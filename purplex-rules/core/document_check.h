// 문서 판정(순수 로직). Win32 에 의존하지 않습니다.
#pragma once

#include <cstddef>
#include <cstdint>
#include <span>
#include <string>
#include <vector>

namespace purplex_rules {

// 규칙 문서 크기 상한 1MB(PRD FR-RULE-12).
inline constexpr std::size_t kMaxDocumentBytes = 1048576;

struct DocumentVerdict {
    bool accepted = false;
    std::vector<std::string> errors;
};

// Phase 0 임시 규칙: 빈 문서와 상한 초과만 거부하고 나머지는 통과시킵니다. Phase 1 이 대체합니다.
DocumentVerdict check_document(std::span<const std::uint8_t> document);

} // namespace purplex_rules
