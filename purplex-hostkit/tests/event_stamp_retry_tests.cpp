#include <cstdint>
#include <string>

#include "event_queue.h"
#include "event_stamp.h"
#include "fake_clock.h"
#include "native_test.h"
#include "retry_backoff.h"

namespace {

std::uint32_t delay_after_failures(int failures) {
    purplex_hostkit::RetryBackoff backoff;
    for (int count = 0; count < failures; ++count) {
        backoff.record_failure();
    }
    return backoff.next_delay_ms();
}

} // namespace

// Scenario: LDAP-001/S-30 번호와 시각은 넣기 전에 찍히고 재전송해도 같다.
PURPLEX_TEST(event_id_and_time_are_stamped_before_queuing_and_stay_the_same_when_peeked_again) {
    // Given Fake 시계가 1700000000123을 돌려준다.
    hostkit_test::FakeClock clock(1700000000123);
    purplex_hostkit::EventStamper stamper(clock);
    purplex_hostkit::EventQueue queue(purplex_hostkit::EventQueueLimits{});
    // When 이벤트 둘을 찍고 시계를 옮긴 뒤 첫 줄을 다시 본다.
    for (int count = 0; count < 2; ++count) {
        const purplex_hostkit::EventStamp stamp = stamper.next();
        queue.push("id=" + std::to_string(stamp.event_id) + ",time=" + std::to_string(stamp.timestamp_ms));
    }
    clock.set(1700000099999);
    const std::optional<std::string> first = queue.peek();
    queue.pop();
    const std::optional<std::string> second = queue.peek();
    // Then 번호는 1과 2이고 첫 줄의 시각은 처음 찍은 값이다.
    check_that(first == std::optional<std::string>("id=1,time=1700000000123"));
    check_that(second == std::optional<std::string>("id=2,time=1700000000123"));
}

// Scenario: LDAP-001/S-31 재시도 간격은 두 배로 늘어 3초에서 멈춘다.
PURPLEX_TEST(first_failure_waits_100_ms) {
    check_that(delay_after_failures(1) == 100);
}

// Scenario: LDAP-001/S-31 재시도 간격은 두 배로 늘어 3초에서 멈춘다.
PURPLEX_TEST(second_failure_waits_200_ms) {
    check_that(delay_after_failures(2) == 200);
}

// Scenario: LDAP-001/S-31 재시도 간격은 두 배로 늘어 3초에서 멈춘다.
PURPLEX_TEST(third_failure_waits_400_ms) {
    check_that(delay_after_failures(3) == 400);
}

// Scenario: LDAP-001/S-31 재시도 간격은 두 배로 늘어 3초에서 멈춘다.
PURPLEX_TEST(fourth_failure_waits_800_ms) {
    check_that(delay_after_failures(4) == 800);
}

// Scenario: LDAP-001/S-31 재시도 간격은 두 배로 늘어 3초에서 멈춘다.
PURPLEX_TEST(fifth_failure_waits_1600_ms) {
    check_that(delay_after_failures(5) == 1600);
}

// Scenario: LDAP-001/S-31 재시도 간격은 두 배로 늘어 3초에서 멈춘다.
PURPLEX_TEST(sixth_failure_is_capped_at_3000_ms) {
    check_that(delay_after_failures(6) == 3000);
}

// Scenario: LDAP-001/S-31 재시도 간격은 두 배로 늘어 3초에서 멈춘다.
PURPLEX_TEST(seventh_failure_stays_at_3000_ms) {
    check_that(delay_after_failures(7) == 3000);
}

// Scenario: LDAP-001/S-31 재시도 간격은 두 배로 늘어 3초에서 멈춘다.
PURPLEX_TEST(a_success_resets_the_delay_to_100_ms) {
    // Given 재시도 계산기에서 실패 5번 뒤 성공이 있었다.
    purplex_hostkit::RetryBackoff backoff;
    for (int count = 0; count < 5; ++count) {
        backoff.record_failure();
    }
    backoff.record_success();
    // When 실패 1번 뒤에 다음 간격을 묻는다.
    backoff.record_failure();
    // Then 간격은 100밀리초이다.
    check_that(backoff.next_delay_ms() == 100);
}
