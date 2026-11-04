// metadata.updatedAt(RULE-001 BR-26, BR-55): 입력은 RFC 3339 date-time, 출력은 UTC 정수 초.
#pragma once

#include <cstdint>
#include <optional>
#include <string>
#include <string_view>

namespace purplex_rules {

// `text`가 UTC 1 ~ 9999년 안의 RFC 3339 date-time이면 Unix 초(소수부는 버림).
std::optional<std::int64_t> read_rfc3339_seconds(std::string_view text);

// "YYYY-MM-DDTHH:MM:SSZ". 호출자가 `seconds`를 1 ~ 9999년 안으로 유지한다.
std::string utc_text(std::int64_t seconds);

} // namespace purplex_rules
