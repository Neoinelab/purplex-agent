// LDAP-003 BR-34·BR-35: 빈 규칙 문서도 정상 문서이고, 그 정책은 모든 요청을 허용하고 기록한다.
#ifndef NOMINMAX
#    define NOMINMAX
#endif
#include <Windows.h>

#include <cstdint>
#include <string>
#include <vector>

#include "contract_samples.h"
#include "decision_event.h"
#include "fault_barrier.h"
#include "native_test.h"
#include "policy_document.h"
#include "request_flow.h"
#include "request_memory_fixture.h"

namespace {

constexpr int kOriginalValue = 7;

// 요청을 처리한 뒤의 관찰 결과: 규칙 DLL 판정, 돌려준 값, 원래 함수 호출 수, 조건 바꾸기 여부, 기록된 이벤트.
struct Observed {
    PurplexRulesDecision decision{};
    int result = 0;
    int originals = 0;
    bool masked = false;
    std::vector<purplex_ldap::RequestEvent> events;
};

std::string empty_document_text() {
    return contract_samples::read_text("hook-config/ldap-empty.hook-config.json");
}

purplex_ldap::PolicyRead read_empty_document() {
    const std::string text = empty_document_text();
    return purplex_ldap::read_policy_document(
            {reinterpret_cast<const std::uint8_t*>(text.data()), text.size()}
    );
}

// 해석할 수 있는 검색 요청을 만든다: DN "DC=corp", 범위 subtree, 조건 (cn=x).
void put_equality_search(ldap_test::RequestArena& arena) {
    arena.slice(16, 1024, "DC=corp");
    arena.put<std::uint32_t>(32, 2);
    arena.put<std::uint64_t>(56, 4);
    arena.slice(64, 1100, "cn");
    arena.slice(80, 1200, "x");
}

// 빈 정책으로 요청 하나를 판정하고 집행한 결과를 모은다. 판정 입력은 호스트와 같은 값(주소·사용자)이다.
Observed handle(const purplex_ldap::PolicyDocument& document, int operation) {
    Observed seen;
    ldap_test::RequestArena arena;
    if (operation == PURPLEX_RULES_LDAP_SEARCH) {
        put_equality_search(arena);
    }
    purplex_hostkit::FaultCounter faults;
    seen.result = purplex_hostkit::fault_barrier(
            faults,
            [&] {
                ++seen.originals;
                return kOriginalValue;
            },
            [&](auto& call) {
                return purplex_ldap::process_request(
                        call,
                        purplex_ldap::RequestSource{arena, {operation, arena.at(0)}},
                        purplex_ldap::RequestHandlers{
                                [&](purplex_ldap::DecodedRequest& request) {
                                    const std::string address = "10.0.0.5";
                                    const std::string user = "CORP\\alice";
                                    PurplexRulesLdapRequest rules{};
                                    rules.operation = operation;
                                    rules.scope = request.scope;
                                    rules.client_address = {address.data(), address.size()};
                                    rules.user = {user.data(), user.size()};
                                    check_that(
                                            purplex_rules_evaluate_ldap(
                                                    document.policy.get(), &rules, &seen.decision
                                            ) == 0
                                    );
                                    const purplex_ldap::EnforcementDecision enforcement{
                                            seen.decision.action == PURPLEX_RULES_ACTION_BLOCK,
                                            operation == PURPLEX_RULES_LDAP_SEARCH,
                                            seen.decision.audit != 0 || document.debug
                                    };
                                    return purplex_ldap::RequestVerdict{
                                            enforcement, std::move(request.event)
                                    };
                                },
                                [&] { seen.masked = true; },
                                [&](purplex_ldap::RequestEvent& event) {
                                    purplex_ldap::fill_event_from_decision(event, document, seen.decision);
                                    seen.events.push_back(event);
                                }
                        }
                );
            }
    );
    return seen;
}

void check_empty_policy_allows_and_records(int operation) {
    // Given 빈 규칙 문서를 DLL의 문서 읽기로 읽었고, 읽기는 이유 없이 성공했다.
    const purplex_ldap::PolicyRead read = read_empty_document();
    check_that(read.document != nullptr);
    check_that(read.reason.empty());
    check_that(read.document->rule_count == 0);
    check_that(!read.document->debug);
    // When 그 정책으로 요청 하나를 판정하고 집행하면,
    const Observed seen = handle(*read.document, operation);
    // Then 판정은 allow, 대표 규칙 -1, 기록 1이다.
    check_that(seen.decision.action == PURPLEX_RULES_ACTION_ALLOW);
    check_that(seen.decision.matched_rule == -1);
    check_that(seen.decision.audit == 1);
    // And 원래 함수는 1번 불리고 결과는 7이며, 검색 조건은 바뀌지 않는다.
    check_that(seen.originals == 1);
    check_that(seen.result == kOriginalValue);
    check_that(!seen.masked);
    // And 이벤트는 1개이고 Action "Allowed", MatchedRuleName "", RulesetHash는 읽은 문서의 해시이다.
    check_that(seen.events.size() == 1);
    check_that(seen.events.front().action == "Allowed");
    check_that(seen.events.front().matched_rule_name.empty());
    check_that(seen.events.front().ruleset_hash.has_value());
    check_that(seen.events.front().ruleset_hash.value() == read.document->hash);
}

} // namespace

// Scenario: LDAP-003/S-21 빈 규칙 문서로 만든 정책은 모든 요청을 허용하고 기록한다.
PURPLEX_TEST(an_empty_rule_document_is_accepted_as_a_policy_with_zero_rules) {
    // Given 빈 규칙 문서를 읽으면,
    const purplex_ldap::PolicyRead read = read_empty_document();
    // Then 거부 이유 없이 규칙 0개짜리 정책이 만들어지고 규칙 묶음 해시는 예시 해시 파일(rules/ldap-empty.hash)과 같다.
    check_that(read.document != nullptr);
    check_that(read.reason.empty());
    check_that(read.document->rule_count == 0);
    const std::string expected = contract_samples::read_text("rules/ldap-empty.hash");
    check_that(std::stoull(expected, nullptr, 16) == read.document->hash);
}

// Scenario: LDAP-003/S-21 빈 규칙 문서로 만든 정책은 모든 요청을 허용하고 기록한다.
PURPLEX_TEST(an_empty_policy_allows_and_records_an_add_request) {
    check_empty_policy_allows_and_records(PURPLEX_RULES_LDAP_ADD);
}

// Scenario: LDAP-003/S-21 빈 규칙 문서로 만든 정책은 모든 요청을 허용하고 기록한다.
PURPLEX_TEST(an_empty_policy_allows_and_records_a_delete_request) {
    check_empty_policy_allows_and_records(PURPLEX_RULES_LDAP_DELETE);
}

// Scenario: LDAP-003/S-21 빈 규칙 문서로 만든 정책은 모든 요청을 허용하고 기록한다.
PURPLEX_TEST(an_empty_policy_allows_and_records_a_modify_request) {
    check_empty_policy_allows_and_records(PURPLEX_RULES_LDAP_MODIFY);
}

// Scenario: LDAP-003/S-21 빈 규칙 문서로 만든 정책은 모든 요청을 허용하고 기록한다.
PURPLEX_TEST(an_empty_policy_allows_and_records_a_modifydn_request) {
    check_empty_policy_allows_and_records(PURPLEX_RULES_LDAP_MODIFYDN);
}

// Scenario: LDAP-003/S-21 빈 규칙 문서로 만든 정책은 모든 요청을 허용하고 기록한다.
PURPLEX_TEST(an_empty_policy_allows_and_records_a_compare_request) {
    check_empty_policy_allows_and_records(PURPLEX_RULES_LDAP_COMPARE);
}

// Scenario: LDAP-003/S-21 빈 규칙 문서로 만든 정책은 모든 요청을 허용하고 기록한다.
PURPLEX_TEST(an_empty_policy_allows_and_records_a_search_request) {
    check_empty_policy_allows_and_records(PURPLEX_RULES_LDAP_SEARCH);
}

// Scenario: LDAP-003/S-21 빈 규칙 문서로 만든 정책은 모든 요청을 허용하고 기록한다.
PURPLEX_TEST(an_empty_policy_allows_and_records_an_extended_request) {
    check_empty_policy_allows_and_records(PURPLEX_RULES_LDAP_EXTENDED);
}
