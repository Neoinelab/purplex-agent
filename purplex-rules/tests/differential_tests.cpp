#include <cstddef>
#include <string>
#include <vector>

#include "eval_policy.h"
#include "native_test.h"
#include "random_requests.h"
#include "reference_decide.h"
#include "rule_json.h"

using namespace rules_test;

namespace {

constexpr std::uint64_t kSeed = 20261105;

// 처음 몇 건의 불일치만 출력해서 고장 난 엔진이 10만 줄로 출력을 덮지 않게 합니다.
class DiffReport {
  public:
    void compare(const std::string& label, const std::string& actual, const std::string& expected) {
        if (actual == expected) {
            return;
        }
        ++mismatches_;
        if (mismatches_ <= kShown) {
            fail_case(label, actual, expected);
        }
    }
    void finish(const std::string& label) const {
        if (mismatches_ > kShown) {
            expect_that(label + ": " + std::to_string(mismatches_) + " mismatches in total", false);
        }
    }

  private:
    static constexpr std::size_t kShown = 5;
    std::size_t mismatches_ = 0;
};

// SID 제공 콜백 함수는 요청당 최대 한 번만 묻고, 어떤 규칙도 요청자 SID를 필요로 하지 않으면 아예 묻지 않습니다.
std::string supplier_verdict(int calls, bool needed) {
    return calls == 0 || (calls == 1 && needed) ? "ok" : "calls=" + std::to_string(calls);
}

std::string describe(const LdapSpec& request) {
    return "op=" + std::to_string(request.operation) + " scope=" + std::to_string(request.scope) +
           " ip=" + request.ip + " user=" + request.user + " dn=" + request.dn + " filter=" + request.filter +
           " oid=" + request.oid + " attrs=" + std::to_string(request.attributes.size()) +
           " groups=" + std::to_string(request.identity.groups.size());
}

std::string describe(const RpcSpec& call) {
    return "uuid=" + guid_text(call.uuid) + " opnum=" + std::to_string(call.opnum) + " ip=" + call.ip +
           " proto=" + call.protocol;
}

struct LdapRun {
    std::string label;
    const std::vector<LdapRuleSpec>* rules;
    const CompiledPolicy* policy;
};

struct RpcRun {
    std::string label;
    const std::vector<RpcRuleSpec>* rules;
    const CompiledPolicy* policy;
};

void compare_ldap(const LdapRun& run, const LdapSpec& request, DiffReport& report) {
    const Evaluated got = evaluate(run.policy->get(), request);
    const std::string expected = decision_text(reference_ldap(*run.rules, request));
    report.compare(run.label + " | " + describe(request), evaluated_text(got, false), expected);
    report.compare(run.label + " | supplier calls", supplier_verdict(got.calls, uses_groups(*run.rules)), "ok");
}

void compare_rpc(const RpcRun& run, const RpcSpec& call, DiffReport& report) {
    const Evaluated got = evaluate(run.policy->get(), call);
    const std::string expected = decision_text(reference_rpc(*run.rules, call));
    report.compare(run.label + " | " + describe(call), evaluated_text(got, false), expected);
    report.compare(run.label + " | supplier calls", supplier_verdict(got.calls, uses_sids(*run.rules)), "ok");
}

} // namespace

// Scenario: RULE-002/S-33 무작위 정책·요청에서 판정은 전수 비교와 같다.
PURPLEX_TEST(random_small_policies_are_decided_like_the_exhaustive_reference) {
    // Given 규칙 1~64개짜리 시드 정책 200개(절반 LDAP, 절반 RPC)와 정책마다 요청 500개,
    Rng rng(kSeed);
    const Pools pools;
    DiffReport report;
    for (int number = 0; number < 200; ++number) {
        const std::size_t count = 1 + rng.below(64);
        const std::string label = "small policy " + std::to_string(number);
        if (number % 2 == 0) {
            const std::vector<LdapRuleSpec> rules = random_ldap_rules(rng, count, pools);
            const CompiledPolicy policy = policy_of(ldap_document(rules));
            if (!policy_is_usable(label, policy)) {
                continue;
            }
            // When 엔진과 기준 구현이 같은 요청을 판정하면,
            for (int request = 0; request < 500; ++request) {
                compare_ldap(LdapRun{label, &rules, &policy}, random_ldap_request(rng, pools), report);
            }
        } else {
            const std::vector<RpcRuleSpec> rules = random_rpc_rules(rng, count, pools);
            const CompiledPolicy policy = policy_of(rpc_document(rules));
            if (!policy_is_usable(label, policy)) {
                continue;
            }
            for (int request = 0; request < 500; ++request) {
                compare_rpc(RpcRun{label, &rules, &policy}, random_rpc_call(rng, pools), report);
            }
        }
    }
    // Then 모든 판정 필드가 같고 SID 제공 콜백 함수는 요청당 최대 한 번 불린다.
    report.finish("small policies");
}

// Scenario: RULE-002/S-33 무작위 정책·요청에서 판정은 전수 비교와 같다.
PURPLEX_TEST(random_policies_with_8192_rules_are_decided_like_the_exhaustive_reference) {
    // Given 규칙 8,192개짜리 LDAP 정책과 RPC 정책(큰 값 풀)과 정책마다 요청 2,000개,
    Rng rng(kSeed + 1);
    const Pools pools = large_pools();
    DiffReport report;
    const std::vector<LdapRuleSpec> ldap_rules = random_ldap_rules(rng, 8192, pools);
    const CompiledPolicy ldap_policy = policy_of(ldap_document(ldap_rules));
    if (policy_is_usable("large ldap policy", ldap_policy)) {
        for (int request = 0; request < 2000; ++request) {
            compare_ldap(
                    LdapRun{"large ldap", &ldap_rules, &ldap_policy}, random_ldap_request(rng, pools), report
            );
        }
    }
    const std::vector<RpcRuleSpec> rpc_rules = random_rpc_rules(rng, 8192, pools);
    const CompiledPolicy rpc_policy = policy_of(rpc_document(rpc_rules));
    if (policy_is_usable("large rpc policy", rpc_policy)) {
        for (int request = 0; request < 2000; ++request) {
            compare_rpc(RpcRun{"large rpc", &rpc_rules, &rpc_policy}, random_rpc_call(rng, pools), report);
        }
    }
    // Then 모든 판정이 기준 구현과 같다.
    report.finish("8192-rule policies");
}
