#include <chrono>
#include <cstddef>
#include <string>
#include <vector>

#include "eval_policy.h"
#include "native_test.h"

using namespace rules_test;

namespace {

constexpr std::size_t kMebibyte = 1048576;
const std::string kDnTail = ",OU=Servers,DC=corp,DC=local";

// 부록 B의 모든 LDAP 예시를 정책 하나에 모아 많은 규칙이 악의적인 값을 보게 합니다.
std::string combined_b1_document() {
    std::string rules;
    for (int index = 1; index <= 10; ++index) {
        rules += (rules.empty() ? "" : ",") +
                 rules_of(fixture("appendix-b/b1-" + std::to_string(index) + ".canonical.json"));
    }
    return ldap(rules);
}

// 악의적인 요청과, 올바른 의미라면 똑같이 판정되어야 하는 작은 쌍둥이 요청.
struct HostileCase {
    std::string name;
    LdapSpec hostile;
    LdapSpec twin;
};

LdapSpec with_filter(const std::string& base, const std::string& filter) {
    LdapSpec spec = ldap_request(base);
    spec.filter = filter;
    return spec;
}

std::vector<HostileCase> hostile_cases() {
    std::vector<HostileCase> cases;
    const std::string deletion = R"(op=delete user=CORP\svc-deploy sidUser=S-1-5-21-1-2-3-1202 ip=10.0.20.5)";
    LdapSpec long_dn = ldap_request(deletion);
    long_dn.dn = std::string(kMebibyte - kDnTail.size(), 'x') + kDnTail;
    LdapSpec short_dn = ldap_request(deletion);
    short_dn.dn = "x" + kDnTail;
    cases.push_back({"dn of 1 MiB", long_dn, short_dn});

    cases.push_back(
            {"1 MiB of opening parentheses",
             with_filter("op=search", std::string(kMebibyte, '(')),
             with_filter("op=search", "(")}
    );

    std::string wide = "(&";
    for (int item = 0; item < 500; ++item) {
        wide += "(a" + std::to_string(item) + "=" + std::string(2000, 'v') + ")";
    }
    wide += "(servicePrincipalName=*))";
    cases.push_back(
            {"valid 1 MiB filter",
             with_filter("op=search groups=[-513]", wide),
             with_filter("op=search groups=[-513]", "(&(a0=v)(servicePrincipalName=*))")}
    );

    LdapSpec bad_user = ldap_request("op=search");
    bad_user.user = bytes_of({0xFF, 0xFE, 0x80});
    cases.push_back({"user with invalid UTF-8", bad_user, ldap_request(R"(op=search user=nobody)")});

    LdapSpec many_attributes = ldap_request("op=search groups=[-513]");
    for (int index = 0; index < 99999; ++index) {
        many_attributes.attributes.push_back("a" + std::to_string(index));
    }
    many_attributes.attributes.push_back("ms-Mcs-AdmPwd");
    cases.push_back(
            {"100,000 attributes",
             many_attributes,
             ldap_request("op=search groups=[-513] attrs=[ms-Mcs-AdmPwd]")}
    );

    LdapSpec long_ip = ldap_request("op=search");
    long_ip.ip = std::string(kMebibyte, 'x');
    cases.push_back({"ip of 1 MiB", long_ip, ldap_request("op=search")});

    LdapSpec many_sids = ldap_request("op=search attrs=[ms-Mcs-AdmPwd]");
    many_sids.identity.malformed_group_count = 1000000;
    cases.push_back(
            {"1,000,000 malformed group SIDs",
             many_sids,
             ldap_request("op=search attrs=[ms-Mcs-AdmPwd] groups=[]")}
    );
    return cases;
}

} // namespace

// Scenario: RULE-002/S-38 크거나 깨진 요청 값에도 정해진 결과를 돌려준다.
PURPLEX_TEST(large_or_broken_request_values_still_get_the_same_decision_as_a_small_equivalent_quickly) {
    // Given 합쳐 놓은 부록 B 정책,
    const CompiledPolicy policy = policy_of(combined_b1_document());
    if (!policy_is_usable("combined b1", policy)) {
        return;
    }
    for (const HostileCase& row : hostile_cases()) {
        // When 악의적인 요청을 판정하면(시간을 재고, 요청 객체는 미리 만들어 둔다),
        const BuiltLdap built(row.hostile);
        PurplexRulesDecision decision = garbage_decision();
        const auto start = std::chrono::steady_clock::now();
        const std::int32_t status = purplex_rules_evaluate_ldap(policy.get(), &built.request(), &decision);
        const auto milliseconds =
                std::chrono::duration<double, std::milli>(std::chrono::steady_clock::now() - start).count();
        // Then 상태는 0이고 판정은 쌍둥이와 같으며 100 ms가 안 걸린다.
        const std::string twin = evaluated_text(evaluate(policy.get(), row.twin), false);
        expect_equal(row.name, evaluated_text(Evaluated{status, decision, 0}, false), twin);
        expect_that(row.name + ": the unconditional block of b1-10 applies", decision.action == PURPLEX_RULES_ACTION_BLOCK);
#if defined(NDEBUG)
        expect_that(row.name + ": took " + std::to_string(milliseconds) + " ms", milliseconds < 100.0);
#else
        static_cast<void>(milliseconds);
#endif
    }
}
