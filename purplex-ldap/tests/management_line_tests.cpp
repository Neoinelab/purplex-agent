#include <string>

#include "contract_samples.h"
#include "event_fields.h"
#include "management_line.h"
#include "native_test.h"

namespace {

// 관리 줄 한 종류가 LDAP 예시와 바이트까지 같은지, 그리고 프로세스 키가 없는지 봅니다.
void check_ldap_management_sample(const std::string& id) {
    // Given contracts/ldap-event/<id>의 .fields.tsv와 .jsonl.
    const ldap_test::FieldMap fields = ldap_test::read_fields(id);
    const std::string expected = contract_samples::read_text("ldap-event/" + id + ".jsonl");
    // When 함께 쓰는 관리 줄 코드로 같은 필드의 줄을 만든다(프로세스 정보 없음).
    const purplex_ldap::ManagementEvent event = ldap_test::management_from(fields);
    const std::string line = purplex_hostkit::build_management_line(event);
    // Then 만든 줄은 예시의 .jsonl과 바이트까지 같다.
    check_that(line == expected + "\n");
    // And 줄에 ProcessID와 ProcessName 키가 없다.
    check_that(line.find("\"ProcessID\"") == std::string::npos);
    check_that(line.find("\"ProcessName\"") == std::string::npos);
}

} // namespace

// Scenario: RPC-001/S-19 관리 줄 코드를 함께 써도 LDAP 관리 줄 바이트는 그대로이다.
PURPLEX_TEST(shared_management_line_keeps_the_ldap_protection_added_bytes) {
    check_ldap_management_sample("protection-added");
}

// Scenario: RPC-001/S-19 관리 줄 코드를 함께 써도 LDAP 관리 줄 바이트는 그대로이다.
PURPLEX_TEST(shared_management_line_keeps_the_ldap_protection_removed_bytes) {
    check_ldap_management_sample("protection-removed");
}

// Scenario: RPC-001/S-19 관리 줄 코드를 함께 써도 LDAP 관리 줄 바이트는 그대로이다.
PURPLEX_TEST(shared_management_line_keeps_the_ldap_config_updated_bytes) {
    check_ldap_management_sample("config-updated");
}

// Scenario: RPC-001/S-19 관리 줄 코드를 함께 써도 LDAP 관리 줄 바이트는 그대로이다.
PURPLEX_TEST(shared_management_line_keeps_the_ldap_config_rejected_bytes) {
    check_ldap_management_sample("config-rejected");
}

// Scenario: LDAP-004/S-20 누적 수 보고 예시를 양쪽이 같게 만들고 읽는다.
PURPLEX_TEST(shared_management_line_builds_the_dll_counters_bytes) {
    check_ldap_management_sample("dll-counters");
}
