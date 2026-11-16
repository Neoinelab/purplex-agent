#include <cstdint>
#include <string>

#include "call_event_line.h"
#include "contract_samples.h"
#include "counter_change.h"
#include "event_fields.h"
#include "management_line.h"
#include "native_test.h"

namespace {

using purplex_hostkit::DllCounters;

constexpr DllCounters kNone{0, 0, 0, 0, 0};
constexpr DllCounters kTwoLost{0, 2, 0, 0, 0};
constexpr DllCounters kTwoLostOneFault{0, 2, 0, 0, 1};

// protection_added를 0밀리초에 보냈고 직전 보고가 at_ms에 sent 값으로 나갔다면(at_ms가 0이면 보낸 적 없음)
// now_ms에 current 값으로 보고할 때인가.
bool report_due(
        std::int64_t at_ms, const DllCounters& sent, std::int64_t now_ms, const DllCounters& current
) {
    purplex_rpc::CounterChangeSchedule schedule(0);
    if (at_ms > 0) {
        schedule.check(at_ms, sent);
    }
    return schedule.check(now_ms, current);
}


// 위와 같되 보고 주기를 interval_sec초로 정한 계산기다.
bool report_due_with_interval(
        std::int64_t interval_sec, std::int64_t at_ms, const DllCounters& sent, std::int64_t now_ms,
        const DllCounters& current
) {
    purplex_rpc::CounterChangeSchedule schedule(0);
    schedule.set_interval_ms(interval_sec * 1000);
    if (at_ms > 0) {
        schedule.check(at_ms, sent);
    }
    return schedule.check(now_ms, current);
}

} // namespace

// Scenario: RPC-003/S-50 보호 중에는 보고 주기(기본 30초)마다 확인하고 값이 바뀌었을 때만 보낸다.
PURPLEX_TEST(all_zero_values_are_not_reported_at_30000_ms) {
    check_that(!report_due(0, kNone, 30000, kNone));
}

// Scenario: RPC-003/S-50 보호 중에는 보고 주기(기본 30초)마다 확인하고 값이 바뀌었을 때만 보낸다.
PURPLEX_TEST(a_changed_value_is_not_reported_before_30000_ms) {
    check_that(!report_due(0, kNone, 29999, kTwoLost));
}

// Scenario: RPC-003/S-50 보호 중에는 보고 주기(기본 30초)마다 확인하고 값이 바뀌었을 때만 보낸다.
PURPLEX_TEST(a_changed_value_is_reported_at_30000_ms) {
    check_that(report_due(0, kNone, 30000, kTwoLost));
}

// Scenario: RPC-003/S-50 보호 중에는 보고 주기(기본 30초)마다 확인하고 값이 바뀌었을 때만 보낸다.
PURPLEX_TEST(an_unchanged_value_is_not_reported_again_at_60000_ms) {
    check_that(!report_due(30000, kTwoLost, 60000, kTwoLost));
}

// Scenario: RPC-003/S-50 보호 중에는 보고 주기(기본 30초)마다 확인하고 값이 바뀌었을 때만 보낸다.
PURPLEX_TEST(a_late_check_at_95000_ms_reports_a_changed_value_only_once) {
    purplex_rpc::CounterChangeSchedule schedule(0);
    check_that(schedule.check(30000, kTwoLost));
    check_that(schedule.check(95000, kTwoLostOneFault));
    check_that(!schedule.check(95001, kTwoLostOneFault));
}

// Scenario: RPC-003/S-49 RPC 누적 수 보고 예시를 양쪽이 같게 만들고 읽는다.
PURPLEX_TEST(dll_counters_sample_line_matches_byte_for_byte_with_process_info_after_action) {
    // Given contracts/rpc-event/dll-counters.jsonl과 dll-counters.fields.tsv.
    const rpc_test::FieldMap fields = rpc_test::read_fields("dll-counters");
    const std::string expected = contract_samples::read_text("rpc-event/dll-counters.jsonl");
    // When 네이티브가 필드 값으로 프로세스 정보가 있는 관리 줄을 만든다.
    const std::string line = purplex_hostkit::build_management_line(rpc_test::management_from(fields));
    // Then 네이티브가 만든 바이트는 .jsonl과 같고 ProcessID와 ProcessName은 Action 바로 뒤에 있다.
    check_that(line == expected + "\n");
    check_that(
            line.find("\"Action\":\"Allowed\",\"ProcessID\":1234,\"ProcessName\":\"spoolsv.exe\",") !=
            std::string::npos
    );
}

// Scenario: LDAP-005/S-14 RPC DLL은 설정한 주기로 확인하되 값이 바뀌었을 때만 보낸다.
PURPLEX_TEST(with_a_10_second_interval_all_zero_values_are_not_reported_at_10000_ms) {
    check_that(!report_due_with_interval(10, 0, kNone, 10000, kNone));
}

// Scenario: LDAP-005/S-14 RPC DLL은 설정한 주기로 확인하되 값이 바뀌었을 때만 보낸다.
PURPLEX_TEST(with_a_10_second_interval_a_changed_value_is_not_reported_at_9999_ms) {
    check_that(!report_due_with_interval(10, 0, kNone, 9999, kTwoLost));
}

// Scenario: LDAP-005/S-14 RPC DLL은 설정한 주기로 확인하되 값이 바뀌었을 때만 보낸다.
PURPLEX_TEST(with_a_10_second_interval_a_changed_value_is_reported_at_10000_ms) {
    check_that(report_due_with_interval(10, 0, kNone, 10000, kTwoLost));
}

// Scenario: LDAP-005/S-14 RPC DLL은 설정한 주기로 확인하되 값이 바뀌었을 때만 보낸다.
PURPLEX_TEST(with_a_10_second_interval_an_unchanged_value_is_not_reported_again_at_20000_ms) {
    check_that(!report_due_with_interval(10, 10000, kTwoLost, 20000, kTwoLost));
}

// Scenario: LDAP-005/S-14 RPC DLL은 설정한 주기로 확인하되 값이 바뀌었을 때만 보낸다.
PURPLEX_TEST(with_a_10_second_interval_a_late_check_at_45000_ms_reports_a_changed_value_only_once) {
    purplex_rpc::CounterChangeSchedule schedule(0);
    schedule.set_interval_ms(10000);
    check_that(schedule.check(10000, kTwoLost));
    check_that(schedule.check(45000, kTwoLostOneFault));
    check_that(!schedule.check(45001, kTwoLostOneFault));
}
