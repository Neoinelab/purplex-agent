// RULE-002의 대소문자 무시 텍스트 비교(BR-14): 텍스트를 접힌 심볼의 흐름으로 읽는다.
// 유효한 코드 포인트는 단순 대소문자 접기를 주고, 유효한 UTF-8이 아닌 바이트는 자기만의 심볼을 주므로
// 깨진 바이트는 있는 그대로 비교된다. 읽기, 해시, 일치 검사는 할당하지 않는다.
#pragma once

#include <cstddef>
#include <cstdint>
#include <string_view>
#include <vector>

#include "utf8_text.h"

namespace purplex_rules {

// 모든 코드 포인트보다 위의 심볼: 원시 바이트는 kRawByteSymbol + 바이트다.
inline constexpr std::uint32_t kRawByteSymbol = 0x110000;

inline constexpr std::uint64_t kHashSeed = 0xCBF29CE484222325ULL;
inline constexpr std::uint64_t kHashPrime = 0x100000001B3ULL;

inline std::uint32_t ascii_folded(std::uint8_t byte) noexcept {
    return byte >= 'A' && byte <= 'Z' ? byte + 32U : byte;
}

inline std::uint64_t hash_step(std::uint64_t hash, std::uint64_t value) noexcept {
    return (hash ^ value) * kHashPrime;
}

std::uint32_t folded_symbol(const Utf8Step& step) noexcept;

class FoldedSymbols {
  public:
    explicit FoldedSymbols(std::string_view text) noexcept : text_(text) {}

    // 흔한 ASCII는 호출 없이 여기서 접는다.
    bool next(std::uint32_t& symbol) noexcept {
        if (at_ >= text_.size()) {
            return false;
        }
        const auto byte = static_cast<std::uint8_t>(text_[at_]);
        if (byte >= 0x80) {
            return next_wide(symbol);
        }
        ++at_;
        symbol = ascii_folded(byte);
        return true;
    }
    std::size_t position() const noexcept {
        return at_;
    }

  private:
    bool next_wide(std::uint32_t& symbol) noexcept;

    std::string_view text_;
    std::size_t at_ = 0;
};

// 같은 심볼을 마지막부터 처음 순서로 읽는다.
class FoldedSymbolsBackward {
  public:
    explicit FoldedSymbolsBackward(std::string_view text) noexcept : text_(text), end_(text.size()) {}

    bool next(std::uint32_t& symbol) noexcept {
        if (end_ == 0) {
            return false;
        }
        const auto byte = static_cast<std::uint8_t>(text_[end_ - 1]);
        if (byte >= 0x80) {
            return next_wide(symbol);
        }
        --end_;
        symbol = ascii_folded(byte);
        return true;
    }
    // 지금까지 읽은 심볼이 시작하는 바이트 위치.
    std::size_t position() const noexcept {
        return end_;
    }

  private:
    bool next_wide(std::uint32_t& symbol) noexcept;

    std::string_view text_;
    std::size_t end_;
};

std::uint64_t folded_hash(std::string_view text) noexcept;
bool folded_equal(std::string_view left, std::string_view right) noexcept;

// 컴파일된 정책이 보관하는, 규칙 값의 접힌 심볼.
std::vector<std::uint32_t> folded_symbols_of(std::string_view text);

// "대소문자 무시 포함"(BR-29, BR-33): 규칙 값의 접힌 심볼을 요청 텍스트에서 한 번에 찾으므로
// (Knuth-Morris-Pratt) 1 MiB 요청도 한 번만 읽는다.
class FoldedPattern {
  public:
    FoldedPattern() = default;
    explicit FoldedPattern(std::string_view text);

    bool found_in(std::string_view text) const noexcept;

  private:
    std::vector<std::uint32_t> symbols_;
    std::vector<std::uint32_t> fallback_; // 각 접두의 가장 긴 진접두-접미 일치(border).
};

} // namespace purplex_rules
