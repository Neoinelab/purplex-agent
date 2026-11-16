// LDAP-005 누적 수 보고 시각 계산: 기본 30초, 설정한 주기, 주기가 바뀔 때. 계산만 하는 순수 코드라 시각은 숫자로 넘긴다.
#include <cstdint>

#include "counter_report.h"
#include "native_test.h"

namespace {

using purplex_hostkit::CounterReportSchedule;

constexpr std::int64_t kNoReport = -1;

// 보호 시작을 0밀리초에 알렸고 직전 확인이 last_ms(kNoReport면 아직 없음)일 때의 계산기다. 주기는 바꾸지 않은 기본값이다.
CounterReportSchedule schedule_after(std::int64_t last_ms) {
    CounterReportSchedule schedule(0);
    if (last_ms != kNoReport) {
        schedule.reported(last_ms);
    }
    return schedule;
}

// 같은 계산기에 주기를 interval_sec초로 정해 준다.
CounterReportSchedule schedule_after_with_interval(std::int64_t last_ms, std::int64_t interval_sec) {
    CounterReportSchedule schedule = schedule_after(last_ms);
    schedule.set_interval_ms(interval_sec * 1000);
    return schedule;
}

// 보호 시작 0밀리초, 아직 확인한 적 없고 주기 30초에서 new_sec초로 바꾼 뒤 now_ms에 확인할 때인가. 기준 시각은 건드리지 않으므로 바꾼 시각은 필요 없다.
bool due_after_interval_change(std::int64_t new_sec, std::int64_t now_ms) {
    CounterReportSchedule schedule(0);
    schedule.set_interval_ms(new_sec * 1000);
    return schedule.due(now_ms);
}

} // namespace

// Scenario: LDAP-005/S-11 기본 보고 주기 30초로 확인하고 밀린 주기는 몰아서 보내지 않는다.
PURPLEX_TEST(the_default_interval_is_30000_ms) {
    check_that(purplex_hostkit::kDefaultCounterReportIntervalMs == 30000);
}

// Scenario: LDAP-005/S-11 기본 보고 주기 30초로 확인하고 밀린 주기는 몰아서 보내지 않는다.
PURPLEX_TEST(with_the_default_interval_no_check_is_due_at_29999_ms) {
    check_that(!schedule_after(kNoReport).due(29999));
}

// Scenario: LDAP-005/S-11 기본 보고 주기 30초로 확인하고 밀린 주기는 몰아서 보내지 않는다.
PURPLEX_TEST(with_the_default_interval_the_first_check_is_due_at_30000_ms) {
    check_that(schedule_after(kNoReport).due(30000));
}

// Scenario: LDAP-005/S-11 기본 보고 주기 30초로 확인하고 밀린 주기는 몰아서 보내지 않는다.
PURPLEX_TEST(with_the_default_interval_no_check_is_due_at_59999_ms_after_a_check_at_30000_ms) {
    check_that(!schedule_after(30000).due(59999));
}

// Scenario: LDAP-005/S-11 기본 보고 주기 30초로 확인하고 밀린 주기는 몰아서 보내지 않는다.
PURPLEX_TEST(with_the_default_interval_a_late_check_at_65000_ms_is_due_once) {
    check_that(schedule_after(30000).due(65000));
}

// Scenario: LDAP-005/S-11 기본 보고 주기 30초로 확인하고 밀린 주기는 몰아서 보내지 않는다.
PURPLEX_TEST(with_the_default_interval_no_check_is_due_at_94999_ms_after_a_late_check_at_65000_ms) {
    check_that(!schedule_after(65000).due(94999));
}

// Scenario: LDAP-005/S-11 기본 보고 주기 30초로 확인하고 밀린 주기는 몰아서 보내지 않는다.
PURPLEX_TEST(with_the_default_interval_the_check_after_a_late_one_is_due_at_95000_ms) {
    check_that(schedule_after(65000).due(95000));
}

// Scenario: LDAP-005/S-12 설정한 보고 주기 10초로 확인한다.
PURPLEX_TEST(with_a_10_second_interval_no_check_is_due_at_0_ms_and_the_wait_is_10000_ms) {
    const CounterReportSchedule schedule = schedule_after_with_interval(kNoReport, 10);
    check_that(!schedule.due(0));
    check_that(schedule.wait_ms(0) == 10000);
}

// Scenario: LDAP-005/S-12 설정한 보고 주기 10초로 확인한다.
PURPLEX_TEST(with_a_10_second_interval_no_check_is_due_at_9999_ms_and_the_wait_is_1_ms) {
    const CounterReportSchedule schedule = schedule_after_with_interval(kNoReport, 10);
    check_that(!schedule.due(9999));
    check_that(schedule.wait_ms(9999) == 1);
}

// Scenario: LDAP-005/S-12 설정한 보고 주기 10초로 확인한다.
PURPLEX_TEST(with_a_10_second_interval_the_first_check_is_due_at_10000_ms_with_no_wait) {
    const CounterReportSchedule schedule = schedule_after_with_interval(kNoReport, 10);
    check_that(schedule.due(10000));
    check_that(schedule.wait_ms(10000) == 0);
}

// Scenario: LDAP-005/S-12 설정한 보고 주기 10초로 확인한다.
PURPLEX_TEST(with_a_10_second_interval_no_check_is_due_at_19999_ms_after_a_check_at_10000_ms) {
    const CounterReportSchedule schedule = schedule_after_with_interval(10000, 10);
    check_that(!schedule.due(19999));
    check_that(schedule.wait_ms(19999) == 1);
}

// Scenario: LDAP-005/S-12 설정한 보고 주기 10초로 확인한다.
PURPLEX_TEST(with_a_10_second_interval_a_late_check_at_35000_ms_is_due_with_no_wait) {
    const CounterReportSchedule schedule = schedule_after_with_interval(10000, 10);
    check_that(schedule.due(35000));
    check_that(schedule.wait_ms(35000) == 0);
}

// Scenario: LDAP-005/S-13 보고 주기가 바뀌면 기준 시각은 그대로 두고 다음 확인부터 새 주기를 쓴다.
PURPLEX_TEST(changing_to_10_seconds_at_5000_ms_is_not_due_at_9999_ms) {
    check_that(!due_after_interval_change(10, 9999));
}

// Scenario: LDAP-005/S-13 보고 주기가 바뀌면 기준 시각은 그대로 두고 다음 확인부터 새 주기를 쓴다.
PURPLEX_TEST(changing_to_10_seconds_at_5000_ms_is_due_at_10000_ms) {
    check_that(due_after_interval_change(10, 10000));
}

// Scenario: LDAP-005/S-13 보고 주기가 바뀌면 기준 시각은 그대로 두고 다음 확인부터 새 주기를 쓴다.
PURPLEX_TEST(changing_to_10_seconds_at_15000_ms_is_already_due_at_15000_ms) {
    check_that(due_after_interval_change(10, 15000));
}

// Scenario: LDAP-005/S-13 보고 주기가 바뀌면 기준 시각은 그대로 두고 다음 확인부터 새 주기를 쓴다.
PURPLEX_TEST(changing_to_10_seconds_at_15000_ms_makes_the_next_check_due_at_25000_ms) {
    // 15000밀리초에 한 번 확인하면 기준이 그때로 옮겨지고 다음은 10초 뒤다.
    CounterReportSchedule schedule(0);
    schedule.set_interval_ms(10000);
    schedule.reported(15000);
    check_that(!schedule.due(24999));
    check_that(schedule.due(25000));
}

// Scenario: LDAP-005/S-13 보고 주기가 바뀌면 기준 시각은 그대로 두고 다음 확인부터 새 주기를 쓴다.
PURPLEX_TEST(changing_to_60_seconds_at_20000_ms_is_not_due_at_30000_ms) {
    check_that(!due_after_interval_change(60, 30000));
}

// Scenario: LDAP-005/S-13 보고 주기가 바뀌면 기준 시각은 그대로 두고 다음 확인부터 새 주기를 쓴다.
PURPLEX_TEST(changing_to_60_seconds_at_20000_ms_is_not_due_at_59999_ms) {
    check_that(!due_after_interval_change(60, 59999));
}

// Scenario: LDAP-005/S-13 보고 주기가 바뀌면 기준 시각은 그대로 두고 다음 확인부터 새 주기를 쓴다.
PURPLEX_TEST(changing_to_60_seconds_at_20000_ms_is_due_at_60000_ms) {
    check_that(due_after_interval_change(60, 60000));
}
