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

IntakeResult RuleIntake::check_once(const purplex_hostkit::MemoryWindow& window) {
    const purplex_hostkit::SharedReadResult read =
            purplex_hostkit::read_shared_document({window, last_sequence_, nullptr}, document_);
    if (read.kind != purplex_hostkit::SharedReadKind::rejected &&
        read.kind != purplex_hostkit::SharedReadKind::document) {
        return current_wait();
    }
    // 거부한 문서도 다시 읽지 않도록 번호를 기억합니다. 같은 문서로 거부 보고가 되풀이되지 않습니다.
    last_sequence_ = read.sequence;
    attempt_.sequence = read.sequence;
    attempt_.slot_hash = read.document_hash;
    attempt_.interval_sec = read.check_interval_sec;
    attempt_.line_limit = read.queue_line_limit;
    attempt_.report_interval_sec = read.report_interval_sec;
    if (read.kind == purplex_hostkit::SharedReadKind::rejected) {
        report_rejected(read.reason);
        return current_wait();
    }
    apply();
    return current_wait();
}

void RuleIntake::apply() {
    std::string first_error;
    std::unique_ptr<RpcPolicy> next = RpcPolicy::compile(document_, first_error);
    if (next == nullptr) {
        report_rejected(first_error.empty() ? kApplyFailedReason : std::string_view(first_error));
        return;
    }
    if (observer_ != nullptr) {
        observer_->reached(IntakeStage::before_policy_swap);
    }
    if (!state_.policy.replace(std::move(next))) {
        report_rejected(kRetentionReason);
        return;
    }
    attempt_.applied = true;
    if (observer_ != nullptr) {
        observer_->reached(IntakeStage::after_policy_swap);
    }
    adopt_slot_settings();
    report_updated();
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
            report_updated();
            return;
        }
        report_rejected(kReadFaultReason);
    } catch (...) {
        state_.counters.other_lost();
    }
}

void RuleIntake::report_updated() {
    // 정규화 문서를 그대로 컴파일하므로 문서 해시와 규칙 묶음 해시가 같은 값입니다(BR-19).
    const RpcPolicy* policy = state_.policy.get();
    purplex_hostkit::ManagementEvent event;
    event.kind = purplex_hostkit::ManagementKind::config_updated;
    event.config_sequence = attempt_.sequence;
    event.document_hash = policy->hash();
    event.ruleset_hash = policy->hash();
    event.rule_count = static_cast<std::uint32_t>(policy->rule_count());
    state_.push_management(std::move(event));
    attempt_.reported = true;
}

void RuleIntake::report_rejected(std::string_view reason) {
    purplex_hostkit::ManagementEvent event;
    event.kind = purplex_hostkit::ManagementKind::config_rejected;
    event.config_sequence = attempt_.sequence;
    event.document_hash = attempt_.slot_hash;
    event.reason.assign(reason);
    state_.push_management(std::move(event));
    attempt_.reported = true;
}

} // namespace purplex_rpc
