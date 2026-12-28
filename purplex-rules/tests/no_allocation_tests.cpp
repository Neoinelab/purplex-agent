#include <cstddef>
#include <memory>
#include <string>
#include <vector>

#include "alloc_counter.h"
#include "core_evaluate_bridge.h"
#include "eval_policy.h"
#include "native_test.h"
#include "random_requests.h"
#include "rule_json.h"

using namespace rules_test;

namespace {

constexpr int kRepeats = 10000;

LdapRuleSpec ldap_extra(bool allow, const LdapConditions& match, const LdapConditions& exempt) {
    LdapRuleSpec rule;
    rule.allow = allow;
    rule.match = match;
    rule.exempt = exempt;
    return rule;
}

// 대량 생성물과 느린 경로(필터 해석, 글 대체 비교, IPv6, 그룹, 면제)를 강제하는 규칙.
std::vector<LdapRuleSpec> ldap_rules_with_slow_paths() {
    Rng rng(20261106);
    std::vector<LdapRuleSpec> rules = random_ldap_rules(rng, 8186, large_pools());
    LdapConditions filter;
    filter.filter = "(servicePrincipalName=*)";
    LdapConditions exempt_group;
    exempt_group.groups = {"S-1-5-32-544"};
    LdapConditions broken_filter;
    broken_filter.filter = "(cn=a";
    LdapConditions ipv6;
    ipv6.ips = {"2001:db8::/32"};
    LdapConditions group;
    group.groups = {"S-1-5-32-551"};
    LdapConditions user;
    user.users = {"CORP\\Åsa"};
    LdapConditions dn;
    dn.dn = "OU=Servers,DC=corp,DC=local";
    for (const LdapRuleSpec& extra :
         {ldap_extra(false, filter, exempt_group),
          ldap_extra(false, broken_filter, {}),
          ldap_extra(false, ipv6, {}),
          ldap_extra(true, group, {}),
          ldap_extra(false, user, {}),
          ldap_extra(false, dn, {})}) {
        rules.push_back(extra);
    }
    return rules;
}

std::vector<RpcRuleSpec> rpc_rules_with_slow_paths() {
    Rng rng(20261107);
    std::vector<RpcRuleSpec> rules = random_rpc_rules(rng, 8190, large_pools());
    RpcRuleSpec by_group;
    by_group.sids = {"S-1-5-32-544"};
    by_group.ip = "2001:db8::/32";
    RpcRuleSpec by_user;
    by_user.allow = true;
    by_user.sids = {"S-1-5-21-1-2-3-512"};
    rules.push_back(by_group);
    rules.push_back(by_user);
    return rules;
}

std::vector<std::unique_ptr<BuiltLdap>> hand_written_ldap_requests() {
    std::string too_deep;
    for (int level = 0; level < 40; ++level) {
        too_deep += "(!";
    }
    too_deep += "(cn=a)" + std::string(40, ')');
    std::vector<LdapSpec> specs = {
            ldap_request(
                    "op=search filter=(&(objectClass=user)(servicePrincipalName=*)) groups=[S-1-5-32-544]"
            ),
            ldap_request("op=search filter=(&(cn=a) groups=[-513]"),
            ldap_request("op=search ip=2001:DB8:0:0:0:0:0:1"),
            ldap_request("op=search ip=::ffff:10.0.3.4"),
            ldap_request("op=search ip=dc01.corp.local"),
            ldap_request("op=modify groups=[S-1-5-32-551]"),
            ldap_request(R"(op=delete user=corp\åSA dn=CN=x,OU=Servers,DC=corp,DC=local)"),
            ldap_request("op=search filter=(servicePrincipalName=*) groups=fail"),
            ldap_request(R"(op=search attrs=[*, attr1, attr2] user=CORP\u5 ip=10.0.1.1)"),
            ldap_request("op=search attrs=[]"),
    };
    LdapSpec deep = ldap_request("op=search");
    deep.filter = too_deep;
    specs.push_back(deep);
    std::vector<std::unique_ptr<BuiltLdap>> built;
    for (const LdapSpec& spec : specs) {
        built.push_back(std::make_unique<BuiltLdap>(spec));
    }
    return built;
}

std::vector<std::unique_ptr<BuiltRpc>> hand_written_rpc_calls() {
    const std::string uuid = "uuid=" + rpc_uuid(3);
    std::vector<std::unique_ptr<BuiltRpc>> built;
    for (const std::string& text :
         {uuid + " opnum=3 ip=::ffff:10.0.1.1 proto=ncacn_np groups=[-512]",
          uuid + " opnum=65535 ip=2001:db8::5 proto=NCACN_IP_TCP groups=[S-1-5-32-544]",
          uuid + " opnum=1 ip=dc01 groups=fail",
          uuid + " opnum=0 groups=none",
          uuid + " opnum=70000 sidUser=-512"}) {
        built.push_back(std::make_unique<BuiltRpc>(rpc_call(text)));
    }
    return built;
}

} // namespace

// Scenario: RULE-002/S-34 판정 함수는 힙 할당을 하지 않는다.
PURPLEX_TEST(evaluating_requests_through_the_core_never_allocates_from_the_heap) {
    // Given 규칙 8,192개짜리 LDAP·RPC 정책과 모든 느린 경로를 쓰는 요청,
    const CompiledPolicy ldap_policy = policy_of(ldap_document(ldap_rules_with_slow_paths()));
    const CompiledPolicy rpc_policy = policy_of(rpc_document(rpc_rules_with_slow_paths()));
    if (!policy_is_usable("ldap", ldap_policy) || !policy_is_usable("rpc", rpc_policy)) {
        return;
    }
    const std::vector<std::unique_ptr<BuiltLdap>> ldap_requests = hand_written_ldap_requests();
    const std::vector<std::unique_ptr<BuiltRpc>> rpc_calls = hand_written_rpc_calls();
    // 대조군: 카운터가 실제로 힙 할당을 보므로 아래의 0이 의미를 가집니다.
    alloc_probe::arm();
    {
        std::vector<char> control(64, 'x');
        volatile char sink = control[3];
        static_cast<void>(sink);
    }
    expect_that("the counter sees a control allocation", alloc_probe::disarm() >= 1);
    std::size_t failed_calls = 0;
    PurplexRulesDecision decision{};
    // When 할당 카운터를 켜고 각 요청을 10,000번 평가하면,
    alloc_probe::arm();
    for (int repeat = 0; repeat < kRepeats; ++repeat) {
        for (const auto& request : ldap_requests) {
            failed_calls += core_evaluate(ldap_policy.get(), &request->request(), &decision) != 0 ? 1U : 0U;
        }
        for (const auto& call : rpc_calls) {
            failed_calls += core_evaluate(rpc_policy.get(), &call->call(), &decision) != 0 ? 1U : 0U;
        }
    }
    const std::size_t allocations = alloc_probe::disarm();
    // Then 모든 호출이 성공하고 힙에는 메모리를 한 번도 요청하지 않았다.
    expect_equal("failed core calls", std::to_string(failed_calls), "0");
    expect_equal("heap allocations while evaluating", std::to_string(allocations), "0");
    // And 코어는 그 뒤의 내보낸 함수와 같은 판정을 낸다.
    for (const auto& request : ldap_requests) {
        PurplexRulesDecision via_abi = garbage_decision();
        PurplexRulesDecision via_core = garbage_decision();
        purplex_rules_evaluate_ldap(ldap_policy.get(), &request->request(), &via_abi);
        core_evaluate(ldap_policy.get(), &request->request(), &via_core);
        expect_equal("core vs export (ldap)", decision_text(via_core), decision_text(via_abi));
    }
    for (const auto& call : rpc_calls) {
        PurplexRulesDecision via_abi = garbage_decision();
        PurplexRulesDecision via_core = garbage_decision();
        purplex_rules_evaluate_rpc(rpc_policy.get(), &call->call(), &via_abi);
        core_evaluate(rpc_policy.get(), &call->call(), &via_core);
        expect_equal("core vs export (rpc)", decision_text(via_core), decision_text(via_abi));
    }
}
