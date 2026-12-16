#include <string>
#include <vector>

#include "eval_policy.h"
#include "native_test.h"

using namespace rules_test;

// Scenario: RULE-002/S-12 operations.
PURPLEX_TEST(operations_condition_matches_only_listed_operation_kinds) {
    // Given modifydn과 extended를 막는 block 규칙,
    const CompiledPolicy policy =
            policy_of(ldap(R"j({"action":"block","match":{"operations":["modifydn","extended"]}})j"));
    // When 일곱 operation을 각각 판정하면, Then 목록에 있는 둘만 막힌다.
    std::vector<Row> rows;
    for (const char* operation : {"add", "delete", "modify", "modifydn", "search", "compare", "extended"}) {
        const std::string name = operation;
        const bool listed = name == "modifydn" || name == "extended";
        rows.push_back({"op=" + name, listed ? "block a1 o0 m0 e-1" : "allow a1 o0 m-1 e-1"});
    }
    check_rows("operations", policy, rows);
}

namespace {

const char* const kIpBlock =
        R"j({"action":"block","match":{"ips":["10.0.0.5","10.20.0.0/16","2001:db8::1","2001:db8:100::/40","fe80::1"]}})j";
const char* const kIpAllowThenBlock =
        R"j({"action":"allow","match":{"ips":["10.0.0.5"]}},{"action":"block","match":{"operations":["search"]}})j";

Row ip_row(const std::string& address, const std::string& decision) {
    return Row{"op=search" + (address.empty() ? std::string() : " ip=" + address), decision};
}

} // namespace

// Scenario: RULE-002/S-13 ips는 숫자로 비교하고, IP를 모르는 요청은 어떤 ips 조건에도 맞지 않는다.
PURPLEX_TEST(ips_are_compared_as_numbers_and_an_unknown_address_matches_no_ips_condition) {
    // Given IPv4, IPv6, CIDR 값에 대한 block 규칙,
    const CompiledPolicy policy = policy_of(ldap(kIpBlock));
    const std::string blocked = "block a1 o0 m0 e-1";
    const std::string allowed = "allow a1 o0 m-1 e-1";
    // When 주소 표기가 다른 요청을 판정하면, Then 숫자가 판정하고 모르는 주소는 막히지 않는다.
    check_rows(
            "ips block",
            policy,
            {
                    ip_row("10.0.0.5", blocked),
                    ip_row("10.0.0.6", allowed),
                    ip_row("10.20.255.255", blocked),
                    ip_row("10.21.0.0", allowed),
                    ip_row("2001:DB8:0:0:0:0:0:1", blocked),
                    ip_row("2001:db8::2", allowed),
                    ip_row("2001:db8:1ff:ffff::1", blocked),
                    ip_row("2001:db8:200::1", allowed),
                    ip_row("::ffff:10.0.0.5", blocked),
                    ip_row("::ffff:a00:6", allowed),
                    ip_row("::a00:5", allowed),
                    ip_row("fe80::1%12", blocked),
                    ip_row("fe80::2%12", allowed),
                    ip_row("", allowed),
                    ip_row("010.0.0.5", allowed),
                    ip_row("dc01.corp.local", allowed),
                    ip_row("10.0.0.5:389", allowed),
            }
    );
    // And ips에 대한 allow 규칙도 모르는 주소에 맞지 않으므로 search를 막는 block 규칙이 판정한다.
    const CompiledPolicy allow_policy = policy_of(ldap(kIpAllowThenBlock));
    check_rows(
            "ips allow",
            allow_policy,
            {
                    ip_row("10.0.0.5", "allow a1 o1 m0 e-1"),
                    ip_row("::ffff:10.0.0.5", "allow a1 o1 m0 e-1"),
                    ip_row("", "block a1 o0 m1 e-1"),
                    ip_row("010.0.0.5", "block a1 o0 m1 e-1"),
            }
    );
}

// Scenario: RULE-002/S-14 users는 대소문자 무시, 완전히 같아야 맞는다.
PURPLEX_TEST(users_condition_needs_the_whole_name_equal_ignoring_case) {
    // Given 계정 이름 둘, SID 글, 비ASCII 글자가 든 이름을 가진 block 규칙,
    const CompiledPolicy policy = policy_of(ldap(
            R"j({"action":"block","match":{"users":["CORP\\alice","S-1-5-21-1111111111-2222222222-3333333333-1500","CORP\\Åsa"]}})j"
    ));
    const std::string blocked = "block a1 o0 m0 e-1";
    const std::string allowed = "allow a1 o0 m-1 e-1";
    // When 사용자 이름을 판정하면, Then 같음은 대소문자(ASCII 밖 포함)를 무시하되 그 밖에는 아무것도 무시하지 않는다.
    check_rows(
            "users",
            policy,
            {
                    {R"(op=search user=CORP\alice)", blocked},
                    {R"(op=search user=corp\ALICE)", blocked},
                    {R"(op=search user=CORP\alice2)", allowed},
                    {R"(op=search user=CORP\ali)", allowed},
                    {"op=search", allowed},
                    {"op=search user=s-1-5-21-1111111111-2222222222-3333333333-1500", blocked},
                    {R"(op=search user=corp\åSA)", blocked},
            }
    );
    // And 앞에 공백이 있는 이름은 다른 이름이다.
    if (policy_is_usable("users", policy)) {
        LdapSpec spec = ldap_request("op=search");
        spec.user = R"( CORP\alice)";
        expect_equal("leading space", evaluated_text(evaluate(policy.get(), spec), false), allowed);
    }
}

// Scenario: RULE-002/S-17 dn은 대소문자 무시 접미사다.
PURPLEX_TEST(dn_condition_is_a_case_insensitive_suffix_of_the_request_dn) {
    // Given OU=Servers,DC=corp,DC=local에 대한 block 규칙,
    const CompiledPolicy policy =
            policy_of(ldap(R"j({"action":"block","match":{"dn":"OU=Servers,DC=corp,DC=local"}})j"));
    const std::string blocked = "block a1 o0 m0 e-1";
    const std::string allowed = "allow a1 o0 m-1 e-1";
    // When DN을 판정하면, Then 글자 그대로의 접미사가 맞고 RDN 안에 이스케이프된 쉼표도 포함된다.
    check_rows(
            "dn",
            policy,
            {
                    {"op=delete dn=CN=web01,OU=Servers,DC=corp,DC=local", blocked},
                    {"op=delete dn=OU=Servers,DC=corp,DC=local", blocked},
                    {"op=delete dn=cn=web01,ou=servers,dc=CORP,dc=LOCAL", blocked},
                    {"op=delete dn=CN=a,OU=TestServers,DC=corp,DC=local", allowed},
                    {"op=delete dn=OU=Servers,DC=corp,DC=local,DC=x", allowed},
                    {"op=delete dn=OU=Workstations,DC=corp,DC=local", allowed},
                    {"op=delete", allowed},
                    {R"(op=delete dn=CN=a\,OU=Servers,DC=corp,DC=local)", blocked},
            }
    );
}

// Scenario: RULE-002/S-18 attributes.
PURPLEX_TEST(attributes_condition_follows_the_all_attributes_rule_and_skips_delete_extended_and_modifydn) {
    // Given unicodePwd와 ms-Mcs-AdmPwd에 대한 block 규칙,
    const CompiledPolicy policy =
            policy_of(ldap(R"j({"action":"block","match":{"attributes":["unicodePwd","ms-Mcs-AdmPwd"]}})j"));
    struct AttributeRow {
        std::string operation;
        std::string attributes;
        std::string decision;
    };
    const std::string blocked = "block a1 o0 m0 e-1";
    const std::string allowed = "allow a1 o0 m-1 e-1";
    const std::vector<AttributeRow> table = {
            {"search", "[unicodePwd]", blocked},
            {"search", "[UNICODEPWD]", blocked},
            {"search", "[cn, ms-mcs-admpwd]", blocked},
            {"search", "[cn]", allowed},
            {"search", "[]", blocked},
            {"search", "[*]", blocked},
            {"search", "[+]", allowed},
            {"search", "[1.1]", allowed},
            {"modify", "[unicodePwd]", blocked},
            {"modify", "[]", allowed},
            {"modify", "[*]", allowed},
            {"add", "[unicodePwd]", blocked},
            {"compare", "[unicodePwd]", blocked},
            {"compare", "[cn]", allowed},
            {"delete", "[]", blocked},
            {"extended", "[]", blocked},
            {"modifydn", "[]", blocked},
    };
    // When 모든 operation 종류의 요청을 판정하면, Then 빈 목록이나 *를 전부로 보는 것은 search뿐이다.
    std::vector<Row> rows;
    for (const AttributeRow& row : table) {
        rows.push_back({"op=" + row.operation + " attrs=" + row.attributes, row.decision});
    }
    check_rows("attributes", policy, rows);
}

// Scenario: RULE-002/S-19 oid는 정확히, scope는 요청에 없으면 통과.
PURPLEX_TEST(oid_must_be_equal_bytes_and_a_request_without_scope_passes_the_scope_condition) {
    // Given 확장 OID 하나에 대한 규칙과 base scope 검색에 대한 규칙,
    const CompiledPolicy policy = policy_of(ldap(
            R"j({"action":"block","match":{"operations":["extended"],"oid":"1.3.6.1.4.1.4203.1.11.3"}},)j"
            R"j({"action":"block","match":{"operations":["search"],"scope":"base"}})j"
    ));
    // When 요청을 판정하면, Then OID는 같아야 하고 없는 scope는 통과한다.
    check_rows(
            "oid and scope",
            policy,
            {
                    {"op=extended oid=1.3.6.1.4.1.4203.1.11.3", "block a1 o0 m0 e-1"},
                    {"op=extended oid=1.3.6.1.4.1.4203.1.11.31", "allow a1 o0 m-1 e-1"},
                    {"op=extended", "allow a1 o0 m-1 e-1"},
                    {"op=search scope=base", "block a1 o0 m1 e-1"},
                    {"op=search scope=subtree", "allow a1 o0 m-1 e-1"},
                    {"op=search", "block a1 o0 m1 e-1"},
            }
    );
}
