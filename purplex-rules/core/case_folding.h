// RULE-002의 대소문자 무시 비교(BR-14): 로캘과 무관한 Unicode 단순 대소문자 접기.
#pragma once

#include <cstdint>

namespace purplex_rules {

// 접힌 코드 포인트. C나 S 매핑이 없는 코드 포인트는 자기 자신이다.
std::uint32_t simple_case_fold(std::uint32_t code_point) noexcept;

} // namespace purplex_rules
