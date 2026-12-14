// settings.inputLimits 의 3단계(LDAP-008 BR-3 ~ BR-9). 호출자가 슬롯이 객체인지 이미 확인했다.
#pragma once

#include "input_limit_table.h"
#include "read_scope.h"

namespace purplex_rules {

// 적은 키만 `values`에 덮어쓴다. 문제가 있는 키는 오류를 남기고 값을 바꾸지 않는다.
void read_input_limits(const ReadScope& scope, const Slot& slot, InputLimitValues& values);

} // namespace purplex_rules
