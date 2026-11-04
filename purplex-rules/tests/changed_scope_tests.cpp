#include <string>
#include <vector>

#include "eval_policy.h"
#include "native_test.h"

using namespace rules_test;

namespace {

struct ChangeRow {
    std::string label;
    std::string document;
    std::string request;
    std::string expected;
};

// "거부"는 문서가 정규화를 통과하지 못한다는 뜻입니다(그래서 정책이 되지 않습니다).
void check_change_row(const ChangeRow& row) {
    if (row.expected == "rejected") {
        const Outcome outcome = run_normalize(row.document, standard_context());
        expect_that(
                row.label + ": document is rejected",
                outcome.status == 0 && outcome.verdict == PURPLEX_RULES_VERDICT_REJECTED
        );
        return;
    }
    const CompiledPolicy policy = policy_of(row.document);
    if (policy_is_usable(row.label, policy)) {
        check_row(row.label, policy, Row{row.request, row.expected});
    }
}

} // namespace

// Scenario: RULE-002/S-31 의도적 변경 표.
PURPLEX_TEST(intentional_changes_of_decisions_give_the_new_prd_result) {
    // Given "변경" 표의 문서들(D-22, D-24, D-25, D-26, FR-RULE-14, FR-RULE-33),
    const std::string laps_search =
            ldap(R"j({"action":"block","match":{"operations":["search"],"attributes":["ms-Mcs-AdmPwd"]}})j");
    const std::vector<ChangeRow> rows = {
            {"D-24 ipv6 spelling",
             ldap(R"j({"action":"block","match":{"ips":["2001:db8::1"]}})j"),
             "op=search ip=2001:DB8:0:0:0:0:0:1",
             "block a1 o0 m0 e-1"},
            {"FR-RULE-33 mapped address",
             ldap(R"j({"action":"block","match":{"ips":["10.0.0.5"]}})j"),
             "op=search ip=::ffff:10.0.0.5",
             "block a1 o0 m0 e-1"},
            {"D-26 no attribute list", laps_search, "op=search attrs=[]", "block a1 o0 m0 e-1"},
            {"D-26 star", laps_search, "op=search attrs=[*]", "block a1 o0 m0 e-1"},
            {"D-25 unresolved group name",
             ldap(R"j({"action":"block","match":{"groups":["CORP\\Ghost Group"]}})j"),
             "op=search groups=[-1200]",
             "allow a1 o0 m-1 e-1"},
            {"FR-RULE-14 action case",
             ldap(R"j({"action":"Block","match":{"operations":["delete"]}})j"),
             "op=delete",
             "block a1 o0 m0 e-1"},
            {"rpc audit default",
             rpc(R"j({"action":"block","match":{"opnum":3}})j"),
             "opnum=3",
             "block a1 o0 m0 e-1"},
            {"D-22 star mixed with names",
             ldap(R"j({"action":"allow","match":{"users":["CORP\\alice","*"]}},{"action":"block"})j"),
             "",
             "rejected"},
            {"D-22 empty dn",
             ldap(R"j({"action":"block","match":{"operations":["delete"],"dn":""}})j"),
             "",
             "rejected"},
            {"unknown operation",
             ldap(R"j({"action":"block","match":{"operations":["bind"]}})j"),
             "",
             "rejected"},
            {"scope spelling",
             ldap(R"j({"action":"block","match":{"operations":["search"],"scope":"one level"}})j"),
             "",
             "rejected"},
            {"audit value",
             ldap(R"j({"action":"block","audit":"log","match":{"operations":["delete"]}})j"),
             "",
             "rejected"},
    };
    // When 각 문서를 정규화하고 컴파일해 판정하면, Then 결과는 새 동작이다.
    for (const ChangeRow& row : rows) {
        check_change_row(row);
    }
}
