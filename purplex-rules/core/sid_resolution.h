// SID 표가 LDAP 사용자·그룹과 RPC sid를 바꾸는 방식(RULE-001 BR-52 ~ BR-54, RPC-007 BR-7).
#pragma once

#include <string>
#include <string_view>
#include <vector>

#include "normalize_context.h"
#include "rule_messages.h"
#include "rule_model.h"

namespace purplex_rules {

// 정규 바이트가 쓰는 그룹: 알면 SID, 아니면 이름 그대로.
std::string_view resolved_group(const GroupValue& group, const NormalizeContext& context);

// LDAP-009: 이름 조회를 끝낸 중복 없는 SID만 전달한다.
std::vector<std::string_view> resolved_users(const std::vector<std::string>& users, const NormalizeContext& context);

// RPC-007 BR-7, BR-9: 처음 나온 순서의 중복 없는 SID. 표에 없는 별칭은 적힌 자리를 errors에 알린다.
std::vector<std::string_view> resolved_sids(
        const RpcMatch& match, std::size_t rule, const NormalizeContext& context, MessageList& errors
);

void check_resolved_users(const RuleDocument& document, const NormalizeContext& context, MessageList& errors);

// 이름으로 남는 그룹마다 경고 하나이며 문서 순서다(규칙이 except를 match보다 먼저 쓸 수 있다).
void add_unresolved_group_warnings(
        const RuleDocument& document, const NormalizeContext& context, MessageList& warnings
);

} // namespace purplex_rules
