#include "native_test.h"
#include "rules_call.h"

// Scenario: AGT-001/S-06 잘못된 호출 인수는 상태 -1이고 결과를 내지 않는다.
PURPLEX_TEST(null_input_returns_invalid_argument_and_clears_result) {
    // Given
    PurplexRulesResult* result = rules_test::untouched_marker();
    // When
    const int32_t status = purplex_rules_validate(nullptr, &result);
    // Then
    check_that(status == PURPLEX_RULES_INVALID_ARGUMENT);
    check_that(result == nullptr);
}

// Scenario: AGT-001/S-06 잘못된 호출 인수는 상태 -1이고 결과를 내지 않는다.
PURPLEX_TEST(null_result_pointer_returns_invalid_argument) {
    // Given
    const PurplexRulesInput input{nullptr, 0, PURPLEX_RULES_KIND_ANY};
    // When
    const int32_t status = purplex_rules_validate(&input, nullptr);
    // Then
    check_that(status == PURPLEX_RULES_INVALID_ARGUMENT);
}

// Scenario: AGT-001/S-06 잘못된 호출 인수는 상태 -1이고 결과를 내지 않는다.
PURPLEX_TEST(null_bytes_with_positive_length_returns_invalid_argument_and_clears_result) {
    // Given
    const PurplexRulesInput input{nullptr, 5, PURPLEX_RULES_KIND_ANY};
    PurplexRulesResult* result = rules_test::untouched_marker();
    // When
    const int32_t status = purplex_rules_validate(&input, &result);
    // Then
    check_that(status == PURPLEX_RULES_INVALID_ARGUMENT);
    check_that(result == nullptr);
}

// Scenario: AGT-001/S-06 잘못된 호출 인수는 상태 -1이고 결과를 내지 않는다.
PURPLEX_TEST(expected_kind_above_range_returns_invalid_argument_and_clears_result) {
    // Given
    const PurplexRulesInput input{nullptr, 0, 4};
    PurplexRulesResult* result = rules_test::untouched_marker();
    // When
    const int32_t status = purplex_rules_validate(&input, &result);
    // Then
    check_that(status == PURPLEX_RULES_INVALID_ARGUMENT);
    check_that(result == nullptr);
}

// Scenario: AGT-001/S-06 잘못된 호출 인수는 상태 -1이고 결과를 내지 않는다.
PURPLEX_TEST(negative_expected_kind_returns_invalid_argument_and_clears_result) {
    // Given
    const PurplexRulesInput input{nullptr, 0, -1};
    PurplexRulesResult* result = rules_test::untouched_marker();
    // When
    const int32_t status = purplex_rules_validate(&input, &result);
    // Then
    check_that(status == PURPLEX_RULES_INVALID_ARGUMENT);
    check_that(result == nullptr);
}

// Scenario: AGT-001/S-06 잘못된 호출 인수는 상태 -1이고 결과를 내지 않는다.
PURPLEX_TEST(every_kind_from_zero_to_three_is_accepted_as_a_call) {
    // Given
    const int32_t kinds[] = {
            PURPLEX_RULES_KIND_ANY,
            PURPLEX_RULES_KIND_LDAP_RULE_SET,
            PURPLEX_RULES_KIND_RPC_RULE_SET,
            PURPLEX_RULES_KIND_RPC_PLATFORM_FILTER_SET,
    };
    for (const int32_t kind : kinds) {
        // When
        const rules_test::Validation outcome = rules_test::validate_bytes(nullptr, 0, kind);
        // Then
        check_that(outcome.status == PURPLEX_RULES_OK);
        check_that(outcome.has_result);
    }
}
