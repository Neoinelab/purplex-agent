#include <string>
#include <vector>

#include "eval_policy.h"
#include "native_test.h"

using namespace rules_test;

namespace {

const std::string kRpcUuid = "uuid=e3514235-4b06-11d1-ab04-00c04fc2dcd2 opnum=3 ";

} // namespace

// Scenario: RULE-002/S-41 존이 빈 IPv6 요청 주소는 IP를 모르는 요청이다 (LDAP·RPC).
PURPLEX_TEST(ipv6_address_with_empty_zone_is_an_unknown_ip_for_ldap_and_rpc_policies) {
    // Given 정책 ZB, ZA, ZE, RB, RA,
    const CompiledPolicy zb = policy_of(ldap(R"({"action":"block","match":{"ips":["fe80::1"]}})"));
    const CompiledPolicy za = policy_of(ldap(
            R"({"action":"allow","match":{"ips":["fe80::1"]}},{"action":"block","match":{"operations":["search"]}})"
    ));
    const CompiledPolicy ze = policy_of(
            ldap(R"({"action":"block","match":{"operations":["search"]},"except":{"ips":["fe80::1"]}})")
    );
    const CompiledPolicy rb = policy_of(rpc(R"({"action":"block","match":{"ip":"fe80::1"}})"));
    const CompiledPolicy ra = policy_of(rpc(
            R"({"action":"allow","match":{"ip":"fe80::1"}},{"action":"block","match":{"opnum":3}})"
    ));
    // When 요청을 판정하면 Then 존이 빈 주소는 존을 떼지 않고 IP를 모르는 요청이다(%12 행은 대조).
    check_rows("ZB", zb, std::vector<Row>{
            {"op=search ip=fe80::1%", "allow a1 o0 m-1 e-1"},
            {"op=search ip=fe80::2%", "allow a1 o0 m-1 e-1"},
            {"op=search ip=fe80::2%12", "allow a1 o0 m-1 e-1"},
    });
    check_rows("ZA", za, std::vector<Row>{
            {"op=search ip=fe80::1%", "block a1 o0 m1 e-1"},
            {"op=search ip=fe80::1%12", "allow a1 o1 m0 e-1"},
    });
    check_rows("ZE", ze, std::vector<Row>{
            {"op=search ip=fe80::1%", "block a1 o0 m0 e-1"},
            {"op=search ip=fe80::1%12", "allow a1 o0 m-1 e0"},
    });
    check_rows("RB", rb, std::vector<Row>{
            {kRpcUuid + "ip=fe80::1%", "block a1 o0 m0 e-1"},
    });
    check_rows("RA", ra, std::vector<Row>{
            {kRpcUuid + "ip=fe80::1%", "block a1 o0 m1 e-1"},
            {kRpcUuid + "ip=fe80::1%12", "allow a1 o1 m0 e-1"},
    });
}
