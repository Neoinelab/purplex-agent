#include <chrono>
#include <cstddef>
#include <iostream>
#include <memory>
#include <string>
#include <vector>

#include "large_fixture.h"
#include "native_test.h"

using namespace rules_test;

namespace {

constexpr std::size_t kRequests = 1000;
constexpr int kRounds = 100;

// 판정 한 번의 평균 나노초(rounds x requests 호출 기준). 실패한 호출은 세고 시간에서 빼지 않습니다.
template <typename Built, typename Call>
double average_nanoseconds(const std::vector<std::unique_ptr<Built>>& built, Call call) {
    std::size_t failed = 0;
    const auto start = std::chrono::steady_clock::now();
    for (int round = 0; round < kRounds; ++round) {
        for (const auto& item : built) {
            failed += call(*item) != 0 ? 1U : 0U;
        }
    }
    const double total = std::chrono::duration<double, std::nano>(std::chrono::steady_clock::now() - start).count();
    expect_equal("failed calls while timing", std::to_string(failed), "0");
    return total / static_cast<double>(kRounds * built.size());
}

void report_and_check(const std::string& name, double nanoseconds, double limit_microseconds) {
    std::cout << "    " << name << ": average " << nanoseconds / 1000.0 << " us per decision (limit "
              << limit_microseconds << " us)\n";
#if defined(NDEBUG)
    expect_that(name + ": average is within the limit", nanoseconds / 1000.0 <= limit_microseconds);
#else
    std::cout << "    (not a Release build: limit not enforced)\n";
#endif
}

} // namespace

// Scenario: RULE-002/S-35 규칙 8,192개에서의 판정 시간.
PURPLEX_TEST(ldap_decisions_on_an_8192_rule_policy_average_ten_microseconds_or_less) {
    // Given 혼합 LDAP 규칙 8,192개와, SID 제공 콜백 함수가 한 번에 그룹 50개를 넘겨 주는 서로 다른 요청 1,000개,
    const Pools pools = large_pools();
    const CompiledPolicy policy = large_ldap_policy(20261110, pools);
    if (!policy_is_usable("large ldap policy", policy)) {
        return;
    }
    Rng rng(20261111);
    std::vector<std::unique_ptr<BuiltLdap>> built;
    for (LdapSpec& spec : random_ldap_requests(rng, kRequests, pools)) {
        spec.identity = fifty_group_identity();
        built.push_back(std::make_unique<BuiltLdap>(spec));
    }
    // When 요청 1,000개를 100번 판정하면,
    PurplexRulesDecision decision{};
    const double nanoseconds = average_nanoseconds(built, [&](const BuiltLdap& item) {
        return purplex_rules_evaluate_ldap(policy.get(), &item.request(), &decision);
    });
    // Then 판정 한 번은 평균 10마이크로초 이하이다.
    report_and_check("ldap", nanoseconds, 10.0);
}

// Scenario: RULE-002/S-35 규칙 8,192개에서의 판정 시간.
PURPLEX_TEST(rpc_decisions_on_an_8192_rule_policy_average_one_microsecond_or_less) {
    // Given 혼합 RPC 규칙 8,192개와, SID 제공 콜백 함수가 한 번에 그룹 50개를 넘겨 주는 서로 다른 호출 1,000개,
    const Pools pools = large_pools();
    const CompiledPolicy policy = large_rpc_policy(20261112, pools);
    if (!policy_is_usable("large rpc policy", policy)) {
        return;
    }
    Rng rng(20261113);
    std::vector<std::unique_ptr<BuiltRpc>> built;
    for (RpcSpec& spec : random_rpc_calls(rng, kRequests, pools)) {
        spec.identity = fifty_group_identity();
        built.push_back(std::make_unique<BuiltRpc>(spec));
    }
    // When 호출 1,000개를 100번 판정하면,
    PurplexRulesDecision decision{};
    const double nanoseconds = average_nanoseconds(built, [&](const BuiltRpc& item) {
        return purplex_rules_evaluate_rpc(policy.get(), &item.call(), &decision);
    });
    // Then 판정 한 번은 평균 1마이크로초 이하이다.
    report_and_check("rpc", nanoseconds, 1.0);
}
