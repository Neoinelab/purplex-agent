// RPC DLL 하나의 보호 상태입니다. 시작 판단, 규칙 받기, 호출 처리가 같은 상태를 나눠 씁니다(RPC-003 3.2절).
#pragma once

#include <atomic>
#include <cstdint>
#include <string>
#include <string_view>
#include <vector>

#include "event_queue.h"
#include "event_stamp.h"
#include "management_line.h"
#include "quiescent_value.h"
#include "rpc_counters.h"
#include "rpc_policy.h"

namespace purplex_rpc {

struct ProcessIdentity {
    std::uint32_t process_id;
    std::string image_path;
};

inline constexpr std::size_t kDiagnosticsMaxLines = 1024;
inline constexpr std::size_t kDiagnosticsMaxBytes = 1048576;

class ProtectionState {
  public:
    ProtectionState(const ProcessIdentity& identity, const purplex_hostkit::UnixClock& clock);
    ProtectionState(const ProtectionState&) = delete;
    ProtectionState& operator=(const ProtectionState&) = delete;

    // 후킹 확정 뒤 protection_added와 config_updated를 넣은 다음에만 켭니다. 꺼져 있으면 후킹 본문은 원래 함수만 부릅니다(BR-11, BR-42).
    std::atomic<bool> protection_started{false};
    // 에이전트가 debug 모드인지입니다. 규칙 받기 스레드가 쓰고 호출 경로가 읽습니다(DIAG-001 BR-7).
    std::atomic<bool> debug_logging{false};
    // policy보다 먼저 선언해야 합니다. policy가 생성될 때 이 객체를 참조합니다.
    purplex_hostkit::ActiveReaders readers;
    purplex_hostkit::QuiescentValue<RpcPolicy> policy;
    purplex_hostkit::EventQueue events;
    purplex_hostkit::LineLane diagnostics;
    RpcCounters counters;
    purplex_hostkit::EventStamper stamper;
    purplex_hostkit::ProcessStamp process;
    // 관리 차선에 받아들여진 줄의 누적 수입니다. 작업 스레드가 이번 주기에 새 줄을 넣었는지 알려고 씁니다(BR-78).
    std::atomic<std::uint64_t> management_pushed{0};

    // 번호·시각·프로세스 정보를 찍어 관리 차선에 넣습니다. 줄을 만들지 못하면 OtherLost로 셉니다.
    // 메모리 부족 예외는 호출자가 받습니다.
    void push_management(purplex_hostkit::ManagementEvent event);
    void push_management_lines(const std::vector<std::string>& lines);
};

// 폴더를 뺀 실행 파일 이름입니다. 역슬래시와 슬래시를 모두 폴더 구분으로 봅니다.
std::string_view image_file_name(std::string_view image_path);

} // namespace purplex_rpc
