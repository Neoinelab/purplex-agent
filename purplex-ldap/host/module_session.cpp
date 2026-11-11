#include "module_session.h"
#include <array>
#include <filesystem>
#include <stdexcept>
#include <delayimp.h>

namespace purplex_ldap {
namespace {
constexpr DWORD kDelayLoadFailures[] = {
    static_cast<DWORD>(VcppException(ERROR_SEVERITY_ERROR, ERROR_MOD_NOT_FOUND)),
    static_cast<DWORD>(VcppException(ERROR_SEVERITY_ERROR, ERROR_PROC_NOT_FOUND)),
    static_cast<DWORD>(VcppException(ERROR_SEVERITY_ERROR, ERROR_INVALID_PARAMETER)),
};

int delay_load_filter(DWORD code) {
    for (const auto failure : kDelayLoadFailures) {
        if (code == failure) { return EXCEPTION_EXECUTE_HANDLER; }
    }
    return EXCEPTION_CONTINUE_SEARCH;
}

// 요청 스레드가 첫 규칙 함수 호출에서 지연 로드 도우미를 돌리지 않게 작업 스레드에서 미리 연결한다.
// 함수가 없으면 도우미는 SEH 예외를 올리고 fault_barrier는 이를 잡지 않으므로 여기서 실패 값으로 바꾼다.
HRESULT bind_rules_functions() {
    __try { return __HrLoadAllImportsForDll(kRulesDllName); }
    __except (delay_load_filter(GetExceptionCode())) { return HRESULT_FROM_WIN32(ERROR_PROC_NOT_FOUND); }
}

std::int64_t tick_now() { return static_cast<std::int64_t>(GetTickCount64()); }

// 풀기에 성공한 뒤 스레드 위치를 확인하고도 남는 짧은 창(Detours 트램펄린 등)을 덮는 유예다(LDAP-004 Q9).
constexpr DWORD kUnloadGraceMs = 500;
} // namespace

ModuleSession::ModuleSession(HMODULE module) : module_(module), receiver_(state_) { set_runtime(&state_); }
ModuleSession::~ModuleSession() { finish(); set_runtime(nullptr); }

void ModuleSession::run() {
    sender_ = std::jthread([this] {
        while (!state_.stopping.load()) {
            purplex_hostkit::fault_barrier(state_.faults, [] { return 0; }, [&](auto&) { transmit_events(state_); return 0; });
        }
    });
    if (!supported_hook_build()) {
        state_.announce_removal("Debug DLL은 후킹을 시작하지 않습니다. Release DLL을 사용하세요");
        return;
    }
    diagnostic_writer_ = std::jthread([this] {
        purplex_hostkit::fault_barrier(state_.faults, [] { return 0; }, [&](auto&) { write_diagnostics(state_); return 0; });
    });
    std::array<wchar_t, 32768> path{};
    const auto length = GetModuleFileNameW(module_, path.data(), static_cast<DWORD>(path.size()));
    if (length == 0 || length >= path.size()) { throw std::runtime_error("LDAP DLL 경로를 읽지 못했습니다"); }
    const auto rules_path = std::filesystem::path(std::wstring_view(path.data(), length)).parent_path() / kRulesDllName;
    rules_.reset(LoadLibraryExW(rules_path.c_str(), nullptr, LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR | LOAD_LIBRARY_SEARCH_SYSTEM32));
    if (!rules_) { throw std::runtime_error("규칙 DLL을 불러오지 못했습니다"); }
    if (FAILED(bind_rules_functions())) { throw std::runtime_error("규칙 DLL 함수를 미리 연결하지 못했습니다"); }
    const auto deadline = GetTickCount64() + 25000;
    bool received = false;
    while (GetTickCount64() < deadline) {
        const auto result = receiver_.poll(true);
        if (result == ReceiveStatus::failed) { return; }
        if (result == ReceiveStatus::accepted) { received = true; break; }
        Sleep(50);
    }
    if (!received) { state_.announce_removal("첫 후킹 설정 문서 대기 시간 초과 (25초)"); return; }
    if (!change_hooks(true)) { state_.announce_removal("후킹을 시작하지 못했습니다"); return; }
    attached_ = true;
    receiver_.announce_initial();
    state_.ready.store(true, std::memory_order_release);
    resolver_ = std::jthread([this] {
        while (!state_.stopping.load()) {
            purplex_hostkit::fault_barrier(state_.faults, [] { return 0; }, [&](auto&) { resolve_requester_names(state_); return 0; });
        }
    });
    watch_rules();
}

// 규칙 확인 주기와 누적 수 보고 주기(protection_added 뒤 60초마다, LDAP-004 BR-27) 중 먼저 오는 때에 깬다.
void ModuleSession::watch_rules() {
    CounterReportSchedule reports(tick_now());
    auto next_poll = tick_now() + receiver_.wait_ms();
    const HANDLE events[] = {state_.unload.get(), state_.changed.get()};
    for (;;) {
        const auto now = tick_now();
        const auto until_poll = next_poll > now ? next_poll - now : 0;
        const auto until_report = reports.wait_ms(now);
        const auto wait = static_cast<DWORD>(until_poll < until_report ? until_poll : until_report);
        const auto signaled = WaitForMultipleObjects(2, events, FALSE, wait);
        if (signaled == WAIT_OBJECT_0) { return; }
        if (signaled == WAIT_FAILED) { throw std::runtime_error("규칙 변경 신호 대기 오류"); }
        if (reports.due(tick_now())) {
            try { state_.report_counters(); } catch (...) { state_.count_lost(); }
            reports.reported(tick_now());
        }
        if (signaled == WAIT_TIMEOUT && tick_now() < next_poll) { continue; }
        const auto received_cycle = purplex_hostkit::fault_barrier(state_.faults, [] { return 0; }, [&](auto&) {
            receiver_.poll(false); return 1;
        });
        if (received_cycle == 0) {
            try { receiver_.report_receive_failure(); } catch (...) { state_.count_lost(); }
        }
        state_.policy.collect();
        next_poll = tick_now() + receiver_.wait_ms();
    }
}

// 걸기·풀기 중 하드웨어 오류는 LDAP-001 BR-42의 코드만 잡아 그 시도를 실패로 세고 잡은 오류 수를 늘린다(LDAP-004 BR-21).
bool ModuleSession::change_hooks(bool attach) noexcept {
    return purplex_hostkit::fault_barrier(state_.faults, [] { return 0; }, [&](auto&) {
        return update_hooks(state_.functions, attach, attach ? nullptr : &pending_threads_) ? 1 : 0;
    }) == 1;
}

// 풀기는 LSASS의 모든 스레드를 잠깐 멈추므로 10초가 지나면 더 시도하지 않는다(LDAP-004 BR-20, Q6).
bool ModuleSession::release_hooks() noexcept {
    const auto started = tick_now();
    for (;;) {
        const auto released = change_hooks(false);
        const auto decision = decide_after_unhook({released, tick_now() - started});
        if (decision.action == UnhookAction::proceed) { return true; }
        if (decision.action == UnhookAction::give_up) { return false; }
        Sleep(static_cast<DWORD>(decision.wait_ms));
    }
}

// 남은 후킹이 DLL 코드와 정책·연결 표·이름 캐시를 계속 쓰므로 아무것도 해제하지 않고 작업 스레드만 끝낸다(LDAP-004 BR-24).
// 판정은 이미 멈췄으므로(ready=false) 남은 후킹은 원래 함수만 부른다.
void ModuleSession::leave_hooks_behind() noexcept {
    hooks_left_behind_ = true;
    announce_removal("후킹을 10초 안에 풀지 못해 DLL을 남겨 둡니다");
    drain_management();
    stop_workers();
}

void ModuleSession::announce_removal(std::string_view reason) noexcept {
    try { state_.announce_removal(reason); } catch (...) { state_.count_lost(); }
}

// 관리 이벤트가 실제 전송되어 큐에서 빠질 때까지 기다리되 끊긴 파이프는 5초로 제한한다.
void ModuleSession::drain_management() noexcept {
    const auto drain_deadline = GetTickCount64() + 5000;
    while (state_.events.management_line_count() != 0 && GetTickCount64() < drain_deadline) { Sleep(10); }
}

void ModuleSession::stop_workers() noexcept {
    state_.stopping.store(true, std::memory_order_release);
    SetEvent(state_.sender_wake.get());
    for (auto* worker : {&sender_, &resolver_, &diagnostic_writer_}) {
        while (worker->joinable()) {
            try { worker->join(); } catch (...) { Sleep(1000); }
        }
    }
}

// 순서는 LDAP-004 BR-22다. 판정을 먼저 멈춰 풀기 동안 들어온 요청은 원래 함수로만 간다(BR-19).
void ModuleSession::finish() noexcept {
    if (finished_) { return; }
    finished_ = true;
    state_.ready.store(false, std::memory_order_release);
    const bool unhooked = attached_;
    if (attached_) {
        if (!release_hooks()) { leave_hooks_behind(); return; }
        attached_ = false;
        announce_removal("제거 신호 또는 DLL 작업 종료");
    }
    for (const auto& thread : pending_threads_) {
        while (!thread_left_module(thread.get(), module_)) { Sleep(10); }
    }
    while (!state_.readers.empty()) { Sleep(10); }
    drain_management();
    stop_workers();
    if (unhooked) {
        // 호출 수를 줄인 뒤에도 스레드는 DLL 안의 마무리 명령을 몇 개 더 실행한다(리뷰 Major 3).
        wait_until_threads_leave(module_);
        Sleep(kUnloadGraceMs);
    }
}
} // namespace purplex_ldap
