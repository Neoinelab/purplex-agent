#include "detour_batch.h"

#include <detours.h>
#include <malloc.h>
#include <psapi.h>
#include <tlhelp32.h>

namespace purplex_hostkit {

namespace {

constexpr DWORD kThreadRights =
        THREAD_SUSPEND_RESUME | THREAD_GET_CONTEXT | THREAD_SET_CONTEXT | THREAD_QUERY_INFORMATION;

// 이 정적 라이브러리를 링크한 DLL의 범위를 구하려고 그 DLL 안의 주소 하나를 쓴다.
HMODULE linking_module() {
    MEMORY_BASIC_INFORMATION memory{};
    if (VirtualQuery(reinterpret_cast<const void*>(&linking_module), &memory, sizeof memory) == 0) {
        return nullptr;
    }
    return static_cast<HMODULE>(memory.AllocationBase);
}

} // namespace

bool hooking_build() {
#if defined(_DEBUG)
    return false;
#else
    return true;
#endif
}

ModuleRange module_range(HMODULE module) {
    MODULEINFO info{};
    if (module == nullptr || !GetModuleInformation(GetCurrentProcess(), module, &info, sizeof info)) {
        return {0, 0};
    }
    const auto base = reinterpret_cast<std::uintptr_t>(module);
    return {base, base + info.SizeOfImage};
}

DetourBatch::DetourBatch(std::vector<KernelResource>* pending) : pending_(pending) {
    if (!collect_threads()) {
        return;
    }
    if (pending_ != nullptr) {
        pending_->reserve(threads_.size());
    }
    module_ = module_range(linking_module());
    prepared_ = module_.end != 0;
}

DetourBatch::~DetourBatch() {
    release();
}

// 멈춘 스레드가 CRT 힙 잠금을 쥐면 Detours의 할당이 교착되므로 힙 잠금을 먼저 잡는다(BR-61).
bool DetourBatch::begin() {
    heap_ = reinterpret_cast<HANDLE>(_get_heap_handle());
    if (!prepared_ || heap_ == nullptr || heap_ != GetProcessHeap()) {
        return false;
    }
    heap_held_ = HeapLock(heap_) != FALSE;
    if (!heap_held_) {
        return false;
    }
    started_ = DetourTransactionBegin() == NO_ERROR;
    if (!started_) {
        DetourTransactionAbort();
    }
    return started_;
}

void DetourBatch::release() {
    __try {
        if (started_) {
            DetourTransactionAbort();
            started_ = false;
        }
    } __finally {
        if (heap_held_) {
            HeapUnlock(heap_);
            heap_held_ = false;
        }
    }
}

bool DetourBatch::enlist_threads() {
    for (auto& thread : threads_) {
        if (DetourUpdateThread(thread.handle.get()) != NO_ERROR) {
            return false;
        }
        if (pending_ != nullptr) {
            CONTEXT context{};
            context.ContextFlags = CONTEXT_CONTROL;
            if (!GetThreadContext(thread.handle.get(), &context)) {
                return false;
            }
            thread.in_module = module_.contains(context.Rip);
        }
    }
    return true;
}

// 없는 함수(nullptr)는 건너뛴다. 부르는 DLL이 찾지 못한 진입점을 그대로 넘겨도 된다.
void DetourBatch::change(void** original, void* hook, bool attach) {
    if (*original == nullptr) {
        return;
    }
    const auto status = attach ? DetourAttach(original, hook) : DetourDetach(original, hook);
    if (status != NO_ERROR) {
        failed_ = true;
    }
}

bool DetourBatch::finish() {
    if (failed_) {
        return false;
    }
    const auto result = DetourTransactionCommit();
    started_ = false;
    if (result == NO_ERROR && pending_ != nullptr) {
        for (auto& thread : threads_) {
            if (thread.in_module) {
                pending_->push_back(std::move(thread.handle));
            }
        }
    }
    return result == NO_ERROR;
}

bool DetourBatch::collect_threads() {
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
        if (entry.th32OwnerProcessID != GetCurrentProcessId() || entry.th32ThreadID == GetCurrentThreadId()) {
            continue;
        }
        KernelResource thread(OpenThread(kThreadRights, FALSE, entry.th32ThreadID));
        if (!thread) {
            // 목록을 찍은 뒤 끝난 스레드다. 그 밖의 실패는 멈추지 못한 스레드가 남으므로 걸지 않는다.
            if (GetLastError() == ERROR_INVALID_PARAMETER) {
                continue;
            }
            return false;
        }
        threads_.push_back({std::move(thread), false});
    } while (Thread32Next(snapshot.get(), &entry));
    return GetLastError() == ERROR_NO_MORE_FILES;
}

bool run_detour_batch(DetourBatch& batch, void (*fill)(DetourBatch&, void*), void* context) {
    __try {
        if (!batch.begin() || !batch.enlist_threads()) {
            return false;
        }
        fill(batch, context);
        return batch.finish();
    } __finally {
        batch.release();
    }
}

} // namespace purplex_hostkit
