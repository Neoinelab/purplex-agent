#include "protection_worker.h"

#include <algorithm>

namespace purplex_rpc {

WorkerStep ProtectionWorker::step(std::int64_t now_ms, const purplex_hostkit::MemoryWindow& window) {
    const std::uint64_t pushed_before = state_.management_pushed.load(std::memory_order_relaxed);
    const IntakeResult intake = intake_.check(window);
    // 쓰던 호출이 모두 끝난 이전 정책을 여기서 해제합니다. 요청 스레드는 해제하지 않습니다.
    state_.policy.collect();
    counters_.set_interval_ms(static_cast<std::int64_t>(intake.report_interval_sec) * 1000);
    report_counters(now_ms);
    const bool wake_sender = state_.management_pushed.load(std::memory_order_relaxed) != pushed_before;
    return WorkerStep{std::min(intake.next_wait_ms, counters_.wait_ms(now_ms)), false, wake_sender};
}

void ProtectionWorker::report_counters(std::int64_t now_ms) {
    try {
        const purplex_hostkit::DllCounters current = state_.counters.snapshot(state_.events);
        if (!counters_.check(now_ms, current)) {
            return;
        }
        purplex_hostkit::ManagementEvent event;
        event.kind = purplex_hostkit::ManagementKind::dll_counters;
        event.counters = current;
        state_.push_management(std::move(event));
    } catch (...) {
        state_.counters.other_lost();
    }
}

} // namespace purplex_rpc
