// RULE-002용 테스트 지원: 생성한 규칙 구조체를 정규화기가 받아들이는 규칙 문서로 쓴다.
#pragma once

#include <cstddef>
#include <string>
#include <vector>

#include "random_rules.h"
#include "rule_text.h"

namespace rules_test {

inline std::string quoted(const std::string& value) {
    return "\"" + json_escape(value) + "\"";
}

inline std::string quoted_list(const std::vector<std::string>& values) {
    std::string text = "[";
    for (std::size_t index = 0; index < values.size(); ++index) {
        text += (index == 0 ? "" : ",") + quoted(values[index]);
    }
    return text + "]";
}

inline void add_member(std::string& object, const std::string& member) {
    object += (object.empty() ? "" : ",") + member;
}

inline std::string conditions_json(const LdapConditions& c) {
    std::string object;
    if (!c.operations.empty()) {
        std::vector<std::string> names;
        for (const std::int32_t operation : c.operations) {
            names.push_back(kOperationNames[operation - 1]);
        }
        add_member(object, "\"operations\":" + quoted_list(names));
    }
    if (!c.ips.empty()) {
        add_member(object, "\"ips\":" + quoted_list(c.ips));
    }
    if (!c.users.empty()) {
        add_member(object, "\"users\":" + quoted_list(c.users));
    }
    if (!c.groups.empty()) {
        add_member(object, "\"groups\":" + quoted_list(c.groups));
    }
    if (!c.dn.empty()) {
        add_member(object, "\"dn\":" + quoted(c.dn));
    }
    if (!c.attributes.empty()) {
        add_member(object, "\"attributes\":" + quoted_list(c.attributes));
    }
    if (!c.oid.empty()) {
        add_member(object, "\"oid\":" + quoted(c.oid));
    }
    if (!c.filter.empty()) {
        add_member(object, "\"filter\":" + quoted(c.filter));
    }
    if (c.scope != 0) {
        add_member(object, std::string("\"scope\":\"") + kScopeNames[c.scope] + "\"");
    }
    return "{" + object + "}";
}

inline std::string rule_head(bool allow, bool audit) {
    return std::string("{\"action\":\"") + (allow ? "allow" : "block") +
           "\",\"audit\":" + (audit ? "true" : "false");
}

inline std::string ldap_rule_json(const LdapRuleSpec& rule) {
    std::string text = rule_head(rule.allow, rule.audit);
    if (rule.match.any()) {
        text += ",\"match\":" + conditions_json(rule.match);
    }
    if (rule.exempt.any()) {
        text += ",\"except\":" + conditions_json(rule.exempt);
    }
    return text + "}";
}

// 값이 하나면 정수, 둘 이상이면 배열로 적는다.
inline std::string opnum_json(const std::vector<int>& values) {
    std::string text;
    for (const int value : values) {
        add_member(text, std::to_string(value));
    }
    return values.size() == 1 ? text : "[" + text + "]";
}

inline std::string rpc_rule_json(const RpcRuleSpec& rule) {
    std::string match;
    if (!rule.uuid.empty()) {
        add_member(match, "\"uuid\":" + quoted(rule.uuid));
    }
    if (!rule.opnums.empty()) {
        add_member(match, "\"opnum\":" + opnum_json(rule.opnums));
    }
    if (!rule.ip.empty()) {
        add_member(match, "\"ip\":" + quoted(rule.ip));
    }
    if (!rule.protocol.empty()) {
        add_member(match, "\"protocol\":" + quoted(rule.protocol));
    }
    if (!rule.sids.empty()) {
        add_member(match, "\"sid\":" + quoted_list(rule.sids));
    }
    return rule_head(rule.allow, rule.audit) + (match.empty() ? "" : ",\"match\":{" + match + "}") + "}";
}

inline std::string ldap_document(const std::vector<LdapRuleSpec>& rules) {
    std::string text;
    for (const LdapRuleSpec& rule : rules) {
        add_member(text, ldap_rule_json(rule));
    }
    return ldap(text);
}

inline std::string rpc_document(const std::vector<RpcRuleSpec>& rules) {
    std::string text;
    for (const RpcRuleSpec& rule : rules) {
        add_member(text, rpc_rule_json(rule));
    }
    return rpc(text);
}

inline std::vector<LdapRuleSpec> random_ldap_rules(Rng& rng, std::size_t count, const Pools& pools) {
    std::vector<LdapRuleSpec> rules;
    for (std::size_t index = 0; index < count; ++index) {
        rules.push_back(random_ldap_rule(rng, pools));
    }
    return rules;
}

inline std::vector<RpcRuleSpec> random_rpc_rules(Rng& rng, std::size_t count, const Pools& pools) {
    std::vector<RpcRuleSpec> rules;
    for (std::size_t index = 0; index < count; ++index) {
        rules.push_back(random_rpc_rule(rng, pools));
    }
    return rules;
}

} // namespace rules_test
