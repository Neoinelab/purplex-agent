#include <cstdint>
#include <string>
#include <vector>

#include "counter_report.h"
#include "event_stamp.h"
#include "management_line.h"
#include "native_test.h"

namespace {

class StepClock : public purplex_hostkit::UnixClock {
  public:
    std::int64_t now_unix_ms() const override {
        return 1700000000000;
    }
};

std::int64_t number_after(const std::string& line, const std::string& key) {
    const std::string head = "\"" + key + "\":";
    const std::size_t from = line.find(head);
    return from == std::string::npos ? -1 : std::stoll(line.substr(from + head.size()));
}

bool has(const std::string& line, const std::string& piece) {
    return line.find(piece) != std::string::npos;
}

void check_removal_pair(const std::string& reason) {
    // Given 누적 수 (0, 3, 1, 0, 2)와 프로세스 번호 812, 실행 파일 이름 lsass.exe.
    StepClock clock;
    purplex_hostkit::EventStamper stamper(clock);
    purplex_hostkit::RemovalReport report;
    report.counters = purplex_hostkit::DllCounters{0, 3, 1, 0, 2};
    report.reason = reason;
    report.process = purplex_hostkit::ProcessStamp{812, "lsass.exe"};
    // When 그 사유로 보호 해제 알림 줄들을 만든다.
    const std::vector<std::string> lines = purplex_hostkit::build_removal_lines(report, stamper);
    // Then 줄은 두 개이고 첫 줄은 프로세스 정보가 든 dll_counters이다.
    check_that(lines.size() == 2);
    check_that(has(lines[0], "\"Operation\":\"dll_counters\""));
    check_that(has(lines[0], "\"ProcessID\":812,\"ProcessName\":\"lsass.exe\""));
    check_that(number_after(lines[0], "ConnectionsDropped") == 0);
    check_that(number_after(lines[0], "EventsLost") == 3);
    check_that(number_after(lines[0], "OtherLost") == 1);
    check_that(number_after(lines[0], "DiagnosticsLost") == 0);
    check_that(number_after(lines[0], "FaultsCaught") == 2);
    // And 둘째 줄은 같은 프로세스 정보와 사유를 담은 protection_removed이다.
    check_that(has(lines[1], "\"Operation\":\"protection_removed\""));
    check_that(has(lines[1], "\"ProcessID\":812,\"ProcessName\":\"lsass.exe\""));
    check_that(has(lines[1], "\"Reason\":\"" + reason + "\""));
    // And 첫 줄의 번호가 둘째 줄보다 1 작다.
    check_that(number_after(lines[0], "NativeEventId") + 1 == number_after(lines[1], "NativeEventId"));
}

} // namespace

// Scenario: RPC-003/S-51 보호 해제 알림 바로 앞에 프로세스 정보가 든 누적 수 보고를 둔다.
PURPLEX_TEST(first_document_timeout_reason_gets_a_counters_line_with_process_info_before_it) {
    check_removal_pair("첫 RPC 규칙 문서 대기 시간 초과 (25초)");
}

// Scenario: RPC-003/S-51 보호 해제 알림 바로 앞에 프로세스 정보가 든 누적 수 보고를 둔다.
PURPLEX_TEST(rules_dll_failure_reason_gets_a_counters_line_with_process_info_before_it) {
    check_removal_pair("규칙 DLL을 준비하지 못했습니다");
}

// Scenario: RPC-003/S-51 보호 해제 알림 바로 앞에 프로세스 정보가 든 누적 수 보고를 둔다.
PURPLEX_TEST(hook_failure_reason_gets_a_counters_line_with_process_info_before_it) {
    check_removal_pair("후킹을 시작하지 못했습니다");
}
