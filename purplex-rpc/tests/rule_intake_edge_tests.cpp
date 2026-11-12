#include <cstdint>
#include <string>
#include <vector>

#include "intake_rig.h"
#include "native_test.h"
#include "protection_worker.h"

namespace {

using purplex_rpc::IntakeStage;
using rpc_test::IntakeRig;
using rpc_test::ThrowAt;
using rpc_test::drain;
using rpc_test::hash_of;
using rpc_test::hash_text;
using rpc_test::kSlotOneInfo;
using rpc_test::kSlotZeroInfo;
using rpc_test::number_of;
using rpc_test::text_of;
using rpc_test::three_rule_document;

} // namespace

// Scenario: RPC-003/S-58 후킹 뒤 첫 문서가 25초 넘게 오지 않아도 DLL은 내려가지 않고 규칙 없음 상태로 다시 확인한다.
PURPLEX_TEST(no_document_after_25000_ms_keeps_the_dll_in_the_no_rules_state) {
    IntakeRig t;
    purplex_rpc::ProtectionWorker worker(t.state(), 50);
    const purplex_rpc::WorkerStep step = worker.step(25000, t.image().window());
    check_that(drain(t.state().events).empty());
    check_that(!step.stop_requested);
    check_that(t.state().policy.get() == nullptr);
    check_that(step.next_wait_ms == 1000);
}

// Scenario: RPC-003/S-58 후킹 뒤 첫 문서가 25초 넘게 오지 않아도 DLL은 내려가지 않고 규칙 없음 상태로 다시 확인한다.
PURPLEX_TEST(no_document_after_25051_ms_keeps_the_dll_in_the_no_rules_state) {
    IntakeRig t;
    purplex_rpc::ProtectionWorker worker(t.state(), 50);
    const purplex_rpc::WorkerStep step = worker.step(25051, t.image().window());
    check_that(drain(t.state().events).empty());
    check_that(!step.stop_requested);
    check_that(t.state().policy.get() == nullptr);
    check_that(step.next_wait_ms == 1000);
}

// Scenario: RPC-003/S-58 후킹 뒤 첫 문서가 25초 넘게 오지 않아도 DLL은 내려가지 않고 규칙 없음 상태로 다시 확인한다.
PURPLEX_TEST(no_document_at_50000_ms_after_a_late_hook_keeps_the_dll_in_the_no_rules_state) {
    IntakeRig t;
    purplex_rpc::ProtectionWorker worker(t.state(), 24000);
    const purplex_rpc::WorkerStep step = worker.step(50000, t.image().window());
    check_that(drain(t.state().events).empty());
    check_that(!step.stop_requested);
    check_that(t.state().policy.get() == nullptr);
    check_that(step.next_wait_ms == 1000);
}

// Scenario: RPC-003/S-13 확인 주기와 이벤트 큐 줄 상한은 칸 정보를 따른다.
PURPLEX_TEST(no_document_uses_one_second_and_the_default_line_limit) {
    IntakeRig t;
    const purplex_rpc::IntakeResult result = t.check();
    check_that(result.next_wait_ms == 1000);
    check_that(result.queue_line_limit == 65536);
}

// Scenario: RPC-003/S-13 확인 주기와 이벤트 큐 줄 상한은 칸 정보를 따른다.
PURPLEX_TEST(slot_info_interval_and_line_limit_are_applied) {
    IntakeRig t;
    t.image().publish(3, rpc_test::numbered_document(3));
    t.image().put_u32(kSlotOneInfo + 24, 5);
    t.image().put_u32(kSlotOneInfo + 28, 1000);
    const purplex_rpc::IntakeResult result = t.check();
    check_that(result.next_wait_ms == 5000);
    check_that(result.queue_line_limit == 1000);
}

// Scenario: RPC-003/S-47 보호 중 규칙 확인 한 번이 오류로 끝나도 후킹을 풀지 않고 보고한다.
PURPLEX_TEST(an_error_before_the_policy_swap_reports_config_rejected_and_keeps_the_old_policy) {
    ThrowAt fault(IntakeStage::before_policy_swap);
    IntakeRig t(&fault);
    const std::string first = rpc_test::numbered_document(1);
    t.apply(1, first);
    drain(t.state().events);
    fault.armed = true;
    t.image().publish(2, rpc_test::numbered_document(2));
    t.check();
    const std::vector<std::string> lines = drain(t.state().events);
    check_that(lines.size() == 1);
    check_that(text_of(lines[0], "Operation") == "config_rejected");
    check_that(number_of(lines[0], "ConfigSequence") == 2);
    check_that(text_of(lines[0], "Reason") == "규칙 문서를 읽다가 오류가 났습니다");
    check_that(t.policy_hash() == hash_of(first));
    check_that(t.state().counters.snapshot(t.state().events).faults_caught == 1);
}

// Scenario: RPC-003/S-47 보호 중 규칙 확인 한 번이 오류로 끝나도 후킹을 풀지 않고 보고한다.
PURPLEX_TEST(an_error_after_the_policy_swap_still_reports_config_updated_for_the_new_policy) {
    ThrowAt fault(IntakeStage::after_policy_swap);
    IntakeRig t(&fault);
    t.apply(1, rpc_test::numbered_document(1));
    drain(t.state().events);
    fault.armed = true;
    const std::string second = rpc_test::numbered_document(2);
    t.image().publish(2, second);
    t.check();
    const std::vector<std::string> lines = drain(t.state().events);
    check_that(lines.size() == 1);
    check_that(text_of(lines[0], "Operation") == "config_updated");
    check_that(number_of(lines[0], "ConfigSequence") == 2);
    check_that(t.policy_hash() == hash_of(second));
    check_that(t.state().counters.snapshot(t.state().events).faults_caught == 1);
}
