// RPC call 이벤트 줄의 형식입니다(RPC-001 4.3절). 읽는 쪽은 에이전트이고,
// 양쪽이 contracts/rpc-event/의 같은 예시를 읽습니다. 관리 줄은 purplex-hostkit의 management_line입니다.
#pragma once

#include <cstdint>
#include <optional>
#include <string>

namespace purplex_rpc {

struct CallEvent {
    std::string function_name;
    std::uint32_t process_id = 0;
    std::string process_name;
    std::string protocol;
    std::string endpoint;
    std::string source_address;
    std::string uuid_string;
    std::uint32_t op_num = 0;
    std::string client_name;
    std::int32_t authn_level = -1;
    std::int32_t authn_svc = -1;
    std::string src_port;
    std::string dest_address;
    std::string dst_port;
    std::string client_sid;
    std::string action; // "Allowed" 또는 "Blocked"입니다.
    std::string matched_rule_name;
    std::optional<std::uint64_t> ruleset_hash;
    std::uint64_t native_event_id = 0;
    std::int64_t timestamp = 0;
};

// 끝에 줄바꿈이 붙은 한 줄을 만듭니다. 줄이 상한(4194304바이트)을 넘으면 빈 문자열이고 호출자가 유실로 셉니다.
std::string build_call_line(const CallEvent& event);

} // namespace purplex_rpc
