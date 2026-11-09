#include <cstdint>
#include <optional>
#include <stdexcept>

#ifndef NOMINMAX
#define NOMINMAX
#endif
#include <windows.h>

#include "fault_barrier.h"
#include "native_test.h"

namespace {

using purplex_hostkit::BarrierCall;
using purplex_hostkit::FaultCounter;

// 0은 C++ 예외, 그 밖의 값은 그 코드의 구조적 예외를 올립니다.
constexpr unsigned long kCppException = 0;
constexpr int kOriginalValue = 7;
constexpr int kBlockedValue = 50;

void raise_fault(unsigned long code) {
    if (code == kCppException) {
        throw std::runtime_error("fault");
    }
    RaiseException(code, 0, 0, nullptr);
}

// 원래 함수 대역: 부른 횟수를 세고, 정해진 오류가 있으면 올립니다.
struct Original {
    int calls = 0;
    std::optional<unsigned long> fault;

    int operator()() {
        ++calls;
        if (fault.has_value()) {
            raise_fault(*fault);
        }
        return kOriginalValue;
    }
};

// 호출자까지 밖으로 나온 오류입니다.
struct Escaped {
    bool cpp_exception = false;
    unsigned long seh_code = 0;
};

// C++ 예외는 그대로 통과시키고 구조적 예외만 코드로 돌려줍니다.
template <class Action> unsigned long escaped_seh_code(Action& action) {
    __try {
        action();
    } __except (GetExceptionCode() == 0xE06D7363 ? EXCEPTION_CONTINUE_SEARCH : EXCEPTION_EXECUTE_HANDLER) {
        return GetExceptionCode();
    }
    return 0;
}

template <class Action> Escaped run_and_capture(Action action) {
    Escaped escaped;
    try {
        escaped.seh_code = escaped_seh_code(action);
    } catch (const std::runtime_error&) {
        escaped.cpp_exception = true;
    }
    return escaped;
}

void check_fault_before_decision(unsigned long fault) {
    // Given 판정 전에 오류를 내는 본문.
    FaultCounter counter;
    Original original;
    int returned = 0;
    // When fault_barrier 안에서 실행한다.
    const Escaped escaped = run_and_capture([&] {
        returned = purplex_hostkit::fault_barrier(counter, original, [&](BarrierCall<int>&) -> int {
            raise_fault(fault);
            return -1;
        });
    });
    // Then 오류는 밖으로 나오지 않고, 원래 함수를 한 번 부른 값을 돌려주며, 잡은 횟수가 1 늘어난다.
    check_that(!escaped.cpp_exception && escaped.seh_code == 0);
    check_that(original.calls == 1);
    check_that(returned == kOriginalValue);
    check_that(counter.caught() == 1);
}

void check_fault_after_allow(unsigned long fault) {
    // Given 판정이 허용이고 기록 단계에서 오류를 내는 본문.
    FaultCounter counter;
    Original original;
    int returned = 0;
    // When fault_barrier 안에서 실행한다.
    const Escaped escaped = run_and_capture([&] {
        returned = purplex_hostkit::fault_barrier(counter, original, [&](BarrierCall<int>& call) -> int {
            call.allow();
            raise_fault(fault);
            return -1;
        });
    });
    // Then 허용 판정의 결과인 원래 함수의 값을 돌려주고 원래 함수는 한 번 불린다.
    check_that(!escaped.cpp_exception && escaped.seh_code == 0);
    check_that(returned == kOriginalValue);
    check_that(original.calls == 1);
}

void check_fault_in_original(unsigned long fault) {
    // Given 오류를 내는 원래 함수.
    FaultCounter counter;
    Original original;
    original.fault = fault;
    // When fault_barrier 안에서 실행한다.
    const Escaped escaped = run_and_capture([&] {
        purplex_hostkit::fault_barrier(counter, original, [&](BarrierCall<int>& call) -> int {
            call.allow();
            return call.call_original();
        });
    });
    // Then 같은 오류가 호출자에게 전달되고 원래 함수는 한 번만 불리며 잡은 횟수는 그대로이다.
    check_that(fault == kCppException ? escaped.cpp_exception : escaped.seh_code == fault);
    check_that(original.calls == 1);
    check_that(counter.caught() == 0);
}

} // namespace

// Scenario: LDAP-001/S-32 판정 전 오류는 원래 함수를 한 번 부른다.
PURPLEX_TEST(a_cpp_exception_before_the_decision_calls_the_original_once) {
    check_fault_before_decision(kCppException);
}

// Scenario: LDAP-001/S-32 판정 전 오류는 원래 함수를 한 번 부른다.
PURPLEX_TEST(access_violation_before_the_decision_calls_the_original_once) {
    check_fault_before_decision(0xC0000005);
}

// Scenario: LDAP-001/S-32 판정 전 오류는 원래 함수를 한 번 부른다.
PURPLEX_TEST(datatype_misalignment_before_the_decision_calls_the_original_once) {
    check_fault_before_decision(0x80000002);
}

// Scenario: LDAP-001/S-32 판정 전 오류는 원래 함수를 한 번 부른다.
PURPLEX_TEST(array_bounds_exceeded_before_the_decision_calls_the_original_once) {
    check_fault_before_decision(0xC000008C);
}

// Scenario: LDAP-001/S-32 판정 전 오류는 원래 함수를 한 번 부른다.
PURPLEX_TEST(in_page_error_before_the_decision_calls_the_original_once) {
    check_fault_before_decision(0xC0000006);
}

// Scenario: LDAP-001/S-32 판정 전 오류는 원래 함수를 한 번 부른다.
PURPLEX_TEST(illegal_instruction_before_the_decision_calls_the_original_once) {
    check_fault_before_decision(0xC000001D);
}

// Scenario: LDAP-001/S-32 판정 전 오류는 원래 함수를 한 번 부른다.
PURPLEX_TEST(privileged_instruction_before_the_decision_calls_the_original_once) {
    check_fault_before_decision(0xC0000096);
}

// Scenario: LDAP-001/S-32 판정 전 오류는 원래 함수를 한 번 부른다.
PURPLEX_TEST(stack_overflow_code_before_the_decision_calls_the_original_once) {
    check_fault_before_decision(0xC00000FD);
}

// Scenario: LDAP-001/S-32 판정 전 오류는 원래 함수를 한 번 부른다.
PURPLEX_TEST(integer_divide_by_zero_before_the_decision_calls_the_original_once) {
    check_fault_before_decision(0xC0000094);
}

// Scenario: LDAP-001/S-33 판정 뒤 오류는 판정을 유지한다.
PURPLEX_TEST(a_cpp_exception_after_a_block_decision_keeps_the_block_without_calling_the_original) {
    // Given 판정이 차단이고 기록 단계에서 C++ 예외를 내는 본문.
    FaultCounter counter;
    Original original;
    int returned = 0;
    // When fault_barrier 안에서 실행한다.
    run_and_capture([&] {
        returned = purplex_hostkit::fault_barrier(counter, original, [&](BarrierCall<int>& call) -> int {
            call.block(kBlockedValue);
            raise_fault(kCppException);
            return -1;
        });
    });
    // Then 돌려준 값은 차단의 결과이고 원래 함수는 부르지 않는다.
    check_that(returned == kBlockedValue);
    check_that(original.calls == 0);
}

// Scenario: LDAP-001/S-33 판정 뒤 오류는 판정을 유지한다.
PURPLEX_TEST(access_violation_after_a_block_decision_keeps_the_block_without_calling_the_original) {
    // Given 판정이 차단이고 기록 단계에서 코드 0xC0000005를 내는 본문.
    FaultCounter counter;
    Original original;
    int returned = 0;
    // When fault_barrier 안에서 실행한다.
    run_and_capture([&] {
        returned = purplex_hostkit::fault_barrier(counter, original, [&](BarrierCall<int>& call) -> int {
            call.block(kBlockedValue);
            raise_fault(0xC0000005);
            return -1;
        });
    });
    // Then 돌려준 값은 차단의 결과이고 원래 함수는 부르지 않는다.
    check_that(returned == kBlockedValue);
    check_that(original.calls == 0);
}

// Scenario: LDAP-001/S-33 판정 뒤 오류는 판정을 유지한다.
PURPLEX_TEST(a_cpp_exception_after_an_allow_decision_keeps_the_allow_and_calls_the_original_once) {
    check_fault_after_allow(kCppException);
}

// Scenario: LDAP-001/S-34 원래 함수의 예외는 그대로 통과한다.
PURPLEX_TEST(a_cpp_exception_from_the_original_reaches_the_caller_without_a_second_call) {
    check_fault_in_original(kCppException);
}

// Scenario: LDAP-001/S-34 원래 함수의 예외는 그대로 통과한다.
PURPLEX_TEST(an_access_violation_from_the_original_reaches_the_caller_without_a_second_call) {
    check_fault_in_original(0xC0000005);
}

// Scenario: LDAP-001/S-35 하드웨어 오류가 아닌 특수 예외는 그대로 통과한다.
PURPLEX_TEST(a_special_exception_outside_the_hardware_list_passes_through_uncounted) {
    // Given 표에 없는 코드 0x000006BA를 내는 본문.
    FaultCounter counter;
    Original original;
    // When fault_barrier 안에서 실행한다.
    const Escaped escaped = run_and_capture([&] {
        purplex_hostkit::fault_barrier(counter, original, [&](BarrierCall<int>&) -> int {
            raise_fault(0x000006BA);
            return -1;
        });
    });
    // Then 같은 코드가 호출자에게 전달되고 잡은 횟수는 늘어나지 않는다.
    check_that(escaped.seh_code == 0x000006BA);
    check_that(counter.caught() == 0);
}
