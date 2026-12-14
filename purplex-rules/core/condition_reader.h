// "match"와 "except"의 3단계(RULE-001 BR-27 ~ BR-46). 호출자가 슬롯이 객체인지 이미
// 확인했다.
#pragma once

#include <array>
#include <string_view>

#include "read_scope.h"
#include "rule_model.h"

namespace purplex_rules {

inline constexpr std::array<std::string_view, 9> kLdapMatchKeys = {
        "operations", "ips", "users", "groups", "dn", "attributes", "oid", "filter", "scope"
};
inline constexpr std::array<std::string_view, 5> kRpcMatchKeys = {"uuid", "opnum", "ip", "protocol", "sid"};

void read_ldap_match(const ReadScope& scope, const Slot& slot, LdapMatch& match);
void read_ldap_except(const ReadScope& scope, const Slot& slot, LdapExcept& except);

// "target"이 "match"보다 뒤에 있어도 결과가 같도록 규칙 객체에서 먼저 읽는다(RPC-006 BR-4).
// 값이 틀리면 dll로 보고, 오류는 check_rule_target이 낸다.
RuleTarget peek_rule_target(const JsonTree& tree, NodeIndex rule);
void check_rule_target(const ReadScope& scope, const Slot& slot);

// rule.target이 protocol 검증을 정하므로 target을 먼저 채운 규칙을 받는다.
void read_rpc_match(const ReadScope& scope, const Slot& slot, RuleEntry& rule);

} // namespace purplex_rules
