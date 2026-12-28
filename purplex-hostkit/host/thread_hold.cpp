#include "thread_hold.h"

#include "patch_safety.h"

#include <tlhelp32.h>

#include <algorithm>
#include <atomic>
#include <cstdlib>

namespace purplex_hostkit {

namespace {

constexpr DWORD kThreadRights =
        SYNCHRONIZE | THREAD_SUSPEND_RESUME | THREAD_GET_CONTEXT | THREAD_SET_CONTEXT | THREAD_QUERY_INFORMATION;

// 멈춘 동안 새 스레드를 만들 수 있는 것은 다른 프로세스뿐이라 보통 두 번이면 목록이 그대로다.
constexpr int kThreadRounds = 8;

// 이 동안 다른 스레드가 모두 멈춰 있으므로 짧게 둔다.
constexpr DWORD kThreadExitWaitMs = 10;

// 멈춘 동안에는 할당할 수 없으므로 그사이 생길 스레드의 자리를 미리 잡는다.
constexpr std::size_t kSpareThreads = 256;

// 다른 스레드를 멈춘 스레드의 ID. 0이면 멈춘 동안이 아니다.
std::atomic<DWORD> holder{0};

// 멈춘 동안 놓은 메모리. 블록 자신의 앞 8바이트를 다음 블록을 가리키는 데 쓴다. 멈춘 스레드만 만진다.
void* deferred = nullptr;

bool defer_free(void* block) {
    const DWORD thread = holder.load(std::memory_order_relaxed);
    if (thread == 0 || thread != GetCurrentThreadId()) {
        return false;
    }
    *static_cast<void**>(block) = deferred;
    deferred = block;
    return true;
}

void free_deferred() {
    while (deferred != nullptr) {
        void* const next = *static_cast<void**>(deferred);
        std::free(deferred);
        deferred = next;
    }
}

// 문서에 없는 ntdll 함수지만 자기 프로세스의 스레드만 돌려준다. Toolhelp는 시스템 전체를 훑어 수십 ms가 걸리므로
// 모든 스레드를 멈춘 동안에는 이 함수를 쓴다.
// metrics:allow-params NtGetNextThread의 OS 시그니처가 인자 6개다.
using NextThread = LONG(NTAPI*)(HANDLE, HANDLE, ACCESS_MASK, ULONG, ULONG, PHANDLE);
constexpr LONG kNoMoreEntries = static_cast<LONG>(0x8000001A);

// 찾기는 loader lock을 잡으므로 스레드를 멈추기 전에 한 번 불러 둔다.
NextThread next_thread() {
    static const auto function =
            reinterpret_cast<NextThread>(GetProcAddress(GetModuleHandleW(L"ntdll.dll"), "NtGetNextThread"));
    return function;
}

} // namespace

bool release_memory_later(void* block) {
    return defer_free(block);
}

ThreadHold::~ThreadHold() {
    resume();
}

// 멈춘 동안 새 스레드를 찾을 함수가 없으면 안전하게 바꿀 수 없으므로 실패한다.
bool ThreadHold::prepare() {
    if (next_thread() == nullptr || !collect_first()) {
        return false;
    }
    threads_.reserve(threads_.size() + kSpareThreads);
    return true;
}

void ThreadHold::resume() {
    if (!holding_) {
        return;
    }
    holding_ = false;
    for (auto& thread : threads_) {
        if (thread.held) {
            ResumeThread(thread.handle.get());
            thread.held = false;
        }
    }
    holder.store(0, std::memory_order_relaxed);
    free_deferred();
}

// 여기서부터 resume까지는 힙을 쓰지 않는다. 멈춘 스레드가 힙의 내부 잠금을 쥐고 있으면 영원히 기다린다.
// 목록을 찍은 뒤 멈추기 전에 생긴 스레드는 바뀌는 중인 함수 앞부분을 실행할 수 있다.
// 그래서 모두 멈춘 뒤 목록을 다시 찍고, 새 스레드가 없을 때까지 되풀이한다.
bool ThreadHold::hold_all(std::span<const ModuleRange> forbidden) {
    holding_ = true;
    holder.store(GetCurrentThreadId(), std::memory_order_relaxed);
    std::size_t held = 0;
    for (int round = 0; round < kThreadRounds; ++round) {
        for (; held < threads_.size(); ++held) {
            if (!hold(threads_[held], forbidden)) {
                return false;
            }
        }
        if (!collect_new()) {
            return false;
        }
        if (held == threads_.size()) {
            return true;
        }
    }
    changed_ = true;
    return false;
}

bool ThreadHold::hold(TrackedThread& thread, std::span<const ModuleRange> forbidden) {
    const HANDLE handle = thread.handle.get();
    CONTEXT context{};
    context.ContextFlags = CONTEXT_CONTROL;
    thread.held = SuspendThread(handle) != MAXDWORD;
    // SuspendThread는 요청만 하고 돌아온다. 위치를 읽어야 정말 멈춘 뒤가 된다.
    if (thread.held && GetThreadContext(handle, &context)) {
        if (!in_any_zone(context.Rip, forbidden)) {
            return true;
        }
    } else if (WaitForSingleObject(handle, kThreadExitWaitMs) == WAIT_OBJECT_0) {
        // 끝나는 중인 스레드는 멈출 수 없지만 사용자 코드로 돌아오지 않는다.
        return true;
    }
    changed_ = true;
    return false;
}

// 멈춘 동안에는 자리를 늘리지 않는다. 늘리면 할당이 일어난다.
bool ThreadHold::track(KernelResource&& thread, DWORD id) {
    if (holding_ && threads_.size() == threads_.capacity()) {
        changed_ = true;
        return false;
    }
    threads_.push_back({std::move(thread), id});
    return true;
}

bool ThreadHold::tracked(DWORD id) const {
    return std::any_of(threads_.begin(), threads_.end(), [id](const TrackedThread& thread) { return thread.id == id; });
}

bool ThreadHold::collect_first() {
    const KernelResource snapshot(CreateToolhelp32Snapshot(TH32CS_SNAPTHREAD, 0));
    if (!snapshot) {
        return false;
    }
    THREADENTRY32 entry{};
    entry.dwSize = sizeof entry;
    if (!Thread32First(snapshot.get(), &entry)) {
        return false;
    }
    do {
        if (entry.th32OwnerProcessID != GetCurrentProcessId() || entry.th32ThreadID == GetCurrentThreadId() ||
            tracked(entry.th32ThreadID)) {
            continue;
        }
        KernelResource thread(OpenThread(kThreadRights, FALSE, entry.th32ThreadID));
        if (!thread) {
            // 목록을 찍은 뒤 끝난 스레드다. 그 밖의 실패는 멈추지 못한 스레드가 남으므로 걸지 않는다.
            if (GetLastError() == ERROR_INVALID_PARAMETER) {
                continue;
            }
            changed_ = true;
            return false;
        }
        if (!track(std::move(thread), entry.th32ThreadID)) {
            return false;
        }
    } while (Thread32Next(snapshot.get(), &entry));
    return GetLastError() == ERROR_NO_MORE_FILES;
}

bool ThreadHold::collect_new() {
    const NextThread read_next = next_thread();
    // 다음 스레드를 읽을 때까지 앞 스레드의 핸들이 살아 있어야 한다.
    KernelResource passed;
    HANDLE cursor = nullptr;
    for (;;) {
        HANDLE found = nullptr;
        const LONG status = read_next(GetCurrentProcess(), cursor, kThreadRights, 0, 0, &found);
        if (status == kNoMoreEntries) {
            return true;
        }
        if (status < 0) {
            changed_ = true;
            return false;
        }
        cursor = found;
        KernelResource thread(found);
        const DWORD id = GetThreadId(found);
        if (id == GetCurrentThreadId() || tracked(id)) {
            passed = std::move(thread);
        } else if (!track(std::move(thread), id)) {
            return false;
        }
    }
}

} // namespace purplex_hostkit

// Detours는 확정하거나 취소할 때 스레드가 멈춘 채로 delete를 부른다. 그 메모리는 재개한 뒤에 놓는다.
// 이 라이브러리를 링크한 DLL 안에서만 쓰인다. 멈춘 동안이 아니면 원래처럼 바로 놓는다.
void operator delete(void* block) noexcept {
    if (block != nullptr && !purplex_hostkit::release_memory_later(block)) {
        std::free(block);
    }
}
