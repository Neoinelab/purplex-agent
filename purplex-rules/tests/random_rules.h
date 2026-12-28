// RULE-002용 테스트 지원: 시드 규칙 생성기. 규칙은 단순 구조체로 설명한다.
// 그래서 기준 엔진이 JSON을 읽지 않고 판정할 수 있고, rule_json.h가 같은 구조체를 규칙 문서로 쓴다.
#pragma once

#include <algorithm>
#include <cstddef>
#include <cstdint>
#include <cstdio>
#include <string>
#include <vector>

namespace rules_test {

inline constexpr const char* kOperationNames[7] = {
        "add", "delete", "modify", "modifydn", "search", "compare", "extended"
};
inline constexpr const char* kScopeNames[4] = {"", "base", "one", "subtree"};
inline constexpr const char* kSidPool[4] = {
        "S-1-5-32-544", "S-1-5-32-551", "S-1-5-21-1-2-3-512", "S-1-5-21-1-2-3-513"
};

// SplitMix64: 작고 고정되어 있으며 모든 플랫폼과 빌드 구성에서 같다.
class Rng {
  public:
    explicit Rng(std::uint64_t seed) : state_(seed) {}
    std::uint64_t next() {
        state_ += 0x9E3779B97F4A7C15ULL;
        std::uint64_t mixed = state_;
        mixed = (mixed ^ (mixed >> 30)) * 0xBF58476D1CE4E5B9ULL;
        mixed = (mixed ^ (mixed >> 27)) * 0x94D049BB133111EBULL;
        return mixed ^ (mixed >> 31);
    }
    std::size_t below(std::size_t limit) {
        return limit == 0 ? 0 : static_cast<std::size_t>(next() % limit);
    }
    bool chance(unsigned percent) {
        return below(100) < percent;
    }

  private:
    std::uint64_t state_;
};

// 조건마다 뽑는 서로 다른 값의 수와 규칙이 각 조건을 쓰는 빈도(퍼센트).
struct Pools {
    std::size_t users = 6;
    std::size_t subnets = 6;
    std::size_t attributes = 6;
    std::size_t dns = 4;
    std::size_t interfaces = 4;
    std::size_t max_list = 3;
    unsigned operations = 40;
    unsigned user_list = 30;
    unsigned ip_list = 30;
    unsigned groups = 12;
    unsigned dn = 15;
    unsigned attribute_list = 25;
    unsigned filter = 10;
    unsigned except_rule = 15;
    unsigned sid = 15;
};

inline Pools large_pools() {
    Pools pools;
    pools.users = 2000;
    pools.subnets = 250;
    pools.attributes = 300;
    pools.dns = 200;
    pools.interfaces = 200;
    pools.max_list = 2;
    pools.operations = 30;
    pools.user_list = 25;
    pools.ip_list = 25;
    pools.groups = 10;
    pools.dn = 10;
    pools.attribute_list = 20;
    pools.filter = 5;
    pools.except_rule = 17; // block 규칙이 60%이므로 전체 규칙의 약 10%가 except를 가진다(RULE-002 S-35).
    pools.sid = 10;
    return pools;
}

struct LdapConditions {
    std::vector<std::int32_t> operations;
    std::vector<std::string> ips;
    std::vector<std::string> users;
    std::vector<std::string> groups;
    std::vector<std::string> attributes;
    std::string dn;
    std::string oid;
    std::string filter;
    std::int32_t scope = 0;

    bool any() const {
        return !operations.empty() || !ips.empty() || !users.empty() || !groups.empty() ||
               !attributes.empty() || !dn.empty() || !oid.empty() || !filter.empty() || scope != 0;
    }
};

struct LdapRuleSpec {
    bool allow = false;
    bool audit = true;
    LdapConditions match;
    LdapConditions exempt;
};

struct RpcRuleSpec {
    bool allow = false;
    bool audit = true;
    std::string uuid;
    std::vector<int> opnums;
    std::string ip;
    std::string protocol;
    std::vector<std::string> sids;
};

inline std::string upper_hex(std::size_t value) {
    char text[32];
    std::snprintf(text, sizeof text, "%zX", value);
    return text;
}

inline std::string lower_hex(std::size_t value) {
    char text[32];
    std::snprintf(text, sizeof text, "%zx", value);
    return text;
}

inline std::string rule_ip(Rng& rng, const Pools& pools) {
    const std::string net = std::to_string(rng.below(pools.subnets));
    const std::size_t hex_net = rng.below(pools.subnets);
    switch (rng.below(4)) {
    case 0:
        return "10.0." + net + ".0/24";
    case 1:
        return "10.0." + net + "." + std::to_string(rng.below(8));
    case 2:
        return "2001:db8:" + lower_hex(hex_net) + "::/48";
    default:
        return "2001:db8:" + lower_hex(hex_net) + "::" + lower_hex(1 + rng.below(7));
    }
}

template <typename Maker> std::vector<std::string> pick_list(Rng& rng, std::size_t max_count, Maker maker) {
    std::vector<std::string> values;
    const std::size_t count = 1 + rng.below(max_count);
    for (std::size_t index = 0; index < count; ++index) {
        const std::string value = maker();
        if (std::find(values.begin(), values.end(), value) == values.end()) {
            values.push_back(value);
        }
    }
    return values;
}

inline const std::vector<std::string>& rule_filters() {
    static const std::vector<std::string> filters = {
            "(a=1)", "(b=2)", "(&(a=1)(b=2))", "(|(a=1)(b=2))", "(!(c=3))", "(a=1"
    };
    return filters;
}

inline std::vector<std::string> sid_list(Rng& rng, std::size_t max_count) {
    return pick_list(rng, max_count, [&rng]() { return std::string(kSidPool[rng.below(4)]); });
}

inline LdapConditions random_ldap_conditions(Rng& rng, const Pools& pools) {
    LdapConditions c;
    if (rng.chance(pools.operations)) {
        c.operations.push_back(static_cast<std::int32_t>(1 + rng.below(7)));
        if (rng.chance(40)) {
            const auto second = static_cast<std::int32_t>(1 + rng.below(7));
            if (second != c.operations[0]) {
                c.operations.push_back(second);
            }
        }
    }
    if (rng.chance(pools.user_list)) {
        c.users = pick_list(rng, pools.max_list, [&]() {
            return "S-1-5-21-1-2-3-" + std::to_string(2000 + rng.below(pools.users));
        });
    }
    if (rng.chance(pools.ip_list)) {
        c.ips = pick_list(rng, pools.max_list, [&]() { return rule_ip(rng, pools); });
    }
    if (rng.chance(pools.groups)) {
        c.groups = sid_list(rng, 2);
    }
    if (rng.chance(pools.dn)) {
        c.dn = "OU=s" + std::to_string(rng.below(pools.dns)) + ",DC=corp,DC=local";
    }
    if (rng.chance(pools.attribute_list)) {
        c.attributes = pick_list(rng, pools.max_list, [&]() {
            return "attr" + std::to_string(rng.below(pools.attributes));
        });
    }
    if (rng.chance(pools.filter)) {
        c.filter = rule_filters()[rng.below(rule_filters().size())];
    }
    if (rng.chance(8)) {
        c.scope = static_cast<std::int32_t>(1 + rng.below(3));
    }
    if (rng.chance(5)) {
        c.oid = "1.2." + std::to_string(rng.below(3));
    }
    return c;
}

inline LdapConditions random_exemption(Rng& rng, const Pools& pools) {
    LdapConditions c;
    if (rng.chance(50)) {
        c.users = pick_list(rng, pools.max_list, [&]() {
            return "S-1-5-21-1-2-3-" + std::to_string(2000 + rng.below(pools.users));
        });
    }
    if (rng.chance(40)) {
        c.ips = pick_list(rng, pools.max_list, [&]() { return rule_ip(rng, pools); });
    }
    if (rng.chance(30) || !c.any()) {
        c.groups = sid_list(rng, 2);
    }
    return c;
}

// allow 규칙에는 user, group, ip 대상이 필요하므로(RULE-001) 뽑은 값에 없으면 하나를 더한다.
inline LdapRuleSpec random_ldap_rule(Rng& rng, const Pools& pools) {
    LdapRuleSpec rule;
    rule.allow = rng.chance(40);
    rule.audit = rng.chance(60);
    rule.match = random_ldap_conditions(rng, pools);
    if (rule.allow && rule.match.users.empty() && rule.match.groups.empty() && rule.match.ips.empty()) {
        rule.match.users = {"S-1-5-21-1-2-3-" + std::to_string(2000 + rng.below(pools.users))};
    }
    if (!rule.allow && rng.chance(pools.except_rule) && rule.match.any()) {
        rule.exempt = random_exemption(rng, pools);
    }
    return rule;
}

inline std::string rpc_uuid(std::size_t index) {
    char text[64];
    std::snprintf(text, sizeof text, "%08zx-1234-5678-9abc-def012345678", index);
    return text;
}

// opnum 하나가 대부분이고 가끔 목록이다. 같은 값이 겹치면 정규화가 없애는지도 함께 시험한다.
inline std::vector<int> random_opnums(Rng& rng) {
    static const int choices[4] = {0, 1, 3, 65535};
    std::vector<int> values(rng.chance(70) ? 1 : 2 + rng.below(2));
    for (int& value : values) {
        value = choices[rng.below(4)];
    }
    return values;
}

inline RpcRuleSpec random_rpc_rule(Rng& rng, const Pools& pools) {
    static const char* const protocols[4] = {"ip_tcp", "np", "ncalrpc", "tcp"};
    RpcRuleSpec rule;
    rule.allow = rng.chance(40);
    rule.audit = rng.chance(60);
    if (rng.chance(70)) {
        rule.uuid = rpc_uuid(rng.below(pools.interfaces));
    }
    if (rng.chance(40)) {
        rule.opnums = random_opnums(rng);
    }
    if (rng.chance(25)) {
        rule.ip = rule_ip(rng, pools);
    }
    if (rng.chance(25)) {
        rule.protocol = protocols[rng.below(4)];
    }
    if (rng.chance(pools.sid)) {
        rule.sids = sid_list(rng, 3);
    }
    const bool has_condition = !rule.uuid.empty() || !rule.opnums.empty() || !rule.ip.empty() ||
                               !rule.protocol.empty() || !rule.sids.empty();
    if (rule.allow && !has_condition) {
        rule.uuid = rpc_uuid(rng.below(pools.interfaces));
    }
    return rule;
}

} // namespace rules_test
