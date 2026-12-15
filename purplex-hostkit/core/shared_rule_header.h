// 규칙 공유 메모리의 바이트 형식과 읽는 쪽 절차입니다(LDAP-001 3.1, 3.3, 4.1절).
// 네이티브의 형식 정의는 이 파일 하나뿐이고, 메모리 구간을 인자로 받으므로 Win32 없이 시험합니다.
#pragma once

#include <cstddef>
#include <cstdint>
#include <string>
#include <string_view>
#include <vector>

namespace purplex_hostkit {

inline constexpr std::string_view kSharedMagic = "PXRULMEM";
inline constexpr std::uint32_t kSharedFormatVersion = 1;
inline constexpr std::size_t kSharedHeaderSize = 128;
inline constexpr std::size_t kSharedSlotSize = 1048576;
inline constexpr std::size_t kSharedTotalSize = kSharedHeaderSize + 2 * kSharedSlotSize;
inline constexpr std::size_t kSharedSequenceOffset = 16;
inline constexpr std::size_t kSharedSlotInfoSize = 32;
inline constexpr std::size_t kSharedReportIntervalOffset = 24;
inline constexpr std::uint32_t kDefaultReportIntervalSec = 30;
inline constexpr std::size_t kSharedDebugOffset = 28;

// 별도의 "현재 칸" 필드를 두지 않아 일련번호와 칸이 어긋나는 상태가 생기지 않습니다(BR-2).
constexpr unsigned slot_of(std::uint64_t sequence) {
    return static_cast<unsigned>(sequence % 2);
}

constexpr std::size_t slot_info_offset(unsigned slot) {
    return 32 + slot * kSharedSlotInfoSize;
}

constexpr std::size_t slot_document_offset(unsigned slot) {
    return kSharedHeaderSize + slot * kSharedSlotSize;
}

// base는 8바이트 정렬이어야 합니다. 일련번호를 한 번에 읽는 조건입니다.
struct MemoryWindow {
    const std::uint8_t* base;
    std::size_t size;
};

class DocumentCopier {
  public:
    virtual ~DocumentCopier() = default;
    virtual void copy(std::uint8_t* destination, const std::uint8_t* source, std::size_t length) = 0;
};

// 에이전트가 debug 모드이면 1입니다. 문서와 따로 바뀌므로 확인할 때마다 읽습니다(DIAG-001 BR-5).
// 1이 아닌 값과 읽을 수 없는 구간은 끔입니다.
inline bool debug_logging_requested(const MemoryWindow& window) {
    if (window.base == nullptr || window.size < kSharedHeaderSize) {
        return false;
    }
    const std::uint8_t* at = window.base + kSharedDebugOffset;
    return at[0] == 1 && at[1] == 0 && at[2] == 0 && at[3] == 0;
}

struct SharedReadRequest {
    MemoryWindow window;
    std::uint64_t last_sequence;
    DocumentCopier* copier; // nullptr이면 memcpy입니다.
};

enum class SharedReadKind {
    no_document,
    unchanged,
    document,
    rejected,
    next_cycle
};

struct SharedReadResult {
    SharedReadKind kind = SharedReadKind::no_document;
    std::uint64_t sequence = 0; // 거부된 문서의 일련번호도 담습니다. config_rejected에 실립니다.
    unsigned slot = 0;
    std::size_t document_offset = 0;
    std::uint64_t document_length = 0;
    std::uint64_t document_hash = 0; // 칸 정보에 적힌 값입니다.
    std::uint32_t check_interval_sec = 0;
    std::uint32_t queue_line_limit = 0;
    std::uint32_t report_interval_sec = kDefaultReportIntervalSec; // 머리말 +24, 범위 밖이면 30입니다(LDAP-005).
    std::string reason; // 거부일 때만 있고 config_rejected의 Reason에 그대로 실립니다.
};

// 쓰는 쪽과 겹쳐도 찢어진 문서를 돌려주지 않습니다. document는 결과가 document일 때만 바뀌어,
// 호출자는 다른 결과에서 이전 문서를 그대로 쓸 수 있습니다.
// std::bad_alloc만 밖으로 나갈 수 있고, 호출자는 수신 스레드의 경계에서 잡습니다.
SharedReadResult read_shared_document(const SharedReadRequest& request, std::vector<std::uint8_t>& document);

} // namespace purplex_hostkit
