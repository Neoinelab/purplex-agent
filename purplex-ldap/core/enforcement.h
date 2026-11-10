#pragma once
#include <utility>

namespace purplex_ldap {

struct EnforcementDecision { bool block; bool search; bool audit; };
template <class Mask, class Audit> struct RequestActions { Mask mask; Audit audit; };

// 울타리에 판정을 먼저 기록해 감사나 검색 조건 쓰기의 오류가 차단을 풀지 못하게 한다.
template <class Call, class Actions>
int enforce_request(Call& call, const EnforcementDecision& decision, Actions&& actions) {
    int result = 50;
    if (!decision.block) {
        call.allow();
        result = call.call_original();
    } else {
        call.block(50);
        if (decision.search) {
            actions.mask();
            result = call.call_original();
            call.block(result);
        }
    }
    if (decision.audit) { actions.audit(); }
    return result;
}
} // namespace purplex_ldap
