// 규칙 DLL의 판정 결과를 이벤트 값으로 옮긴다(LDAP-003 BR-37). Windows API 없이 규칙 DLL 함수만 쓴다.
#pragma once

#include "event_line.h"
#include "policy_document.h"

namespace purplex_ldap {

void fill_event_from_decision(
        RequestEvent& event, const PolicyDocument& policy, const PurplexRulesDecision& decision
);

} // namespace purplex_ldap
