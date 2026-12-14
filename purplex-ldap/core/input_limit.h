// 요청 하나에서 읽는 양의 상한입니다(LDAP-004 BR-1).
// 상한 초과는 요청자가 고를 수 있는 입력이라 해석 오류와 구별해 판정 없이 막습니다(BR-2).
#pragma once

#include <cstddef>
#include <cstdint>
#include <stdexcept>
#include <string_view>

#include "purplex_rules.h"

namespace purplex_ldap {

enum class InputLimit {
    none,
    string_bytes,
    filter_depth,
    filter_items,
    filter_bytes,
    attribute_count,
    attribute_bytes
};

// 규칙 문서에 상한을 적지 않았을 때의 값입니다. 실제 요청은 정책에 담긴 유효 상한으로 읽습니다(LDAP-008 BR-19).
// 허용 범위 검증은 purplex-rules 가 하므로 여기서는 다시 검사하지 않습니다(BR-17).
inline constexpr PurplexRulesLdapInputLimits kDefaultInputLimits{1048576, 32, 65536, 1048576, 65536, 4194304};
// 확장·비교 값은 읽지 않고 크기만 싣습니다. 일부 JSON 도구가 큰 정수를 정확히 읽지 못해 자릅니다(BR-4).
inline constexpr std::uint64_t kMaxReportedValueSize = 1048576;

// 이벤트의 InputLimit 값입니다. 에이전트는 이 글자를 그대로 옮기므로 바꾸면 계약이 바뀝니다.
inline std::string_view input_limit_name(InputLimit limit) {
    switch (limit) {
    case InputLimit::string_bytes:
        return "string_bytes";
    case InputLimit::filter_depth:
        return "filter_depth";
    case InputLimit::filter_items:
        return "filter_items";
    case InputLimit::filter_bytes:
        return "filter_bytes";
    case InputLimit::attribute_count:
        return "attribute_count";
    case InputLimit::attribute_bytes:
        return "attribute_bytes";
    default:
        return "";
    }
}

struct InputLimitExceeded : std::runtime_error {
    explicit InputLimitExceeded(InputLimit which) : std::runtime_error("요청 입력 상한 초과"), limit(which) {}
    InputLimit limit;
};

} // namespace purplex_ldap
