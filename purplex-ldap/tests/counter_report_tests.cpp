#include <cstdint>
#include <string>
#include <vector>

#include "counter_report.h"
#include "event_queue.h"
#include "event_stamp.h"
#include "native_test.h"

namespace {

using purplex_hostkit::CounterReportSchedule;

class StepClock : public purplex_hostkit::UnixClock {
  public:
    std::int64_t now_unix_ms() const override { return 1700000000000; }
};

// 보호 시작을 0밀리초에 알렸고 직전 보고가 last_ms(음수면 아직 없음)일 때 now_ms에 보고할 때인가.
bool due(std::int64_t last_ms, std::int64_t now_ms) {
    CounterReportSchedule schedule(0);
    if (last_ms >= 0) {
        schedule.reported(last_ms);
    }
    return schedule.due(now_ms);
}

// 줄 안에서 "<키>":숫자 의 숫자를 읽는다. 키가 없으면 -1이다.
std::int64_t number_after(const std::string& line, const std::string& key) {
    const std::string head = "\"" + key + "\":";
    const std::size_t from = line.find(head);
    return from == std::string::npos ? -1 : std::stoll(line.substr(from + head.size()));
}

std::vector<std::string> removal_lines(const std::string& reason) {
    StepClock clock;
    purplex_hostkit::EventStamper stamper(clock);
    return purplex_hostkit::build_removal_lines(purplex_hostkit::DllCounters{1, 0, 0, 0, 2}, reason, stamper);
}

void check_removal_pair(const std::string& reason) {
    const std::vector<std::string> lines = removal_lines(reason);
    check_that(lines.size() == 2);
    // 첫 줄은 누적 수 보고이고 값은 (1, 0, 0, 0, 2)다.
    check_that(lines[0].find("\"Operation\":\"dll_counters\"") != std::string::npos);
    check_that(number_after(lines[0], "ConnectionsDropped") == 1);
    check_that(number_after(lines[0], "EventsLost") == 0);
    check_that(number_after(lines[0], "OtherLost") == 0);
    check_that(number_after(lines[0], "DiagnosticsLost") == 0);
    check_that(number_after(lines[0], "FaultsCaught") == 2);
    // 둘째 줄은 같은 사유의 보호 해제 알림이다.
    check_that(lines[1].find("\"Operation\":\"protection_removed\"") != std::string::npos);
    check_that(lines[1].find("\"Reason\":\"" + reason + "\"") != std::string::npos);
    // 첫 줄의 번호가 둘째 줄보다 1 작다.
    check_that(number_after(lines[0], "NativeEventId") + 1 == number_after(lines[1], "NativeEventId"));
}

} // namespace

// Scenario: LDAP-004/S-21 보호를 시작한 뒤 보고 주기(기본 30초)마다 한 번 보고하고 밀린 주기는 몰아서 보내지 않는다.
PURPLEX_TEST(no_report_is_due_at_29999_ms_after_protection_added) {
    check_that(!due(-1, 29999));
}

// Scenario: LDAP-004/S-21 보호를 시작한 뒤 보고 주기(기본 30초)마다 한 번 보고하고 밀린 주기는 몰아서 보내지 않는다.
PURPLEX_TEST(the_first_report_is_due_at_30000_ms_after_protection_added) {
    check_that(due(-1, 30000));
}

// Scenario: LDAP-004/S-21 보호를 시작한 뒤 보고 주기(기본 30초)마다 한 번 보고하고 밀린 주기는 몰아서 보내지 않는다.
PURPLEX_TEST(no_report_is_due_at_59999_ms_after_a_report_at_30000_ms) {
    check_that(!due(30000, 59999));
}

// Scenario: LDAP-004/S-21 보호를 시작한 뒤 보고 주기(기본 30초)마다 한 번 보고하고 밀린 주기는 몰아서 보내지 않는다.
PURPLEX_TEST(a_late_check_at_65000_ms_is_due_once) {
    check_that(due(30000, 65000));
}

// Scenario: LDAP-004/S-21 보호를 시작한 뒤 보고 주기(기본 30초)마다 한 번 보고하고 밀린 주기는 몰아서 보내지 않는다.
PURPLEX_TEST(the_report_after_a_late_one_at_65000_ms_is_not_due_at_94999_ms) {
    check_that(!due(65000, 94999));
}

// Scenario: LDAP-004/S-21 보호를 시작한 뒤 보고 주기(기본 30초)마다 한 번 보고하고 밀린 주기는 몰아서 보내지 않는다.
PURPLEX_TEST(the_report_after_a_late_one_at_65000_ms_is_due_at_95000_ms) {
    check_that(due(65000, 95000));
}

// Scenario: LDAP-004/S-22 보호 해제 알림 바로 앞에 누적 수 보고를 둔다.
PURPLEX_TEST(removal_by_signal_puts_dll_counters_right_before_protection_removed) {
    check_removal_pair("제거 신호 또는 DLL 작업 종료");
}

// Scenario: LDAP-004/S-22 보호 해제 알림 바로 앞에 누적 수 보고를 둔다.
PURPLEX_TEST(giving_up_the_unhook_puts_dll_counters_right_before_protection_removed) {
    check_removal_pair("후킹을 10초 안에 풀지 못해 DLL을 남겨 둡니다");
}

// Scenario: LDAP-004/S-22 보호 해제 알림 바로 앞에 누적 수 보고를 둔다.
PURPLEX_TEST(a_first_document_timeout_puts_dll_counters_right_before_protection_removed) {
    check_removal_pair("첫 후킹 설정 문서 대기 시간 초과 (25초)");
}

// Scenario: LDAP-004/S-26 큐 줄 수 설정값 때문에 버린 일반 줄은 EventsLost로 센다.
PURPLEX_TEST(general_lines_dropped_by_the_line_limit_are_counted_as_events_lost_only) {
    purplex_hostkit::EventQueue queue(purplex_hostkit::EventQueueLimits{});
    queue.set_line_limit(1);
    check_that(queue.push("first\n") == purplex_hostkit::PushResult::accepted);
    check_that(queue.push("second\n") == purplex_hostkit::PushResult::dropped);
    check_that(queue.push("third\n") == purplex_hostkit::PushResult::dropped);
    check_that(queue.line_count() == 1);
    // EventsLost의 원천은 일반 줄 유실이고, 관리 줄 유실은 OtherLost 쪽이라 섞이지 않는다.
    check_that(queue.general_lost_count() == 2);
    check_that(queue.management_lost_count() == 0);
}
