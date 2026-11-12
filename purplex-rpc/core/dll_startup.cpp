#include "dll_startup.h"

#include "counter_report.h"
#include "fault_barrier.h"

namespace purplex_rpc {

namespace {

// 사유 문구는 스펙 BR-10 표와 한 글자도 달라지면 안 됩니다. 에이전트와 운영자가 이 글자로 원인을 찾습니다.
constexpr const char* kDebugBuildReason = "Debug DLL은 후킹을 시작하지 않습니다. Release DLL을 사용하세요";
constexpr const char* kRulesLibraryReason = "규칙 DLL을 준비하지 못했습니다";
constexpr const char* kNoEntryPointReason = "후킹할 RPC 진입점이 없습니다";
constexpr const char* kChannelTimeoutReason = "첫 RPC 규칙 문서 대기 시간 초과 (25초)";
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
    const char* reason = purplex_hostkit::fault_barrier(
            state_.counters.faults(),
            [] {
                return kWorkErrorReason;
            },
            [this](purplex_hostkit::BarrierCall<const char*>&) {
                return prepare();
            }
    );
    if (reason != nullptr) {
        return removed(reason, StartupVerdict::not_hooked_unload);
    }
    return attach();
}

const char* DllStartup::prepare() {
    if (!steps_.is_release_build()) {
        return kDebugBuildReason;
    }
    if (!steps_.prepare_rules_library()) {
        return kRulesLibraryReason;
    }
    if (steps_.select_entry_points() == 0) {
        return kNoEntryPointReason;
    }
    // 첫 문서는 기다리지 않습니다. 통로를 열 수 있으면 바로 후킹합니다(BR-9).
    while (!steps_.open_trusted_channel()) {
        if (steps_.elapsed_ms() >= kChannelWaitLimitMs) {
            return kChannelTimeoutReason;
        }
        steps_.wait_ms(kChannelRetryMs);
    }
    return nullptr;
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
    // 첫 문서 전이므로 해시는 빈 글자입니다(BR-11). 보고를 만들지 못해도 보호는 시작합니다.
    try {
        purplex_hostkit::ManagementEvent event;
        event.kind = purplex_hostkit::ManagementKind::protection_added;
        event.document_hash = std::nullopt;
        event.ruleset_hash = std::nullopt;
        state_.push_management(std::move(event));
    } catch (...) {
        state_.counters.other_lost();
    }
    // 후킹 본문은 이 표시를 본 뒤에야 판정합니다. protection_added가 첫 관리 줄이 되게 하는 순서입니다(BR-11, BR-42).
    state_.protection_started.store(true, std::memory_order_release);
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
