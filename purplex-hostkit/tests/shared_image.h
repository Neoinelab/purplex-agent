// LDAP-001 테스트 지원: 공유 메모리 한 덩어리를 스펙 4.1절의 표대로 직접 만든다.
// 제품 코드의 상수나 함수를 쓰지 않는 기준 구현이라서, 제품이 표와 어긋나면 이 헬퍼와의 비교에서 드러난다.
#pragma once

#include <atomic>
#include <cstddef>
#include <cstdint>
#include <cstring>
#include <string>
#include <string_view>
#include <vector>

#include "shared_rule_header.h"

namespace hostkit_test {

inline constexpr std::size_t kImageSize = 2097280;
inline constexpr std::size_t kImageHeaderSize = 128;
inline constexpr std::size_t kImageSlotSize = 1048576;
inline constexpr std::size_t kImageSequenceOffset = 16;

// 제품 코드와 따로 쓴 기준 FNV-1a 64입니다(시작값과 곱하는 값은 스펙 4.1절).
inline std::uint64_t reference_fnv1a(std::string_view bytes) {
    std::uint64_t hash = 0xcbf29ce484222325ULL;
    for (const char letter : bytes) {
        hash ^= static_cast<std::uint8_t>(letter);
        hash *= 0x100000001b3ULL;
    }
    return hash;
}

// 소문자 16진수 글자를 바이트로 바꿉니다. 공백과 줄바꿈은 건너뜁니다.
inline std::string bytes_from_hex(std::string_view text) {
    std::string bytes;
    int pending = -1;
    for (const char letter : text) {
        int digit = -1;
        if (letter >= '0' && letter <= '9') {
            digit = letter - '0';
        } else if (letter >= 'a' && letter <= 'f') {
            digit = letter - 'a' + 10;
        }
        if (digit < 0) {
            continue;
        }
        if (pending < 0) {
            pending = digit;
        } else {
            bytes.push_back(static_cast<char>(pending * 16 + digit));
            pending = -1;
        }
    }
    return bytes;
}

// 8바이트 경계에 놓인 공유 메모리 대역입니다. 처음에는 모두 0(처음 만든 객체)입니다.
class SharedImage {
  public:
    SharedImage() : words_(kImageSize / 8, 0) {}

    std::uint8_t* data() {
        return reinterpret_cast<std::uint8_t*>(words_.data());
    }
    const std::uint8_t* data() const {
        return reinterpret_cast<const std::uint8_t*>(words_.data());
    }
    purplex_hostkit::MemoryWindow window() const {
        return purplex_hostkit::MemoryWindow{data(), kImageSize};
    }

    void put(std::size_t offset, std::string_view bytes) {
        std::memcpy(data() + offset, bytes.data(), bytes.size());
    }
    void put_u32(std::size_t offset, std::uint32_t value) {
        std::memcpy(data() + offset, &value, sizeof(value));
    }
    void put_u64(std::size_t offset, std::uint64_t value) {
        std::memcpy(data() + offset, &value, sizeof(value));
    }
    // LDAP-005 4.1절: 머리말 위치 24의 4바이트가 보고 주기(초)입니다. 제품 상수 없이 표의 위치를 그대로 씁니다.
    void put_report_interval(std::uint32_t seconds) {
        put_u32(24, seconds);
    }

    // 식별자, 형식 버전, 칸 크기를 적습니다. 일련번호는 0으로 둡니다.
    void write_format_fields() {
        put(0, "PXRULMEM");
        put_u32(8, 1);
        put_u32(12, static_cast<std::uint32_t>(kImageSlotSize));
    }

    // 128바이트 머리말을 16진수 글자에서 그대로 옮깁니다.
    void load_header_hex(std::string_view hex) {
        put(0, bytes_from_hex(hex));
    }

    std::uint64_t sequence() const {
        return read_sequence();
    }

    // 에이전트의 쓰기 순서를 따릅니다: 칸 문서, 칸 정보, 마지막에 일련번호 통째로 쓰기.
    void publish(std::uint64_t sequence, std::string_view document) {
        const std::size_t slot = static_cast<std::size_t>(sequence % 2);
        put(kImageHeaderSize + slot * kImageSlotSize, document);
        const std::size_t info = 32 + slot * 32;
        put_u64(info, sequence);
        put_u64(info + 8, document.size());
        put_u64(info + 16, reference_fnv1a(document));
        put_u32(info + 24, 1);
        put_u32(info + 28, 65536);
        write_format_fields();
        std::atomic_ref<std::uint64_t>(words_[kImageSequenceOffset / 8])
                .store(sequence, std::memory_order_release);
    }

  private:
    std::uint64_t read_sequence() const {
        std::uint64_t value = 0;
        std::memcpy(&value, data() + kImageSequenceOffset, sizeof(value));
        return value;
    }

    std::vector<std::uint64_t> words_;
};

} // namespace hostkit_test
