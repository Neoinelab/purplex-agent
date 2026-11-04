#include <new>
#include <stdexcept>

#include "export_fence.h"
#include "native_test.h"
#include "purplex_rules.h"

namespace {

// 본문을 울타리 안에서 실행하고 예외가 밖으로 새는지 함께 확인합니다.
template <typename Body> int32_t run_and_expect_no_escape(Body&& body) {
    int32_t status = 12345;
    bool escaped = false;
    try {
        status = purplex_rules::fenced_status(body);
    } catch (...) {
        escaped = true;
    }
    check_that(!escaped);
    return status;
}

} // namespace

// Scenario: AGT-001/S-08 내보내기 울타리는 C++ 예외를 상태 코드로 바꾼다.
PURPLEX_TEST(fence_turns_bad_alloc_into_out_of_memory) {
    // Given
    // When
    const int32_t status = run_and_expect_no_escape([] { throw std::bad_alloc(); });
    // Then
    check_that(status == PURPLEX_RULES_OUT_OF_MEMORY);
}

// Scenario: AGT-001/S-08 내보내기 울타리는 C++ 예외를 상태 코드로 바꾼다.
PURPLEX_TEST(fence_turns_runtime_error_into_internal_error) {
    const int32_t status = run_and_expect_no_escape([] { throw std::runtime_error("boom"); });
    check_that(status == PURPLEX_RULES_INTERNAL_ERROR);
}

// Scenario: AGT-001/S-08 내보내기 울타리는 C++ 예외를 상태 코드로 바꾼다.
PURPLEX_TEST(fence_turns_a_non_standard_exception_into_internal_error) {
    const int32_t status = run_and_expect_no_escape([] { throw 7; });
    check_that(status == PURPLEX_RULES_INTERNAL_ERROR);
}

// Scenario: AGT-001/S-08 내보내기 울타리는 C++ 예외를 상태 코드로 바꾼다.
PURPLEX_TEST(fence_returns_ok_when_the_body_does_not_throw) {
    bool ran = false;
    const int32_t status = run_and_expect_no_escape([&ran] { ran = true; });
    check_that(ran);
    check_that(status == PURPLEX_RULES_OK);
}
