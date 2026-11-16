#include "shared_rule_header.h"

#include <atomic>
#include <cstring>
#include <utility>

namespace purplex_hostkit {

namespace {

constexpr int kReadAttempts = 3;
constexpr std::uint32_t kMaxReportIntervalSec = 3600;
constexpr std::size_t kFormatVersionOffset = 8;
constexpr std::size_t kSlotSizeOffset = 12;

constexpr std::string_view kFormatReason = "공유 메모리 형식이 다릅니다 (식별자 또는 버전)";
constexpr std::string_view kSlotInfoReason = "공유 메모리 칸 정보가 머리말과 다릅니다";
constexpr std::string_view kHashReason = "문서 해시가 머리말과 다릅니다";

// purplex-rules의 문서 해시와 같은 계산입니다. hostkit이 규칙 코어를 링크하면 그 코어가
// 두 후킹 DLL 안에 또 들어가므로 여기서 따로 계산하고, 공용 예시 파일로 값이 같은지 봅니다.
std::uint64_t fnv1a(const std::vector<std::uint8_t>& bytes) {
    std::uint64_t hash = 0xcbf29ce484222325ULL;
    for (const std::uint8_t byte : bytes) {
        hash ^= byte;
        hash *= 0x100000001b3ULL;
    }
    return hash;
}

template <class Value> Value read_field(const std::uint8_t* base, std::size_t offset) {
    Value value{};
    std::memcpy(&value, base + offset, sizeof(value));
    return value;
}

// C++20의 atomic_ref는 const 대상을 받지 못합니다. x64에서 이 읽기는 쓰기를 만들지 않으므로
// 읽기 전용으로 연 공유 메모리에도 안전합니다.
std::uint64_t load_sequence(const std::uint8_t* base) {
    const auto* word = reinterpret_cast<const std::uint64_t*>(base + kSharedSequenceOffset);
    return std::atomic_ref<std::uint64_t>(*const_cast<std::uint64_t*>(word)).load(std::memory_order_acquire);
}

// 앞선 평범한 읽기가 재확인 뒤로 밀리면 복사가 끝나기 전의 값으로 판단하게 됩니다(BR-10의 6단계).
bool sequence_is_still(const std::uint8_t* base, std::uint64_t sequence) {
    std::atomic_thread_fence(std::memory_order_acquire);
    return load_sequence(base) == sequence;
}

bool window_is_usable(const MemoryWindow& window) {
    return window.base != nullptr && window.size >= kSharedTotalSize &&
           reinterpret_cast<std::uintptr_t>(window.base) % alignof(std::uint64_t) == 0;
}

bool format_matches(const std::uint8_t* base) {
    return std::memcmp(base, kSharedMagic.data(), kSharedMagic.size()) == 0 &&
           read_field<std::uint32_t>(base, kFormatVersionOffset) == kSharedFormatVersion &&
           read_field<std::uint32_t>(base, kSlotSizeOffset) == kSharedSlotSize;
}

SharedReadResult with_kind(SharedReadKind kind, std::uint64_t sequence) {
    SharedReadResult result;
    result.kind = kind;
    result.sequence = sequence;
    return result;
}

SharedReadResult refused(SharedReadResult result, std::string_view reason) {
    result.kind = SharedReadKind::rejected;
    result.reason = reason;
    return result;
}

// 칸 정보는 쓰는 쪽이 두 번 앞서가면 덮어쓰는 중일 수 있습니다. 값을 지역 변수로 한 번만 읽어
// 범위를 확인한 길이와 복사에 쓰는 길이가 다른 값이 되지 않게 합니다.
SharedReadResult read_slot_info(const std::uint8_t* base, std::uint64_t sequence) {
    SharedReadResult result = with_kind(SharedReadKind::document, sequence);
    const auto report_interval = read_field<std::uint32_t>(base, kSharedReportIntervalOffset);
    if (report_interval >= 1 && report_interval <= kMaxReportIntervalSec) {
        result.report_interval_sec = report_interval;
    }
    result.slot = slot_of(sequence);
    result.document_offset = slot_document_offset(result.slot);
    const std::size_t info = slot_info_offset(result.slot);
    const auto written_sequence = read_field<std::uint64_t>(base, info);
    result.document_length = read_field<std::uint64_t>(base, info + 8);
    result.document_hash = read_field<std::uint64_t>(base, info + 16);
    result.check_interval_sec = read_field<std::uint32_t>(base, info + 24);
    result.queue_line_limit = read_field<std::uint32_t>(base, info + 28);
    if (written_sequence != sequence || result.check_interval_sec == 0) {
        return refused(std::move(result), kSlotInfoReason);
    }
    if (result.document_length == 0 || result.document_length > kSharedSlotSize) {
        const std::string reason =
                "문서 길이가 범위를 벗어났습니다 (" + std::to_string(result.document_length) + "바이트)";
        return refused(std::move(result), reason);
    }
    return result;
}

SharedReadResult check_slot(const std::uint8_t* base, std::uint64_t sequence) {
    if (!format_matches(base)) {
        return refused(with_kind(SharedReadKind::rejected, sequence), kFormatReason);
    }
    return read_slot_info(base, sequence);
}

void copy_document(
        const SharedReadRequest& request, const SharedReadResult& slot, std::vector<std::uint8_t>& staged
) {
    const std::uint8_t* source = request.window.base + slot.document_offset;
    const auto length = static_cast<std::size_t>(slot.document_length);
    staged.resize(length);
    if (request.copier != nullptr) {
        request.copier->copy(staged.data(), source, length);
    } else {
        std::memcpy(staged.data(), source, length);
    }
}

} // namespace

SharedReadResult read_shared_document(const SharedReadRequest& request, std::vector<std::uint8_t>& document) {
    if (!window_is_usable(request.window)) {
        return refused(with_kind(SharedReadKind::rejected, 0), kFormatReason);
    }
    const std::uint8_t* base = request.window.base;
    std::vector<std::uint8_t> staged;
    for (int attempt = 0; attempt < kReadAttempts; ++attempt) {
        const std::uint64_t sequence = load_sequence(base);
        if (sequence == 0) {
            return with_kind(SharedReadKind::no_document, 0);
        }
        if (sequence == request.last_sequence) {
            return with_kind(SharedReadKind::unchanged, sequence);
        }
        SharedReadResult result = check_slot(base, sequence);
        if (result.kind == SharedReadKind::rejected) {
            // 일련번호가 바뀌었으면 덮어쓰는 칸을 본 것이지 문서가 잘못된 것이 아닙니다(BR-11a).
            if (sequence_is_still(base, sequence)) {
                return result;
            }
            continue;
        }
        copy_document(request, result, staged);
        if (!sequence_is_still(base, sequence)) {
            continue;
        }
        if (fnv1a(staged) != result.document_hash) {
            return refused(std::move(result), kHashReason);
        }
        document.swap(staged);
        return result;
    }
    return with_kind(SharedReadKind::next_cycle, 0);
}

} // namespace purplex_hostkit
