#include "detour_batch.h"

#include "attach_retry.h"
#include "patch_safety.h"

#include <detours.h>
#include <malloc.h>
#include <psapi.h>

namespace purplex_hostkit {

namespace {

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

DetourBatch::DetourBatch() {
    module_ = module_range(linking_module());
    prepared_ = module_.end != 0 && threads_.prepare();
}

DetourBatch::~DetourBatch() {
    release();
}

// 힙 잠금은 LDAP DLL과 RPC DLL의 묶음이 서로의 작업 스레드를 멈추지 않고 차례로 돌게 한다(RPC-003 BR-61).
// 이 잠금만으로는 작은 할당의 내부 잠금(LFH)을 막지 못하므로, 멈춘 동안에는 힙을 아예 쓰지 않는다.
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
        threads_.resume();
        if (heap_held_) {
            HeapUnlock(heap_);
            heap_held_ = false;
        }
    }
}

// 없는 함수(nullptr)는 건너뛴다. 부르는 DLL이 찾지 못한 진입점을 그대로 넘겨도 된다.
void DetourBatch::change(void** original, void* hook, bool attach) {
    if (*original == nullptr) {
        return;
    }
    LONG status = NO_ERROR;
    if (attach) {
        void* target = nullptr;
        status = DetourAttachEx(original, hook, nullptr, &target, nullptr);
        zones_.push_back(attach_zone(reinterpret_cast<std::uintptr_t>(target)));
    } else {
        // 걸려 있는 동안 원래 함수 자리는 중간 코드의 시작을 가리킨다. Detours는 그 앞 8바이트에 있는 스레드만
        // 옮기므로 직접 막는다. 본문이 그 주소를 읽고 부르기 직전일 수 있어 이 DLL 안도 막는다.
        zones_.push_back(detach_zone(reinterpret_cast<std::uintptr_t>(*original)));
        zones_.push_back(module_);
        status = DetourDetach(original, hook);
    }
    if (status != NO_ERROR) {
        failed_ = true;
    }
}

// 멈춘 스레드를 Detours(DetourUpdateThread)에 맡기지 않는다. 4.0.1은 옮길 자리를 3비트로 적어, 앞부분을 8바이트 이상
// 덮어쓰면 첫 명령의 스레드를 엉뚱한 자리로 옮긴다. ThreadHold가 옮길 스레드가 없을 때만 여기로 보낸다.
bool DetourBatch::commit() {
    const auto result = DetourTransactionCommit();
    started_ = false;
    return result == NO_ERROR;
}

bool run_detour_batch(DetourBatch& batch, void (*fill)(DetourBatch&, void*), void* context) {
    __try {
        if (!batch.begin()) {
            return false;
        }
        // 바꿀 함수를 등록하는 일은 할당하므로 스레드를 멈추기 전에 끝낸다.
        fill(batch, context);
        return !batch.failed_ && batch.threads_.hold_all(batch.zones_) && batch.commit();
    } __finally {
        batch.release();
    }
}

bool attach_detours(void (*fill)(DetourBatch&, void*), void* context) {
    for (int attempts = 1;; ++attempts) {
        bool changed = false;
        {
            DetourBatch batch;
            if (run_detour_batch(batch, fill, context)) {
                return true;
            }
            changed = batch.threads_changed();
        }
        if (!retry_attach(attempts, changed)) {
            return false;
        }
        Sleep(kAttachRetryMs);
    }
}

} // namespace purplex_hostkit
