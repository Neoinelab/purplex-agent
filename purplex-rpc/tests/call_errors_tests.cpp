#include <windows.h>

#include <cstdint>
#include <new>
#include <string>
#include <vector>

#include "call_rig.h"
#include "native_test.h"

namespace {

using rpc_test::CallRig;
using rpc_test::hash_text;
using rpc_test::rule;
using rpc_test::text_of;

constexpr unsigned long kAccessDenied = 5;
constexpr unsigned long kRpcCallFailed = 1783;

std::string audit_block_drs() {
    return rule("drs-block", "block", rpc_test::drs_match(), true);
}

} // namespace

// Scenario: RPC-003/S-27 차단 판정은 이벤트를 넣은 뒤 접근 거부 예외로 끝난다.
PURPLEX_TEST(a_block_decision_queues_the_event_then_raises_access_denied_without_the_original) {
    // Given uuid e3514235-..., opnum 3에 맞는 audit block 규칙과 원격 호출.
    CallRig t;
    t.use_rules({audit_block_drs()});
    // When 호출을 처리한다.
    const rpc_test::RunOutcome outcome = t.call();
    // Then 원래 함수는 불리지 않고 코드 5인 예외가 처리 코드 밖으로 나간다.
    check_that(t.original_calls == 0);
    check_that(outcome.raised && outcome.code == kAccessDenied);
    // And 예외가 나가기 전에 Action이 Blocked인 이벤트 하나가 큐에 있다.
    const std::vector<std::string> lines = t.events();
    check_that(lines.size() == 1);
    check_that(text_of(lines[0], "Action") == "Blocked");
    // And 정책 사용 중 표시는 꺼져 있다.
    check_that(t.state().readers.empty());
}

// Scenario: RPC-003/S-28 판정 뒤 이벤트 만들기 오류는 내린 판정을 바꾸지 않는다.
PURPLEX_TEST(an_event_building_failure_after_a_block_decision_still_raises_access_denied) {
    CallRig t;
    t.use_rules({audit_block_drs()});
    t.env.extras_throw_bad_alloc = true;
    const rpc_test::RunOutcome outcome = t.call();
    check_that(t.original_calls == 0);
    check_that(outcome.raised && outcome.code == kAccessDenied);
    check_that(t.faults() == 1);
}

// Scenario: RPC-003/S-28 판정 뒤 이벤트 만들기 오류는 내린 판정을 바꾸지 않는다.
PURPLEX_TEST(an_event_building_failure_after_an_allow_decision_still_runs_the_original_once) {
    CallRig t;
    t.use_rules({rule("drs-allow", "allow", rpc_test::drs_match(), true)});
    t.env.extras_throw_bad_alloc = true;
    const rpc_test::RunOutcome outcome = t.call();
    check_that(t.original_calls == 1);
    check_that(!outcome.raised);
    check_that(t.faults() == 1);
}

// Scenario: RPC-003/S-29 판정 전 메모리 접근 위반은 원래 함수를 한 번 부른다.
PURPLEX_TEST(an_access_violation_before_the_decision_runs_the_original_once_without_an_event) {
    CallRig t;
    t.use_rules({rule("all-block", "block", "{}", true)});
    t.env.info_faults = true;
    const rpc_test::RunOutcome outcome = t.call();
    check_that(!outcome.raised);
    check_that(t.original_calls == 1);
    check_that(t.events().empty());
    check_that(t.faults() == 1);
}

// Scenario: RPC-003/S-30 원래 함수의 예외는 그대로 전달하고 다시 부르지 않는다.
PURPLEX_TEST(an_exception_from_the_original_passes_through_and_leaves_no_state_behind) {
    // Given 허용 판정이 나고 원래 함수가 코드 1783인 RPC 예외를 일으키는 호출.
    CallRig t;
    t.use_rules({rule("drs-allow", "allow", rpc_test::drs_match(), true)});
    int original_calls = 0;
    // When 호출을 처리한다.
    const rpc_test::RunOutcome outcome = rpc_test::run_catching([&] {
        return t.flow().run("NdrServerCallAll", [&] {
            ++original_calls;
            RaiseException(kRpcCallFailed, 0, 0, nullptr);
            return 0;
        });
    });
    // Then 코드 1783인 예외가 처리 코드 밖으로 나가고 원래 함수는 1번만 불린다.
    check_that(outcome.raised && outcome.code == kRpcCallFailed);
    check_that(original_calls == 1);
    // And 가장 상태, 정책 사용 중 표시, 안쪽 진입 표시는 모두 정리되어 있다.
    check_that(!t.env.impersonating_now());
    check_that(t.state().readers.empty());
    t.env.judge_calls = 0;
    t.call();
    check_that(t.env.judge_calls == 1);
}

// Scenario: RPC-003/S-31 한 호출이 진입점 두 개를 지나도 판정과 이벤트는 한 번이다.
PURPLEX_TEST(a_nested_entry_point_call_is_judged_and_recorded_once_under_the_outer_name) {
    // Given 바깥 진입점의 원래 함수가 같은 호출 메시지로 안쪽 진입점을 부르는 호출과 audit allow 규칙.
    CallRig t;
    t.use_rules({rule("drs-allow", "allow", rpc_test::drs_match(), true)});
    int outer_original = 0;
    int inner_original = 0;
    // When 바깥 진입점으로 호출을 처리한다.
    const rpc_test::RunOutcome outcome = rpc_test::run_catching([&] {
        return t.flow().run("NdrServerCallAll", [&] {
            ++outer_original;
            return t.flow().run("NdrStubCall2", [&] {
                ++inner_original;
                return 0;
            });
        });
    });
    // Then 판정 함수는 1번 불리고 이벤트는 1개이며 FunctionName은 바깥 진입점이다.
    check_that(!outcome.raised);
    check_that(t.env.judge_calls == 1);
    const std::vector<std::string> lines = t.events();
    check_that(lines.size() == 1);
    check_that(text_of(lines[0], "FunctionName") == "NdrServerCallAll");
    // And 두 진입점의 원래 함수는 각각 1번 불린다.
    check_that(outer_original == 1);
    check_that(inner_original == 1);
}

// Scenario: RPC-003/S-35 이벤트에는 바깥 진입점, 폴더 없는 실행 파일 이름, 지금 정책 해시가 들어간다.
PURPLEX_TEST(an_event_carries_the_entry_name_the_bare_exe_name_and_the_policy_hash) {
    // Given 실행 파일 경로 C:\Windows\System32\spoolsv.exe, 프로세스 번호 1234, 정책과 audit block 규칙.
    CallRig t(1234, "C:\\Windows\\System32\\spoolsv.exe");
    t.use_rules({audit_block_drs()});
    // When NdrAsyncServerCall 진입점으로 원격 호출을 처리한다.
    t.call("NdrAsyncServerCall");
    // Then 이벤트의 FunctionName, ProcessID, ProcessName, RulesetHash가 정해진 값이다.
    const std::vector<std::string> lines = t.events();
    check_that(lines.size() == 1);
    check_that(text_of(lines[0], "FunctionName") == "NdrAsyncServerCall");
    check_that(rpc_test::number_of(lines[0], "ProcessID") == 1234);
    check_that(text_of(lines[0], "ProcessName") == "spoolsv.exe");
    check_that(text_of(lines[0], "RulesetHash") == hash_text(t.state().policy.get()->hash()));
}

// Scenario: RPC-003/S-39 debug 모드에서 규칙에 맞은 호출만 상한 있는 진단 큐에 들어간다.
// Scenario: DIAG-001/S-05 진단 표시가 켜진 RPC DLL은 규칙에 맞은 호출의 진단 줄을 만든다.
PURPLEX_TEST(only_matched_calls_in_debug_mode_enter_the_bounded_diagnostics_queue_without_changing_decisions) {
    // Given debug 모드이고 audit false allow 규칙 하나.
    CallRig t;
    t.use_rules({rule("matched", "allow", rpc_test::drs_match(), false)});
    t.state().debug_logging.store(true);
    // When 규칙에 맞는 호출 1,025개와 안 맞는 호출 1개를 처리한다.
    for (int at = 0; at < 1025; ++at) {
        t.call();
    }
    t.env.opnum_value = 9;
    t.call();
    // Then 진단 큐에는 1,024줄이 있고 유실 수는 1이다.
    check_that(t.state().diagnostics.line_count() == 1024);
    check_that(t.state().counters.snapshot(t.state().events).diagnostics_lost == 1);
    // And 진단 줄은 "[purplex-rpc <PID>] "로 시작한다.
    const std::string* first = t.state().diagnostics.front();
    check_that(first != nullptr && first->rfind("[purplex-rpc 812] ", 0) == 0);
    // And 모든 호출의 판정은 진단이 없을 때와 같다.
    check_that(t.original_calls == 1026);
    // 안 맞은 호출 1개만 기본 기록으로 이벤트가 남고 진단 줄은 없습니다.
    check_that(t.events().size() == 1);
}
