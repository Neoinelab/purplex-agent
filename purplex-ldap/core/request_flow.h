// 요청 후킹 하나의 처리 순서입니다: 읽기 → (상한 초과면 판정 없이 차단) → 판정 → 집행 → 기록.
// 후킹 껍데기는 판정·검색 조건 바꾸기·기록만 넘기고, 순서와 안전 방향은 여기서 정합니다(LDAP-004 BR-2, BR-7).
#pragma once

#include <memory>
#include <utility>

#include "enforcement.h"
#include "policy_document.h"
#include "purplex_rules.h"
#include "request_decode.h"
#include "request_lifetime.h"

namespace purplex_ldap {

// applied 는 요청을 시작할 때 잡은 정책의 몫이다. 처리 중에 정책이 바뀌어도 이 값만 쓴다(LDAP-008 BR-21).
struct RequestSource {
    const RequestMemory& memory;
    RequestShape shape;
    AppliedPolicy applied{kDefaultInputLimits, std::nullopt};
};

struct RequestVerdict {
    EnforcementDecision decision;
    RequestEvent event;
};

// judge: DecodedRequest& -> RequestVerdict, mask: 인자 없음, record: RequestEvent&.
// 판정이 요청을 옮겨 가도 되도록 둘 다 수정 가능한 참조로 넘긴다(요청마다 복사하지 않으려고).
template <class Judge, class Mask, class Record> struct RequestHandlers {
    Judge judge;
    Mask mask;
    Record record;
};

namespace request_flow_detail {

// 원래 함수가 SEH로 빠져나가도 요청이 소유한 문자열이 남지 않게 힙에 두고 __finally로 정리한다.
struct RequestState {
    int operation = 0;
    ReadOutcome read;
    RequestVerdict verdict{};
};

// 상한 초과는 요청자가 고른 입력이라 규칙과 상관없이 막고 늘 기록한다(BR-2, BR-3). 오류가 아니므로 울타리를 거치지 않는다.
template <class Call, class Handlers> int refuse_oversized(Call& call, RequestState& state, Handlers& handlers) {
    RequestEvent& event = state.read.request.event;
    event.action = "Blocked";
    event.input_limit = input_limit_name(state.read.exceeded);
    const EnforcementDecision decision{true, state.operation == PURPLEX_RULES_LDAP_SEARCH, true};
    return enforce_request(call, decision, RequestActions{[&] { handlers.mask(); }, [&] { handlers.record(event); }});
}

template <class Call, class Handlers> int settle(Call& call, RequestState& state, Handlers& handlers) {
    if (state.read.exceeded != InputLimit::none) {
        return refuse_oversized(call, state, handlers);
    }
    state.verdict = handlers.judge(state.read.request);
    RequestEvent& event = state.verdict.event;
    return enforce_request(call, state.verdict.decision, RequestActions{[&] { handlers.mask(); }, [&] { handlers.record(event); }});
}

} // namespace request_flow_detail

// 읽기·판정에서 던진 예외는 그대로 나가 울타리가 판정 전 오류(fail-open)로 처리한다(BR-5, BR-6).
template <class Call, class Handlers>
int process_request(Call& call, const RequestSource& source, Handlers&& handlers) {
    auto state = std::make_unique<request_flow_detail::RequestState>();
    state->operation = source.shape.operation;
    state->read = read_request(source.memory, source.shape, source.applied.limits);
    if (state->read.exceeded != InputLimit::none) {
        // 읽기에 쓴 상한과 같은 정책의 해시여야 이벤트로 그때의 규칙 문서를 찾을 수 있다.
        state->read.request.event.ruleset_hash = source.applied.hash;
    }
    return with_request_cleanup(state, [&](request_flow_detail::RequestState& owned) {
        return request_flow_detail::settle(call, owned, handlers);
    });
}

} // namespace purplex_ldap
