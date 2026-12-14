// LdapRuleSet settings.inputLimits 의 키, 기본값, 허용 범위(LDAP-008 BR-1).
// 허용 범위 검증은 이 표 한 곳에서만 하고 LDAP DLL은 다시 검사하지 않는다(BR-17).
#pragma once

#include <array>
#include <cstddef>
#include <cstdint>
#include <string_view>

namespace purplex_rules {

struct InputLimitRange {
    std::string_view key;
    std::uint32_t fallback; // 키를 적지 않았을 때의 값(LDAP-004 BR-1 의 지금 값).
    std::uint32_t lowest;
    std::uint32_t highest;
};

// 순서가 정규화 문서의 키 순서이고 C ABI 구조체의 칸 순서다(BR-12, 4.1절).
inline constexpr std::array<InputLimitRange, 6> kInputLimitRanges = {{
        {"maxFieldBytes", 1048576, 65536, 4194304},
        {"maxFilterDepth", 32, 8, 32},
        {"maxFilterItems", 65536, 512, 262144},
        {"maxFilterBytes", 1048576, 65536, 4194304},
        {"maxAttributeCount", 65536, 1024, 262144},
        {"maxAttributeBytes", 4194304, 65536, 16777216},
}};

using InputLimitValues = std::array<std::uint32_t, kInputLimitRanges.size()>;

constexpr std::array<std::string_view, kInputLimitRanges.size()> input_limit_keys() {
    std::array<std::string_view, kInputLimitRanges.size()> keys{};
    for (std::size_t index = 0; index < keys.size(); ++index) {
        keys[index] = kInputLimitRanges[index].key;
    }
    return keys;
}

constexpr InputLimitValues default_input_limits() {
    InputLimitValues values{};
    for (std::size_t index = 0; index < values.size(); ++index) {
        values[index] = kInputLimitRanges[index].fallback;
    }
    return values;
}

inline constexpr std::array<std::string_view, kInputLimitRanges.size()> kInputLimitKeys = input_limit_keys();

} // namespace purplex_rules
