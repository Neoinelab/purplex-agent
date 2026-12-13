// RPC-003 규칙 통로 열기 재시도(BR-9): 이미 연 통로는 다시 열지 않고, 늦게 열려도 25초 안이면 보호를 시작한다.
#include <windows.h>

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
using rpc_test::text_of;

std::string one_rule_document() {
    return rpc_test::canonical_document({rpc_test::rule("a", "block", rpc_test::drs_match())});
}

StartupVerdict start(FakeSteps& steps, rpc_test::StateRig& rig) {
    purplex_rpc::RuleIntake intake(rig.state());
    return purplex_rpc::DllStartup(steps, rig.state(), intake).run();
}

} // namespace

// Scenario: RPC-003/S-58 통로를 열었어도 25초 안에 첫 문서를 적용하지 못하면 후킹 없이 시간 초과를 알린다.
PURPLEX_TEST(an_opened_channel_is_not_opened_again_while_waiting_for_the_first_document) {
    // Given 통로는 열리지만 문서가 없는(일련번호 0) 공유 메모리.
    rpc_test::StateRig rig;
    FakeSteps steps(rig.state());
    // When 25초를 기다리다 시간 초과로 끝난다.
    const StartupVerdict verdict = start(steps, rig);
    // Then 여러 번 기다렸지만 통로는 한 번만 열었다.
    check_that(verdict == StartupVerdict::not_hooked_unload);
    check_that(steps.waits.size() > 1);
    check_that(steps.channel_open_calls == 1);
}

// Scenario: RPC-003/S-58 통로를 열었어도 25초 안에 첫 문서를 적용하지 못하면 후킹 없이 시간 초과를 알린다.
PURPLEX_TEST(a_channel_that_opens_late_but_within_25_seconds_still_applies_and_hooks) {
    // Given 처음 두 번의 시도에는 통로가 열리지 않고 일련번호 1의 정상 문서가 든 공유 메모리.
    rpc_test::StateRig rig(812);
    FakeSteps steps(rig.state());
    steps.channel_opens = false;
    steps.image.publish(1, one_rule_document());
    steps.on_wait = [&steps] {
        if (steps.waits.size() == 2) {
            steps.channel_opens = true;
        }
    };
    // When DLL 시작 판단을 실행한다.
    const StartupVerdict verdict = start(steps, rig);
    // Then 통로가 열린 시도에서 첫 문서를 적용하고 25초 안에 후킹한다.
    check_that(verdict == StartupVerdict::hooked);
    check_that(steps.attach_calls == 1);
    check_that(steps.channel_open_calls == 3);
    check_that(steps.elapsed_at_end() < 25000);
    // And 보호 시작과 적용을 알리고 시간 초과 해제는 없다.
    const std::vector<std::string> lines = drain(rig.state().events);
    check_that(lines.size() == 2);
    if (lines.size() != 2) {
        return;
    }
    check_that(text_of(lines[0], "Operation") == "protection_added");
    check_that(text_of(lines[1], "Operation") == "config_updated");
}
