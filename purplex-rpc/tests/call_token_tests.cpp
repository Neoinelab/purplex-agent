#include <cstdint>
#include <string>
#include <vector>

#include "call_rig.h"
#include "native_test.h"

namespace {

using purplex_rpc::TokenScope;
using rpc_test::CallRig;
using rpc_test::has;
using rpc_test::kUserSid;
using rpc_test::rule;
using rpc_test::text_of;
using rpc_test::TokenFailure;

constexpr unsigned long kAccessDenied = 5;
const std::string kUuidOnly = std::string("{\"uuid\":\"") + rpc_test::kDrsUuid + "\"}";

// 사용자 SID가 아닌 값이라 맞지 않는 sid 조건입니다.
std::string other_sid_match() {
    return rpc_test::drs_match(",\"sid\":\"S-1-5-21-9-9-9-500\"");
}

// sid 조건이 있어서 맞지 않으면 유효 규칙이 없어 허용하고 기록 1이 된다.
void use_sid_allow_rule(CallRig& t) {
    t.use_rules({rule(
            "sid-allow", "allow", rpc_test::drs_match(std::string(",\"sid\":\"") + kUserSid + "\""), false
    )});
}

} // namespace

// Scenario: RPC-003/S-20 가장 횟수는 판정과 기록 필요에 따라 0번 또는 1번이다.
PURPLEX_TEST(a_sid_condition_makes_one_impersonation_that_reads_user_and_groups) {
    CallRig t;
    t.use_rules({rule("sid-block", "block", other_sid_match(), true)});
    t.call();
    check_that(t.env.impersonate_calls == 1);
    check_that(t.env.fetches == std::vector<TokenScope>{TokenScope::user_and_groups});
}

// Scenario: RPC-003/S-20 가장 횟수는 판정과 기록 필요에 따라 0번 또는 1번이다.
PURPLEX_TEST(an_audited_uuid_only_block_impersonates_once_to_read_the_user_sid_only) {
    CallRig t;
    t.use_rules({rule("uuid-block", "block", kUuidOnly, true)});
    t.call();
    check_that(t.env.impersonate_calls == 1);
    check_that(t.env.fetches == std::vector<TokenScope>{TokenScope::user_only});
}

// Scenario: RPC-003/S-20 가장 횟수는 판정과 기록 필요에 따라 0번 또는 1번이다.
PURPLEX_TEST(an_unaudited_uuid_only_allow_never_impersonates) {
    CallRig t;
    t.use_rules({rule("uuid-allow", "allow", kUuidOnly, false)});
    t.call();
    check_that(t.env.impersonate_calls == 0);
    check_that(t.env.fetches.empty());
}

// Scenario: RPC-003/S-21 토큰을 읽다 실패해도 가장은 한 번 복귀하고 SID 없음으로 판정한다.
PURPLEX_TEST(a_failed_thread_token_open_reverts_once_and_judges_without_a_sid) {
    CallRig t;
    use_sid_allow_rule(t);
    t.env.token_failure = TokenFailure::open_failed;
    t.call();
    check_that(t.env.revert_calls == 1);
    check_that(t.env.judged_decision.matched_rule == -1);
    const std::vector<std::string> lines = t.events();
    check_that(lines.size() == 1);
    check_that(text_of(lines[0], "MatchedRuleName").empty());
    check_that(text_of(lines[0], "ClientSID").empty());
}

// Scenario: RPC-003/S-21 토큰을 읽다 실패해도 가장은 한 번 복귀하고 SID 없음으로 판정한다.
PURPLEX_TEST(a_token_over_the_size_limit_reverts_once_and_judges_without_a_sid) {
    CallRig t;
    use_sid_allow_rule(t);
    t.env.token_failure = TokenFailure::too_large;
    t.call();
    check_that(t.env.revert_calls == 1);
    check_that(t.env.judged_decision.matched_rule == -1);
    const std::vector<std::string> lines = t.events();
    check_that(lines.size() == 1);
    check_that(text_of(lines[0], "ClientSID").empty());
}

// Scenario: RPC-003/S-21 토큰을 읽다 실패해도 가장은 한 번 복귀하고 SID 없음으로 판정한다.
PURPLEX_TEST(an_access_violation_while_reading_the_token_reverts_once_and_runs_the_original_once) {
    CallRig t;
    use_sid_allow_rule(t);
    t.env.token_failure = TokenFailure::access_violation;
    const rpc_test::RunOutcome outcome = t.call();
    check_that(t.env.revert_calls == 1);
    check_that(!outcome.raised);
    check_that(t.original_calls == 1);
    check_that(t.events().empty());
    check_that(t.faults() == 1);
}

// Scenario: RPC-003/S-22 이미 가장 중인 스레드에서는 가장하지 않는다.
PURPLEX_TEST(an_already_impersonating_thread_is_not_impersonated_and_the_sid_allow_does_not_match) {
    CallRig t;
    use_sid_allow_rule(t);
    t.env.already_impersonating = true;
    t.call();
    check_that(t.env.impersonate_calls == 0);
    check_that(t.env.revert_calls == 0);
    check_that(t.env.judged_decision.matched_rule == -1);
}

// Scenario: RPC-003/S-23 상한을 넘는 클라이언트 바인딩 문자열은 자르지 않고 모름으로 판정한다.
PURPLEX_TEST(a_binding_string_over_4096_units_is_unknown_and_the_ip_block_rule_blocks) {
    // Given 끝 표시가 4,097번째 단위에 있는 바인딩 문자열과 원격 주소 조회 실패.
    CallRig t;
    t.env.binding_text = std::u16string(4096, u'a') + u'\0';
    t.env.peer = std::nullopt;
    // And uuid와 ip 10.0.0.1이 있는 block 규칙.
    t.use_rules({rule("ip-block", "block", rpc_test::drs_match(",\"ip\":\"10.0.0.1\""), true)});
    // When 호출을 처리한다.
    const rpc_test::RunOutcome outcome = t.call();
    // Then 판정 입력의 프로토콜은 빈 값이고 IP를 모르는 호출이다.
    check_that(t.env.judged_protocol.empty());
    check_that(t.env.judged_address.empty());
    // And 판정은 차단이다.
    check_that(outcome.raised && outcome.code == kAccessDenied);
    check_that(t.original_calls == 0);
}

// Scenario: RPC-003/S-44 상한을 넘은 클라이언트 바인딩 문자열의 호출도 판정 없이 막지 않고 규칙대로 판정한다.
PURPLEX_TEST(an_over_limit_binding_with_a_known_remote_address_blocks_by_the_uuid_rule) {
    CallRig t;
    t.env.binding_text = std::u16string(4096, u'a') + u'\0';
    t.use_rules({rule("uuid-block", "block", kUuidOnly, true)});
    const rpc_test::RunOutcome outcome = t.call();
    check_that(t.env.judge_calls == 1);
    check_that(outcome.raised && outcome.code == kAccessDenied);
    check_that(t.faults() == 0);
    const std::vector<std::string> lines = t.events();
    check_that(lines.size() == 1);
    check_that(text_of(lines[0], "Protocol").empty());
    check_that(text_of(lines[0], "SourceAddress") == "10.0.0.5");
    check_that(text_of(lines[0], "Action") == "Blocked");
}

// Scenario: RPC-003/S-44 상한을 넘은 클라이언트 바인딩 문자열의 호출도 판정 없이 막지 않고 규칙대로 판정한다.
PURPLEX_TEST(an_over_limit_binding_does_not_match_a_protocol_block_rule_so_the_call_is_allowed) {
    CallRig t;
    t.env.binding_text = std::u16string(4096, u'a') + u'\0';
    t.use_rules(
            {rule("np-block",
                  "block",
                  std::string("{\"uuid\":\"") + rpc_test::kDrsUuid + "\",\"protocol\":\"ncacn_np\"}",
                  true)}
    );
    const rpc_test::RunOutcome outcome = t.call();
    check_that(t.env.judge_calls == 1);
    check_that(!outcome.raised);
    check_that(t.original_calls == 1);
    check_that(t.faults() == 0);
    const std::vector<std::string> lines = t.events();
    check_that(lines.size() == 1);
    check_that(text_of(lines[0], "Protocol").empty());
    check_that(text_of(lines[0], "MatchedRuleName").empty());
    check_that(text_of(lines[0], "Action") == "Allowed");
}

// Scenario: RPC-003/S-44 상한을 넘은 클라이언트 바인딩 문자열의 호출도 판정 없이 막지 않고 규칙대로 판정한다.
PURPLEX_TEST(an_over_limit_binding_with_an_unknown_remote_address_skips_the_ip_allow_and_blocks) {
    CallRig t;
    t.env.binding_text = std::u16string(4096, u'a') + u'\0';
    t.env.peer = std::nullopt;
    t.use_rules(
            {rule("ip-allow",
                  "allow",
                  std::string("{\"uuid\":\"") + rpc_test::kDrsUuid + "\",\"ip\":\"10.0.0.0/8\"}",
                  true),
             rule("uuid-block", "block", kUuidOnly, true)}
    );
    const rpc_test::RunOutcome outcome = t.call();
    check_that(t.env.judge_calls == 1);
    check_that(outcome.raised && outcome.code == kAccessDenied);
    check_that(t.env.judged_decision.matched_rule == 1);
    const std::vector<std::string> lines = t.events();
    check_that(lines.size() == 1);
    check_that(has(lines[0], "\"Action\":\"Blocked\""));
    check_that(t.faults() == 0);
}
