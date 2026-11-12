// 규칙 통로 객체와 이벤트 파이프 서버를 믿을지 정하는 순수 판단입니다(RPC-003 BR-3·BR-4·BR-15·BR-52).
// 보안 정보를 읽는 일은 host가 하고, 여기서는 읽은 사실과 통로 프로필만 받습니다. 그래서 Windows 없이 시험합니다.
#pragma once

#include <cstdint>
#include <vector>

namespace purplex_hostkit {

// 판단에 필요한 주체만 구별합니다. 나머지는 모두 other입니다.
enum class Principal {
    system,
    administrators,
    all_services,
    network_service,
    local_service,
    everyone,
    other
};

struct AceFacts {
    Principal principal;
    std::uint32_t access_mask;
    bool allow = true;
    bool inherited = false;
};

struct ObjectFacts {
    Principal owner;
    bool has_dacl = true; // false면 NULL DACL입니다. 누구나 무엇이든 할 수 있으므로 믿지 않습니다.
    bool dacl_protected = true;
    std::vector<AceFacts> aces;
};

enum class AceShape {
    single_system_owner_ace, // LDAP: SYSTEM 전체 권한 ACE 하나만 있음.
    readers_without_write    // RPC: 쓰기는 SYSTEM만, 읽는 주체는 정해진 권한 안.
};

struct ObjectProfile {
    AceShape shape;
    std::uint32_t reader_access_mask;
};

ObjectProfile ldap_object_profile();
// reader_access_mask는 RPC-001 4.1절에서 읽는 주체에게 주는 권한 값입니다. 객체마다 다릅니다.
ObjectProfile rpc_object_profile(std::uint32_t reader_access_mask);
bool is_trusted_object(const ObjectFacts& object, const ObjectProfile& profile);

struct PipeServerFacts {
    bool server_opened;       // 서버 프로세스와 그 토큰 사용자를 읽었는가.
    Principal token_user;     // server_opened일 때만 뜻이 있습니다.
    unsigned long open_error; // server_opened가 아닐 때의 Windows 오류 코드.
    Principal pipe_owner;
};

enum class PipeServerVerdict {
    connect,
    disconnect_and_retry
};

struct PipeServerProfile {
    // 서버 프로세스를 열 권한이 없을 때(오류 5) 파이프 소유자로 대신 확인하는가(RPC만).
    bool owner_when_denied;
};

PipeServerProfile ldap_pipe_server_profile();
PipeServerProfile rpc_pipe_server_profile();
PipeServerVerdict judge_pipe_server(const PipeServerFacts& facts, const PipeServerProfile& profile);

} // namespace purplex_hostkit
