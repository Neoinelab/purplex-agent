// RULE-002용 테스트 지원: 규칙과 같은 작은 값 풀에서 뽑는 시드 요청 생성기.
// 그래서 요청이 규칙에 자주 맞고 까다로운 표기(대소문자 변경, 매핑된 주소, 모르는 주소)도 나온다.
#pragma once

#include <cstddef>
#include <string>
#include <vector>

#include "eval_notation.h"
#include "random_rules.h"

namespace rules_test {

inline std::string request_ip(Rng& rng, const Pools& pools) {
    const std::string net = std::to_string(rng.below(pools.subnets));
    const std::size_t hex_net = rng.below(pools.subnets);
    const std::size_t host = rng.below(10);
    const std::size_t pick = rng.below(100);
    if (pick < 55) {
        return "10.0." + net + "." + std::to_string(host);
    }
    if (pick < 70) {
        return "2001:db8:" + lower_hex(hex_net) + "::" + lower_hex(host);
    }
    if (pick < 75) {
        return "2001:DB8:" + upper_hex(hex_net) + ":0:0:0:0:" + upper_hex(host);
    }
    if (pick < 82) {
        return "::ffff:10.0." + net + "." + std::to_string(host);
    }
    if (pick < 88) {
        return "";
    }
    return pick < 94 ? "dc01.corp.local" : "10.0." + net + "." + std::to_string(host) + ":389";
}

inline std::string case_variant(Rng& rng, std::string text) {
    const std::size_t pick = rng.below(3);
    for (char& letter : text) {
        if (pick == 1 && letter >= 'a' && letter <= 'z') {
            letter = static_cast<char>(letter - 'a' + 'A');
        } else if (pick == 2 && letter >= 'A' && letter <= 'Z') {
            letter = static_cast<char>(letter - 'A' + 'a');
        }
    }
    return text;
}

inline IdentitySpec random_identity(Rng& rng) {
    static const std::uint32_t attributes[5] = {kGroupEnabled, kGroupDenyOnly, 0, 0x14, 0x4};
    IdentitySpec identity;
    const std::size_t mode = rng.below(100);
    identity.mode = mode < 85 ? SupplyMode::kProvide : (mode < 93 ? SupplyMode::kFail : SupplyMode::kNone);
    if (rng.chance(40)) {
        identity.user_sid = sid_binary(kSidPool[rng.below(4)]);
    }
    const std::size_t count = rng.below(4);
    for (std::size_t index = 0; index < count; ++index) {
        identity.groups.push_back(GroupSpec{sid_binary(kSidPool[rng.below(4)]), attributes[rng.below(5)]});
    }
    return identity;
}

inline const std::vector<std::string>& request_filters() {
    static const std::vector<std::string> filters = {
            "",
            "(a=1)",
            "(A=1)",
            "(b=2)",
            "(&(a=1)(b=2)(c=3))",
            "(&(b=2)(a=1))",
            "(&(c=3)(&(a=1)(b=2)))",
            "(|(a=1)(b=2))",
            "(|(b=2)(a=1)(c=3))",
            "(!(a=1))",
            "(&(!(c=3))(d=4))",
            "(&(a=1)",
            "(!(!(b=2)))"
    };
    return filters;
}

inline LdapSpec random_ldap_request(Rng& rng, const Pools& pools) {
    LdapSpec spec;
    spec.operation = static_cast<std::int32_t>(1 + rng.below(7));
    spec.scope = static_cast<std::int32_t>(rng.below(4));
    spec.ip = request_ip(rng, pools);
    if (rng.chance(85)) {
        spec.user = case_variant(rng, "CORP\\u" + std::to_string(rng.below(pools.users)));
    }
    if (rng.chance(80)) {
        const std::string tail = "OU=s" + std::to_string(rng.below(pools.dns)) + ",DC=corp,DC=local";
        spec.dn =
                rng.chance(25) ? tail : case_variant(rng, "CN=h" + std::to_string(rng.below(5)) + "," + tail);
    }
    spec.filter = request_filters()[rng.below(request_filters().size())];
    if (rng.chance(40)) {
        spec.oid = "1.2." + std::to_string(rng.below(4));
    }
    const std::size_t count = rng.below(4);
    for (std::size_t index = 0; index < count; ++index) {
        spec.attributes.push_back(
                rng.chance(8) ? "*" : case_variant(rng, "attr" + std::to_string(rng.below(pools.attributes)))
        );
    }
    spec.identity = random_identity(rng);
    if (rng.chance(60)) {
        spec.identity.user_sid = sid_binary("S-1-5-21-1-2-3-" + std::to_string(2000 + rng.below(pools.users)));
    }
    return spec;
}

inline RpcSpec random_rpc_call(Rng& rng, const Pools& pools) {
    static const std::uint32_t opnums[7] = {0, 1, 3, 4, 65535, 65536, 4294967295U};
    static const char* const protocols[6] = {
            "ncacn_ip_tcp", "ncacn_np", "ncalrpc", "NCACN_NP", "", "ncacn_http"
    };
    RpcSpec spec;
    spec.uuid = guid_layout(rpc_uuid(rng.below(pools.interfaces + 1)));
    spec.opnum = opnums[rng.below(7)];
    spec.ip = request_ip(rng, pools);
    spec.protocol = protocols[rng.below(6)];
    spec.identity = random_identity(rng);
    return spec;
}

} // namespace rules_test
