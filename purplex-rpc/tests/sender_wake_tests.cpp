#include <cstdint>
#include <string>
#include <vector>

#include "intake_rig.h"
#include "line_probe.h"
#include "native_test.h"
#include "protection_worker.h"

namespace {

using rpc_test::drain;
using rpc_test::IntakeRig;
using rpc_test::operation_of;

// 보호를 0밀리초에 시작한 규칙 없음 상태에서 now_ms에 한 주기를 돌고, 깨우기 알림과 그 주기에 넣은 관리 줄을 돌려준다.
struct StepOutcome {
    bool wake;
    std::vector<std::string> operations;
};

StepOutcome step_at(IntakeRig& t, std::int64_t now_ms) {
    purplex_rpc::ProtectionWorker worker(t.state(), 0);
    const purplex_rpc::WorkerStep step = worker.step(now_ms, t.image().window());
    StepOutcome outcome{step.wake_sender, {}};
    for (const std::string& line : drain(t.state().events)) {
        outcome.operations.push_back(operation_of(line));
    }
    return outcome;
}

} // namespace

// Scenario: RPC-003/S-61 규칙 받기 스레드는 한 주기 동안 관리 줄을 새로 넣었을 때만 전송 스레드를 깨우라고 알린다.
PURPLEX_TEST(an_idle_step_without_documents_or_counter_changes_does_not_wake_the_sender) {
    IntakeRig t;
    t.start_protection();
    const StepOutcome outcome = step_at(t, 1000);
    check_that(outcome.operations.empty());
    check_that(!outcome.wake);
}

// Scenario: RPC-003/S-61 규칙 받기 스레드는 한 주기 동안 관리 줄을 새로 넣었을 때만 전송 스레드를 깨우라고 알린다.
PURPLEX_TEST(a_step_that_applies_a_new_document_wakes_the_sender_for_config_updated) {
    IntakeRig t;
    t.start_protection();
    t.image().publish(1, rpc_test::three_rule_document());
    const StepOutcome outcome = step_at(t, 1000);
    check_that(outcome.operations == std::vector<std::string>{"config_updated"});
    check_that(outcome.wake);
}

// Scenario: RPC-003/S-61 규칙 받기 스레드는 한 주기 동안 관리 줄을 새로 넣었을 때만 전송 스레드를 깨우라고 알린다.
PURPLEX_TEST(a_step_that_reports_changed_counters_at_60000_ms_wakes_the_sender_for_dll_counters) {
    IntakeRig t;
    t.start_protection();
    t.state().counters.other_lost();
    const StepOutcome outcome = step_at(t, 60000);
    check_that(outcome.operations == std::vector<std::string>{"dll_counters"});
    check_that(outcome.wake);
}

// Scenario: RPC-003/S-61 규칙 받기 스레드는 한 주기 동안 관리 줄을 새로 넣었을 때만 전송 스레드를 깨우라고 알린다.
PURPLEX_TEST(a_step_before_the_counter_interval_does_not_wake_the_sender) {
    IntakeRig t;
    t.start_protection();
    t.state().counters.other_lost();
    const StepOutcome outcome = step_at(t, 59999);
    check_that(outcome.operations.empty());
    check_that(!outcome.wake);
}

// Scenario: RPC-003/S-61 규칙 받기 스레드는 한 주기 동안 관리 줄을 새로 넣었을 때만 전송 스레드를 깨우라고 알린다.
PURPLEX_TEST(a_line_left_unsent_from_the_previous_step_does_not_wake_the_sender_again) {
    // 에이전트가 멈춰 줄이 남아 있어도 매 주기 깨우지 않아야 재시도 간격이 지켜진다(BR-50, BR-78).
    IntakeRig t;
    t.start_protection();
    t.image().publish(1, rpc_test::three_rule_document());
    purplex_rpc::ProtectionWorker worker(t.state(), 0);
    check_that(worker.step(1000, t.image().window()).wake_sender);
    const purplex_rpc::WorkerStep second = worker.step(2000, t.image().window());
    check_that(t.state().events.management_line_count() == 1);
    check_that(!second.wake_sender);
}
