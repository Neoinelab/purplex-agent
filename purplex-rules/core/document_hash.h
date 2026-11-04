// 문서 해시(RULE-001 BR-59): 정규 바이트 전체에 대한 FNV-1a 64.
#pragma once

#include <cstdint>
#include <span>

namespace purplex_rules {

std::uint64_t document_hash(std::span<const std::uint8_t> bytes) noexcept;

} // namespace purplex_rules
