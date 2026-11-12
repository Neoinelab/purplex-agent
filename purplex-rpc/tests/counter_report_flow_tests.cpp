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

} // namespace

// Scenario: RPC-003/S-50 보호 중에는 60초마다 확인하고 값이 바뀌었을 때만 보낸다.
PURPLEX_TEST(all_zero_values_are_not_reported_at_60000_ms) {
    check_that(!report_due(0, kNone, 60000, kNone));
}

// Scenario: RPC-003/S-50 보호 중에는 60초마다 확인하고 값이 바뀌었을 때만 보낸다.
PURPLEX_TEST(a_changed_value_is_not_reported_before_60000_ms) {
    check_that(!report_due(0, kNone, 59999, kTwoLost));
}

// Scenario: RPC-003/S-50 보호 중에는 60초마다 확인하고 값이 바뀌었을 때만 보낸다.
PURPLEX_TEST(a_changed_value_is_reported_at_60000_ms) {
    check_that(report_due(0, kNone, 60000, kTwoLost));
}

// Scenario: RPC-003/S-50 보호 중에는 60초마다 확인하고 값이 바뀌었을 때만 보낸다.
PURPLEX_TEST(an_unchanged_value_is_not_reported_again_at_120000_ms) {
    check_that(!report_due(60000, kTwoLost, 120000, kTwoLost));
}

// Scenario: RPC-003/S-50 보호 중에는 60초마다 확인하고 값이 바뀌었을 때만 보낸다.
PURPLEX_TEST(a_late_check_at_185000_ms_reports_a_changed_value_only_once) {
    purplex_rpc::CounterChangeSchedule schedule(0);
    check_that(schedule.check(60000, kTwoLost));
    check_that(schedule.check(185000, kTwoLostOneFault));
    check_that(!schedule.check(185001, kTwoLostOneFault));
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
