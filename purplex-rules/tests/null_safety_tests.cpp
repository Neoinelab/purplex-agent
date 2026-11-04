#include <cstddef>

#include "native_test.h"
#include "rules_call.h"

// Scenario: AGT-001/S-07 결과 조회 함수는 NULL과 범위 밖에 안전하다.
PURPLEX_TEST(accessors_on_a_null_result_return_safe_values) {
    // Given 널 결과 객체.
    PurplexRulesResult* none = nullptr;
    // When
    const int32_t verdict = purplex_rules_result_verdict(none);
    const size_t count = purplex_rules_result_error_count(none);
    const char* error = purplex_rules_result_error(none, 0);
    // Then
    check_that(verdict == PURPLEX_RULES_VERDICT_REJECTED);
    check_that(count == 0);
    check_that(error == nullptr);
}

// Scenario: AGT-001/S-07 결과 조회 함수는 NULL과 범위 밖에 안전하다.
PURPLEX_TEST(error_lookup_outside_the_range_returns_null) {
    // Given 오류가 정확히 하나인 실제 결과.
    const PurplexRulesInput input{nullptr, 0, PURPLEX_RULES_KIND_ANY};
    rules_test::OwnedResult owned;
    check_that(purplex_rules_validate(&input, owned.out()) == PURPLEX_RULES_OK);
    check_that(purplex_rules_result_error_count(owned.get()) == 1);
    // When
    const char* in_range = purplex_rules_result_error(owned.get(), 0);
    const char* just_outside = purplex_rules_result_error(owned.get(), 1);
    const char* far_outside = purplex_rules_result_error(owned.get(), static_cast<size_t>(-1));
    // Then
    check_that(in_range != nullptr);
    check_that(just_outside == nullptr);
    check_that(far_outside == nullptr);
}

// Scenario: AGT-001/S-07 결과 조회 함수는 NULL과 범위 밖에 안전하다.
PURPLEX_TEST(freeing_a_null_result_does_nothing) {
    // Given
    PurplexRulesResult* none = nullptr;
    // When
    purplex_rules_result_free(none);
    // Then 호출이 돌아왔고 이후 검증 호출도 평소처럼 성공한다.
    check_that(rules_test::validate_bytes(nullptr, 0).status == PURPLEX_RULES_OK);
}
