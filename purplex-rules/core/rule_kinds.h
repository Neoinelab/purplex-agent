// 문서 종류이며 번호는 C ABI의 PURPLEX_RULES_KIND_* 값이다.
#pragma once

#include <cstdint>
#include <string_view>

namespace purplex_rules {

inline constexpr std::int32_t kKindAny = 0;
inline constexpr std::int32_t kKindLdap = 1;
inline constexpr std::int32_t kKindRpc = 2;
inline constexpr std::int32_t kKindPlatformFilter = 3;
// 규칙 문서가 아니라서 아래의 이름 표와 검증·정규화 입력에는 들어가지 않는다.
inline constexpr std::int32_t kKindHookConfig = 4;

inline std::string_view kind_name(std::int32_t kind) {
    switch (kind) {
    case kKindLdap:
        return "LdapRuleSet";
    case kKindRpc:
        return "RpcRuleSet";
    case kKindPlatformFilter:
        return "RpcPlatformFilterSet";
    default:
        return "";
    }
}

inline std::int32_t kind_from_name(std::string_view name) {
    for (const std::int32_t kind : {kKindLdap, kKindRpc, kKindPlatformFilter}) {
        if (name == kind_name(kind)) {
            return kind;
        }
    }
    return kKindAny;
}

} // namespace purplex_rules
