// 에이전트가 해제 사유 글자로 다시 주입할지 정하므로 core 상수가 예시 파일과 같아야 한다.
#include <string>

#include "event_fields.h"
#include "first_document_wait.h"
#include "native_test.h"
#include "release_reasons.h"

PURPLEX_TEST(release_reason_constants_equal_the_shared_sample_file) {
    const auto fields = ldap_test::read_fields("release-reasons");
    check_that(fields.size() == 5);
    check_that(fields.at("first_document_timeout") == purplex_ldap::kFirstDocumentTimeoutReason);
    check_that(fields.at("attach_failed") == purplex_ldap::kAttachFailedReason);
    check_that(fields.at("worker_fault") == purplex_ldap::kWorkerFaultReason);
    check_that(fields.at("finished") == purplex_ldap::kFinishedReason);
    check_that(fields.at("hooks_left") == purplex_ldap::kHooksLeftReason);
}
