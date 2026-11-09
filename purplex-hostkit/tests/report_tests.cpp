#include <cstdlib>
#include <filesystem>
#include <fstream>
#include <iterator>
#include <sstream>
#include <string>
#include <vector>

#include "contract_samples.h"
#include "native_test.h"
#include "temp_tree.h"

namespace {

constexpr const char* kReportVariable = "PURPLEX_TEST_REPORT";

// 환경 변수를 정한 값으로 두고, 끝나면 지웁니다. 빈 값을 주면 변수가 없는 상태가 됩니다.
class ReportVariable {
  public:
    explicit ReportVariable(const std::string& value) {
        _putenv_s(kReportVariable, value.c_str());
    }
    ReportVariable(const ReportVariable&) = delete;
    ReportVariable& operator=(const ReportVariable&) = delete;
    ~ReportVariable() {
        _putenv_s(kReportVariable, "");
    }
};

void passing_body() {
    check_that(true);
}

void failing_body() {
    check_that(false);
}

// 안쪽에서 돌린 케이스의 실패 수가 바깥 테스트의 판정에 섞이지 않게 되돌립니다.
int run_nested(const std::vector<purplex_test::TestCase>& cases, std::ostream& console) {
    const int failures_before = purplex_test::run_state().failures_in_current_test;
    const int code = purplex_test::run_cases(cases, console);
    purplex_test::run_state().failures_in_current_test = failures_before;
    return code;
}

std::string read_all_bytes(const std::filesystem::path& path) {
    std::ifstream stream(path, std::ios::binary);
    return std::string(std::istreambuf_iterator<char>(stream), std::istreambuf_iterator<char>());
}

} // namespace

// Scenario: HAR-002/S-27 네이티브 케이스 결과 줄은 계약 예시와 글자까지 같다.
PURPLEX_TEST(report_lines_equal_the_contract_sample_character_for_character) {
    // Given 예시 파일의 각 줄과 같은 값의 케이스 결과. 세 번째 message에는 큰따옴표와 역슬래시가 있다.
    const std::string sample = contract_samples::read_text("test-report/cases.jsonl");
    const std::vector<purplex_test::CaseReport> reports{
            {"symbol_server_answers", purplex_test::CaseStatus::pass, 340, ""},
            {"collector_accepts_event",
             purplex_test::CaseStatus::skip,
             0,
             "[integration-skip] 설정 값이 없습니다: collector.url (PURPLEX_IT_COLLECTOR_URL)"},
            {"portal_returns_rules",
             purplex_test::CaseStatus::fail,
             1200,
             "check failed: portal_tests.cpp(42): path == \"C:\\temp\""},
    };
    // When
    std::string made;
    for (const purplex_test::CaseReport& report : reports) {
        if (!made.empty()) {
            made += '\n';
        }
        made += purplex_test::format_report_line(report);
    }
    // Then 만든 줄은 예시와 같고, 필드 순서는 name, status, elapsedMs, message이다.
    check_that(made == sample);
    const std::string first = purplex_test::format_report_line(reports.front());
    const std::size_t name_at = first.find("\"name\"");
    const std::size_t status_at = first.find("\"status\"");
    const std::size_t elapsed_at = first.find("\"elapsedMs\"");
    const std::size_t message_at = first.find("\"message\"");
    check_that(name_at < status_at);
    check_that(status_at < elapsed_at);
    check_that(elapsed_at < message_at);
}

// Scenario: HAR-002/S-45 환경 변수가 있으면 케이스마다 결과 한 줄을 쓴다.
PURPLEX_TEST(report_variable_makes_the_run_write_one_line_per_case) {
    // Given 쓸 수 있는 파일 경로를 가리키는 PURPLEX_TEST_REPORT와 성공·실패 케이스 하나씩.
    hostkit_test::TempTree tree;
    const std::filesystem::path report_path = tree.root() / "cases.jsonl";
    ReportVariable report{report_path.string()};
    const std::vector<purplex_test::TestCase> cases{
            {"ok_case", &passing_body, false},
            {"failing_case", &failing_body, false},
    };
    std::ostringstream console;
    // When
    run_nested(cases, console);
    // Then 줄마다 LF로 끝나고 BOM이 없으며, 순서와 필드가 정해진 대로다.
    const std::string written = read_all_bytes(report_path);
    check_that(!written.empty() && written.front() == '{');
    check_that(!written.empty() && written.back() == '\n');
    const std::size_t split = written.find('\n');
    check_that(split != std::string::npos);
    const std::string first = written.substr(0, split);
    const std::string second = written.substr(split + 1);
    check_that(first.rfind("{\"name\":\"ok_case\",\"status\":\"pass\",\"elapsedMs\":", 0) == 0);
    check_that(first.size() > 14 && first.compare(first.size() - 14, 14, ",\"message\":\"\"}") == 0);
    check_that(second.rfind("{\"name\":\"failing_case\",\"status\":\"fail\",\"elapsedMs\":", 0) == 0);
    check_that(second.find("\"message\":\"check failed: ") != std::string::npos);
}

// Scenario: HAR-002/S-28 환경 변수가 없으면 파일을 만들지 않고 콘솔 출력도 그대로다.
PURPLEX_TEST(without_the_report_variable_the_console_output_is_unchanged) {
    // Given PURPLEX_TEST_REPORT가 없다.
    ReportVariable unset{""};
    const std::vector<purplex_test::TestCase> cases{
            {"ok_case", &passing_body, false},
            {"failing_case", &failing_body, false},
    };
    std::ostringstream console;
    // When 성공 케이스 하나와 실패 케이스 하나를 돌린다.
    const int code = run_nested(cases, console);
    // Then 결과 파일 문제를 알리지 않고, 콘솔 줄은 지금과 같이 나온다.
    const std::string output = console.str();
    check_that(output.find("[ PASS ] ok_case\n") != std::string::npos);
    check_that(output.find("[ FAIL ] failing_case\n") != std::string::npos);
    check_that(output.find("passed 1, failed 1, skipped 0\n") != std::string::npos);
    check_that(output.find("report file not writable") == std::string::npos);
    check_that(code != 0);
}

// Scenario: HAR-002/S-29 결과 파일을 열 수 없으면 실패로 끝난다.
PURPLEX_TEST(an_unwritable_report_file_fails_the_run) {
    // Given PURPLEX_TEST_REPORT가 없는 폴더 안의 파일을 가리킨다.
    hostkit_test::TempTree tree;
    const std::filesystem::path unreachable = tree.root() / "no_such_folder" / "cases.jsonl";
    ReportVariable report{unreachable.string()};
    const std::vector<purplex_test::TestCase> cases{{"ok_case", &passing_body, false}};
    std::ostringstream console;
    // When 성공 케이스 하나를 돌린다.
    const int code = run_nested(cases, console);
    // Then 콘솔에 안내가 나오고 돌려주는 값은 0이 아니다.
    check_that(console.str().find("report file not writable: ") != std::string::npos);
    check_that(code != 0);
}
