// RPC-003 첫 문서를 적용한 뒤에 후킹하는 시작 순서(BR-9, BR-11, BR-77): 적용과 시간 초과.
#include <windows.h>

#include <cstdint>
#include <string>
#include <vector>

#include "dll_startup.h"
#include "fake_startup_steps.h"
#include "intake_rig.h"
#include "native_test.h"

namespace {

using purplex_rpc::StartupVerdict;
using rpc_test::drain;
using rpc_test::FakeSteps;
using rpc_test::hash_of;
using rpc_test::hash_text;
using rpc_test::number_of;
using rpc_test::text_of;

constexpr const char* kTimeoutReason = "첫 RPC 규칙 문서 대기 시간 초과 (25초)";

std::string two_rule_document() {
    return rpc_test::canonical_document(
            {rpc_test::rule("a", "block", rpc_test::drs_match()),
             rpc_test::rule("b", "block", "{\"opnum\":9}")}
    );
}

StartupVerdict
start(FakeSteps& steps, rpc_test::StateRig& rig, purplex_rpc::IntakeObserver* observer = nullptr) {
    purplex_rpc::RuleIntake intake(rig.state(), observer);
    return purplex_rpc::DllStartup(steps, rig.state(), intake).run();
}

// protection_added 또는 config_updated 한 줄이 그 문서의 값을 담았는지 본다.
void check_applied_line(const std::string& line, const std::string& operation, const std::string& document) {
    check_that(text_of(line, "Operation") == operation);
    check_that(number_of(line, "ConfigSequence") == 1);
    check_that(text_of(line, "DocumentHash") == hash_text(hash_of(document)));
    check_that(text_of(line, "RulesetHash") == hash_text(hash_of(document)));
    check_that(number_of(line, "RuleCount") == 2);
    check_that(number_of(line, "ProcessID") == 812);
    check_that(text_of(line, "ProcessName") == "lsass.exe");
}

// 관리 줄에 번호와 시각을 찍는 순간의 보호 시작 표시를 적어 두는 시계다.
class FlagAtStampClock : public purplex_hostkit::UnixClock {
  public:
    std::int64_t now_unix_ms() const override {
        if (state != nullptr) {
            flags.push_back(state->protection_started.load());
        }
        return 1700000000000;
    }

    const purplex_rpc::ProtectionState* state = nullptr;
    mutable std::vector<bool> flags;
};

} // namespace

// Scenario: RPC-003/S-04 첫 문서를 적용한 뒤에 후킹하고 그 문서의 값으로 보호 시작과 적용을 차례로 알린다.
PURPLEX_TEST(startup_applies_the_first_document_before_hooking_and_reports_added_then_updated) {
    // Given 일련번호 1, 규칙 2개인 정상 문서가 든 공유 메모리와 규칙 통로를 열 수 있는 DLL 시작 상태.
    rpc_test::StateRig rig(812);
    FakeSteps steps(rig.state());
    const std::string document = two_rule_document();
    steps.image.publish(1, document);
    // When DLL 시작 판단을 실행하고 후킹 확정을 알린다.
    const StartupVerdict verdict = start(steps, rig);
    // Then 후킹 요청 때 정책은 이미 그 문서의 것이고, 관리 이벤트와 보호 시작 표시는 아직 없다.
    check_that(verdict == StartupVerdict::hooked);
    check_that(steps.attach_calls == 1);
    check_that(steps.policy_hash_at_attach == hash_of(document));
    check_that(steps.management_lines_at_attach == 0);
    check_that(!steps.protection_flag_at_attach);
    // And 확정 뒤 protection_added, config_updated 순서로 그 문서의 값을 알린다.
    const std::vector<std::string> lines = drain(rig.state().events);
    check_that(lines.size() == 2);
    if (lines.size() != 2) {
        return;
    }
    check_applied_line(lines[0], "protection_added", document);
    check_applied_line(lines[1], "config_updated", document);
    check_that(rig.state().protection_started.load());
}

// Scenario: RPC-003/S-04 첫 문서를 적용한 뒤에 후킹하고 그 문서의 값으로 보호 시작과 적용을 차례로 알린다.
PURPLEX_TEST(the_protection_flag_turns_on_only_after_both_startup_lines_are_stamped) {
    // Given 줄에 시각을 찍을 때마다 보호 시작 표시를 적어 두는 DLL 상태와 정상 첫 문서.
    FlagAtStampClock clock;
    purplex_rpc::ProtectionState state(
            purplex_rpc::ProcessIdentity{812, "C:\\Windows\\System32\\lsass.exe"}, clock
    );
    clock.state = &state;
    FakeSteps steps(state);
    steps.image.publish(1, two_rule_document());
    // When DLL 시작 판단을 실행한다.
    purplex_rpc::RuleIntake intake(state);
    purplex_rpc::DllStartup(steps, state, intake).run();
    // Then 두 줄은 표시가 꺼진 때 만들었고 그 뒤에 표시가 켜졌다.
    check_that(clock.flags == std::vector<bool>({false, false}));
    check_that(state.protection_started.load());
}

// Scenario: RPC-003/S-58 통로를 열었어도 25초 안에 첫 문서를 적용하지 못하면 후킹 없이 시간 초과를 알린다.
PURPLEX_TEST(without_a_document_at_24999_ms_it_retries_250_ms_later_without_reporting) {
    // Given 문서 없는 공유 메모리와 작업 스레드 시작 뒤 24999밀리초.
    rpc_test::StateRig rig;
    FakeSteps steps(rig.state());
    steps.start_at(24999);
    // When 작업 스레드가 시도한다.
    start(steps, rig);
    // Then 관리 이벤트와 후킹 요청 없이 250밀리초를 기다린다.
    check_that(steps.waits.size() == 1);
    if (steps.waits.size() != 1) {
        return;
    }
    check_that(steps.waits[0].at_ms == 24999);
    check_that(steps.waits[0].duration_ms == 250);
    check_that(steps.waits[0].management_lines == 0);
    check_that(steps.waits[0].attach_calls == 0);
}

// Scenario: RPC-003/S-58 통로를 열었어도 25초 안에 첫 문서를 적용하지 못하면 후킹 없이 시간 초과를 알린다.
PURPLEX_TEST(without_a_document_at_25000_ms_it_removes_with_the_timeout_reason) {
    // Given 문서 없는 공유 메모리와 작업 스레드 시작 뒤 25000밀리초.
    rpc_test::StateRig rig;
    FakeSteps steps(rig.state());
    steps.start_at(25000);
    // When 작업 스레드가 시도한다.
    const StartupVerdict verdict = start(steps, rig);
    // Then 후킹 없이 시간 초과 사유로 해제를 알리고 DLL을 내린다.
    check_that(verdict == StartupVerdict::not_hooked_unload);
    check_that(steps.attach_calls == 0);
    check_that(steps.waits.empty());
    const std::vector<std::string> lines = drain(rig.state().events);
    check_that(lines.size() == 2);
    if (lines.size() != 2) {
        return;
    }
    check_that(text_of(lines[0], "Operation") == "dll_counters");
    check_that(text_of(lines[1], "Operation") == "protection_removed");
    check_that(text_of(lines[1], "Reason") == kTimeoutReason);
}

// Scenario: RPC-003/S-58 통로를 열었어도 25초 안에 첫 문서를 적용하지 못하면 후킹 없이 시간 초과를 알린다.
PURPLEX_TEST(a_good_document_seen_at_25000_ms_is_applied_and_hooked) {
    // Given 일련번호 1의 정상 문서와 작업 스레드 시작 뒤 25000밀리초.
    rpc_test::StateRig rig;
    FakeSteps steps(rig.state());
    steps.image.publish(1, two_rule_document());
    steps.start_at(25000);
    // When 작업 스레드가 시도한다.
    const StartupVerdict verdict = start(steps, rig);
    // Then 후킹을 요청하고 확정 뒤 protection_added와 config_updated를 알린다.
    check_that(verdict == StartupVerdict::hooked);
    check_that(steps.attach_calls == 1);
    const std::vector<std::string> lines = drain(rig.state().events);
    check_that(lines.size() == 2);
    if (lines.size() != 2) {
        return;
    }
    check_that(text_of(lines[0], "Operation") == "protection_added");
    check_that(text_of(lines[1], "Operation") == "config_updated");
}

// Scenario: RPC-003/S-58 통로를 열었어도 25초 안에 첫 문서를 적용하지 못하면 후킹 없이 시간 초과를 알린다.
PURPLEX_TEST(a_document_that_arrives_while_retrying_is_applied_and_hooked) {
    // Given 문서 없이 시작해 두 번째 기다림 동안 정상 문서가 올라오는 상태.
    rpc_test::StateRig rig;
    FakeSteps steps(rig.state());
    const std::string document = two_rule_document();
    steps.on_wait = [&] {
        if (steps.waits.size() == 2) {
            steps.image.publish(1, document);
        }
    };
    // When DLL 시작 판단을 실행한다.
    const StartupVerdict verdict = start(steps, rig);
    // Then 250밀리초씩 두 번 기다린 뒤 그 문서를 적용하고 후킹한다.
    check_that(verdict == StartupVerdict::hooked);
    check_that(steps.waits.size() == 2);
    if (steps.waits.size() != 2) {
        return;
    }
    check_that(steps.elapsed_at_end() == 500);
    check_that(steps.policy_hash_at_attach == hash_of(document));
}

// Scenario: RPC-003/S-13 확인 주기와 이벤트 큐 줄 상한은 칸 정보를 따른다.
PURPLEX_TEST(the_first_document_slot_info_stays_in_use_after_hooking) {
    // Given 칸 정보의 확인 주기 5초, 줄 상한 1000인 첫 문서로 후킹한 상태.
    rpc_test::StateRig rig;
    FakeSteps steps(rig.state());
    steps.image.publish(1, two_rule_document());
    steps.image.put_u32(rpc_test::kSlotOneInfo + 24, 5);
    steps.image.put_u32(rpc_test::kSlotOneInfo + 28, 1000);
    purplex_rpc::RuleIntake intake(rig.state());
    purplex_rpc::DllStartup(steps, rig.state(), intake).run();
    drain(rig.state().events);
    // When 규칙 받기 판단이 새 문서 없이 한 번 확인한다.
    const purplex_rpc::IntakeResult result = intake.check(steps.image.window());
    // Then 첫 문서의 값을 그대로 쓰고 같은 문서를 다시 알리지 않는다.
    check_that(result.next_wait_ms == 5000);
    check_that(result.queue_line_limit == 1000);
    check_that(drain(rig.state().events).empty());
}
