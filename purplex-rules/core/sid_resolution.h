// SID 표가 LDAP 그룹을 바꾸는 방식(RULE-001 BR-52, BR-53).
#pragma once

#include <string_view>

#include "normalize_context.h"
#include "rule_messages.h"
#include "rule_model.h"

namespace purplex_rules {

// 정규 바이트가 쓰는 그룹: 알면 SID, 아니면 이름 그대로.
std::string_view resolved_group(const GroupValue& group, const NormalizeContext& context);

// 이름으로 남는 그룹마다 경고 하나이며 문서 순서다(규칙이 except를 match보다 먼저 쓸 수 있다).
void add_unresolved_group_warnings(
        const RuleDocument& document, const NormalizeContext& context, MessageList& warnings
);

} // namespace purplex_rules
