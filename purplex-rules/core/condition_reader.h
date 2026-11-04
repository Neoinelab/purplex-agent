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

// RpcRuleSet과 RpcPlatformFilterSet은 키를 공유하며 scope.kind가 프로토콜 규칙을 정한다(BR-44).
void read_rpc_match(const ReadScope& scope, const Slot& slot, RpcMatch& match);

} // namespace purplex_rules
