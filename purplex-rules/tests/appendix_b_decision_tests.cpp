#include <string>
#include <vector>

#include "eval_policy.h"
#include "native_test.h"

using namespace rules_test;

namespace {

struct AppendixRow {
    std::string id;
    std::string request;
    std::string decision;
};

const std::string kDcsync = "uuid=367abb81-9844-35f1-ad32-98f038001003 opnum=12";
const std::string kOid = "oid=1.3.6.1.4.1.4203.1.11.3";
const std::string kAdminSdHolder = "dn=CN=AdminSDHolder,CN=System,DC=corp,DC=local";

} // namespace

// Scenario: RULE-002/S-32 그 밖의 부록 B 예시는 설명대로 판정된다.
PURPLEX_TEST(the_remaining_appendix_b_examples_are_decided_as_their_descriptions_say) {
    // Given 앞선 시나리오가 다루지 않는 부록 B 정본 fixture들,
    const std::vector<AppendixRow> rows = {
            {"b1-2", "op=search attrs=[adminCount] ip=10.0.50.10", "allow a1 o1 m1 e-1"},
            {"b1-2", "op=search attrs=[adminCount] ip=10.0.0.9", "block a1 o0 m0 e-1"},
            {"b1-2", "op=search attrs=[userPassword] ip=10.0.50.10", "block a1 o0 m0 e-1"},
            {"b1-4", "op=modify attrs=[servicePrincipalName] groups=[-513]", "block a1 o0 m0 e-1"},
            {"b1-4", "op=modify attrs=[servicePrincipalName] groups=[-512]", "allow a1 o0 m-1 e0"},
            {"b1-4",
             "op=modify attrs=[msDS-AllowedToActOnBehalfOfOtherIdentity] groups=[-512]",
             "allow a1 o0 m-1 e1"},
            {"b1-5", "op=modify " + kAdminSdHolder + " attrs=[nTSecurityDescriptor]", "block a1 o0 m0 e-1"},
            {"b1-5", "op=modify " + kAdminSdHolder + " attrs=[description]", "allow a1 o0 m-1 e-1"},
            {"b1-7", "op=add ip=10.20.3.4", "block a1 o0 m0 e-1"},
            {"b1-7", "op=search ip=10.20.3.4", "allow a1 o0 m-1 e-1"},
            {"b1-7", "op=modify ip=10.22.0.1", "allow a1 o0 m-1 e-1"},
            {"b1-8", "op=search groups=[-512]", "allow a1 o0 m0 e-1"},
            {"b1-8", "op=search groups=[-513]", "allow a1 o0 m-1 e-1"},
            {"b1-9", "op=search ip=10.0.60.21", "allow a0 o0 m0 e-1"},
            {"b1-9", "op=extended " + kOid + " ip=10.0.60.21", "allow a0 o0 m1 e-1"},
            {"b1-9", "op=extended oid=1.3.6.1.4.1.1466.20037 ip=10.0.60.21", "allow a1 o0 m-1 e-1"},
            {"b2-3", "uuid=c681d488-d850-11d0-8c52-00c04fd90f7e", "block a1 o0 m0 e-1"},
            {"b2-3", "uuid=df1941c5-fe89-4e79-bf10-463657acf44d", "block a1 o0 m1 e-1"},
            {"b2-5", kDcsync + " ip=10.0.70.3", "allow a1 o1 m0 e-1"},
            {"b2-5", kDcsync + " ip=10.0.70.16", "block a1 o0 m1 e-1"},
            {"b2-5", kDcsync, "block a1 o0 m1 e-1"},
            {"b2-7", "uuid=12345678-1234-abcd-ef00-01234567cffb opnum=26", "allow a1 o0 m0 e-1"},
            {"b2-7", "uuid=12345678-1234-abcd-ef00-01234567cffb opnum=30", "allow a1 o0 m1 e-1"},
            {"b2-7", "uuid=12345678-1234-abcd-ef00-01234567cffb opnum=4", "allow a1 o0 m-1 e-1"},
            {"b2-8", "proto=ncalrpc", "allow a0 o0 m0 e-1"},
            {"b2-8", "proto=ncacn_ip_tcp", "allow a1 o0 m-1 e-1"},
            {"b2-9", "proto=ncalrpc", "allow a1 o1 m0 e-1"},
            {"b2-9", "proto=ncacn_ip_tcp groups=[-516]", "allow a1 o1 m1 e-1"},
            {"b2-9", "proto=ncacn_ip_tcp groups=[-513]", "block a1 o0 m2 e-1"},
    };
    // When 각 요청을 fixture로 컴파일한 정책으로 판정하면, Then 판정은 설명된 그대로다.
    for (const AppendixRow& row : rows) {
        const CompiledPolicy policy = policy_of_fixture(row.id);
        if (policy_is_usable(row.id, policy)) {
            check_row(row.id, policy, Row{row.request, row.decision});
        }
    }
}
