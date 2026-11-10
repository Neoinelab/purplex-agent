#include "native_test.h"
#include "diagnostic_journal.h"
#include <vector>

namespace {
class RecordingDiagnostics : public purplex_ldap::DiagnosticOutput {
  public:
    bool append(std::string_view path, std::string_view line) override {
        paths.emplace_back(path); lines.emplace_back(line); return succeeds;
    }
    std::vector<std::string> paths;
    std::vector<std::string> lines;
    bool succeeds = true;
};

// Scenario: LDAP-003/S-15 설정을 끈 요청은 진단을 만들지 않고 켠 요청은 생성 당시 경로를 쓴다.
PURPLEX_TEST(diagnostics_follow_enabled_policy_and_captured_destination) {
    purplex_ldap::DiagnosticJournal journal;
    purplex_ldap::RequestEvent event;
    event.operation = "search"; event.action = "Blocked"; event.filter = "(cn=alice)";
    event.matched_rule_json = "do not dump event queue contents";
    journal.record({false, "off.log"}, event);
    journal.record({true, "first.log"}, event);
    journal.record({false, "off-again.log"}, event);
    journal.record({true, "second.log"}, event);
    RecordingDiagnostics output;
    check_that(journal.drain_one(output));
    check_that(journal.drain_one(output));
    check_that(!journal.drain_one(output));
    check_that(output.paths == std::vector<std::string>({"first.log", "second.log"}));
    check_that(output.lines[0].find("(cn=alice)") != std::string::npos);
    check_that(output.lines[0].find("Blocked") != std::string::npos);
    check_that(output.lines[0].find(event.matched_rule_json) == std::string::npos);
    check_that(output.lines[0].back() == '\n');
    check_that(journal.lost_count() == 0);
}

// Scenario: LDAP-003/S-15 큐 초과와 파일 쓰기 실패는 진단만 버린다.
PURPLEX_TEST(diagnostics_bound_backlog_and_count_write_failures) {
    purplex_ldap::DiagnosticJournal journal;
    purplex_ldap::RequestEvent event;
    event.operation = "compare";
    for (int at = 0; at < 1025; ++at) { journal.record({true, "test.log"}, event); }
    check_that(journal.line_count() == 1024);
    check_that(journal.lost_count() == 1);
    RecordingDiagnostics output;
    output.succeeds = false;
    check_that(journal.drain_one(output));
    check_that(journal.line_count() == 1023);
    check_that(journal.lost_count() == 2);
}

// Scenario: LDAP-003/S-15 줄과 바이트 상한도 건수와 별도로 적용한다.
PURPLEX_TEST(diagnostics_bound_line_path_and_total_bytes) {
    purplex_ldap::DiagnosticJournal journal;
    purplex_ldap::RequestEvent event;
    event.filter.assign(65537, 'x');
    journal.record({true, "test.log"}, event);
    check_that(journal.line_count() == 0);
    check_that(journal.lost_count() == 1);
    event.filter.clear();
    const std::string too_long(32769, 'x');
    journal.record({true, too_long}, event);
    check_that(journal.line_count() == 0);
    check_that(journal.lost_count() == 2);
    const std::string long_path(32768, 'x');
    for (int at = 0; at < 100; ++at) { journal.record({true, long_path}, event); }
    check_that(journal.line_count() < 32);
    check_that(journal.line_count() > 0);
    check_that(journal.lost_count() > 2);
}
} // namespace
