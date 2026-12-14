// LDAP-008: 컴파일한 정책에서 유효 상한을 읽는 C 함수.
#include <cstdint>
#include <memory>
#include <string>

#include "native_test.h"
#include "rule_text.h"

using namespace rules_test;

namespace {

struct PolicyFree {
    void operator()(PurplexRulesPolicy* policy) const {
        purplex_rules_policy_free(policy);
    }
};
using Policy = std::unique_ptr<PurplexRulesPolicy, PolicyFree>;

Policy compile(const std::string& canonical_path, std::int32_t kind) {
    const std::string canonical = fixture(canonical_path);
    const PurplexRulesInput input = as_input(canonical, kind);
    OwnedResult result;
    PurplexRulesPolicy* raw = nullptr;
    const std::int32_t status = purplex_rules_policy_compile(&input, result.out(), &raw);
    expect_that(canonical_path + " compiles", status == PURPLEX_RULES_OK && raw != nullptr);
    return Policy{raw};
}

// 함수가 출력 자리를 건드렸는지 알아보는 표식 값이다.
PurplexRulesLdapInputLimits marked() {
    return PurplexRulesLdapInputLimits{11, 12, 13, 14, 15, 16};
}

std::string text_of(const PurplexRulesLdapInputLimits& limits) {
    return std::to_string(limits.max_field_bytes) + "," + std::to_string(limits.max_filter_depth) + "," +
           std::to_string(limits.max_filter_items) + "," + std::to_string(limits.max_filter_bytes) + "," +
           std::to_string(limits.max_attribute_count) + "," + std::to_string(limits.max_attribute_bytes);
}

void check_limits(const PurplexRulesPolicy* policy, std::int32_t status, const std::string& limits) {
    PurplexRulesLdapInputLimits out = marked();
    const std::int32_t actual = purplex_rules_policy_ldap_input_limits(policy, &out);
    expect_equal("status", std::to_string(actual), std::to_string(status));
    expect_equal("limits", text_of(out), limits);
}

} // namespace

static_assert(sizeof(PurplexRulesLdapInputLimits) == 24, "x64 ABI layout");

// Scenario: LDAP-008/S-08 정책에서 유효 상한을 읽는 함수.
PURPLEX_TEST(an_ldap_policy_without_limits_reports_the_six_defaults) {
    // Given 빈 LDAP 규칙으로 컴파일한 정책.
    const Policy policy = compile("ldap-empty.canonical.json", PURPLEX_RULES_KIND_LDAP_RULE_SET);
    // When 함수를 부른다. Then 상태 0과 기본값이다.
    check_limits(policy.get(), 0, "1048576,32,65536,1048576,65536,4194304");
}

// Scenario: LDAP-008/S-08 정책에서 유효 상한을 읽는 함수.
PURPLEX_TEST(an_ldap_policy_reports_the_written_limits_and_defaults_for_the_rest) {
    // Given 두 항목을 바꾼 LDAP 정책.
    const Policy policy = compile("extra/ldap-input-limits.canonical.json", PURPLEX_RULES_KIND_LDAP_RULE_SET);
    // When 함수를 부른다. Then 적은 값과 나머지 기본값이다.
    check_limits(policy.get(), 0, "1048576,16,65536,1048576,65536,8388608");
}

// Scenario: LDAP-008/S-08 정책에서 유효 상한을 읽는 함수.
PURPLEX_TEST(an_rpc_policy_is_an_invalid_argument_and_leaves_the_output_alone) {
    // Given RPC 정책.
    const Policy policy = compile("rpc-empty.canonical.json", PURPLEX_RULES_KIND_RPC_RULE_SET);
    // When 함수를 부른다. Then 상태 -1이고 출력은 그대로다.
    check_limits(policy.get(), PURPLEX_RULES_INVALID_ARGUMENT, text_of(marked()));
}

// Scenario: LDAP-008/S-08 정책에서 유효 상한을 읽는 함수.
PURPLEX_TEST(a_null_policy_or_output_is_an_invalid_argument) {
    // Given NULL 정책. Then 상태 -1이고 출력은 그대로다.
    check_limits(nullptr, PURPLEX_RULES_INVALID_ARGUMENT, text_of(marked()));
    // Given LDAP 정책과 NULL 출력 자리. Then 상태 -1이다.
    const Policy policy = compile("ldap-empty.canonical.json", PURPLEX_RULES_KIND_LDAP_RULE_SET);
    const std::int32_t status = purplex_rules_policy_ldap_input_limits(policy.get(), nullptr);
    expect_equal("status", std::to_string(status), std::to_string(PURPLEX_RULES_INVALID_ARGUMENT));
}
