#include "module_session.h"
#include <array>
#include <filesystem>
#include <stdexcept>

namespace purplex_ldap {

ModuleSession::ModuleSession(HMODULE module) : module_(module), receiver_(state_) { set_runtime(&state_); }
ModuleSession::~ModuleSession() { finish(); set_runtime(nullptr); }

void ModuleSession::run() {
    sender_ = std::jthread([this] {
        while (!state_.stopping.load()) {
            purplex_hostkit::fault_barrier(state_.faults, [] { return 0; }, [&](auto&) { transmit_events(state_); return 0; });
        }
    });
    if (!supported_hook_build()) {
        state_.management({ManagementKind::protection_removed, 0, 0, 0, 0, "Debug DLL은 후킹을 시작하지 않습니다. Release DLL을 사용하세요"});
        return;
    }
    diagnostic_writer_ = std::jthread([this] {
        purplex_hostkit::fault_barrier(state_.faults, [] { return 0; }, [&](auto&) { write_diagnostics(state_); return 0; });
    });
    std::array<wchar_t, 32768> path{};
    const auto length = GetModuleFileNameW(module_, path.data(), static_cast<DWORD>(path.size()));
    if (length == 0 || length >= path.size()) { throw std::runtime_error("LDAP DLL 경로를 읽지 못했습니다"); }
    const auto rules_path = std::filesystem::path(std::wstring_view(path.data(), length)).parent_path() / L"purplex-rules.dll";
    rules_.reset(LoadLibraryExW(rules_path.c_str(), nullptr, LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR | LOAD_LIBRARY_SEARCH_SYSTEM32));
    if (!rules_) { throw std::runtime_error("규칙 DLL을 불러오지 못했습니다"); }
    const auto deadline = GetTickCount64() + 25000;
    bool received = false;
    while (GetTickCount64() < deadline) {
        const auto result = receiver_.poll(true);
        if (result == ReceiveStatus::failed) { return; }
        if (result == ReceiveStatus::accepted) { received = true; break; }
        Sleep(50);
    }
    if (!received) { state_.management({ManagementKind::protection_removed, 0, 0, 0, 0, "첫 후킹 설정 문서 대기 시간 초과 (25초)"}); return; }
    if (!update_hooks(state_.functions, true)) {
        state_.management({ManagementKind::protection_removed, 0, 0, 0, 0, "후킹을 시작하지 못했습니다"}); return;
    }
    attached_ = true;
    receiver_.announce_initial();
    state_.ready.store(true, std::memory_order_release);
    resolver_ = std::jthread([this] {
        while (!state_.stopping.load()) {
            purplex_hostkit::fault_barrier(state_.faults, [] { return 0; }, [&](auto&) { resolve_requester_names(state_); return 0; });
        }
    });
    const HANDLE events[] = {state_.unload.get(), state_.changed.get()};
    for (;;) {
        const auto wait = WaitForMultipleObjects(2, events, FALSE, receiver_.wait_ms());
        if (wait == WAIT_OBJECT_0) { return; }
        if (wait == WAIT_FAILED) { throw std::runtime_error("규칙 변경 신호 대기 오류"); }
        const auto received_cycle = purplex_hostkit::fault_barrier(state_.faults, [] { return 0; }, [&](auto&) {
            receiver_.poll(false); return 1;
        });
        if (received_cycle == 0) {
            try { receiver_.report_receive_failure(); } catch (...) { state_.count_lost(); }
        }
        state_.policy.collect();
    }
}

void ModuleSession::finish() noexcept {
    if (finished_) { return; }
    state_.ready.store(false, std::memory_order_release);
    if (attached_) {
        // 해제하지 못한 DLL을 내리면 함수 입구가 해제된 코드를 가리킨다. 성공할 때까지 남는다.
        while (attached_) {
            try { if (update_hooks(state_.functions, false, &pending_threads_)) { attached_ = false; } }
            catch (...) { state_.count_lost(); }
            if (attached_) { Sleep(100); }
        }
        try { state_.management({ManagementKind::protection_removed, 0, 0, 0, 0, "제거 신호 또는 DLL 작업 종료"}); }
        catch (...) { state_.count_lost(); }
    }
    for (const auto& thread : pending_threads_) {
        while (!thread_left_module(thread.get(), module_)) { Sleep(10); }
    }
    while (!state_.readers.empty()) { Sleep(10); }
    // 관리 이벤트가 실제 전송되어 큐에서 빠질 때까지 기다리되 끊긴 파이프는 5초로 제한한다.
    const auto drain_deadline = GetTickCount64() + 5000;
    while (state_.events.management_line_count() != 0 && GetTickCount64() < drain_deadline) { Sleep(10); }
    state_.stopping.store(true, std::memory_order_release);
    SetEvent(state_.sender_wake.get());
    for (auto* worker : {&sender_, &resolver_, &diagnostic_writer_}) {
        while (worker->joinable()) {
            try { worker->join(); } catch (...) { Sleep(1000); }
        }
    }
    finished_ = true;
}
} // namespace purplex_ldap
