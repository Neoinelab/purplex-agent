// 후킹된 진입점 하나가 호출을 처리하는 순서입니다(RPC-003 BR-42~BR-47). host는 CallEnvironment만 채워 넘깁니다.
//
// 안전 방향(스펙 8절): 판정 전 오류는 원래 함수를 한 번 부르고(fail-open), 판정 뒤 오류는 내린 판정을 지킵니다.
// 원래 함수의 예외와 차단 예외는 잡지 않고 그대로 RPC 런타임에 넘깁니다.
#pragma once

#include <memory>
#include <string_view>
#include <type_traits>

#include "call_environment.h"
#include "fault_barrier.h"
#include "protection_state.h"

namespace purplex_rpc {

// 울타리가 다루는 결과입니다. 차단이면 울타리 밖에서 접근 거부 예외를 일으킵니다.
struct CallOutcome {
    int value;
    bool blocked;
};

class CallerToken;
class JudgeInput;

class CallFlow {
  public:
    CallFlow(CallEnvironment& env, ProtectionState& state) : env_(env), state_(state) {}

    // original은 인자 없이 원래 함수를 부르고 정수를 돌려주는 호출 가능 객체입니다.
    template <class Original> int run(std::string_view function_name, Original&& original);

  private:
    using Barrier = purplex_hostkit::BarrierCall<CallOutcome>;

    enum class Settled {
        allowed,
        blocked,
        unreadable
    };

    struct CallRecord {
        std::string_view function_name;
        const JudgeInput& input;
        const PurplexRulesDecision& decision;
        const RpcPolicy* policy;
    };

    bool inner_entry();
    // 안쪽 진입 표시를 켜고 thunk를 부릅니다. 어떤 예외로 끝나도 표시를 이전 값으로 돌립니다.
    int run_marked(int (*thunk)(void*), void* context);
    template <class Target> int guarded(std::string_view function_name, Target& original);
    CallOutcome settle(std::string_view function_name, Barrier& call);
    Settled decide(std::string_view function_name, Barrier& call, CallerToken& token);
    void record(const CallRecord& record, CallerToken& token);

    CallEnvironment& env_;
    ProtectionState& state_;
};

template <class Original> int CallFlow::run(std::string_view function_name, Original&& original) {
    if (!state_.protection_started.load(std::memory_order_acquire) || inner_entry()) {
        return static_cast<int>(original());
    }
    using Target = std::remove_reference_t<Original>;
    struct Pending {
        CallFlow* flow;
        std::string_view name;
        Target* original;
    };
    Pending pending{this, function_name, std::addressof(original)};
    const auto thunk = [](void* context) -> int {
        Pending& call = *static_cast<Pending*>(context);
        return call.flow->guarded(call.name, *call.original);
    };
    return run_marked(thunk, &pending);
}

template <class Target> int CallFlow::guarded(std::string_view function_name, Target& original) {
    const CallOutcome outcome = purplex_hostkit::fault_barrier(
            state_.counters.faults(),
            [&original] { return CallOutcome{static_cast<int>(original()), false}; },
            [this, function_name](Barrier& call) { return settle(function_name, call); }
    );
    if (outcome.blocked) {
        env_.raise_access_denied();
    }
    return outcome.value;
}

} // namespace purplex_rpc
