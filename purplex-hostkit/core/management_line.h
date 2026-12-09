// 관리 이벤트 줄(protection_added 등)을 만드는 공용 코드입니다. LDAP·RPC가 같은 바이트를 내야 해서 한 곳에 둡니다.
// 프로세스 정보는 한 프로세스에서 여러 DLL이 도는 RPC 쪽만 쓰므로 선택입니다(없으면 키 자체를 쓰지 않습니다).
#pragma once

#include <cstdint>
#include <optional>
#include <string>

namespace purplex_hostkit {

// LDAP은 이 열거를 별칭(using)으로 그대로 씁니다. 종류 정의가 한 곳뿐이어야 두 DLL의 줄이 어긋나지 않습니다.
enum class ManagementKind {
    protection_added,
    protection_removed,
    config_updated,
    config_rejected,
    dll_counters
};

struct ProcessStamp {
    std::uint32_t process_id = 0;
    std::string process_name;
};

// DLL이 로드된 뒤의 누적 수입니다. 줄어들지 않습니다(LDAP-004 BR-26).
struct DllCounters {
    std::uint64_t connections_dropped = 0;
    std::uint64_t events_lost = 0;
    std::uint64_t other_lost = 0;
    std::uint64_t diagnostics_lost = 0;
    std::uint64_t faults_caught = 0;
    // LDAP만 씁니다(LDAP-007 BR-17). 값이 없으면 키를 쓰지 않아 RPC 줄은 그대로입니다.
    std::optional<std::uint64_t> unrecorded_connections;
};

struct ManagementEvent {
    ManagementKind kind = ManagementKind::protection_added;
    std::uint64_t config_sequence = 0;
    // 값이 없으면 빈 글자를 씁니다. RPC DLL이 첫 문서 전에 보내는 protection_added가 씁니다(RPC-003 BR-11).
    std::optional<std::uint64_t> document_hash = 0;
    std::optional<std::uint64_t> ruleset_hash = 0;
    std::uint32_t rule_count = 0;
    std::string reason;
    std::uint64_t native_event_id = 0;
    std::int64_t timestamp = 0;
    std::optional<ProcessStamp> process;
    DllCounters counters; // dll_counters 종류만 씁니다.
};

// 종류별로 정해진 키만 씁니다. User와 Action은 고정 값이고, 프로세스 키는 Action 바로 뒤에 옵니다.
// 줄이 상한을 넘으면 빈 문자열을 돌려주고, 호출자가 유실로 셉니다.
std::string build_management_line(const ManagementEvent& event);

} // namespace purplex_hostkit
