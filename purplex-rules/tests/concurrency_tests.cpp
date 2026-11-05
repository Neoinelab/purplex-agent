#include <cstddef>
#include <memory>
#include <string>
#include <thread>
#include <vector>

#include "large_fixture.h"
#include "native_test.h"
#include "reference_decide.h"

using namespace rules_test;

namespace {

constexpr std::size_t kThreads = 8;
constexpr std::size_t kRequests = 1000;
constexpr int kRounds = 100;

struct ThreadWork {
    const PurplexRulesPolicy* policy;
    const std::vector<LdapSpec>* requests;
    const std::vector<std::string>* expected;
    std::size_t thread_number;
};

// 각 스레드는 자기 요청 객체를 만들고(SID 제공 콜백 함수 호출 수를 세므로) 자기 순서로 훑습니다.
std::string run_thread(const ThreadWork& work) {
    std::vector<std::unique_ptr<BuiltLdap>> built;
    for (const LdapSpec& spec : *work.requests) {
        built.push_back(std::make_unique<BuiltLdap>(spec));
    }
    static const std::size_t strides[kThreads] = {1, 3, 7, 9, 11, 13, 17, 19};
    const std::size_t stride = strides[work.thread_number];
    std::size_t mismatches = 0;
    std::string first;
    for (int round = 0; round < kRounds; ++round) {
        for (std::size_t step = 0; step < kRequests; ++step) {
            const std::size_t index = (work.thread_number * 125 + step * stride) % kRequests;
            PurplexRulesDecision decision = garbage_decision();
            const std::int32_t status =
                    purplex_rules_evaluate_ldap(work.policy, &built[index]->request(), &decision);
            const std::string actual = evaluated_text(Evaluated{status, decision, 0}, false);
            if (actual != (*work.expected)[index]) {
                first = first.empty() ? "request " + std::to_string(index) + ": " + actual : first;
                ++mismatches;
            }
        }
    }
    return mismatches == 0 ? "" : std::to_string(mismatches) + " mismatches, first " + first;
}

} // namespace

// Scenario: RULE-002/S-37 한 정책을 여러 스레드가 동시에 판정해도 결과가 같다.
PURPLEX_TEST(eight_threads_deciding_with_one_policy_get_the_single_threaded_results) {
    // Given 규칙 8,192개 정책 하나, 요청 1,000개, 스레드 하나가 내린 판정,
    const Pools pools = large_pools();
    Rng policy_rng(20261108);
    const std::vector<LdapRuleSpec> rules = random_ldap_rules(policy_rng, 8192, pools);
    const CompiledPolicy policy = policy_of(ldap_document(rules));
    if (!policy_is_usable("large ldap policy", policy)) {
        return;
    }
    Rng rng(20261109);
    const std::vector<LdapSpec> requests = random_ldap_requests(rng, kRequests, pools);
    std::vector<std::string> expected;
    for (const LdapSpec& request : requests) {
        expected.push_back(decision_text(reference_ldap(rules, request)));
    }
    // When 스레드 여덟 개가 서로 다른 순서로 모든 요청을 100번씩 판정하면,
    std::vector<std::string> outcomes(kThreads);
    std::vector<std::thread> threads;
    for (std::size_t number = 0; number < kThreads; ++number) {
        threads.emplace_back([&, number]() {
            outcomes[number] = run_thread(ThreadWork{policy.get(), &requests, &expected, number});
        });
    }
    for (std::thread& thread : threads) {
        thread.join();
    }
    // Then 모든 판정이 단일 스레드 판정과 같다.
    for (std::size_t number = 0; number < kThreads; ++number) {
        expect_equal("thread " + std::to_string(number), outcomes[number], "");
    }
}
