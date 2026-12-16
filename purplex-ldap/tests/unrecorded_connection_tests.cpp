// LDAP-007: 연결 표에서 주소를 찾지 못한 요청을 세고, 판정은 그대로 두고, 누적 수 보고에 싣는다.
#include <cstdint>
#include <string>

#include "connection_directory.h"
#include "contract_samples.h"
#include "management_line.h"
#include "native_test.h"
#include "policy_document.h"

namespace {

constexpr std::uintptr_t kKnownKey = 0x1000;
constexpr std::uintptr_t kUnknownKey = 0x2000;

// 규칙 목록이 빈 정규화 문서에 ips 차단 규칙 하나를 넣어 컴파일한다.
purplex_ldap::PolicyDocument block_by_ips_policy() {
    std::string text = contract_samples::read_text("rules/ldap-empty.canonical.json");
    const std::string empty = R"j("rules":[])j";
    text.replace(
            text.find(empty),
            empty.size(),
            R"j("rules":[{"action":"block","audit":true,"match":{"ips":["10.0.0.0/8"]}}])j"
    );
    const PurplexRulesInput input{
            reinterpret_cast<const std::uint8_t*>(text.data()), text.size(), PURPLEX_RULES_KIND_LDAP_RULE_SET
    };
    PurplexRulesResult* result = nullptr;
    PurplexRulesPolicy* policy = nullptr;
    purplex_rules_policy_compile(&input, &result, &policy);
    purplex_rules_result_free(result);
    purplex_ldap::PolicyDocument document;
    document.policy.reset(policy);
    return document;
}

} // namespace

// Scenario: LDAP-007/S-12 주소를 못 찾으면 수가 하나 늘어난다.
PURPLEX_TEST(looking_up_a_connection_without_a_record_counts_one_unrecorded_request) {
    // Given 연결 표에 이 연결의 기록이 없다.
    purplex_ldap::ConnectionDirectory directory(64);
    // When 그 연결의 요청 하나를 처리하려고 주소를 찾으면,
    const purplex_ldap::ConnectionFacts facts = directory.find_for_request(kUnknownKey);
    // Then 주소는 비어 있고 기록 없는 연결 요청 수가 1이다.
    check_that(facts.address.empty());
    check_that(directory.unrecorded_count() == 1);
}

// Scenario: LDAP-007/S-12 주소를 못 찾으면 수가 하나 늘어난다.
PURPLEX_TEST(looking_up_a_recorded_connection_does_not_count_an_unrecorded_request) {
    // Given 연결 표에 이 연결의 주소가 기록되어 있다.
    purplex_ldap::ConnectionDirectory directory(64);
    directory.remember_address(kKnownKey, {"10.1.2.3", "50000", {}});
    // When 그 연결의 요청 하나를 처리하려고 주소를 찾으면,
    const purplex_ldap::ConnectionFacts facts = directory.find_for_request(kKnownKey);
    // Then 기록된 주소가 나오고 기록 없는 연결 요청 수는 0이다.
    check_that(facts.address == "10.1.2.3");
    check_that(directory.unrecorded_count() == 0);
}

// Scenario: LDAP-007/S-12 주소를 못 찾으면 수가 하나 늘어난다.
PURPLEX_TEST(the_unrecorded_request_count_is_written_into_the_dll_counters_line) {
    // Given 기록 없는 연결 요청 수가 4인 누적 수.
    purplex_hostkit::ManagementEvent event;
    event.kind = purplex_hostkit::ManagementKind::dll_counters;
    event.counters.unrecorded_connections = 4;
    // When 누적 수 보고 줄을 만들면,
    const std::string line = purplex_hostkit::build_management_line(event);
    // Then 줄에 UnrecordedConnections 키와 값 4가 FaultsCaught 바로 뒤에 있다.
    const std::string faults = "\"FaultsCaught\":0,";
    const std::size_t at = line.find(faults);
    check_that(at != std::string::npos);
    check_that(
            line.compare(
                    at + faults.size(),
                    std::string("\"UnrecordedConnections\":4,").size(),
                    "\"UnrecordedConnections\":4,"
            ) == 0
    );
}

// Scenario: LDAP-007/S-13 기록 없는 연결의 요청은 IP를 모르는 요청이며 ips 조건에 맞지 않는다.
PURPLEX_TEST(a_request_from_an_unrecorded_connection_is_an_unknown_ip_and_is_not_blocked) {
    // Given ips가 ["10.0.0.0/8"]인 block 규칙과 연결 기록이 없는 요청이 있다.
    const purplex_ldap::PolicyDocument document = block_by_ips_policy();
    check_that(document.policy != nullptr);
    purplex_ldap::ConnectionDirectory directory(64);
    const purplex_ldap::ConnectionFacts facts = directory.find_for_request(kUnknownKey);
    const std::string user = "unknown";
    PurplexRulesLdapRequest request{};
    request.operation = PURPLEX_RULES_LDAP_SEARCH;
    request.scope = PURPLEX_RULES_SCOPE_SUBTREE;
    request.client_address = PurplexRulesText{facts.address.data(), facts.address.size()};
    request.user = PurplexRulesText{user.data(), user.size()};
    PurplexRulesDecision decision{};
    // When 그 요청을 판정하면,
    const std::int32_t status = purplex_rules_evaluate_ldap(document.policy.get(), &request, &decision);
    // Then IP를 모르는 요청으로 보아 ips 조건에 맞지 않으므로 차단하지 않는다.
    check_that(status == 0);
    check_that(decision.action == PURPLEX_RULES_ACTION_ALLOW);
}
