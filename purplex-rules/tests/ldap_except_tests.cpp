#include <string>

#include "eval_policy.h"
#include "native_test.h"

using namespace rules_test;

namespace {

const std::string kBlocked = "block a1 o0 m0 e-1";

} // namespace

// Scenario: RULE-002/S-23 except는 규칙이 맞았을 때만 보고, 항목끼리 AND다.
PURPLEX_TEST(except_is_looked_at_only_after_the_rule_matched_and_its_items_are_anded) {
    // Given 그룹(b1-1)과 사용자·ip 함께(b1-6)로 면제하는 부록 B 예시,
    const CompiledPolicy laps = policy_of_fixture("b1-1");
    const CompiledPolicy deletion = policy_of_fixture("b1-6");
    const std::string dn = "dn=CN=s1,OU=Servers,DC=corp,DC=local";
    const std::string laps_read = "op=search attrs=[ms-Mcs-AdmPwd]";
    const std::string key_write = "op=modify attrs=[msDS-KeyCredentialLink]";
    // When 요청을 판정하면, Then 면제된 규칙은 건너뛰고(기록 켜짐) 실패한 면제는 건너뛰지 않는다.
    check_rows(
            "b1-1",
            laps,
            {
                    {laps_read + " groups=[-1105]", "allow a1 o0 m-1 e0"},
                    {laps_read + " groups=[-1105 deny]", kBlocked},
                    {laps_read + " groups=fail", kBlocked},
                    {laps_read + " groups=[-513]", kBlocked},
                    {key_write + R"( user=CORP\svc-entraconnect sidUser=S-1-5-21-1-2-3-1203)", "allow a1 o0 m-1 e1"},
                    {key_write + R"( user=corp\SVC-EntraConnect sidUser=S-1-5-21-1-2-3-1203)", "allow a1 o0 m-1 e1"},
                    {key_write + R"( user=CORP\alice sidUser=S-1-5-21-1-2-3-1105)", "block a1 o0 m1 e-1"},
                    {"op=search attrs=[cn] groups=[-1105]", "allow a1 o0 m-1 e-1"},
            }
    );
    check_rows(
            "b1-6",
            deletion,
            {
                    {"op=delete " + dn + R"( user=CORP\svc-deploy sidUser=S-1-5-21-1-2-3-1202 ip=10.0.20.5)", "allow a1 o0 m-1 e0"},
                    {"op=delete " + dn + R"( user=CORP\svc-deploy sidUser=S-1-5-21-1-2-3-1202 ip=10.0.20.6)", kBlocked},
                    {"op=delete " + dn + R"( user=CORP\alice sidUser=S-1-5-21-1-2-3-1105 ip=10.0.20.5)", kBlocked},
                    {"op=delete " + dn + R"( user=CORP\svc-deploy sidUser=S-1-5-21-1-2-3-1202)", kBlocked},
                    {"op=modifydn " + dn + R"( user=CORP\alice sidUser=S-1-5-21-1-2-3-1105)", kBlocked},
            }
    );
    // And "*"만으로 된 except는 면제가 없다는 뜻이다.
    const CompiledPolicy star = policy_of(
            ldap(R"j({"action":"block","match":{"operations":["delete"]},"except":{"users":["*"]}})j")
    );
    check_rows("except users *", star, {{R"(op=delete user=CORP\alice sidUser=S-1-5-21-1-2-3-1105)", kBlocked}});
}

// Scenario: RULE-002/S-24 면제 대표는 면제된 규칙 중 앞 번호.
PURPLEX_TEST(the_exempted_representative_is_the_earliest_exempted_rule) {
    // Given allow 규칙 하나와 면제될 수 있는 block 규칙 셋(면제는 block 규칙에만 있다),
    const CompiledPolicy policy = policy_of(ldap(
            R"j({"name":"allow-a","action":"allow","match":{"users":["CORP\\alice"]}},)j"
            R"j({"name":"block-ex1","action":"block","match":{"operations":["delete"]},"except":{"users":["CORP\\alice"]}},)j"
            R"j({"name":"block-ex2","action":"block","match":{"operations":["delete"]},"except":{"ips":["10.0.0.0/8"]}},)j"
            R"j({"name":"block3","action":"block","match":{"operations":["modify"]},"except":{"users":["CORP\\bob"]}})j"
    ));
    // When 요청을 판정하면, Then e는 면제된 규칙 중 앞 번호를 가리키고 면제된 규칙은 Overrode를 만들지 않는다.
    check_rows(
            "exempted representative",
            policy,
            {
                    {R"(op=delete user=CORP\alice sidUser=S-1-5-21-1-2-3-1105 ip=10.0.0.5)", "allow a1 o0 m0 e1"},
                    {R"(op=delete user=CORP\bob sidUser=S-1-5-21-1-2-3-1106 ip=10.0.0.5)", "block a1 o0 m1 e2"},
                    {R"(op=delete user=CORP\alice sidUser=S-1-5-21-1-2-3-1105 ip=192.168.0.1)", "allow a1 o1 m0 e1"},
                    {R"(op=modify user=CORP\bob sidUser=S-1-5-21-1-2-3-1106 ip=10.0.0.5)", "allow a1 o0 m-1 e3"},
                    {R"(op=delete user=CORP\bob sidUser=S-1-5-21-1-2-3-1106 ip=192.168.0.1)", "block a1 o0 m1 e-1"},
            }
    );
}
