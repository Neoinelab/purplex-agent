// 지금 운영에서 받지 않는 규칙의 거부(PRD FR-RULE-07·08). 판정 엔진의 allow 처리는 다른 시험이 그대로 본다.
#include <cstdint>
#include <string>

#include "native_test.h"
#include "rules_call.h"

namespace {

using rules_test::OwnedResult;

struct Checked {
    int32_t verdict = -1;
    std::string first_error;
};

Checked check(const std::string& rule) {
    const std::string text = R"({"apiVersion":"purplex/v1","kind":"RpcRuleSet","rules":[)" + rule + "]}";
    const PurplexRulesInput input{
            reinterpret_cast<const uint8_t*>(text.data()), text.size(), PURPLEX_RULES_KIND_RPC_RULE_SET
    };
    OwnedResult owned;
    Checked checked;
    if (purplex_rules_check_enforceable(&input, owned.out()) != PURPLEX_RULES_OK) {
        return checked;
    }
    checked.verdict = purplex_rules_result_verdict(owned.get());
    if (purplex_rules_result_error_count(owned.get()) > 0) {
        checked.first_error = purplex_rules_result_error(owned.get(), 0);
    }
    return checked;
}

} // namespace

PURPLEX_TEST(an_allow_rule_is_not_enforceable) {
    const Checked checked = check(R"({"action":"allow","match":{"opnum":3}})");
    check_that(checked.verdict != 1);
    check_that(checked.first_error.find("allow 규칙은 지금 사용할 수 없습니다") != std::string::npos);
}

PURPLEX_TEST(a_rule_without_an_action_is_an_allow_rule_and_is_not_enforceable) {
    check_that(check(R"({"match":{"opnum":3}})").verdict != 1);
}

PURPLEX_TEST(a_block_rule_without_a_condition_is_not_enforceable) {
    const Checked checked = check(R"({"action":"block"})");
    check_that(checked.verdict != 1);
    check_that(checked.first_error.find("조건 없는 block") != std::string::npos);
}

PURPLEX_TEST(a_block_rule_with_a_condition_is_enforceable) {
    check_that(check(R"({"action":"block","match":{"opnum":3}})").verdict == 1);
}
