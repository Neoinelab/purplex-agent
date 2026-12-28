// RULE-002용 테스트 지원: 전수 기준 구현. 모든 규칙을 순서대로 본다.
// 명세 BR-7..BR-37을 인덱스 없이 글자 그대로 적용하므로 시험 대상 엔진과 비교할 수 있다.
#pragma once

#ifndef WIN32_LEAN_AND_MEAN
#    define WIN32_LEAN_AND_MEAN
#endif
#ifndef NOMINMAX
#    define NOMINMAX
#endif
#include <winsock2.h>
#include <ws2tcpip.h>

#include <algorithm>
#include <array>
#include <cstddef>
#include <cstdio>
#include <string>
#include <vector>

#include "eval_probe.h"
#include "random_rules.h"
#include "reference_filter.h"

namespace rules_test {

struct RefIp {
    bool known = false;
    bool v6 = false;
    std::array<std::uint8_t, 16> bytes{};
};

// 플랫폼 파서는 시험 대상 코드와 독립이다. IPv4 매핑 IPv6 주소는 IPv4로 센다.
inline RefIp reference_ip(const std::string& text) {
    RefIp ip;
    in_addr v4{};
    in6_addr v6{};
    if (inet_pton(AF_INET, text.c_str(), &v4) == 1) {
        ip.known = true;
        std::copy_n(reinterpret_cast<const std::uint8_t*>(&v4), 4, ip.bytes.begin());
    } else if (inet_pton(AF_INET6, text.c_str(), &v6) == 1) {
        ip.known = true;
        ip.v6 = true;
        std::copy_n(reinterpret_cast<const std::uint8_t*>(&v6), 16, ip.bytes.begin());
        const bool mapped =
                std::all_of(ip.bytes.begin(), ip.bytes.begin() + 10, [](std::uint8_t b) { return b == 0; }) &&
                ip.bytes[10] == 0xFF && ip.bytes[11] == 0xFF;
        if (mapped) {
            ip.v6 = false;
            std::copy_n(ip.bytes.begin() + 12, 4, ip.bytes.begin());
        }
    }
    return ip;
}

inline bool range_contains(const std::string& value, const RefIp& ip) {
    const std::size_t slash = value.find('/');
    const RefIp base = reference_ip(value.substr(0, slash));
    if (!base.known || base.v6 != ip.v6) {
        return false;
    }
    const int total = ip.v6 ? 128 : 32;
    const int bits = slash == std::string::npos ? total : std::stoi(value.substr(slash + 1));
    for (int bit = 0; bit < bits; ++bit) {
        const auto mask = static_cast<std::uint8_t>(0x80 >> (bit % 8));
        if ((base.bytes[static_cast<std::size_t>(bit / 8)] & mask) !=
            (ip.bytes[static_cast<std::size_t>(bit / 8)] & mask)) {
            return false;
        }
    }
    return true;
}

// 모르는 주소가 목록에 맞는지는 호출하는 쪽이 정한다. RPC는 block 규칙에만 맞고, LDAP은 어디에도 맞지 않는다.
inline bool
ips_match(const std::vector<std::string>& values, const std::string& address, bool unknown_matches) {
    const RefIp ip = reference_ip(address);
    if (!ip.known) {
        return unknown_matches;
    }
    return std::any_of(values.begin(), values.end(), [&](const std::string& value) {
        return range_contains(value, ip);
    });
}

inline bool contains_text(const std::vector<std::string>& values, const std::string& wanted) {
    return std::any_of(values.begin(), values.end(), [&](const std::string& value) {
        return folded(value) == folded(wanted);
    });
}

inline bool enabled_group(std::uint32_t attributes) {
    return (attributes & 0x4) != 0 && (attributes & kGroupDenyOnly) == 0;
}

inline bool group_listed(const std::vector<std::string>& sids, const IdentitySpec& identity, bool with_user) {
    if (identity.mode != SupplyMode::kProvide) {
        return false;
    }
    const auto listed = [&](const std::string& binary) {
        return std::any_of(sids.begin(), sids.end(), [&](const std::string& sid) {
            return sid_binary(sid) == binary;
        });
    };
    if (with_user && listed(identity.user_sid)) {
        return true;
    }
    return std::any_of(identity.groups.begin(), identity.groups.end(), [&](const GroupSpec& group) {
        return enabled_group(group.attributes) && listed(group.sid);
    });
}

inline bool ends_with_folded(const std::string& text, const std::string& tail) {
    const std::string a = folded(text);
    const std::string b = folded(tail);
    return a.size() >= b.size() && a.compare(a.size() - b.size(), b.size(), b) == 0;
}

inline bool attributes_match(const LdapConditions& c, const LdapSpec& r) {
    if (c.attributes.empty()) {
        return true;
    }
    const bool passes = r.operation == PURPLEX_RULES_LDAP_DELETE ||
                        r.operation == PURPLEX_RULES_LDAP_EXTENDED ||
                        r.operation == PURPLEX_RULES_LDAP_MODIFYDN;
    if (passes) {
        return true;
    }
    if (r.operation == PURPLEX_RULES_LDAP_SEARCH &&
        (r.attributes.empty() ||
         std::find(r.attributes.begin(), r.attributes.end(), "*") != r.attributes.end())) {
        return true;
    }
    return std::any_of(r.attributes.begin(), r.attributes.end(), [&](const std::string& name) {
        return contains_text(c.attributes, name);
    });
}

// 역할이 모르는 주소의 뜻을 정한다: block 규칙에만 맞고 allow 규칙이나 면제에는 맞지 않는다.
enum class Role { kAllowRule, kBlockRule, kExemption };

// 값싼 조건을 먼저: 규칙 8,192개 곱하기 요청 2,000개가 빨라야 한다.
inline bool ldap_conditions_match(const LdapConditions& c, const LdapSpec& r, Role) {
    if (!c.operations.empty() &&
        std::find(c.operations.begin(), c.operations.end(), r.operation) == c.operations.end()) {
        return false;
    }
    if (c.scope != 0 && r.scope != 0 && r.scope != c.scope) {
        return false;
    }
    if (!c.oid.empty() && (r.oid.empty() || r.oid != c.oid)) {
        return false;
    }
    if (!c.users.empty() && (r.identity.mode != SupplyMode::kProvide ||
        !std::any_of(c.users.begin(), c.users.end(), [&](const std::string& sid) {
            return sid_binary(sid) == r.identity.user_sid;
        }))) {
        return false;
    }
    if (!c.dn.empty() && (r.dn.empty() || !ends_with_folded(r.dn, c.dn))) {
        return false;
    }
    if (!c.ips.empty() && !ips_match(c.ips, r.ip, false)) {
        return false;
    }
    if (!attributes_match(c, r)) {
        return false;
    }
    if (!c.filter.empty() && !filter_matches(c.filter, r.filter)) {
        return false;
    }
    return c.groups.empty() || group_listed(c.groups, r.identity, false);
}

// GUID 메모리 배치를 규칙 문서가 쓰는 8-4-4-4-12 글로 되돌린다.
inline std::string guid_text(const std::array<std::uint8_t, 16>& layout) {
    const int order[16] = {3, 2, 1, 0, 5, 4, 7, 6, 8, 9, 10, 11, 12, 13, 14, 15};
    std::string text;
    for (int index = 0; index < 16; ++index) {
        char pair[4];
        std::snprintf(pair, sizeof pair, "%02x", layout[static_cast<std::size_t>(order[index])]);
        text += pair;
        text += (index == 3 || index == 5 || index == 7 || index == 9) ? "-" : "";
    }
    return text;
}

inline bool opnum_listed(const std::vector<int>& listed, std::uint32_t opnum) {
    return std::any_of(listed.begin(), listed.end(), [opnum](int value) {
        return static_cast<std::uint32_t>(value) == opnum;
    });
}

inline bool rpc_rule_matches(const RpcRuleSpec& rule, const RpcSpec& call, const std::string& call_uuid_text) {
    if (!rule.uuid.empty() && rule.uuid != call_uuid_text) {
        return false;
    }
    if (!rule.opnums.empty() && !opnum_listed(rule.opnums, call.opnum)) {
        return false;
    }
    if (!rule.protocol.empty() &&
        (call.protocol.empty() || folded(call.protocol).find(folded(rule.protocol)) == std::string::npos)) {
        return false;
    }
    if (!rule.ip.empty() && !ips_match({rule.ip}, call.ip, !rule.allow)) {
        return false;
    }
    return rule.sids.empty() || group_listed(rule.sids, call.identity, true);
}

} // namespace rules_test
