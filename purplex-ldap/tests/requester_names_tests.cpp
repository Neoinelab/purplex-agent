#include "native_test.h"
#include "requester_names.h"
#include "event_queue.h"
#include <stdexcept>

namespace {
// Scenario: LDAP-003/S-09 이름 캐시는 조회 전 SID를 쓰고 큐 상한 변경은 새 이벤트에 적용한다.
PURPLEX_TEST(requester_name_lookup_is_deferred_and_negative_results_are_cached) {
    purplex_hostkit::ActiveReaders readers;
    purplex_ldap::RequesterNames names(readers);
    {
        purplex_hostkit::ActiveReaders::Pin pin(readers);
        check_that(names.name_or_sid("S-1-5-21-123") == "S-1-5-21-123");
    }
    check_that(names.pending() != nullptr);
    check_that(*names.pending() == "S-1-5-21-123");
    names.complete("S-1-5-21-123", "CORP\\alice");
    {
        purplex_hostkit::ActiveReaders::Pin pin(readers);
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
// Scenario: LDAP-003/S-20 계정 이름 조회 하나가 예외로 끝나도 다음 예약 조회는 진행된다.
PURPLEX_TEST(failed_lookup_leaves_queue_and_next_lookup_fills_cache) {
    purplex_hostkit::ActiveReaders readers;
    purplex_ldap::RequesterNames names(readers);
    {
        purplex_hostkit::ActiveReaders::Pin pin(readers);
        names.name_or_sid("S-1-5-21-1");
        names.name_or_sid("S-1-5-21-2");
    }
    bool thrown = false;
    try {
        names.resolve_next([](const std::string&) -> std::string { throw std::runtime_error("lookup failed"); });
    } catch (const std::runtime_error&) { thrown = true; }
    check_that(thrown);
    check_that(names.resolve_next([](const std::string&) { return std::string("CORP-bob"); }));
    purplex_hostkit::ActiveReaders::Pin pin(readers);
    check_that(names.name_or_sid("S-1-5-21-2") == "CORP-bob");
    check_that(names.name_or_sid("S-1-5-21-1") == "S-1-5-21-1");
    check_that(names.pending() != nullptr);
    check_that(*names.pending() == "S-1-5-21-1");
}
} // namespace
