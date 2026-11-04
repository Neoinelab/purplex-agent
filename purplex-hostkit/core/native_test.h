// 네이티브 테스트 exe 공용 표기: PURPLEX_TEST, check_that, PURPLEX_SKIP, purplex_test::run_all().
// 헤더 전용이며 표준 라이브러리 밖에 의존하지 않습니다.
#pragma once

#include <exception>
#include <iostream>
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
};

inline RunState& run_state() {
    static RunState instance;
    return instance;
}

inline void record_check(bool condition, const CheckSite& site) {
    if (condition) {
        return;
    }
    ++run_state().failures_in_current_test;
    std::cout << "    check failed: " << site.file << "(" << site.line << "): " << site.expression << "\n";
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
        ++run_state().failures_in_current_test;
        std::cout << "    uncaught exception: " << error.what() << "\n";
    } catch (...) {
        ++run_state().failures_in_current_test;
        std::cout << "    uncaught exception of unknown type\n";
    }
}

struct Tally {
    int passed = 0;
    int skipped = 0;
    std::vector<std::string> failed_names;
};

inline void run_one(const TestCase& test, Tally& tally) {
    if (test.skipped) {
        ++tally.skipped;
        std::cout << "[ SKIP ] " << test.name << "\n";
        return;
    }
    run_state().failures_in_current_test = 0;
    run_body(test);
    if (run_state().failures_in_current_test == 0) {
        ++tally.passed;
        std::cout << "[ PASS ] " << test.name << "\n";
        return;
    }
    tally.failed_names.emplace_back(test.name);
    std::cout << "[ FAIL ] " << test.name << "\n";
}

// 하나라도 실패하거나 등록된 테스트가 없으면 0이 아닌 값을 돌려줍니다.
inline int run_all() {
    Tally tally;
    for (const TestCase& test : run_state().cases) {
        run_one(test, tally);
    }
    std::cout << "\npassed " << tally.passed << ", failed " << tally.failed_names.size() << ", skipped "
              << tally.skipped << "\n";
    for (const std::string& name : tally.failed_names) {
        std::cout << "failed: " << name << "\n";
    }
    std::cout.flush();
    if (run_state().cases.empty()) {
        std::cout << "no tests registered\n";
        return 1;
    }
    return tally.failed_names.empty() ? 0 : 1;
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
