#include "input_limit_reader.h"

#include <cstdint>
#include <optional>
#include <string>

namespace purplex_rules {

namespace {

constexpr std::size_t kMaxDigits = 10; // uint32_t 최대값의 자릿수. 이보다 길면 어느 범위에도 들지 않는다.

std::size_t index_of(std::string_view key) {
    std::size_t index = 0;
    while (kInputLimitKeys[index] != key) {
        ++index;
    }
    return index;
}

// 음수와 -0, 64비트에 안 들어가는 수도 범위 밖으로 본다(BR-7). 호출자가 소수점·지수를 먼저 걸렀다.
std::optional<std::uint32_t> ranged_integer(std::string_view token, const InputLimitRange& range) {
    if (token.empty() || token[0] == '-' || token.size() > kMaxDigits) {
        return std::nullopt;
    }
    std::uint64_t value = 0;
    for (const char letter : token) {
        value = value * 10 + static_cast<std::uint64_t>(letter - '0');
    }
    if (value < range.lowest || value > range.highest) {
        return std::nullopt;
    }
    return static_cast<std::uint32_t>(value);
}

std::string range_reason(const InputLimitRange& range) {
    return std::to_string(range.lowest) + "~" + std::to_string(range.highest) + " 범위를 벗어났습니다";
}

} // namespace

void read_input_limits(const ReadScope& scope, const Slot& slot, InputLimitValues& values) {
    visit_members(
            scope,
            MemberWalk{slot, KeyRules{kInputLimitKeys, {}}},
            [&](std::string_view key, const Slot& member) {
                const JsonType type = scope.tree.at(member.value).type;
                if (type != JsonType::Number) {
                    // null 도 타입 오류다. settings.debug 와 같은 규칙이다(BR-5).
                    scope.error(member.value, member.path, type_mismatch("정수", type));
                    return;
                }
                const std::string_view token = scope.tree.text(member.value);
                if (token.find_first_of(".eE") != std::string_view::npos) {
                    scope.error(member.value, member.path, with_value("정수가 아닙니다", token));
                    return;
                }
                const std::size_t index = index_of(key);
                const std::optional<std::uint32_t> value = ranged_integer(token, kInputLimitRanges[index]);
                if (!value) {
                    scope.error(
                            member.value,
                            member.path,
                            with_value(range_reason(kInputLimitRanges[index]), token)
                    );
                    return;
                }
                values[index] = *value;
            }
    );
}

} // namespace purplex_rules
