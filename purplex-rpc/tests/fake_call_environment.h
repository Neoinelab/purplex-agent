// RPC-003 테스트 지원: 후킹 본문이 Windows에서 얻는 값(호출 메시지, RPC 런타임 조회, 가장, 판정 함수)을
// 시나리오가 정한 값으로 돌려주는 가짜입니다. 판정은 실제 purplex-rules 라이브러리가 하고, 불린 횟수와 입력을 기록합니다.
#pragma once

#include <windows.h>

#include <cstdint>
#include <functional>
#include <optional>
#include <string>
#include <vector>

#include "call_environment.h"
#include "line_probe.h"
#include "peer_address.h"
#include "purplex_rules.h"
#include "rule_docs.h"
#include "state_rig.h"

namespace rpc_test {

enum class TokenFailure {
    none,
    open_failed,
    too_large,
    access_violation
};

inline std::vector<std::uint8_t> drs_interface_info() {
    std::vector<std::uint8_t> bytes(96, 0);
    bytes[0] = 96;
    const std::uint8_t uuid[16] = {
            0x35, 0x42, 0x51, 0xe3, 0x06, 0x4b, 0xd1, 0x11, 0xab, 0x04, 0x00, 0xc0, 0x4f, 0xc2, 0xdc, 0xd2
    };
    for (std::size_t at = 0; at < 16; ++at) {
        bytes[4 + at] = uuid[at];
    }
    return bytes;
}

// S-1-5-21-1-2-3-1105 의 이진값입니다.
inline std::vector<std::uint8_t> user_sid_bytes() {
    return {1, 5, 0, 0, 0, 0, 0, 5, 21, 0, 0, 0, 1, 0, 0, 0, 2, 0, 0, 0, 3, 0, 0, 0, 0x51, 0x04, 0, 0};
}

inline purplex_rpc::PeerAddress
ipv4_peer(std::uint8_t a, std::uint8_t b, std::uint8_t c, std::uint8_t d, std::uint16_t port) {
    purplex_rpc::PeerAddress peer;
    peer.family = purplex_rpc::AddressFamily::ipv4;
    peer.bytes[0] = a;
    peer.bytes[1] = b;
    peer.bytes[2] = c;
    peer.bytes[3] = d;
    peer.port = port;
    return peer;
}

inline std::u16string terminated(const std::u16string& text) {
    std::u16string units = text;
    units.push_back(u'\0');
    return units;
}

class FakeCallEnvironment : public purplex_rpc::CallEnvironment {
  public:
    // 시나리오 입력.
    std::vector<std::uint8_t> info = drs_interface_info();
    bool info_missing = false;
    bool info_faults = false;
    std::uint32_t opnum_value = 3;
    unsigned long binding_status = 0;
    std::u16string binding_text = terminated(u"ncacn_ip_tcp:10.0.0.5[49731]");
    std::optional<purplex_rpc::PeerAddress> peer = ipv4_peer(10, 0, 0, 5, 49731);
    std::u16string server_binding = terminated(u"ncacn_ip_tcp:dc01[49667]");
    std::u16string auth_name = terminated(u"CORP\\alice");
    bool extras_throw_bad_alloc = false;
    bool already_impersonating = false;
    TokenFailure token_failure = TokenFailure::none;
    std::function<void()> on_judge;

    // 관찰.
    int impersonate_calls = 0;
    int revert_calls = 0;
    int judge_calls = 0;
    std::vector<purplex_rpc::TokenScope> fetches;
    std::string judged_protocol = "<not judged>";
    std::string judged_address = "<not judged>";
    PurplexRulesDecision judged_decision{-9, 0, 0, -9, -9, 0};

    const void* message_identity() override {
        return this;
    }
    const std::uint8_t* interface_info() override {
        if (info_faults) {
            RaiseException(0xC0000005, 0, 0, nullptr);
        }
        return info_missing ? nullptr : info.data();
    }
    std::uint32_t opnum() override {
        return opnum_value;
    }
    purplex_rpc::ClientBinding client_binding() override {
        return purplex_rpc::ClientBinding{binding_status, binding_text};
    }
    std::optional<purplex_rpc::PeerAddress> remote_peer() override {
        return peer;
    }
    purplex_rpc::EventExtras event_extras() override {
        if (extras_throw_bad_alloc) {
            throw std::bad_alloc();
        }
        purplex_rpc::EventExtras extras;
        extras.server_binding = server_binding;
        extras.local_peer = ipv4_peer(10, 0, 0, 1, 49667);
        extras.auth = purplex_rpc::AuthQuery{true, 10, auth_name};
        extras.authn_level = 6;
        return extras;
    }
    bool thread_is_impersonating() override {
        return already_impersonating || impersonating_;
    }
    bool impersonate_client() override {
        ++impersonate_calls;
        impersonating_ = true;
        return true;
    }
    bool revert_client() override {
        ++revert_calls;
        impersonating_ = false;
        return true;
    }
    purplex_rpc::TokenFetch fetch_token(purplex_rpc::TokenScope scope) override {
        fetches.push_back(scope);
        if (token_failure == TokenFailure::access_violation) {
            RaiseException(0xC0000005, 0, 0, nullptr);
        }
        purplex_rpc::TokenFetch fetched;
        if (token_failure == TokenFailure::open_failed) {
            return fetched;
        }
        fetched.opened = true;
        fetched.info_bytes = token_failure == TokenFailure::too_large ? 1048577 : 128;
        fetched.user_sid = user_sid_bytes();
        return fetched;
    }
    std::int32_t
    judge(const purplex_rpc::RpcPolicy& policy,
          const PurplexRulesRpcCall& call,
          PurplexRulesDecision& decision) override {
        ++judge_calls;
        judged_protocol.assign(call.protocol.data == nullptr ? "" : call.protocol.data, call.protocol.length);
        judged_address.assign(
                call.client_address.data == nullptr ? "" : call.client_address.data,
                call.client_address.length
        );
        if (on_judge) {
            on_judge();
        }
        const std::int32_t status = purplex_rules_evaluate_rpc(policy.handle(), &call, &decision);
        judged_decision = decision;
        return status;
    }
    void raise_access_denied() override {
        RaiseException(5, 0, 0, nullptr);
    }

    bool impersonating_now() const {
        return impersonating_;
    }

  private:
    bool impersonating_ = false;
};

struct RunOutcome {
    bool raised;
    unsigned long code;
    int returned;
};

// __try가 있는 함수에는 소멸자가 있는 지역 객체를 둘 수 없어 따로 뺍니다.
inline unsigned long catch_code(int (*thunk)(void*), void* target, int* returned) {
    __try {
        *returned = thunk(target);
        return 0;
    } __except (EXCEPTION_EXECUTE_HANDLER) {
        return GetExceptionCode();
    }
}

template <class Body> RunOutcome run_catching(Body&& body) {
    int returned = 0;
    const auto thunk = [](void* target) -> int {
        return (*static_cast<std::remove_reference_t<Body>*>(target))();
    };
    const unsigned long code =
            catch_code(thunk, const_cast<void*>(static_cast<const void*>(&body)), &returned);
    return RunOutcome{code != 0, code, returned};
}

} // namespace rpc_test
