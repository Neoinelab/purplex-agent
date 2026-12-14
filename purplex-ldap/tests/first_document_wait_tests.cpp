// LDAP-003 BR-36: 첫 문서 대기 시간, 확인 간격, 시간 초과 사유 글자는 core 한 곳의 상수이고 예시 파일과 같다.
#include <string>

#include "event_fields.h"
#include "first_document_wait.h"
#include "native_test.h"

// Scenario: LDAP-003/S-22 첫 문서 대기 값과 시간 초과 사유는 core 한 곳에 정해진 값이다.
PURPLEX_TEST(the_first_document_wait_is_10000_ms_with_a_50_ms_poll) {
    // Given core의 첫 문서 대기 상수를 읽으면,
    // Then 대기 시간은 10000밀리초이고 확인 간격은 50밀리초이다.
    check_that(purplex_ldap::kFirstDocumentWaitMs == 10000);
    check_that(purplex_ldap::kFirstDocumentPollMs == 50);
}

// Scenario: LDAP-003/S-22 첫 문서 대기 값과 시간 초과 사유는 core 한 곳에 정해진 값이다.
PURPLEX_TEST(the_first_document_timeout_reason_is_exactly_the_10_second_text) {
    // Then 사유 글자는 정확히 10초 문구이다.
    check_that(std::string(purplex_ldap::kFirstDocumentTimeoutReason) == "첫 후킹 설정 문서 대기 시간 초과 (10초)");
}

// Scenario: PORTAL-004/S-40 해제 사유 예시 파일을 네이티브와 에이전트가 함께 읽는다.
PURPLEX_TEST(the_core_timeout_reason_equals_the_reason_of_the_shared_sample_file) {
    // Given 예시 파일 protection-removed-timeout의 Reason 필드가 있다.
    const auto fields = ldap_test::read_fields("protection-removed-timeout");
    // Then core의 시간 초과 사유 상수는 그 Reason과 바이트까지 같다.
    check_that(std::string(purplex_ldap::kFirstDocumentTimeoutReason) == fields.at("Reason"));
}
