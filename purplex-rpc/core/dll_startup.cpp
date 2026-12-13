#include "dll_startup.h"

#include "counter_report.h"
#include "fault_barrier.h"

namespace purplex_rpc {

namespace {

// 사유 문구는 스펙 BR-10 표와 한 글자도 달라지면 안 됩니다. 에이전트와 운영자가 이 글자로 원인을 찾습니다.
constexpr const char* kDebugBuildReason = "Debug DLL은 후킹을 시작하지 않습니다. Release DLL을 사용하세요";
constexpr const char* kRulesLibraryReason = "규칙 DLL을 준비하지 못했습니다";
constexpr const char* kNoEntryPointReason = "후킹할 RPC 진입점이 없습니다";
constexpr const char* kFirstDocumentTimeoutReason = "첫 RPC 규칙 문서 대기 시간 초과 (25초)";
constexpr const char* kAttachReason = "후킹을 시작하지 못했습니다";
constexpr const char* kWorkErrorReason = "DLL 작업 오류";

enum class AttachOutcome {
    attached,
    rolled_back,
    faulted
};

} // namespace

StartupVerdict DllStartup::run() {
    // 후킹 전 단계의 예외와 하드웨어 오류는 후킹 요청이 없었으므로 DLL을 내려도 됩니다.
    // 첫 문서 확인 중의 오류도 여기서 잡혀 거부가 아니라 DLL 작업 오류가 됩니다(BR-77, 9절 Q22).
    const std::string_view reason = purplex_hostkit::fault_barrier(
            state_.counters.faults(),
            [] {
                return std::string_view(kWorkErrorReason);
            },
            [this](purplex_hostkit::BarrierCall<std::string_view>&) {
                return prepare();
            }
    );
    if (!reason.empty()) {
        const StartupVerdict verdict = removed(reason, StartupVerdict::not_hooked_unload);
        if (first_rejected_) {
            report_first_rejection();
        }
        return verdict;
    }
    return attach();
}

std::string_view DllStartup::prepare() {
    if (!steps_.is_release_build()) {
        return kDebugBuildReason;
    }
    if (!steps_.prepare_rules_library()) {
        return kRulesLibraryReason;
    }
    if (steps_.select_entry_points() == 0) {
        return kNoEntryPointReason;
    }
    return wait_first_document();
}

std::string_view DllStartup::wait_first_document() {
    // 한 시도는 통로 열기(이미 열었으면 건너뜀) 뒤 첫 문서 확인입니다. 정책을 넣은 뒤에만 후킹합니다(BR-9).
    for (;;) {
        if (!channel_open_) {
            channel_open_ = steps_.open_trusted_channel();
        }
        if (channel_open_) {
            const IntakeOutcome outcome = intake_.check_first(steps_.rules_window());
            if (outcome == IntakeOutcome::applied) {
                return {};
            }
            // 거부한 문서는 기다려도 바뀌지 않으므로 25초를 채우지 않고 끝냅니다(BR-77).
            if (outcome == IntakeOutcome::rejected) {
                first_rejected_ = true;
                return intake_.rejection_reason();
            }
        }
        if (steps_.elapsed_ms() >= kFirstDocumentWaitLimitMs) {
            return kFirstDocumentTimeoutReason;
        }
        steps_.wait_ms(kFirstDocumentRetryMs);
    }
}

StartupVerdict DllStartup::attach() {
    const AttachOutcome outcome = purplex_hostkit::fault_barrier(
            state_.counters.faults(),
            [] {
                return AttachOutcome::faulted;
            },
            [this](purplex_hostkit::BarrierCall<AttachOutcome>&) {
                return steps_.attach_hooks() ? AttachOutcome::attached : AttachOutcome::rolled_back;
            }
    );
    if (outcome == AttachOutcome::rolled_back) {
        return removed(kAttachReason, StartupVerdict::not_hooked_unload);
    }
    if (outcome == AttachOutcome::faulted) {
        return removed(kAttachReason, StartupVerdict::not_hooked_keep_dll);
    }
    announce_protection();
    return StartupVerdict::hooked;
}

void DllStartup::announce_protection() {
    // 두 줄 모두 적용한 첫 문서의 값입니다(BR-11). 보고를 만들지 못해도 보호는 시작합니다.
    try {
        intake_.report_first_applied(purplex_hostkit::ManagementKind::protection_added);
        intake_.report_first_applied(purplex_hostkit::ManagementKind::config_updated);
    } catch (...) {
        state_.counters.other_lost();
    }
    // 후킹 본문은 이 표시를 본 뒤에야 판정합니다. 두 관리 줄이 일반 이벤트보다 앞서게 하는 순서입니다(BR-11, BR-42).
    state_.protection_started.store(true, std::memory_order_release);
}

void DllStartup::report_first_rejection() {
    // 거부 보고는 protection_removed 뒤에 옵니다. LDAP DLL이 첫 문서를 거부할 때와 같은 순서입니다(BR-77).
    try {
        intake_.report_first_rejected();
    } catch (...) {
        state_.counters.other_lost();
    }
}

StartupVerdict DllStartup::removed(std::string_view reason, StartupVerdict verdict) {
    try {
        const purplex_hostkit::RemovalReport report{
                state_.counters.snapshot(state_.events), std::string(reason), state_.process
        };
        state_.push_management_lines(purplex_hostkit::build_removal_lines(report, state_.stamper));
    } catch (...) {
        state_.counters.other_lost();
    }
    return verdict;
}

} // namespace purplex_rpc
