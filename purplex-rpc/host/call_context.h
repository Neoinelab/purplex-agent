// 후킹된 진입점 하나의 호출 정보를 RPC 런타임 함수로 읽어 CallFlow에 넘깁니다(RPC-003 BR-27~BR-38, BR-43).
// 판단은 하지 않습니다. 순서와 예외 처리는 core의 CallFlow가 정합니다.
#pragma once

#include "call_environment.h"
#include "runtime_calls.h"

namespace purplex_rpc {

class CallContext final : public CallEnvironment {
  public:
    CallContext(const RuntimeCalls& calls, PRPC_MESSAGE message) : calls_(calls), message_(message) {}
    CallContext(const CallContext&) = delete;
    CallContext& operator=(const CallContext&) = delete;
    ~CallContext() override {
        drop_call_data();
    }

    const void* message_identity() override {
        return message_;
    }
    const std::uint8_t* interface_info() override;
    std::uint32_t opnum() override;
    ClientBinding client_binding() override;
    std::optional<PeerAddress> remote_peer() override;
    EventExtras event_extras() override;
    bool thread_is_impersonating() override;
    bool impersonate_client() override;
    bool revert_client() override;
    TokenFetch fetch_token(TokenScope scope) override;
    std::int32_t
    judge(const RpcPolicy& policy, const PurplexRulesRpcCall& call, PurplexRulesDecision& decision) override;
    void raise_access_denied() override;
    void drop_call_data() override;

  private:
    const RuntimeCalls& calls_;
    PRPC_MESSAGE message_;
    // RPC 런타임이 할당한 글자입니다. 원래 함수나 차단 예외 전에 돌려줍니다.
    RPC_WSTR client_text_ = nullptr;
    RPC_WSTR server_text_ = nullptr;
};

} // namespace purplex_rpc
