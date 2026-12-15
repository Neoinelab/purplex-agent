#include "rule_intake.h"

#include <memory>
#include <string>
#include <utility>

#include "fault_barrier.h"

namespace purplex_rpc {

namespace {

constexpr std::string_view kApplyFailedReason = "규칙 문서를 적용하지 못했습니다";
constexpr std::string_view kRetentionReason = "진행 중인 요청의 이전 정책 보관 상한 초과";
constexpr std::string_view kReadFaultReason = "규칙 문서를 읽다가 오류가 났습니다";

} // namespace

IntakeResult RuleIntake::check(const purplex_hostkit::MemoryWindow& window) {
    attempt_ = Attempt{};
    bool faulted = false;
    const IntakeResult result = purplex_hostkit::fault_barrier(
            state_.counters.faults(),
            [this, &faulted] {
                faulted = true;
                return current_wait();
            },
            [this, &window](purplex_hostkit::BarrierCall<IntakeResult>&) {
                return check_once(window);
            }
    );
    if (faulted) {
        report_after_fault();
        return current_wait();
    }
    return result;
}

IntakeOutcome RuleIntake::check_first(const purplex_hostkit::MemoryWindow& window) {
    attempt_ = Attempt{};
    return take(window);
}

void RuleIntake::report_first_applied(purplex_hostkit::ManagementKind kind) {
    report_applied(kind);
}

void RuleIntake::report_first_rejected() {
    report_rejected();
}

IntakeResult RuleIntake::check_once(const purplex_hostkit::MemoryWindow& window) {
    const IntakeOutcome outcome = take(window);
    if (outcome == IntakeOutcome::applied) {
        report_applied(purplex_hostkit::ManagementKind::config_updated);
    } else if (outcome == IntakeOutcome::rejected) {
        report_rejected();
    }
    return current_wait();
}

IntakeOutcome RuleIntake::take(const purplex_hostkit::MemoryWindow& window) {
    state_.debug_logging.store(purplex_hostkit::debug_logging_requested(window), std::memory_order_relaxed);
    const purplex_hostkit::SharedReadResult read =
            purplex_hostkit::read_shared_document({window, last_sequence_, nullptr}, document_);
    if (read.kind != purplex_hostkit::SharedReadKind::rejected &&
        read.kind != purplex_hostkit::SharedReadKind::document) {
        return IntakeOutcome::no_new_document;
    }
    // 거부한 문서도 다시 읽지 않도록 번호를 기억합니다. 같은 문서로 거부 보고가 되풀이되지 않습니다.
    last_sequence_ = read.sequence;
    attempt_.sequence = read.sequence;
    attempt_.slot_hash = read.document_hash;
    attempt_.interval_sec = read.check_interval_sec;
    attempt_.line_limit = read.queue_line_limit;
    attempt_.report_interval_sec = read.report_interval_sec;
    if (read.kind == purplex_hostkit::SharedReadKind::rejected) {
        return reject(read.reason);
    }
    return apply();
}

IntakeOutcome RuleIntake::apply() {
    // 지금 받지 않는 규칙이 든 문서는 적용하지 않고 이전 정책을 둔다(PRD FR-RULE-07·08).
    const std::string banned = RpcPolicy::enforcement_error(document_);
    if (!banned.empty()) {
        return reject(banned);
    }
    std::string first_error;
    std::unique_ptr<RpcPolicy> next = RpcPolicy::compile(document_, first_error);
    if (next == nullptr) {
        return reject(first_error.empty() ? kApplyFailedReason : std::string_view(first_error));
    }
    if (observer_ != nullptr) {
        observer_->reached(IntakeStage::before_policy_swap);
    }
    if (!state_.policy.replace(std::move(next))) {
        return reject(kRetentionReason);
    }
    attempt_.applied = true;
    if (observer_ != nullptr) {
        observer_->reached(IntakeStage::after_policy_swap);
    }
    adopt_slot_settings();
    return IntakeOutcome::applied;
}

IntakeOutcome RuleIntake::reject(std::string_view reason) {
    attempt_.reason.assign(reason);
    return IntakeOutcome::rejected;
}

void RuleIntake::adopt_slot_settings() {
    interval_ms_ = static_cast<std::int64_t>(attempt_.interval_sec) * 1000;
    line_limit_ = attempt_.line_limit;
    report_interval_sec_ = attempt_.report_interval_sec;
    state_.events.set_line_limit(line_limit_);
}

void RuleIntake::report_after_fault() {
    // 보고 자체가 실패하면 더 할 수 있는 일이 없으므로 셈만 남깁니다.
    try {
        if (attempt_.sequence == 0 || attempt_.reported) {
            return;
        }
        if (attempt_.applied) {
            adopt_slot_settings();
            report_applied(purplex_hostkit::ManagementKind::config_updated);
            return;
        }
        attempt_.reason.assign(kReadFaultReason);
        report_rejected();
    } catch (...) {
        state_.counters.other_lost();
    }
}

void RuleIntake::report_applied(purplex_hostkit::ManagementKind kind) {
    // 정규화 문서를 그대로 컴파일하므로 문서 해시와 규칙 묶음 해시가 같은 값입니다(BR-19).
    const RpcPolicy* policy = state_.policy.get();
    purplex_hostkit::ManagementEvent event;
    event.kind = kind;
    event.config_sequence = attempt_.sequence;
    event.document_hash = policy->hash();
    event.ruleset_hash = policy->hash();
    event.rule_count = static_cast<std::uint32_t>(policy->rule_count());
    state_.push_management(std::move(event));
    attempt_.reported = true;
}

void RuleIntake::report_rejected() {
    purplex_hostkit::ManagementEvent event;
    event.kind = purplex_hostkit::ManagementKind::config_rejected;
    event.config_sequence = attempt_.sequence;
    event.document_hash = attempt_.slot_hash;
    event.reason = attempt_.reason;
    state_.push_management(std::move(event));
    attempt_.reported = true;
}

} // namespace purplex_rpc
