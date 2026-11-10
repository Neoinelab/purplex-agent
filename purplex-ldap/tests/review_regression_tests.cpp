#include "native_test.h"
#include "request_decode.h"
#include "request_memory_fixture.h"
#include "policy_document.h"
#include "fault_barrier.h"
#include "enforcement.h"
#include "retry_backoff.h"

namespace {
// Scenario: LDAP-003/S-13 속성 이름만 받는 검색도 같은 규칙으로 판정한다.
PURPLEX_TEST(types_only_search_decodes_and_reaches_block_enforcement) {
    ldap_test::RequestArena memory;
    memory.put<std::uint64_t>(48, 1);
    memory.put<std::uint64_t>(56, 8);
    memory.slice(64, 256, "objectClass");
    memory.put<std::uintptr_t>(128, memory.at(768));
    memory.slice(776, 1024, "cn");
    const auto decoded = purplex_ldap::decode_request(memory, {5, memory.at(0)});
    check_that(decoded.event.filter == "(objectClass=*)");
    check_that(decoded.event.attributes == std::vector<std::string>{"cn"});
    const std::string text = R"({"apiVersion":"purplex/v1","kind":"LdapRuleSet","metadata":{"version":"review","updatedAt":"2026-11-10T00:00:00Z"},"rules":[{"name":"검색 차단","action":"block","audit":true,"match":{"operations":["search"]}}]})";
    const PurplexRulesInput input{reinterpret_cast<const std::uint8_t*>(text.data()), text.size(), PURPLEX_RULES_KIND_LDAP_RULE_SET};
    PurplexRulesResult* raw_normalized = nullptr;
    const PurplexRulesNormalizeInput normalize{input, 0, nullptr, 0};
    check_that(purplex_rules_normalize(&normalize, &raw_normalized) == 0);
    purplex_ldap::RulesResult normalized(raw_normalized);
    const PurplexRulesInput canonical{purplex_rules_result_canonical_bytes(normalized.get()),
        purplex_rules_result_canonical_length(normalized.get()), PURPLEX_RULES_KIND_LDAP_RULE_SET};
    PurplexRulesPolicy* raw = nullptr;
    PurplexRulesResult* raw_result = nullptr;
    check_that(purplex_rules_policy_compile(&canonical, &raw_result, &raw) == 0);
    purplex_ldap::RulesResult result_owner(raw_result);
    std::unique_ptr<PurplexRulesPolicy, purplex_ldap::PolicyDeleter> policy(raw);
    check_that(policy != nullptr);
    const PurplexRulesText filter{decoded.event.filter.data(), decoded.event.filter.size()};
    const PurplexRulesLdapRequest request{5, decoded.scope, {}, {}, {}, filter, {}, nullptr, 0, {}};
    PurplexRulesDecision decision{};
    check_that(purplex_rules_evaluate_ldap(policy.get(), &request, &decision) == 0);
    check_that(decision.action == PURPLEX_RULES_ACTION_BLOCK);
    purplex_hostkit::FaultCounter faults;
    bool masked = false;
    int originals = 0;
    const auto result = purplex_hostkit::fault_barrier(faults, [&] { ++originals; return masked ? 0 : 7; }, [&](auto& call) {
        return purplex_ldap::enforce_request(call, {decision.action == PURPLEX_RULES_ACTION_BLOCK, true, false},
            purplex_ldap::RequestActions{[&] { masked = true; }, [] {}});
    });
    check_that(result == 0);
    check_that(originals == 1);
    check_that(masked);
    check_that(faults.caught() == 0);
}

// Scenario: LDAP-003/S-16 실패를 기록한 뒤 간격을 계산하고 성공 때 초기화한다.
PURPLEX_TEST(delivery_failures_wait_in_required_order) {
    purplex_hostkit::RetryBackoff retry;
    for (const auto expected : {100U, 200U, 400U, 800U, 1600U, 3000U, 3000U}) {
        check_that(retry.failure_delay_ms() == expected);
    }
    retry.record_success();
    check_that(retry.failure_delay_ms() == 100);
}
} // namespace
