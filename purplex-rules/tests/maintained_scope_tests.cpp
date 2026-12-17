#include <string>

#include "eval_policy.h"
#include "native_test.h"

using namespace rules_test;

// Scenario: RULE-002/S-30 판정 범위 유지 표.
PURPLEX_TEST(decisions_that_the_previous_product_made_the_same_way_stay_unchanged) {
    // Given PRD 9.1의 "유지" 표 문서들, When 그 요청을 판정하면,
    // Then 각 판정은 이전 제품이 내린 그대로다.
    const std::string allow_after_block = ldap(
            R"j({"action":"block","match":{"operations":["search"]}},{"action":"allow","match":{"users":["CORP\\a"]}})j"
    );
    const std::string cidr = ldap(R"j({"action":"block","match":{"ips":["10.0.0.0/24"]}})j");
    const std::string ip_allow =
            rpc(R"j({"action":"allow","match":{"ip":"10.0.0.0/8"}},{"action":"block","match":{"opnum":3}})j");
    const std::string dd_alias = rpc(R"j({"action":"block","match":{"sid":"DD"}})j");
    const std::string tcp = rpc(R"j({"action":"block","match":{"protocol":"ip_tcp"}})j");
    check_doc_rows({
            {"allow after block", allow_after_block, {R"(op=search user=CORP\a sidUser=S-1-5-21-1-2-3-1403)", "allow a1 o1 m1 e-1"}},
            {"no rule matches", allow_after_block, {R"(op=modify user=CORP\b sidUser=S-1-5-21-1-2-3-1404)", "allow a1 o0 m-1 e-1"}},
            {"silent block",
             ldap(R"j({"action":"block","audit":false,"match":{"operations":["delete"]}})j"),
             {"op=delete", "block a0 o0 m0 e-1"}},
            {"cidr inside", cidr, {"op=search ip=10.0.0.200", "block a1 o0 m0 e-1"}},
            {"cidr outside", cidr, {"op=search ip=10.0.1.1", "allow a1 o0 m-1 e-1"}},
            {"dn suffix ignores case",
             ldap(R"j({"action":"block","match":{"dn":"DC=corp,DC=local"}})j"),
             {"op=add dn=cn=x,dc=CORP,dc=local", "block a1 o0 m0 e-1"}},
            {"users must be equal",
             ldap(R"j({"action":"block","match":{"users":["CORP\\alice"]}})j"),
             {R"(op=search user=CORP\alice2)", "allow a1 o0 m-1 e-1"}},
            {"no scope in request passes",
             ldap(R"j({"action":"block","match":{"scope":"one"}})j"),
             {"op=modify", "block a1 o0 m0 e-1"}},
            {"delete passes attributes",
             ldap(R"j({"action":"block","match":{"attributes":["unicodePwd"]}})j"),
             {"op=delete", "block a1 o0 m0 e-1"}},
            {"except items are anded",
             ldap(
                     R"j({"action":"block","match":{"operations":["delete"]},"except":{"users":["CORP\\svc"],"ips":["10.0.20.5"]}})j"
             ),
             {R"(op=delete user=CORP\svc sidUser=S-1-5-21-1-2-3-1405 ip=10.0.20.6)", "block a1 o0 m0 e-1"}},
            {"exemption is recorded without audit",
             ldap(
                     R"j({"action":"block","audit":false,"match":{"operations":["delete"]},"except":{"users":["CORP\\svc"]}})j"
             ),
             {R"(op=delete user=CORP\svc sidUser=S-1-5-21-1-2-3-1405)", "allow a1 o0 m-1 e0"}},
            {"filter order and extra conditions",
             ldap(R"j({"action":"block","match":{"filter":"(&(a=1)(b=2))"}})j"),
             {"op=search filter=(&(b=2)(a=1)(c=3))", "block a1 o0 m0 e-1"}},
            {"filter syntax error compares text",
             ldap(R"j({"action":"block","match":{"filter":"(cn=a"}})j"),
             {"op=search filter=(&(cn=a)(x=1))", "block a1 o0 m0 e-1"}},
            {"rpc protocol substring", tcp, {"proto=ncacn_ip_tcp", "block a1 o0 m0 e-1"}},
            {"rpc unknown ip meets ip block",
             rpc(R"j({"action":"block","match":{"ip":"10.0.0.0/8"}})j"),
             {"opnum=1", "block a1 o0 m0 e-1"}},
            {"rpc unknown ip skips ip allow", ip_allow, {"opnum=3", "block a1 o0 m1 e-1"}},
            {"rpc ip compared as number",
             rpc(R"j({"action":"block","match":{"ip":"2001:db8::1"}})j"),
             {"ip=2001:DB8:0:0:0:0:0:1", "block a1 o0 m0 e-1"}},
            {"sddl alias DD", dd_alias, {"groups=[-516]", "block a1 o0 m0 e-1"}},
            {"deny-only group is not a sid match", dd_alias, {"groups=[-516 deny]", "allow a1 o0 m-1 e-1"}},
    });
}
