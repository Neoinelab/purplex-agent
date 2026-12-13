// RPC-003 첫 문서를 거부하거나 확인하다 오류가 난 경우의 시작 판단(BR-77): 후킹하지 않고 빠진다.
#include <windows.h>

#include <cstdint>
#include <string>
#include <vector>

#include "dll_startup.h"
#include "fake_startup_steps.h"
#include "intake_rig.h"
#include "native_test.h"

namespace {

using purplex_rpc::IntakeStage;
using purplex_rpc::StartupVerdict;
using rpc_test::drain;
using rpc_test::FakeSteps;
using rpc_test::hash_text;
using rpc_test::number_of;
using rpc_test::text_of;

constexpr std::size_t kSlotOneHash = rpc_test::kSlotOneInfo + 16;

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

class RaiseAt : public purplex_rpc::IntakeObserver {
  public:
    void reached(IntakeStage stage) override {
        if (stage == IntakeStage::before_policy_swap) {
            RaiseException(0xC0000005, 0, 0, nullptr);
        }
    }
};

// 첫 문서 거부의 공통 확인이다. 시작 뒤 100밀리초에 확인하고 기다리지 않는다.
void check_rejected_first_document(
        const hostkit_test::SharedImage& image, const std::string& reason, std::uint64_t slot_hash
) {
    rpc_test::StateRig rig(812);
    FakeSteps steps(rig.state());
    steps.source = &image;
    steps.start_at(100);
    const StartupVerdict verdict = start(steps, rig);
    check_that(verdict == StartupVerdict::not_hooked_unload);
    check_that(steps.attach_calls == 0);
    check_that(steps.waits.empty());
    check_that(!rig.state().protection_started.load());
    check_that(rig.state().policy.get() == nullptr);
    const std::vector<std::string> lines = drain(rig.state().events);
    check_that(lines.size() == 3);
    if (lines.size() != 3) {
        return;
    }
    check_that(text_of(lines[0], "Operation") == "dll_counters");
    check_that(text_of(lines[1], "Operation") == "protection_removed");
    check_that(text_of(lines[1], "Reason") == reason);
    check_that(number_of(lines[0], "NativeEventId") + 1 == number_of(lines[1], "NativeEventId"));
    check_that(text_of(lines[2], "Operation") == "config_rejected");
    check_that(number_of(lines[2], "ConfigSequence") == 1);
    check_that(text_of(lines[2], "DocumentHash") == hash_text(slot_hash));
    check_that(text_of(lines[2], "Reason") == reason);
}

// 첫 문서를 확인하다 오류가 난 경우의 공통 확인이다.
void check_work_error(purplex_rpc::IntakeObserver& observer) {
    // Given 정상 첫 문서가 있지만 확인하다 오류가 나는 DLL 시작 상태.
    rpc_test::StateRig rig(812);
    FakeSteps steps(rig.state());
    steps.image.publish(1, two_rule_document());
    // When DLL 시작 판단을 실행한다.
    const StartupVerdict verdict = start(steps, rig, &observer);
    // Then 후킹 요청 없이 dll_counters, protection_removed만 보내고 DLL을 내린다.
    check_that(verdict == StartupVerdict::not_hooked_unload);
    check_that(steps.attach_calls == 0);
    check_that(steps.waits.empty());
    const std::vector<std::string> lines = drain(rig.state().events);
    check_that(lines.size() == 2);
    if (lines.size() != 2) {
        return;
    }
    check_that(text_of(lines[0], "Operation") == "dll_counters");
    check_that(number_of(lines[0], "FaultsCaught") == 1);
    check_that(text_of(lines[1], "Operation") == "protection_removed");
    check_that(text_of(lines[1], "Reason") == "DLL 작업 오류");
}

} // namespace

// Scenario: RPC-003/S-05 첫 문서를 거부하면 25초를 기다리지 않고 후킹 없이 해제와 거부를 차례로 알리고 빠진다.
PURPLEX_TEST(a_first_document_with_a_wrong_slot_hash_removes_and_rejects_without_hooking) {
    // Given 칸 정보의 해시와 문서가 다른 일련번호 1 문서.
    hostkit_test::SharedImage image;
    image.publish(1, two_rule_document());
    image.put_u64(kSlotOneHash, 0x1234);
    // When 작업 스레드가 100밀리초에 첫 문서를 확인한다.
    // Then 해제와 거부를 같은 사유로 차례로 알리고 후킹 없이 빠진다.
    check_rejected_first_document(image, "문서 해시가 머리말과 다릅니다", 0x1234);
}

// Scenario: RPC-003/S-05 첫 문서를 거부하면 25초를 기다리지 않고 후킹 없이 해제와 거부를 차례로 알리고 빠진다.
PURPLEX_TEST(a_first_document_that_does_not_compile_removes_and_rejects_without_hooking) {
    // Given 정규화 문서가 아닌 일련번호 1 문서.
    const std::string raw =
            rpc_test::free_form_document({rpc_test::rule("a", "block", rpc_test::drs_match())});
    hostkit_test::SharedImage image;
    image.publish(1, raw);
    // When 작업 스레드가 100밀리초에 첫 문서를 확인한다.
    // Then 두 사유는 컴파일 결과의 첫 오류 문구이다.
    check_rejected_first_document(
            image, rpc_test::first_compile_error(raw), hostkit_test::reference_fnv1a(raw)
    );
}

// Scenario: RPC-003/S-64 후킹 전 첫 문서 확인이 오류로 끝나면 DLL 작업 오류로 끝낸다.
PURPLEX_TEST(a_cpp_exception_while_checking_the_first_document_ends_as_a_dll_work_error) {
    // Given 첫 문서를 확인하다 C++ 예외가 나는 상태.
    rpc_test::ThrowAt fault(IntakeStage::before_policy_swap);
    fault.armed = true;
    check_work_error(fault);
}

// Scenario: RPC-003/S-64 후킹 전 첫 문서 확인이 오류로 끝나면 DLL 작업 오류로 끝낸다.
PURPLEX_TEST(a_hardware_fault_while_checking_the_first_document_ends_as_a_dll_work_error) {
    // Given 첫 문서를 확인하다 하드웨어 오류 0xC0000005가 나는 상태.
    RaiseAt fault;
    check_work_error(fault);
}
