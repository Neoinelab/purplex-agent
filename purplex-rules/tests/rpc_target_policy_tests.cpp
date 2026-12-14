// RPC-006 DLL 층 판정과 계약 예시(b3, 섞은 예시, target 없는 기존 예시).
#include <string>
#include <vector>

#include "eval_policy.h"
#include "native_test.h"

using namespace rules_test;

namespace {

const std::string kReg = "338cd001-2244-31f1-aaaa-900038001003";
const std::string kEfs = "df1941c5-fe89-4e79-bf10-463657acf44d";
const std::string kDrs = "e3514235-4b06-11d1-ab04-00c04fc2dcd2";

struct TargetDecision {
    std::string rules;
    std::string call;
    std::int32_t action;
    std::int32_t matched;
};

std::string verdict_of(std::int32_t action, std::int32_t matched) {
    const std::string name = action == PURPLEX_RULES_ACTION_BLOCK ? "block" : "allow";
    return name + " 대표 " + std::to_string(matched);
}

void expect_decision(const CompiledPolicy& policy, const TargetDecision& row) {
    const std::string label = row.rules + " | " + row.call;
    const Evaluated got = evaluate_text(policy, row.call);
    expect_equal(label + " (status)", std::to_string(got.status), "0");
    expect_equal(
            label,
            verdict_of(got.decision.action, got.decision.matched_rule),
            verdict_of(row.action, row.matched)
    );
}

// 예시 입력을 표준 문맥으로 정규화해 기록한 바이트와 해시가 같은지 본다.
Outcome expect_recorded(const std::string& id) {
    const Outcome outcome = run_normalize(fixture(id + ".json"), standard_context());
    expect_errors(id, outcome, "");
    expect_equal(id + " bytes", outcome.canonical, fixture(id + ".canonical.json"));
    expect_equal(id + " hash", hex16(outcome.hash), fixture(id + ".hash"));
    return outcome;
}

std::string name_of(const PurplexRulesPolicy* policy, std::size_t index) {
    const char* name = purplex_rules_policy_rule_name(policy, index);
    return name != nullptr ? name : "NULL";
}

} // namespace

// Scenario: RPC-006/S-05 target이 없는 기존 RpcRuleSet 예시는 바이트와 해시가 그대로다.
PURPLEX_TEST(rpc_examples_without_target_keep_their_bytes_and_hash) {
    // Given 바꾸지 않은 예시. When 표준 문맥으로 정규화한다. Then 저장소의 바이트와 해시와 같다.
    for (const std::string id : {"rpc-empty", "appendix-b/b2-1", "appendix-b/b2-5", "appendix-b/b2-9"}) {
        expect_recorded(id);
    }
}

// Scenario: RPC-006/S-06 platform 규칙은 DLL 판정에서 맞지 않는다.
PURPLEX_TEST(platform_only_rules_never_match_in_the_dll_decision) {
    // Given platform 규칙이 있는 문서와 그 규칙에 맞는 호출.
    const std::vector<TargetDecision> rows = {
            {R"j({"action":"allow","target":"platform","match":{"uuid":")j" + kReg +
                     R"j(","ip":"10.0.70.5"}},{"action":"block","match":{"uuid":")j" + kReg + R"j("}})j",
             "uuid=" + kReg + " proto=ncacn_ip_tcp ip=10.0.70.5",
             PURPLEX_RULES_ACTION_BLOCK,
             1},
            {R"j({"action":"block","target":"platform","match":{"uuid":")j" + kEfs + R"j("}})j",
             "uuid=" + kEfs + " proto=ncacn_np ip=10.0.70.6",
             PURPLEX_RULES_ACTION_ALLOW,
             -1},
            {R"j({"action":"block","target":"both","match":{"uuid":")j" + kEfs +
                     R"j(","protocol":"ncacn_np"}})j",
             "uuid=" + kEfs + " proto=ncacn_np ip=10.0.70.6",
             PURPLEX_RULES_ACTION_BLOCK,
             0},
            {R"j({"action":"block","target":"both"})j",
             "uuid=" + kDrs + " opnum=3 proto=ncacn_ip_tcp ip=10.0.70.6",
             PURPLEX_RULES_ACTION_BLOCK,
             0},
    };
    for (const TargetDecision& row : rows) {
        // When 정책으로 판정한다. Then 동작과 대표 규칙이 기대와 같다.
        const CompiledPolicy policy = policy_of(rpc(row.rules));
        if (policy_is_usable(row.rules, policy)) {
            expect_decision(policy, row);
        }
    }
}

// Scenario: RPC-006/S-07 규칙 수와 이름은 파일 위치 그대로다.
PURPLEX_TEST(rule_count_and_names_keep_file_positions) {
    // Given 섞은 예시의 정규화 문서로 만든 정책.
    const CompiledPolicy policy(
            fixture("extra/rpc-target-mixed.canonical.json"), PURPLEX_RULES_KIND_RPC_RULE_SET
    );
    if (!policy_is_usable("mixed", policy)) {
        return;
    }
    // When 조회 함수를 부른다. Then platform 규칙도 번호를 그대로 차지한다.
    expect_equal("rule_count", std::to_string(purplex_rules_policy_rule_count(policy.get())), "4");
    expect_equal("rule_name(1)", name_of(policy.get(), 1), "EFSRPC 원격 호출 차단");
    expect_equal("rule_name(3)", name_of(policy.get(), 3), "원격 레지스트리 차단 - TCP");
}

// Scenario: RPC-006/S-08 바뀐 b3는 RpcRuleSet으로 정규화되고 지금과 같은 Windows 필터 계획이 된다.
PURPLEX_TEST(changed_b3_normalizes_as_a_rpc_rule_set_with_the_recorded_bytes) {
    // Given 표준 문맥. When b3.json을 정규화한다. Then 기록한 바이트와 해시이고 종류는 RpcRuleSet이다.
    const Outcome outcome = expect_recorded("appendix-b/b3");
    expect_equal("kind", std::to_string(outcome.kind), std::to_string(PURPLEX_RULES_KIND_RPC_RULE_SET));
}

// Scenario: RPC-006/S-09 섞은 예시에서 DLL과 Windows가 각자의 규칙만 쓴다.
PURPLEX_TEST(mixed_example_is_decided_by_the_dll_with_dll_target_rules_only) {
    // Given 표준 문맥. When 섞은 예시를 정규화한다. Then 기록한 바이트이고 rules[0]에는 target이 없다.
    const Outcome outcome = expect_recorded("extra/rpc-target-mixed");
    const std::string rules = rules_of(outcome.canonical);
    expect_that(
            "rules[0] has no target key",
            rules.substr(0, rules.find("},{")).find("\"target\"") == std::string::npos
    );
    const CompiledPolicy policy(outcome.canonical, PURPLEX_RULES_KIND_RPC_RULE_SET);
    if (!policy_is_usable("mixed", policy)) {
        return;
    }
    // And DLL 판정은 DLL 대상 규칙만 본다.
    const std::vector<TargetDecision> rows = {
            {"mixed", "uuid=" + kDrs + " opnum=3", PURPLEX_RULES_ACTION_BLOCK, 0},
            {"mixed", "uuid=" + kEfs + " proto=ncacn_ip_tcp ip=10.0.70.6", PURPLEX_RULES_ACTION_ALLOW, -1},
            {"mixed", "uuid=" + kReg + " proto=ncacn_ip_tcp ip=10.0.70.5", PURPLEX_RULES_ACTION_ALLOW, 2},
            {"mixed", "uuid=" + kReg + " proto=ncacn_ip_tcp ip=10.0.70.6", PURPLEX_RULES_ACTION_BLOCK, 3},
    };
    for (const TargetDecision& row : rows) {
        expect_decision(policy, row);
    }
}
