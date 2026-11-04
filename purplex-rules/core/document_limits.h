// 규칙 문서를 읽는 모든 단계가 공유하는 한도(RULE-001 BR-3, BR-8, BR-11, BR-16).
#pragma once

#include <cstddef>
#include <cstdint>

namespace purplex_rules {

inline constexpr std::size_t kMaxDocumentBytes = 1048576;
inline constexpr int kMaxNestingDepth = 32;
inline constexpr std::size_t kMaxRuleCount = 8192;
inline constexpr std::size_t kMaxListedMessages = 100;

// 0001-01-01T00:00:00Z와 9999-12-31T23:59:59Z의 Unix 초(BR-26, BR-66).
inline constexpr std::int64_t kEarliestUnixSeconds = -62135596800LL;
inline constexpr std::int64_t kLatestUnixSeconds = 253402300799LL;

} // namespace purplex_rules
