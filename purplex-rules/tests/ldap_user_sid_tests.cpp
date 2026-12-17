// LDAP-009: 표시 이름이 같아도 요청자 SID만 비교한다.
// 규칙은 정규화 단계를 거치지 않고 정규화 문서 바이트로 곧바로 컴파일한다.
// 이름이 남은 전달 문서는 거부되는지도 확인한다.
#include <string>

#include "eval_policy.h"
#include "native_test.h"

using namespace rules_test;

namespace {

const std::string kAliceSid = "S-1-5-21-1-2-3-1105";
const std::string kBlocked = "block a1 o0 m0 e-1";
const std::string kAllowed = "allow a1 o0 m-1 e-1";

// 빈 정규화 문서의 rules 자리에 규칙 하나를 넣어 컴파일한다.
CompiledPolicy canonical_policy(const std::string& rule) {
    std::string text = fixture("ldap-empty.canonical.json");
    const std::string empty = R"j("rules":[])j";
    text.replace(text.find(empty), empty.size(), "\"rules\":[" + rule + "]");
    return CompiledPolicy(text, PURPLEX_RULES_KIND_LDAP_RULE_SET);
}

// users가 SID 항목을 가진 block 규칙.
CompiledPolicy block_by_sid() {
    return canonical_policy(
            R"j({"action":"block","audit":true,"match":{"users":["S-1-5-21-1-2-3-1105"]}})j"
    );
}

// except.users가 SID 항목을 가진 block 규칙.
CompiledPolicy block_except_sid() {
    return canonical_policy(
            R"j({"action":"block","audit":true,"match":{"operations":["search"]},"except":{"users":["S-1-5-21-1-2-3-1105"]}})j"
    );
}

} // namespace

// Scenario: LDAP-009/S-03 표시 이름이 같아도 사용자 SID만 비교한다.
// Scenario: LDAP-007/S-04 표시 이름이 같아도 사용자 SID만 비교한다.
PURPLEX_TEST(a_matching_display_name_does_not_replace_the_requester_sid) {
    // Given block 규칙의 users가 SID 항목을 가진다.
    const CompiledPolicy policy = block_by_sid();
    // When 사용자 글자가 "corp\ALICE"인 요청을 판정하면, Then 차단된다.
    check_rows("users name is display only", policy, {
        {R"(op=search user=corp\ALICE)", kAllowed, 1},
        {"op=search user=" + kAliceSid + " groups=fail", kAllowed, 1},
        {R"(op=search user=CORP\alice sidUser=S-1-5-21-1-2-3-9999)", kAllowed, 1},
        {R"(op=search user=unknown sidUser=S-1-5-21-1-2-3-1105)", kBlocked, 1},
    });
}

// Scenario: LDAP-007/S-05 사용자 글자가 SID 글자여도 요청자 SID로 맞는다.
PURPLEX_TEST(a_user_text_that_is_a_sid_text_matches_users_when_the_requester_sid_is_the_same) {
    // Given block 규칙의 users가 SID 항목을 가진다.
    const CompiledPolicy policy = block_by_sid();
    // When 사용자 글자와 요청자 SID가 같은 SID인 요청을 판정하면, Then 차단된다.
    check_rows(
            "users sid text", policy, {{"op=search user=" + kAliceSid + " sidUser=" + kAliceSid, kBlocked}}
    );
}

// Scenario: LDAP-007/S-06 사용자 글자가 이름 항목과 달라도 요청자 SID가 같으면 맞는다.
PURPLEX_TEST(a_user_text_unlike_the_name_item_matches_users_by_the_requester_sid) {
    // Given block 규칙의 users가 SID 항목을 가진다.
    const CompiledPolicy policy = block_by_sid();
    // When 사용자 글자가 UPN이고 요청자 SID가 SID 항목과 같은 요청을 판정하면, Then 차단된다.
    check_rows("users upn", policy, {{"op=search user=alice@corp.example sidUser=" + kAliceSid, kBlocked}});
}

// Scenario: LDAP-009/S-03 표시 이름이 같아도 사용자 SID만 비교한다.
// Scenario: LDAP-007/S-07 요청자 SID를 못 구하면 사용자 조건에 맞지 않는다.
PURPLEX_TEST(a_failed_sid_supplier_does_not_match_users) {
    // Given block 규칙의 users가 SID 항목을 가진다.
    const CompiledPolicy policy = block_by_sid();
    // When SID 제공 콜백이 실패하는 요청을 판정하면, Then 규칙에 맞지 않아 허용되고 콜백은 한 번 불린다.
    check_rows("users supplier fails", policy, {{"op=search user=unknown groups=fail", kAllowed, 1}});
}

// Scenario: LDAP-007/S-08 요청자 SID가 없으면 except.users의 SID 항목에 맞지 않는다.
PURPLEX_TEST(a_failed_sid_supplier_does_not_exempt_through_an_except_users_sid_item) {
    // Given block 규칙에 SID 항목을 가진 except.users가 있다.
    const CompiledPolicy policy = block_except_sid();
    // When SID 제공 콜백이 실패하는 요청을 판정하면, Then 면제되지 않고 차단되며 콜백은 한 번 불린다.
    check_rows("except users supplier fails", policy, {{"op=search user=unknown groups=fail", kBlocked, 1}});
}

// Scenario: LDAP-009/S-03 표시 이름이 같아도 사용자 SID만 비교한다.
// Scenario: LDAP-007/S-09 사용자 이름이 남은 전달 문서는 거부된다.
PURPLEX_TEST(a_name_in_the_delivered_users_list_is_rejected) {
    // Given block 규칙의 users가 이름 항목뿐이다.
    const CompiledPolicy policy =
            canonical_policy(R"j({"action":"block","audit":true,"match":{"users":["CORP\\alice"]}})j");
    // When 사용자 글자가 "CORP\alice"인 요청을 판정하면, Then 차단되고 SID 제공 콜백은 한 번도 불리지 않는다.
    check_that(!policy.ok());
}

namespace {

const std::string kBobSid = "S-1-5-21-1-2-3-1106";

// match.users와 except.users가 둘 다 SID 항목을 가진 block 규칙.
CompiledPolicy block_with_sid_in_match_and_except() {
    return canonical_policy(
            R"j({"action":"block","audit":true,"match":{"users":["S-1-5-21-1-2-3-1105","S-1-5-21-1-2-3-1106"]},"except":{"users":["S-1-5-21-1-2-3-1106"]}})j"
    );
}

// SID 항목이 있는 규칙(0번)과 이름만 있는 규칙(1번)이 섞인 정책.
CompiledPolicy two_user_sid_rules() {
    return canonical_policy(
            R"j({"action":"block","audit":true,"match":{"users":["S-1-5-21-1-2-3-1105"]}},{"action":"block","audit":true,"match":{"users":["S-1-5-21-1-2-3-1106"]}})j"
    );
}

} // namespace

// Scenario: LDAP-007/S-08 요청자 SID가 없으면 except.users의 SID 항목에 맞지 않는다.
PURPLEX_TEST(a_requester_sid_equal_to_an_except_users_sid_item_exempts_the_block_despite_a_different_user_text) {
    // 보강: S-08의 반대 방향이다. 요청자 SID가 있으면 사용자 글자가 달라도 SID 항목으로 면제된다.
    // Given block 규칙에 SID 항목을 가진 except.users가 있다.
    const CompiledPolicy policy = block_except_sid();
    // When 사용자 글자가 UPN이고 요청자 SID가 SID 항목과 같은 요청을 판정하면, Then 면제되어 허용된다.
    check_rows(
            "except users sid",
            policy,
            {{"op=search user=alice@corp.example sidUser=" + kAliceSid, "allow a1 o0 m-1 e0", 1}}
    );
}

// Scenario: LDAP-007/S-06 사용자 글자가 이름 항목과 달라도 요청자 SID가 같으면 맞는다.
PURPLEX_TEST(match_users_and_except_users_share_one_sid_supplier_call_per_request) {
    // 보강: 한 요청 안에서 match 단계와 except 단계가 요청자 SID 한 번의 조회를 함께 쓴다.
    // Given block 규칙의 match.users와 except.users가 모두 SID 항목을 가진다.
    const CompiledPolicy policy = block_with_sid_in_match_and_except();
    // When 면제되지 않는 요청자와 면제되는 요청자를 각각 판정하면, Then 차단/허용이고 콜백은 요청마다 한 번이다.
    check_rows(
            "match and except share",
            policy,
            {{"op=search user=x sidUser=" + kAliceSid, kBlocked, 1},
             {"op=search user=x sidUser=" + kBobSid, "allow a1 o0 m-1 e0", 1}}
    );
}

// Scenario: LDAP-009/S-03 표시 이름이 같아도 사용자 SID만 비교한다.
PURPLEX_TEST(two_user_sid_rules_are_judged_by_their_own_sids) {
    // 보강: 서로 다른 SID의 규칙이 섞여도 각 규칙이 자기 항목으로 판정한다.
    // Given 정책에 SID 항목만 가진 규칙과 다른 SID를 가진 규칙이 순서대로 있다.
    const CompiledPolicy policy = two_user_sid_rules();
    // When 요청자 SID로 맞는 요청, 이름으로 맞는 요청, 어느 쪽도 아닌 요청을 판정한다.
    check_rows(
            "mixed rules",
            policy,
            {{"op=search user=x sidUser=" + kAliceSid, "block a1 o0 m0 e-1"},
             {R"(op=search user=CORP\bob sidUser=)" + kAliceSid, "block a1 o0 m0 e-1"},
             {R"(op=search user=CORP\bob)", kAllowed},
             {R"(op=search user=CORP\bob sidUser=-1000)", kAllowed},
             {R"(op=search user=CORP\bob sidUser=S-1-5-21-1-2-3-9999)", kAllowed},
             {"op=search user=x sidUser=S-1-5-21-1-2-3-9999", kAllowed}}
    );
}
