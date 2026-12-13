#include "call_flow.h"

#include <cctype>
#include <string>

#include "binding_string.h"
#include "call_input.h"
#include "caller_token.h"
#include "reader_boundary.h"

namespace purplex_rpc {

namespace {

constexpr unsigned long kNoCallActive = 1725;
constexpr std::size_t kBindingUnitLimit = 4096;

// 이 스레드에서 처리 중인 바깥 진입점의 호출 메시지입니다(BR-47).
thread_local const void* active_message = nullptr;

bool is_local_protocol(std::string_view protocol) {
    constexpr std::string_view kLocal = "ncalrpc";
    if (protocol.size() != kLocal.size()) {
        return false;
    }
    for (std::size_t at = 0; at < kLocal.size(); ++at) {
        if (std::tolower(static_cast<unsigned char>(protocol[at])) != kLocal[at]) {
            return false;
        }
    }
    return true;
}

// 상한을 넘거나 조회가 실패한 바인딩은 자르지 않고 빈 글자(모름)로 둡니다(BR-33, BR-41).
std::string binding_text_of(const ClientBinding& binding) {
    if (binding.status != 0) {
        return {};
    }
    return terminated_text(binding.readable, kBindingUnitLimit).value_or(std::string());
}

} // namespace

bool CallFlow::inner_entry() {
    const void* identity = env_.message_identity();
    return identity != nullptr && identity == active_message;
}

int CallFlow::run_marked(int (*thunk)(void*), void* context) {
    const void* previous = active_message;
    active_message = env_.message_identity();
    int value = 0;
    __try {
        value = thunk(context);
    } __finally {
        active_message = previous;
    }
    return value;
}

CallOutcome CallFlow::settle(std::string_view function_name, Barrier& call) {
    CallerToken token(env_, state_.counters.faults());
    // 정책 사용 중 표시는 정보 읽기부터 이벤트 만들기까지만 켭니다. 원래 함수 전에 끕니다(BR-42 7번).
    const Settled settled =
            purplex_hostkit::with_readers(state_.readers, [&] { return decide(function_name, call, token); });
    env_.drop_call_data();
    if (settled == Settled::blocked) {
        return CallOutcome{0, true};
    }
    if (settled == Settled::unreadable) {
        // 판정 전 오류입니다. 원래 함수를 한 번 부르고 잡은 오류로 셉니다(BR-45).
        state_.counters.faults().record();
    }
    return call.call_original();
}

CallFlow::Settled CallFlow::decide(std::string_view function_name, Barrier& call, CallerToken& token) {
    const RpcPolicy* policy = state_.policy.get();
    // 정상 흐름에서는 후킹 전에 첫 문서를 적용하므로 생기지 않습니다. 정책 없이 판정·기록하지 않고 원래 함수만 부릅니다(BR-76, 9절 Q23).
    if (policy == nullptr) {
        call.allow();
        return Settled::allowed;
    }
    const ClientBinding binding = env_.client_binding();
    // 같은 프로세스 안의 COM 호출과 로컬 RPC는 판정·기록·가장 없이 통과합니다(BR-39, BR-40).
    if (binding.status == kNoCallActive) {
        call.allow();
        return Settled::allowed;
    }
    const std::string binding_text = binding_text_of(binding);
    if (is_local_protocol(split_binding(binding_text).protocol)) {
        call.allow();
        return Settled::allowed;
    }
    const std::optional<InterfaceCall> called = read_interface_call(env_.interface_info(), env_.opnum());
    if (!called) {
        return Settled::unreadable;
    }
    const CallFacts facts{
            binding_text, env_.remote_peer().value_or(PeerAddress{}), called->uuid, called->opnum
    };
    const JudgeInput input(facts, token.identity());
    PurplexRulesDecision decision{PURPLEX_RULES_ACTION_ALLOW, 1, 0, -1, -1, 0};
    // 상태가 0이 아니어도 판정 함수가 채운 결과(허용, 기록 1)를 그대로 씁니다(BR-44).
    env_.judge(*policy, input.call(), decision);
    const bool blocked = decision.action == PURPLEX_RULES_ACTION_BLOCK;
    if (blocked) {
        call.block(CallOutcome{0, true});
    } else {
        call.allow();
    }
    record({function_name, input, decision, policy}, token);
    return blocked ? Settled::blocked : Settled::allowed;
}

} // namespace purplex_rpc
