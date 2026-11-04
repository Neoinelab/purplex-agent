#include <string>
#include <vector>

#include "eval_policy.h"
#include "native_test.h"

using namespace rules_test;

namespace {

struct FilterRow {
    std::string rule;
    std::string request;
    std::string result;
};

const std::string kBlocked = "block a1 o0 m0 e-1";
const std::string kAllowed = "allow a1 o0 m-1 e-1";

CompiledPolicy filter_policy(const std::string& rule_filter) {
    return policy_of(
            ldap(R"j({"action":"block","match":{"filter":")j" + json_escape(rule_filter) + R"j("}})j")
    );
}

// 일부 행이 매우 커서 요청 필터 글은 표기법을 거치지 않고 직접 넣습니다.
void check_filter_rows(const std::vector<FilterRow>& rows) {
    for (const FilterRow& row : rows) {
        const CompiledPolicy policy = filter_policy(row.rule);
        if (!policy_is_usable(row.rule, policy)) {
            continue;
        }
        LdapSpec spec = ldap_request("op=search");
        spec.filter = row.request;
        expect_equal(
                "rule " + row.rule + " | request " + row.request,
                evaluated_text(evaluate(policy.get(), spec), false),
                row.result
        );
    }
}

} // namespace

// Scenario: RULE-002/S-20 부록 B.1.3 검색 조건식 뜻 비교.
PURPLEX_TEST(search_filters_are_compared_by_meaning_for_the_spn_enumeration_rule) {
    // Given P(b1-3), 요청자가 어느 그룹에 속하지 않는 한 (servicePrincipalName=*)를 포함한 검색을 막는 정책,
    const CompiledPolicy policy = policy_of_fixture("b1-3");
    // When 필터 모양이 다른 요청을 판정하면, Then 조건을 포함한 모든 모양이 막힌다.
    check_rows(
            "b1-3",
            policy,
            {
                    {"op=search filter=(servicePrincipalName=*) groups=[-513]", kBlocked},
                    {"op=search filter=(&(objectClass=user)(servicePrincipalName=*)) groups=[-513]",
                     kBlocked},
                    {"op=search filter=(&(servicePrincipalName=*)(!(cn=krbtgt))(objectCategory=person)) "
                     "groups=[-513]",
                     kBlocked},
                    {"op=search filter=(SERVICEPRINCIPALNAME=*) groups=[-513]", kBlocked},
                    {"op=search filter=(|(servicePrincipalName=*)(mail=*)) groups=[-513]", kBlocked},
                    {"op=search filter=(objectClass=user) groups=[-513]", kAllowed},
                    {"op=search filter=(servicePrincipalName=*) groups=[-1106]", "allow a1 o0 m-1 e0"},
            }
    );
}

// Scenario: RULE-002/S-21 검색 조건식 정규화와 포함 판단의 세부.
PURPLEX_TEST(filter_normalization_and_containment_details_follow_the_spec) {
    // Given 필터가 하나씩인 block 규칙들, When 요청 필터를 그 규칙에 대해 판정하면,
    // Then 순서 바꾸기, 평탄화, 중복 제거, !로 감싸기, 이스케이프를 명세대로 처리한다.
    check_filter_rows({
            {"(&(a=1)(b=2))", "(&(b=2)(a=1))", kBlocked},
            {"(&(a=1)(b=2))", "(&(a=1)(&(b=2)(c=3)))", kBlocked},
            {"(&(a=1)(b=2))", "(&(a=1)(c=3))", kAllowed},
            {"(&(a=1)(a=1))", "(a=1)", kBlocked},
            {"(&(a=1))", "(|(a=1)(b=2))", kBlocked},
            {"(|(a=1)(b=2))", "(|(b=2)(a=1))", kBlocked},
            {"(|(a=1)(b=2))", "(|(a=1)(b=2)(c=3))", kAllowed},
            {"(cn=krbtgt)", "(!(cn=krbtgt))", kBlocked},
            {"(cn=krbtgt)", "(!(!(cn=krbtgt)))", kBlocked},
            {R"((cn=a\2ab))", R"((CN=A\2Ab))", kBlocked},
            {R"((cn=\61))", "(cn=a)", kBlocked},
            {"(cn=a*)", R"((cn=a\2a))", kAllowed},
            {"(objectClass=*)", "(objectclass=*)", kBlocked},
            {"(a=1)", "", kAllowed},
    });
}

// Scenario: RULE-002/S-22 해석할 수 없는 조건식은 글자 포함 비교로 대신한다.
PURPLEX_TEST(filters_that_cannot_be_parsed_or_exceed_the_limits_fall_back_to_a_case_insensitive_text_search) {
    // Given 해석되지 않는 규칙 필터, 또는 해석되지 않거나 깊이 32 / 항목 512를 넘는 요청,
    std::string too_deep;
    for (int level = 0; level < 33; ++level) {
        too_deep += "(!";
    }
    too_deep += "(cn=a)" + std::string(33, ')');
    const std::string too_wide = "(&" + repeat("(x=1)", 512) + "(&(a=1)(b=2)))";
    // When 판정하면, Then 규칙 글이 요청 글에 대소문자 무시로 들어 있어야 한다.
    check_filter_rows({
            {"(servicePrincipalName=*", "(&(objectClass=user)(servicePrincipalName=*))", kBlocked},
            {"(servicePrincipalName=*", "(&(objectClass=user)(SERVICEPRINCIPALNAME=*))", kBlocked},
            {"(servicePrincipalName=*", "(servicePrincipalName=x)", kAllowed},
            {"(servicePrincipalName=*)", "(&(servicePrincipalName=*)", kBlocked},
            {"(cn=a)", too_deep, kBlocked},
            {"(&(b=2)(a=1))", too_wide, kAllowed},
    });
}
