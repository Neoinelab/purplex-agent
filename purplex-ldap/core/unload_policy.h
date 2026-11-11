// DLL을 내리기 전의 두 판단입니다(LDAP-004 BR-20, BR-23). 스레드 목록을 찍는 일은 host가 하고 판단만 여기서 한다.
#pragma once

#include <cstdint>
#include <optional>
#include <vector>

namespace purplex_ldap {

inline constexpr std::int64_t kUnhookGiveUpMs = 10000;
inline constexpr std::int64_t kUnhookRetryWaitMs = 100;

enum class UnhookAction {
    retry,
    give_up,
    proceed
};

struct UnhookDecision {
    UnhookAction action;
    std::int64_t wait_ms;
};

struct UnhookAttempt {
    bool succeeded;
    std::int64_t elapsed_ms; // 첫 풀기 시도를 시작한 때부터 잰 시간.
};

// 풀기는 매번 LSASS의 모든 스레드를 잠깐 멈추므로 끝없이 다시 시도하지 않는다(Q6).
inline UnhookDecision decide_after_unhook(const UnhookAttempt& attempt) {
    if (attempt.succeeded) {
        return {UnhookAction::proceed, 0};
    }
    if (attempt.elapsed_ms < kUnhookGiveUpMs) {
        return {UnhookAction::retry, kUnhookRetryWaitMs};
    }
    return {UnhookAction::give_up, 0};
}

struct ThreadPosition {
    std::uint32_t thread_id;
    bool finished;
    std::optional<std::uintptr_t> instruction;
};

// [begin, end)
struct ModuleRange {
    std::uintptr_t begin;
    std::uintptr_t end;
    constexpr bool contains(std::uintptr_t address) const {
        return address >= begin && address < end;
    }
};

enum class UnloadVerdict {
    may_unload,
    must_wait
};

// 위치를 모르는 스레드는 안으로 본다. 모를 때 DLL을 내리지 않는 쪽이 LSASS를 죽이지 않는다.
// 작업 스레드는 DLL을 내리는 주체라 보지 않는다.
inline UnloadVerdict judge_threads(
        const std::vector<ThreadPosition>& threads, const ModuleRange& module, std::uint32_t worker_thread_id
) {
    for (const ThreadPosition& thread : threads) {
        if (thread.thread_id == worker_thread_id || thread.finished) {
            continue;
        }
        if (!thread.instruction.has_value() || module.contains(*thread.instruction)) {
            return UnloadVerdict::must_wait;
        }
    }
    return UnloadVerdict::may_unload;
}

} // namespace purplex_ldap
