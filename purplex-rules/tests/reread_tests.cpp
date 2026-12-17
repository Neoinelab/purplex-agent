#include <string>
#include <vector>

#include "core_bridge.h"
#include "fixture_catalog.h"
#include "native_test.h"

using namespace rules_test;

namespace {

struct RereadCase {
    std::string input;
    std::int32_t kind;
    std::string reason; // 비어 있으면 적용 가능하다는 뜻.
};

const std::string kEmptyRules = R"j("rules":[])j";

std::string with_rules(const std::string& canonical_empty, const std::string& rules) {
    std::string text = canonical_empty;
    text.replace(text.find(kEmptyRules), kEmptyRules.size(), "\"rules\":[" + rules + "]");
    return text;
}

void expect_reread(const std::string& label, const RereadOutcome& outcome, const std::string& reason) {
    const std::string actual = outcome.applicable && outcome.reasons.empty() ? "" : joined(outcome.reasons);
    const bool right_verdict = outcome.applicable == reason.empty();
    if (!right_verdict || actual != reason) {
        fail_case(label, (outcome.applicable ? "applicable: " : "not applicable: ") + joined(outcome.reasons),
                  reason.empty() ? "applicable" : reason);
    }
}

void check_reread_cases(const std::vector<RereadCase>& cases) {
    for (const RereadCase& row : cases) {
        expect_reread(row.input, core_reread(row.input, row.kind), row.reason);
    }
}

std::string different_at(int offset) {
    return "문서: 정규화 문서가 아닙니다 (offset " + std::to_string(offset) + "에서 다름)";
}

} // namespace

// Scenario: RULE-001/S-34 정규화 결과는 재읽기를 통과한다.
PURPLEX_TEST(canonical_bytes_of_every_passing_fixture_can_be_applied) {
    // Given 통과하는 LDAP·RPC fixture 각각의 정규화 바이트.
    const NormalizeContext context = standard_context();
    for (const std::string& path : accepted_fixture_paths()) {
        const Outcome normalized = run_normalize(fixture(path), context);
        expect_errors(path, normalized, "");
        const bool reread_kind = normalized.kind == PURPLEX_RULES_KIND_LDAP_RULE_SET ||
                                 normalized.kind == PURPLEX_RULES_KIND_RPC_RULE_SET;
        if (!reread_kind) {
            continue;
        }
        // When 그 kind로 다시 읽으면, Then 이유 없이 적용 가능하다.
        expect_reread(path, core_reread(normalized.canonical, normalized.kind), "");
    }
}

// Scenario: RULE-001/S-35 정규화 문서가 아니면 적용하지 않는다.
PURPLEX_TEST(bytes_that_are_not_the_canonical_form_are_refused_with_the_first_differing_offset) {
    // Given 올바른 문서이지만 정규화된 형태와 바이트가 같지 않은 입력.
    const std::string empty = fixture("ldap-empty.canonical.json");
    const std::string swapped = std::string(R"j({"kind":"LdapRuleSet","apiVersion":"purplex/v1",)j") +
                                empty.substr(std::string(R"j({"apiVersion":"purplex/v1","kind":"LdapRuleSet",)j").size());
    const std::string no_condition_rule = R"j({"action":"block","audit":true,"match":{"users":["*"]}})j";
    // When kind 1로 다시 읽으면, Then 처음 다른 바이트를 짚어 거부된다.
    check_reread_cases({
            {std::string(" ") + fixture("appendix-b/b1-1.canonical.json"), 1, different_at(0)},
            {empty + "\n", 1, different_at(122)},
            {swapped, 1, different_at(2)},
            {with_rules(empty, no_condition_rule), 1, different_at(150)},
            {with_rules(empty, R"j({"action":"BLOCK","audit":true})j"), 1, different_at(131)},
            {with_rules(empty, R"j({"action":"allow","audit":true})j"), 1,
             "rules[0]: 조건 없는 allow 규칙은 모든 block을 무력화하므로 허용하지 않습니다"},
    });
}

// Scenario: RULE-001/S-36 재읽기의 SID 경계 (LDAP 그룹 이름은 받고, RPC 별칭은 거부).
PURPLEX_TEST(re_read_accepts_unresolved_ldap_group_names_but_not_unresolved_rpc_aliases) {
    // Given 그룹 이름, 숫자 그룹 SID, 별칭, 숫자 RPC SID가 든 정규화 모양의 문서.
    const std::string ldap_empty = fixture("ldap-empty.canonical.json");
    const std::string rpc_empty = fixture("rpc-empty.canonical.json");
    const std::string group_rule = R"j({"action":"block","audit":true,"match":{"groups":[")j" + sid_of(1105) + R"j("]}})j";
    const std::string rpc_rule = R"j({"action":"block","audit":true,"match":{"sid":")j";
    // When 다시 읽으면, Then LDAP 그룹 이름은 통과하고 RPC 별칭은 거부된다.
    check_reread_cases({
            {fixture("extra/ldap-unresolved-group.canonical.json"), 1, ""},
            {with_rules(ldap_empty, group_rule), 1, ""},
            {with_rules(rpc_empty, rpc_rule + "DD\"}}"), 2, "rules[0].match.sid: SID로 바꾸지 못했습니다 (DD)"},
            {with_rules(rpc_empty, rpc_rule + sid_of(516) + "\"}}"), 2, ""},
    });
}

// Scenario: RULE-001/S-37 재읽기도 같은 상한과 kind를 지킨다.
PURPLEX_TEST(re_read_keeps_the_size_depth_rule_count_encoding_and_kind_limits) {
    // Given 각 상한을 어기는 입력.
    const std::string rpc_canonical = fixture("rpc-empty.canonical.json");
    const std::string block_rule = R"j({"action":"block","audit":true})j";
    const std::string many_rules = repeat(block_rule + ",", 8192) + block_rule;
    // When kind 1로 다시 읽으면, Then 각각 검증과 같은 이유로 거부된다.
    check_reread_cases({
            {std::string(1048577, ' '), 1, "offset 1048576: 문서 크기가 상한 1048576바이트를 넘었습니다 (1048577바이트)"},
            {repeat("[", 33) + repeat("]", 33), 1, "offset 32: 중첩 깊이가 상한 32를 넘었습니다"},
            {with_rules(fixture("ldap-empty.canonical.json"), many_rules), 1,
             "rules: 규칙 수가 상한 8192개를 넘었습니다 (8193개)"},
            {bytes_of({0x5B, 0x22, 0xC3, 0x28, 0x22, 0x5D}), 1, "offset 2: 잘못된 UTF-8 바이트입니다"},
            {rpc_canonical, 1, "kind: LDAP 규칙 배포에는 LdapRuleSet 문서가 필요합니다 (RpcRuleSet)"},
    });
}
