#include <string>
#include <vector>

#include "native_test.h"
#include "rule_text.h"

using namespace rules_test;

namespace {

const std::string kFilterWarning =
        "rules[0].match.filter: 검색 조건식을 해석하지 못해 글자 포함 비교로 대신합니다";

struct FilterCase {
    std::string filter;
    bool parses;
};

// 리프 하나를 감싼 중첩 "(!" 래퍼: 깊이 = 래퍼 수 + 1, 항목 수 = 래퍼 수 + 1.
std::string negation_chain(int wrappers) {
    return repeat("(!", static_cast<std::size_t>(wrappers)) + "(cn=a)" +
           repeat(")", static_cast<std::size_t>(wrappers));
}

// 주어진 개수의 리프를 가진 AND 하나: 깊이 2, 항목 수 = 리프 수 + 1.
std::string and_of_leaves(int leaves) {
    return "(&" + repeat("(a=1)", static_cast<std::size_t>(leaves)) + ")";
}

} // namespace

// Scenario: RULE-001/S-33 검색 조건식(RFC 4515) 문법 해석과 상한.
PURPLEX_TEST(search_filters_follow_rfc_4515_with_depth_and_item_limits_and_failure_only_warns) {
    // Given 올바르거나 잘못된 필터, 그리고 깊이 32와 항목 512 상한에 딱 맞거나 하나 넘는 필터.
    const std::vector<FilterCase> cases = {
            {"(servicePrincipalName=*)", true},
            {"(&(objectClass=user)(servicePrincipalName=*))", true},
            {"(|(a=1)(b=2))", true},
            {"(!(cn=krbtgt))", true},
            {"(cn=ad*min*s)", true},
            {"(badPwdCount>=3)", true},
            {"(cn~=smith)", true},
            {"(cn:caseExactMatch:=Fred)", true},
            {"(userAccountControl:1.2.840.113556.1.4.803:=2)", true},
            {"(cn=a\\2ab)", true},
            {"(cn;lang-en=x)", true},
            {negation_chain(31), true},
            {and_of_leaves(511), true},
            {"(servicePrincipalName=*", false},
            {"servicePrincipalName=*", false},
            {"(&)", false},
            {"(cn=a\\zz)", false},
            {"(cn=a)(cn=b)", false},
            {"( cn=a)", false},
            {negation_chain(32), false},
            {and_of_leaves(512), false},
    };
    for (const FilterCase& row : cases) {
        // When 검증하면, Then 문서는 통과하고 해석할 수 없는 필터만 경고를 가진다.
        const std::string input =
                ldap(R"j({"action":"block","match":{"filter":")j" + json_escape(row.filter) + R"j("}})j");
        expect_warnings(row.filter, run_validate(input), row.parses ? "" : kFilterWarning);
    }
}
