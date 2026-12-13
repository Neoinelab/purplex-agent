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

// 일련번호 1의 문서를 적용하고 0밀리초에 보호를 시작한 상태에서 now_ms에 한 주기를 돌고, 깨우기 알림과 그 주기에 넣은 관리 줄을 돌려준다.
struct StepOutcome {
    bool wake;
    std::vector<std::string> operations;
};

StepOutcome step_at(IntakeRig& t, std::int64_t now_ms) {
    purplex_rpc::ProtectionWorker worker(t.state(), t.intake(), 0);
    const purplex_rpc::WorkerStep step = worker.step(now_ms, t.image().window());
    StepOutcome outcome{step.wake_sender, {}};
    for (const std::string& line : drain(t.state().events)) {
        outcome.operations.push_back(operation_of(line));
    }
    return outcome;
}

} // namespace

// Scenario: RPC-003/S-61 규칙 받기 스레드는 한 주기 동안 관리 줄을 새로 넣었을 때만 전송 스레드를 깨우라고 알린다.
PURPLEX_TEST(an_idle_step_without_new_documents_or_counter_changes_does_not_wake_the_sender) {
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
    t.image().publish(2, rpc_test::three_rule_document());
    const StepOutcome outcome = step_at(t, 1000);
    check_that(outcome.operations == std::vector<std::string>{"config_updated"});
    check_that(outcome.wake);
}

// Scenario: RPC-003/S-61 규칙 받기 스레드는 한 주기 동안 관리 줄을 새로 넣었을 때만 전송 스레드를 깨우라고 알린다.
PURPLEX_TEST(a_step_that_reports_changed_counters_at_30000_ms_wakes_the_sender_for_dll_counters) {
    IntakeRig t;
    t.start_protection();
    t.state().counters.other_lost();
    const StepOutcome outcome = step_at(t, 30000);
    check_that(outcome.operations == std::vector<std::string>{"dll_counters"});
    check_that(outcome.wake);
}

// Scenario: RPC-003/S-61 규칙 받기 스레드는 한 주기 동안 관리 줄을 새로 넣었을 때만 전송 스레드를 깨우라고 알린다.
PURPLEX_TEST(a_step_before_the_counter_interval_does_not_wake_the_sender) {
    IntakeRig t;
    t.start_protection();
    t.state().counters.other_lost();
    const StepOutcome outcome = step_at(t, 29999);
    check_that(outcome.operations.empty());
    check_that(!outcome.wake);
}

// Scenario: RPC-003/S-61 규칙 받기 스레드는 한 주기 동안 관리 줄을 새로 넣었을 때만 전송 스레드를 깨우라고 알린다.
PURPLEX_TEST(a_line_left_unsent_from_the_previous_step_does_not_wake_the_sender_again) {
    // 에이전트가 멈춰 줄이 남아 있어도 매 주기 깨우지 않아야 재시도 간격이 지켜진다(BR-50, BR-78).
    IntakeRig t;
    t.start_protection();
    t.image().publish(2, rpc_test::three_rule_document());
    purplex_rpc::ProtectionWorker worker(t.state(), t.intake(), 0);
    check_that(worker.step(1000, t.image().window()).wake_sender);
    const purplex_rpc::WorkerStep second = worker.step(2000, t.image().window());
    check_that(t.state().events.management_line_count() == 1);
    check_that(!second.wake_sender);
}

namespace {

// 보고 주기 10초(머리말 +24가 10)인 정상 문서를 공유 메모리에 두고 새 유실 5건을 만든 뒤, now_ms에 한 주기를 돈다.
StepOutcome step_with_a_10_second_document_at(IntakeRig& t, std::int64_t now_ms) {
    t.image().publish(2, rpc_test::three_rule_document());
    t.image().put_report_interval(10);
    for (int i = 0; i < 5; ++i) {
        t.state().counters.other_lost();
    }
    return step_at(t, now_ms);
}

bool contains_dll_counters(const StepOutcome& outcome) {
    for (const std::string& operation : outcome.operations) {
        if (operation == "dll_counters") {
            return true;
        }
    }
    return false;
}

} // namespace

// Scenario: LDAP-005/S-18 RPC 작업 스레드는 문서를 적용한 주기로 보고 시각을 확인한다.
PURPLEX_TEST(with_a_10_second_document_a_step_at_9999_ms_adds_no_dll_counters_line) {
    // Given 보고 주기 10초 정상 문서와 새 유실 5건이 있는 작업 스레드(protection_added는 0밀리초).
    IntakeRig t;
    t.start_protection();
    // When 문서를 적용한 뒤 9999밀리초에 한 주기를 돈다.
    const StepOutcome outcome = step_with_a_10_second_document_at(t, 9999);
    // Then 새로 넣은 관리 줄에 dll_counters는 없다.
    check_that(!contains_dll_counters(outcome));
}

// Scenario: LDAP-005/S-18 RPC 작업 스레드는 문서를 적용한 주기로 보고 시각을 확인한다.
PURPLEX_TEST(with_a_10_second_document_a_step_at_10000_ms_adds_a_dll_counters_line) {
    // Given 보고 주기 10초 정상 문서와 새 유실 5건이 있는 작업 스레드(protection_added는 0밀리초).
    IntakeRig t;
    t.start_protection();
    // When 문서를 적용한 뒤 10000밀리초에 한 주기를 돈다.
    const StepOutcome outcome = step_with_a_10_second_document_at(t, 10000);
    // Then 새로 넣은 관리 줄에 dll_counters가 있다.
    check_that(contains_dll_counters(outcome));
}
