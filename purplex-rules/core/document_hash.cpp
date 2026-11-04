#include "document_hash.h"

namespace purplex_rules {

namespace {

constexpr std::uint64_t kOffsetBasis = 0xcbf29ce484222325ULL;
constexpr std::uint64_t kPrime = 0x100000001b3ULL;

} // namespace

std::uint64_t document_hash(std::span<const std::uint8_t> bytes) noexcept {
    std::uint64_t hash = kOffsetBasis;
    for (const std::uint8_t byte : bytes) {
        hash ^= byte;
        hash *= kPrime;
    }
    return hash;
}

} // namespace purplex_rules
