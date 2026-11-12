// 후킹 본문이 Windows에서 얻는 값입니다. host가 RPC 런타임 함수로 채우고, 시험은 가짜로 채웁니다(RPC-003 BR-42).
// 호출 처리 순서(CallFlow)는 이 경계만 보고 동작하므로 Windows 없이 시험합니다.
#pragma once

#include <cstddef>
#include <cstdint>
#include <optional>
#include <string_view>
#include <vector>

#include "call_decode.h"
#include "peer_address.h"
#include "purplex_rules.h"
#include "rpc_policy.h"

namespace purplex_rpc {

struct ClientBinding {
    unsigned long status;
    // 끝 표시가 있으면 끝 표시까지 포함합니다. 상한 안에 끝 표시가 없으면 값을 모르는 것으로 다룹니다(BR-33).
    std::u16string_view readable;
};

// 판정 뒤 이벤트·진단을 만들 때만 읽는 값입니다(BR-28).
struct EventExtras {
    std::u16string_view server_binding;
    std::optional<PeerAddress> local_peer;
    AuthQuery auth{false, 0, {}};
    std::int32_t authn_level = -1;
};

enum class TokenScope {
    user_only,
    user_and_groups
};

struct GroupSid {
    std::vector<std::uint8_t> sid;
    std::uint32_t attributes;
};

struct TokenFetch {
    bool opened = false;
    std::size_t info_bytes = 0;
    std::vector<std::uint8_t> user_sid;
    std::vector<GroupSid> groups;
};

class CallEnvironment {
  public:
    virtual ~CallEnvironment() = default;
    // 안쪽 진입을 알아보는 호출 메시지 값입니다(BR-47).
    virtual const void* message_identity() = 0;
    virtual const std::uint8_t* interface_info() = 0;
    virtual std::uint32_t opnum() = 0;
    virtual ClientBinding client_binding() = 0;
    virtual std::optional<PeerAddress> remote_peer() = 0;
    virtual EventExtras event_extras() = 0;
    virtual bool thread_is_impersonating() = 0;
    virtual bool impersonate_client() = 0;
    virtual bool revert_client() = 0;
    virtual TokenFetch fetch_token(TokenScope scope) = 0;
    virtual std::int32_t
    judge(const RpcPolicy& policy, const PurplexRulesRpcCall& call, PurplexRulesDecision& decision) = 0;
    // 돌아오지 않습니다. 호출한 쪽은 접근 거부 오류를 받습니다(BR-43).
    virtual void raise_access_denied() = 0;
    // 판정과 기록이 끝난 뒤 RPC 런타임이 준 글자를 돌려줍니다. 원래 함수나 차단 예외 전에 부릅니다.
    virtual void drop_call_data() {}
};

} // namespace purplex_rpc
