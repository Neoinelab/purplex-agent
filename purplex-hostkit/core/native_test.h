// 네이티브 테스트 exe 공용 표기: PURPLEX_TEST, check_that, PURPLEX_SKIP, purplex_test::run_all().
// PURPLEX_TEST_REPORT가 있으면 케이스마다 결과 한 줄(NDJSON)을 씁니다(contracts/test-report/, HAR-002 BR-43).
// 헤더 전용이며 표준 라이브러리와 MSVC CRT 밖에 의존하지 않습니다.
#pragma once

#include <chrono>
#include <cstdio>
#include <cstdlib>
#include <exception>
#include <fstream>
#include <iostream>
#include <ostream>
#include <string>
#include <vector>

namespace purplex_test {

using TestBody = void (*)();

struct CheckSite {
    const char* file;
    int line;
    const char* expression;
};

struct TestCase {
    const char* name;
    TestBody body;
    bool skipped;
};

// 테스트 exe는 단일 스레드로 돌므로 등록부와 실패 수를 함수 안 static 하나로 둡니다.
struct RunState {
    std::vector<TestCase> cases;
    int failures_in_current_test = 0;
    std::string first_failure;
    std::ostream* console = &std::cout;
};

inline RunState& run_state() {
    static RunState instance;
    return instance;
}

// 결과 줄에는 첫 원인만 남깁니다. 뒤따르는 실패는 첫 원인 때문에 생긴 경우가 많습니다.
inline void note_failure(const std::string& message) {
    RunState& state = run_state();
    ++state.failures_in_current_test;
    if (state.first_failure.empty()) {
        state.first_failure = message;
    }
}

inline void record_check(bool condition, const CheckSite& site) {
    if (condition) {
        return;
    }
    const std::string failure = "check failed: " + std::string(site.file) + "(" + std::to_string(site.line) +
                                "): " + site.expression;
    note_failure(failure);
    *run_state().console << "    " << failure << "\n";
}

// 정적 객체 초기화로 테스트를 등록합니다.
struct Registrar {
    Registrar(const char* name, TestBody body, bool skipped) {
        run_state().cases.push_back(TestCase{name, body, skipped});
    }
};

// 본문에서 예외가 나오면 그 테스트만 실패로 세고 다음으로 넘어갑니다.
inline void run_body(const TestCase& test) {
    try {
        test.body();
    } catch (const std::exception& error) {
        // what() 앞에 글자를 붙이면 스크립트가 건너뜀 표시를 찾지 못합니다(HAR-002 BR-39).
        note_failure(error.what());
        *run_state().console << "    uncaught exception: " << error.what() << "\n";
    } catch (...) {
        note_failure("uncaught exception of unknown type");
        *run_state().console << "    uncaught exception of unknown type\n";
    }
}

struct Tally {
    int passed = 0;
    int skipped = 0;
    std::vector<std::string> failed_names;
};

enum class CaseStatus {
    pass,
    fail,
    skip
};

struct CaseReport {
    std::string name;
    CaseStatus status;
    long long elapsed_ms;
    std::string message;
};

inline const char* status_text(CaseStatus status) {
    switch (status) {
    case CaseStatus::pass:
        return "pass";
    case CaseStatus::fail:
        return "fail";
    default:
        return "skip";
    }
}

inline std::string escape_json(const std::string& text) {
    std::string escaped;
    for (const char character : text) {
        const auto code = static_cast<unsigned char>(character);
        if (character == '"' || character == '\\') {
            escaped += '\\';
            escaped += character;
        } else if (code < 0x20) {
            char unicode[7] = {};
            std::snprintf(unicode, sizeof(unicode), "\\u%04x", static_cast<unsigned int>(code));
            escaped += unicode;
        } else {
            escaped += character;
        }
    }
    return escaped;
}

// 필드 순서와 글자는 contracts/test-report/cases.jsonl이 기준입니다. 끝의 LF는 쓰는 쪽이 붙입니다.
inline std::string format_report_line(const CaseReport& report) {
    return "{\"name\":\"" + escape_json(report.name) + "\",\"status\":\"" + status_text(report.status) +
           "\",\"elapsedMs\":" + std::to_string(report.elapsed_ms) + ",\"message\":\"" +
           escape_json(report.message) + "\"}";
}

// /sdl이 std::getenv의 C4996을 오류로 바꾸므로 CRT의 _dupenv_s로 읽습니다. 값이 빈 문자열이면 변수가 없는 것과 같습니다.
inline std::string report_path() {
    char* value = nullptr;
    std::size_t size = 0;
    if (_dupenv_s(&value, &size, "PURPLEX_TEST_REPORT") != 0 || value == nullptr) {
        return {};
    }
    const std::string path{value};
    std::free(value);
    return path;
}

inline CaseReport run_one(const TestCase& test) {
    if (test.skipped) {
        return CaseReport{test.name, CaseStatus::skip, 0, ""};
    }
    RunState& state = run_state();
    state.failures_in_current_test = 0;
    state.first_failure.clear();
    const auto started = std::chrono::steady_clock::now();
    run_body(test);
    const auto elapsed = std::chrono::steady_clock::now() - started;
    const long long elapsed_ms = std::chrono::duration_cast<std::chrono::milliseconds>(elapsed).count();
    if (state.failures_in_current_test == 0) {
        return CaseReport{test.name, CaseStatus::pass, elapsed_ms, ""};
    }
    return CaseReport{test.name, CaseStatus::fail, elapsed_ms, state.first_failure};
}

inline void count_case(const CaseReport& report, Tally& tally, std::ostream& console) {
    if (report.status == CaseStatus::skip) {
        ++tally.skipped;
        console << "[ SKIP ] " << report.name << "\n";
    } else if (report.status == CaseStatus::pass) {
        ++tally.passed;
        console << "[ PASS ] " << report.name << "\n";
    } else {
        tally.failed_names.push_back(report.name);
        console << "[ FAIL ] " << report.name << "\n";
    }
}

inline void print_summary(const Tally& tally, std::ostream& console) {
    console << "\npassed " << tally.passed << ", failed " << tally.failed_names.size() << ", skipped "
            << tally.skipped << "\n";
    for (const std::string& name : tally.failed_names) {
        console << "failed: " << name << "\n";
    }
    console.flush();
}

// 하나라도 실패하거나, 결과 파일을 열 수 없거나, 테스트가 없으면 0이 아닌 값을 돌려줍니다.
inline int run_cases(const std::vector<TestCase>& cases, std::ostream& console) {
    const std::string path = report_path();
    std::ofstream report;
    if (!path.empty()) {
        report.open(path, std::ios::binary | std::ios::trunc);
        if (!report.is_open()) {
            console << "report file not writable: " << path << "\n";
            return 1;
        }
    }
    // 테스트 안에서 다시 돌려도 바깥 테스트의 콘솔과 첫 원인이 바뀌지 않게 되돌립니다.
    std::ostream* const outer_console = run_state().console;
    const std::string outer_failure = run_state().first_failure;
    run_state().console = &console;
    Tally tally;
    for (const TestCase& test : cases) {
        const CaseReport result = run_one(test);
        count_case(result, tally, console);
        if (report.is_open()) {
            // 프로세스가 죽어도 앞선 케이스 결과가 남도록 줄마다 비웁니다.
            report << format_report_line(result) << '\n' << std::flush;
        }
    }
    run_state().console = outer_console;
    run_state().first_failure = outer_failure;
    print_summary(tally, console);
    if (cases.empty()) {
        console << "no tests registered\n";
        return 1;
    }
    return tally.failed_names.empty() ? 0 : 1;
}

inline int run_all() {
    return run_cases(run_state().cases, std::cout);
}

} // namespace purplex_test

#define PURPLEX_TEST_DEFINE(name, skipped)                                                                   \
    static void name();                                                                                      \
    static const ::purplex_test::Registrar purplex_registrar_##name{#name, &name, skipped};                  \
    static void name()

#define PURPLEX_TEST(name) PURPLEX_TEST_DEFINE(name, false)

// 본문은 컴파일만 되고 실행되지 않습니다.
#define PURPLEX_SKIP(name) PURPLEX_TEST_DEFINE(name, true)

// 단언이 실패해도 그 테스트는 끝까지 실행됩니다. 식 글자를 출력해야 해서 매크로입니다.
// NOLINTNEXTLINE(readability-identifier-naming)
#define check_that(...)                                                                                      \
    ::purplex_test::record_check(                                                                            \
            static_cast<bool>((__VA_ARGS__)), ::purplex_test::CheckSite{__FILE__, __LINE__, #__VA_ARGS__}    \
    )
