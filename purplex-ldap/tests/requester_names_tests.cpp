#include "native_test.h"
#include "requester_names.h"
#include "event_queue.h"

namespace {
// Scenario: LDAP-003/S-09 이름 캐시는 조회 전 SID를 쓰고 큐 상한 변경은 새 이벤트에 적용한다.
PURPLEX_TEST(requester_name_lookup_is_deferred_and_negative_results_are_cached) {
    purplex_ldap::ActiveReaders readers;
    purplex_ldap::RequesterNames names(readers);
    {
        purplex_ldap::ActiveReaders::Pin pin(readers);
        check_that(names.name_or_sid("S-1-5-21-123") == "S-1-5-21-123");
    }
    check_that(names.pending() != nullptr);
    check_that(*names.pending() == "S-1-5-21-123");
    names.complete("S-1-5-21-123", "CORP\\alice");
    {
        purplex_ldap::ActiveReaders::Pin pin(readers);
        check_that(names.name_or_sid("S-1-5-21-123") == "CORP\\alice");
        check_that(names.name_or_sid("S-1-5-21-124") == "S-1-5-21-124");
    }
    names.complete("S-1-5-21-124", {});
    check_that(!names.needs_lookup("S-1-5-21-124"));
    check_that(names.pending() == nullptr);
}

// Scenario: LDAP-003/S-09 이름 캐시는 조회 전 SID를 쓰고 큐 상한 변경은 새 이벤트에 적용한다.
PURPLEX_TEST(lower_event_limit_never_discards_already_queued_lines) {
    purplex_hostkit::EventQueue queue({4, 1024, 2});
    check_that(queue.push("one\n") == purplex_hostkit::PushResult::accepted);
    check_that(queue.push("two\n") == purplex_hostkit::PushResult::accepted);
    queue.set_line_limit(1);
    check_that(queue.push("three\n") == purplex_hostkit::PushResult::dropped);
    check_that(queue.peek() == "one\n"); queue.pop();
    check_that(queue.peek() == "two\n"); queue.pop();
    queue.set_line_limit(5);
    check_that(queue.push("next\n") == purplex_hostkit::PushResult::accepted);
}
} // namespace
