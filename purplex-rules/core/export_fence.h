// 내보낸 함수의 예외 울타리. C++ 예외만 잡고 SEH(접근 위반 등)는 잡지 않습니다.
// LSASS 안에서 메모리 손상을 삼키고 계속 도는 것보다 멈추는 쪽이 안전하다고 승인되었습니다(스펙 AGT-001 Q10).
#pragma once

#include <cstdint>
#include <new>

#include "purplex_rules.h"

namespace purplex_rules {

// 본문 실행 뒤 상태 코드를 돌려줍니다. bad_alloc 은 메모리 부족, 그 밖의 모든 C++ 예외는 내부 오류입니다.
template <typename Body> int32_t fenced_status(Body&& body) noexcept {
    try {
        body();
        return PURPLEX_RULES_OK;
    } catch (const std::bad_alloc&) {
        return PURPLEX_RULES_OUT_OF_MEMORY;
    } catch (...) {
        return PURPLEX_RULES_INTERNAL_ERROR;
    }
}

// 상태 코드가 없는 조회 함수용입니다. 예외가 나면 호출자가 정한 안전한 값을 돌려줍니다.
template <typename Value, typename Body> Value fenced_value(Value fallback, Body&& body) noexcept {
    try {
        return body();
    } catch (...) {
        return fallback;
    }
}

} // namespace purplex_rules
