#include <string>
#include <vector>

#include "native_test.h"
#include "reference_decide.h"

using namespace rules_test;

namespace {

LdapRuleSpec rule(bool allow, const LdapConditions& match, const LdapConditions& exempt = LdapConditions{}) {
    LdapRuleSpec spec;
    spec.allow = allow;
    spec.match = match;
    spec.exempt = exempt;
    return spec;
}

LdapConditions ops_ips(std::vector<std::int32_t> operations, std::vector<std::string> ips) {
    LdapConditions conditions;
    conditions.operations = std::move(operations);
    conditions.ips = std::move(ips);
    return conditions;
}

LdapConditions only_users(std::vector<std::string> users) {
    LdapConditions conditions;
    conditions.users = std::move(users);
    return conditions;
}

LdapConditions only_ips(std::vector<std::string> ips) {
    LdapConditions conditions;
    conditions.ips = std::move(ips);
    return conditions;
}

void check_reference(
        const std::vector<LdapRuleSpec>& rules, const std::string& request, const std::string& expected
) {
    expect_equal(request, decision_text(reference_ldap(rules, ldap_request(request))), expected);
}

} // namespace

// Scenario: RULE-002/S-33 무작위 정책·요청에서 판정은 전수 비교와 같다.
PURPLEX_TEST(the_reference_engine_gives_the_decisions_of_the_scenario_tables_it_stands_in_for) {
    // Given 구조체로 쓴 S-09와 S-24의 규칙, When 기준 구현이 그 표의 행을 판정하면,
    const std::int32_t search = PURPLEX_RULES_LDAP_SEARCH;
    const std::vector<LdapRuleSpec> order = {
            rule(false, ops_ips({search}, {"10.0.0.0/8"})),
            rule(true, ops_ips({search}, {"10.1.0.0/16"})),
            rule(false, ops_ips({search}, {})),
            rule(true, only_ips({"10.1.2.3"})),
    };
    check_reference(order, "op=search ip=10.1.2.3", "allow a1 o1 m1 e-1");
    check_reference(order, "op=search ip=10.2.0.1", "block a1 o0 m0 e-1");
    check_reference(order, "op=search ip=192.168.0.1", "block a1 o0 m2 e-1");
    check_reference(order, "op=delete ip=10.1.2.3", "allow a1 o0 m3 e-1");
    const std::int32_t del = PURPLEX_RULES_LDAP_DELETE;
    const std::vector<LdapRuleSpec> exempted = {
            rule(true, only_users({"S-1-5-21-1-2-3-1105"})),
            rule(false, ops_ips({del}, {}), only_users({"S-1-5-21-1-2-3-1105"})),
            rule(false, ops_ips({del}, {}), only_ips({"10.0.0.0/8"})),
    };
    check_reference(exempted, R"(op=delete user=CORP\alice sidUser=S-1-5-21-1-2-3-1105 ip=10.0.0.5)", "allow a1 o0 m0 e1");
    check_reference(exempted, R"(op=delete user=CORP\bob sidUser=S-1-5-21-1-2-3-1106 ip=10.0.0.5)", "block a1 o0 m1 e2");
    check_reference(exempted, R"(op=delete user=CORP\alice sidUser=S-1-5-21-1-2-3-1105 ip=192.168.0.1)", "allow a1 o1 m0 e1");
    // And 주소에 대해: 범위, 매핑된 IPv4, 모르는 주소는 block·allow 규칙 모두에 맞지 않음.
    const std::vector<LdapRuleSpec> by_address = {rule(false, only_ips({"10.0.0.5", "2001:db8:100::/40"}))};
    check_reference(by_address, "op=search ip=::ffff:10.0.0.5", "block a1 o0 m0 e-1");
    check_reference(by_address, "op=search ip=::ffff:a00:6", "allow a1 o0 m-1 e-1");
    check_reference(by_address, "op=search ip=2001:db8:1ff:ffff::1", "block a1 o0 m0 e-1");
    check_reference(by_address, "op=search ip=2001:db8:200::1", "allow a1 o0 m-1 e-1");
    check_reference(by_address, "op=search", "allow a1 o0 m-1 e-1");
    check_reference(by_address, "op=search ip=dc01.corp.local", "allow a1 o0 m-1 e-1");
    const std::vector<LdapRuleSpec> allow_unknown = {
            rule(true, only_ips({"10.0.0.5"})), rule(false, ops_ips({search}, {}))
    };
    check_reference(allow_unknown, "op=search", "block a1 o0 m1 e-1");
    check_reference(allow_unknown, "op=search ip=::ffff:10.0.0.5", "allow a1 o1 m0 e-1");
}

// Scenario: RULE-002/S-33 무작위 정책·요청에서 판정은 전수 비교와 같다.
PURPLEX_TEST(the_reference_filter_containment_follows_the_rows_of_the_filter_scenario) {
    // Given S-21의 규칙 필터와 요청 필터(3.6절의 기준 구현 해석), When 포함 여부를 물으면,
    struct Row {
        std::string rule;
        std::string request;
        bool contained;
    };
    const std::vector<Row> rows = {
            {"(&(a=1)(b=2))", "(&(b=2)(a=1))", true},
            {"(&(a=1)(b=2))", "(&(a=1)(&(b=2)(c=3)))", true},
            {"(&(a=1)(b=2))", "(&(a=1)(c=3))", false},
            {"(&(a=1)(a=1))", "(a=1)", true},
            {"(&(a=1))", "(|(a=1)(b=2))", true},
            {"(|(a=1)(b=2))", "(|(b=2)(a=1))", true},
            {"(|(a=1)(b=2))", "(|(a=1)(b=2)(c=3))", false},
            {"(cn=krbtgt)", "(!(cn=krbtgt))", true},
            {"(cn=krbtgt)", "(!(!(cn=krbtgt)))", true},
            {"(objectClass=*)", "(objectclass=*)", true},
            {"(servicePrincipalName=*", "(&(objectClass=user)(SERVICEPRINCIPALNAME=*))", true},
            {"(servicePrincipalName=*)", "(&(servicePrincipalName=*)", true},
            {"(a=1)", "", false},
    };
    // Then 기준 구현이 표와 일치한다.
    for (const Row& row : rows) {
        expect_equal(
                row.rule + " in " + row.request,
                filter_matches(row.rule, row.request) ? "yes" : "no",
                row.contained ? "yes" : "no"
        );
    }
}
