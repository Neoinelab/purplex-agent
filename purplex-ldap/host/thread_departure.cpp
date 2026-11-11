// DLL을 내리기 전에 다른 스레드가 DLL 코드를 떠났는지 확인한다(LDAP-003 BR-19, LDAP-004 BR-22·BR-23).
// 판단 규칙은 core의 judge_threads가 정하고, 여기서는 스레드 목록과 명령 위치만 읽는다.
#include "function_bindings.h"
#include <tlhelp32.h>
#include <psapi.h>
#include <optional>
#include <vector>

namespace purplex_ldap {
namespace {

constexpr DWORD kRecheckMs = 10;

class ThreadPause {
  public:
    explicit ThreadPause(HANDLE thread) : thread_(thread), held_(SuspendThread(thread) != MAXDWORD) {}
    ~ThreadPause() { if (held_) { ResumeThread(thread_); } }
    ThreadPause(const ThreadPause&) = delete;
    ThreadPause& operator=(const ThreadPause&) = delete;
    bool held() const { return held_; }
  private:
    HANDLE thread_;
    bool held_;
};

// 멈춘 스레드가 힙 잠금을 쥐고 있을 수 있으므로 멈춘 동안에는 할당하지 않는다.
std::optional<std::uintptr_t> instruction_of(HANDLE thread) {
    ThreadPause pause(thread);
    if (!pause.held()) { return std::nullopt; }
    CONTEXT context{}; context.ContextFlags = CONTEXT_CONTROL;
    if (!GetThreadContext(thread, &context)) { return std::nullopt; }
    return static_cast<std::uintptr_t>(context.Rip);
}

// 열지 못한 이유가 "이미 없는 스레드"가 아니면 위치를 모르는 것으로 둔다(BR-23).
ThreadPosition position_of(DWORD thread_id) {
    KernelResource thread(OpenThread(SYNCHRONIZE | THREAD_SUSPEND_RESUME | THREAD_GET_CONTEXT, FALSE, thread_id));
    if (!thread) { return {thread_id, GetLastError() == ERROR_INVALID_PARAMETER, std::nullopt}; }
    if (WaitForSingleObject(thread.get(), 0) == WAIT_OBJECT_0) { return {thread_id, true, std::nullopt}; }
    return {thread_id, false, instruction_of(thread.get())};
}

// 작업 스레드 자신은 멈추면 교착되므로 목록에 넣지 않는다.
bool read_positions(std::vector<ThreadPosition>& positions, DWORD worker) {
    positions.clear();
    KernelResource snapshot(CreateToolhelp32Snapshot(TH32CS_SNAPTHREAD, 0));
    if (!snapshot) { return false; }
    THREADENTRY32 entry{}; entry.dwSize = sizeof entry;
    if (!Thread32First(snapshot.get(), &entry)) { return false; }
    do {
        if (entry.th32OwnerProcessID != GetCurrentProcessId() || entry.th32ThreadID == worker) { continue; }
        const ThreadPosition position = position_of(entry.th32ThreadID);
        positions.push_back(position);
    } while (Thread32Next(snapshot.get(), &entry));
    return GetLastError() == ERROR_NO_MORE_FILES;
}

bool threads_outside(std::vector<ThreadPosition>& positions, HMODULE module) {
    const auto range = module_range(module);
    const auto worker = GetCurrentThreadId();
    return range.end != 0 && read_positions(positions, worker) && judge_threads(positions, range, worker) == UnloadVerdict::may_unload;
}
} // namespace

ModuleRange module_range(HMODULE module) {
    MODULEINFO info{};
    if (!GetModuleInformation(GetCurrentProcess(), module, &info, sizeof info)) { return {0, 0}; }
    const auto base = reinterpret_cast<std::uintptr_t>(module);
    return {base, base + info.SizeOfImage};
}

bool thread_left_module(HANDLE thread, HMODULE module) {
    const auto range = module_range(module);
    if (range.end == 0) { return false; }
    DWORD exit_code = STILL_ACTIVE;
    if (GetExitCodeThread(thread, &exit_code) && exit_code != STILL_ACTIVE) { return true; }
    const auto instruction = instruction_of(thread);
    return instruction.has_value() && !range.contains(*instruction);
}

// 풀기에 이미 성공해 새 호출은 들어오지 않으므로 시간 상한 없이 기다린다(Q7). 기다림은 DLL을 늦게 내릴 뿐이다.
void wait_until_threads_leave(HMODULE module) {
    std::vector<ThreadPosition> positions;
    for (;;) {
        try {
            if (threads_outside(positions, module)) { return; }
        } catch (...) {
            // 목록을 담지 못하면 안을 모르는 것이므로 내리지 않고 다시 찍는다.
            positions.clear();
        }
        Sleep(kRecheckMs);
    }
}

} // namespace purplex_ldap
