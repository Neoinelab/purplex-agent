// RULE-001 BR-35의 RFC 4515 검색 필터 문법(문법만 본다. 의미 비교는 RULE-002).
#pragma once

#include <string_view>

namespace purplex_rules {

inline constexpr int kMaxFilterDepth = 32;
inline constexpr int kMaxFilterItems = 512;

// `text`가 깊이 32, 항목 512개 이내의 괄호 필터 하나일 때만 참이다.
bool is_search_filter(std::string_view text);

} // namespace purplex_rules
