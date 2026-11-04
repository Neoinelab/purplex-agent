#include <cstring>
#include <string>
#include <vector>

#include "eval_policy.h"
#include "native_test.h"

using namespace rules_test;

namespace {

std::vector<std::string> appendix_ids() {
    std::vector<std::string> ids;
    for (int index = 1; index <= 10; ++index) {
        ids.push_back("b1-" + std::to_string(index));
    }
    for (int index = 1; index <= 9; ++index) {
        ids.push_back("b2-" + std::to_string(index));
    }
    return ids;
}

std::string summary_value(const std::string& id, const std::string& key) {
    for (const std::string& line : fixture_lines("rules/appendix-b/" + id + ".summary.txt")) {
        if (line.rfind(key + "=", 0) == 0) {
            return line.substr(key.size() + 1);
        }
    }
    return "<missing " + key + ">";
}

} // namespace

// Scenario: RULE-002/S-02 에이전트가 정규화한 바이트와 DLL이 컴파일한 정책의 해시·규칙 수가 같다.
PURPLEX_TEST(policy_hash_rule_count_and_kind_of_every_appendix_b_fixture_match_the_shared_files) {
    // Given 에이전트 쪽도 읽는 정규화 바이트, When 네이티브 쪽이 컴파일하면,
    // Then 해시, 규칙 수, kind가 .hash와 .summary.txt fixture에 적힌 값이다.
    for (const std::string& id : appendix_ids()) {
        const CompiledPolicy policy = policy_of_fixture(id);
        expect_errors(id + " (compile)", policy.outcome(), "");
        if (!policy.ok()) {
            continue;
        }
        expect_equal(
                id + " (hash)",
                hex16(purplex_rules_policy_hash(policy.get())),
                fixture("appendix-b/" + id + ".hash")
        );
        expect_equal(
                id + " (rules)",
                std::to_string(purplex_rules_policy_rule_count(policy.get())),
                summary_value(id, "rules")
        );
        expect_equal(
                id + " (kind)", kind_name(purplex_rules_policy_kind(policy.get())), summary_value(id, "kind")
        );
    }
}

// Scenario: RULE-002/S-39 정책은 입력 버퍼·결과·다른 정책과 독립이다.
PURPLEX_TEST(a_policy_does_not_depend_on_the_input_buffer_its_result_or_other_policies) {
    // Given 결과가 있는 정책 A(b1-1), 정책 B(b2-1), 같은 바이트를 다시 컴파일한 A2,
    std::string buffer = fixture("appendix-b/b1-1.canonical.json");
    const std::size_t length = buffer.size();
    const PurplexRulesInput input = as_input(buffer, 1);
    PurplexRulesResult* result_a = nullptr;
    PurplexRulesPolicy* policy_a = nullptr;
    PurplexRulesResult* result_a2 = nullptr;
    PurplexRulesPolicy* policy_a2 = nullptr;
    check_that(purplex_rules_policy_compile(&input, &result_a, &policy_a) == 0);
    check_that(purplex_rules_policy_compile(&input, &result_a2, &policy_a2) == 0);
    const CompiledPolicy policy_b = policy_of_fixture("b2-1");
    const std::uint64_t hash_before = purplex_rules_policy_hash(policy_a);
    // When 버퍼를 덮어쓰고 A의 결과와 A2를 해제하면,
    std::memset(buffer.data(), 0xCC, length);
    purplex_rules_result_free(result_a);
    purplex_rules_result_free(result_a2);
    purplex_rules_policy_free(policy_a2);
    // Then A와 B는 이전처럼 판정하고 A는 해시를 유지한다.
    const Evaluated from_a =
            evaluate(policy_a, ldap_request("op=search attrs=[ms-Mcs-AdmPwd] groups=[-513]"));
    expect_equal("A", evaluated_text(from_a, false), "block a1 o0 m0 e-1");
    expect_equal("A hash", hex16(purplex_rules_policy_hash(policy_a)), hex16(hash_before));
    expect_that("A rule json is still readable", purplex_rules_policy_rule_json(policy_a, 0) != nullptr);
    const Evaluated from_b = evaluate(
            policy_b.get(), rpc_call("uuid=e3514235-4b06-11d1-ab04-00c04fc2dcd2 opnum=3 groups=[-516]")
    );
    expect_equal("B", evaluated_text(from_b, false), "allow a1 o1 m0 e-1");
    purplex_rules_policy_free(policy_a);
}
