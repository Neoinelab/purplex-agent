#include <cstdint>
#include <string>
#include <vector>

#include "dll_startup.h"
#include "event_fields.h"
#include "fake_startup_steps.h"
#include "line_probe.h"
#include "native_test.h"
#include "state_rig.h"

namespace {

using purplex_rpc::StartupVerdict;
using rpc_test::Attach;
using rpc_test::FakeSteps;
using rpc_test::drain;
using rpc_test::has;
using rpc_test::number_of;
using rpc_test::text_of;

// 후킹 전 실패의 공통 확인: 후킹 요청 없음, dll_counters 다음 protection_removed, 이어진 번호.
void check_removal_pair(rpc_test::StateRig& rig, const std::string& reason) {
    const std::vector<std::string> lines = drain(rig.state().events);
    check_that(lines.size() == 2);
    check_that(text_of(lines[0], "Operation") == "dll_counters");
    check_that(text_of(lines[1], "Operation") == "protection_removed");
    check_that(text_of(lines[1], "Reason") == reason);
    check_that(number_of(lines[1], "ProcessID") == 812);
    check_that(text_of(lines[1], "ProcessName") == "lsass.exe");
    check_that(number_of(lines[0], "NativeEventId") + 1 == number_of(lines[1], "NativeEventId"));
}

StartupVerdict run(FakeSteps& steps, rpc_test::StateRig& rig) {
    return purplex_rpc::DllStartup(steps, rig.state()).run();
}

} // namespace

// Scenario: RPC-003/S-04 규칙 통로를 열면 첫 문서를 기다리지 않고 후킹하고 값이 비어 있는 보호 시작을 먼저 알린다.
PURPLEX_TEST(startup_hooks_first_then_queues_protection_added_with_empty_values) {
    // Given 규칙 DLL을 준비하고 진입점을 찾았으며 규칙 통로를 열어 믿을 수 있는 DLL 시작 상태.
    rpc_test::StateRig rig(812);
    FakeSteps steps(rig.state());
    // When DLL 시작 판단이 후킹을 요청한다.
    const StartupVerdict verdict = run(steps, rig);
    // Then 후킹 확정 전에는 관리 이벤트도 보호 시작 표시도 없다.
    check_that(verdict == StartupVerdict::hooked);
    check_that(steps.attach_calls == 1);
    check_that(steps.management_lines_at_attach == 0);
    check_that(!steps.protection_flag_at_attach);
    // And 확정 뒤 첫 관리 이벤트는 값이 비어 있는 protection_added이다.
    check_that(rig.state().protection_started.load());
    const std::vector<std::string> lines = drain(rig.state().events);
    check_that(lines.size() == 1);
    check_that(text_of(lines[0], "Operation") == "protection_added");
    check_that(number_of(lines[0], "ConfigSequence") == 0);
    check_that(text_of(lines[0], "DocumentHash") == "");
    check_that(text_of(lines[0], "RulesetHash") == "");
    check_that(number_of(lines[0], "RuleCount") == 0);
    check_that(number_of(lines[0], "ProcessID") == 812);
    check_that(text_of(lines[0], "ProcessName") == "lsass.exe");
}

// Scenario: RPC-003/S-06 후킹 전 실패의 사유 문구가 정해진 글자와 같다.
PURPLEX_TEST(channel_not_opened_for_25_seconds_ends_with_the_timeout_reason) {
    rpc_test::StateRig rig;
    FakeSteps steps(rig.state());
    steps.channel_opens = false;
    const StartupVerdict verdict = run(steps, rig);
    check_that(verdict == StartupVerdict::not_hooked_unload);
    check_that(steps.attach_calls == 0);
    check_that(steps.elapsed_at_end() >= 25000);
    check_removal_pair(rig, "첫 RPC 규칙 문서 대기 시간 초과 (25초)");
}

// Scenario: PORTAL-004/S-40 해제 사유 예시 파일을 네이티브와 에이전트가 함께 읽는다.
PURPLEX_TEST(the_25_second_timeout_reason_equals_the_shared_removal_sample) {
    // Given contracts/rpc-event/protection-removed-timeout의 사유와, 규칙 통로를 열지 못하는 DLL 시작 상태.
    const std::string shared_reason = rpc_test::read_fields("protection-removed-timeout").at("Reason");
    rpc_test::StateRig rig;
    FakeSteps steps(rig.state());
    steps.channel_opens = false;
    // When DLL 시작 판단이 25초를 넘겨 포기한다.
    run(steps, rig);
    // Then 보호 해제 보고의 사유는 예시 파일의 Reason과 같은 글자다.
    check_removal_pair(rig, shared_reason);
}

// Scenario: RPC-003/S-06 후킹 전 실패의 사유 문구가 정해진 글자와 같다.
PURPLEX_TEST(rules_library_not_prepared_ends_with_its_reason) {
    rpc_test::StateRig rig;
    FakeSteps steps(rig.state());
    steps.rules_ready = false;
    const StartupVerdict verdict = run(steps, rig);
    check_that(verdict == StartupVerdict::not_hooked_unload);
    check_that(steps.attach_calls == 0);
    check_removal_pair(rig, "규칙 DLL을 준비하지 못했습니다");
}

// Scenario: RPC-003/S-06 후킹 전 실패의 사유 문구가 정해진 글자와 같다.
PURPLEX_TEST(zero_entry_points_ends_with_its_reason) {
    rpc_test::StateRig rig;
    FakeSteps steps(rig.state());
    steps.entry_points = 0;
    const StartupVerdict verdict = run(steps, rig);
    check_that(verdict == StartupVerdict::not_hooked_unload);
    check_that(steps.attach_calls == 0);
    check_removal_pair(rig, "후킹할 RPC 진입점이 없습니다");
}

// Scenario: RPC-003/S-06 후킹 전 실패의 사유 문구가 정해진 글자와 같다.
PURPLEX_TEST(failed_attach_ends_with_its_reason) {
    rpc_test::StateRig rig;
    FakeSteps steps(rig.state());
    steps.attach = Attach::rolled_back;
    const StartupVerdict verdict = run(steps, rig);
    check_that(verdict == StartupVerdict::not_hooked_unload);
    check_removal_pair(rig, "후킹을 시작하지 못했습니다");
}

// Scenario: RPC-003/S-06 후킹 전 실패의 사유 문구가 정해진 글자와 같다.
PURPLEX_TEST(debug_build_ends_with_its_reason_without_any_hook_request) {
    rpc_test::StateRig rig;
    FakeSteps steps(rig.state());
    steps.release = false;
    const StartupVerdict verdict = run(steps, rig);
    check_that(verdict == StartupVerdict::not_hooked_unload);
    check_that(steps.attach_calls == 0);
    check_removal_pair(rig, "Debug DLL은 후킹을 시작하지 않습니다. Release DLL을 사용하세요");
}

// Scenario: RPC-003/S-46 걸기가 되돌려 실패하면 DLL이 내려가고 울타리가 오류를 잡으면 DLL이 남는다.
PURPLEX_TEST(attach_that_rolls_back_unloads_the_dll_without_a_fault_count) {
    rpc_test::StateRig rig;
    FakeSteps steps(rig.state());
    steps.attach = Attach::rolled_back;
    const StartupVerdict verdict = run(steps, rig);
    check_that(rig.state().counters.snapshot(rig.state().events).faults_caught == 0);
    check_that(!rig.state().protection_started.load());
    check_that(verdict == StartupVerdict::not_hooked_unload);
    check_removal_pair(rig, "후킹을 시작하지 못했습니다");
}

// Scenario: RPC-003/S-46 걸기가 되돌려 실패하면 DLL이 내려가고 울타리가 오류를 잡으면 DLL이 남는다.
PURPLEX_TEST(attach_that_hits_a_hardware_fault_keeps_the_dll_and_counts_one_fault) {
    rpc_test::StateRig rig;
    FakeSteps steps(rig.state());
    steps.attach = Attach::hardware_fault;
    const StartupVerdict verdict = run(steps, rig);
    check_that(rig.state().counters.snapshot(rig.state().events).faults_caught == 1);
    check_that(!rig.state().protection_started.load());
    check_that(verdict == StartupVerdict::not_hooked_keep_dll);
    const std::vector<std::string> lines = drain(rig.state().events);
    check_that(lines.size() == 2);
    check_that(has(lines[0], "\"FaultsCaught\":1"));
    check_that(text_of(lines[1], "Operation") == "protection_removed");
    check_that(text_of(lines[1], "Reason") == "후킹을 시작하지 못했습니다");
}
