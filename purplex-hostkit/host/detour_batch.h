// Detours 걸기·풀기를 한 트랜잭션으로 묶는 공용 부품입니다(RPC-003 BR-1·BR-26·BR-61, LDAP-003 BR-7).
// 어느 함수를 어느 본문과 짝지을지는 부르는 DLL이 정합니다. 하드웨어 오류는 잡지 않고 부르는 쪽 울타리로 보냅니다.
#pragma once

#include <vector>

#include "kernel_handles.h"
#include "module_range.h"

namespace purplex_hostkit {

// 실제 후킹은 정적 CRT의 Release DLL에서만 한다(LDAP-003 BR-28, RPC-003 BR-7).
bool hooking_build();

// 크기를 읽지 못하면 빈 범위({0, 0})다.
ModuleRange module_range(HMODULE module);

class DetourBatch {
  public:
    // pending이 있으면 확정할 때 이 DLL 안에 멈춰 있던 스레드를 담는다(LDAP 풀기만 씀).
    explicit DetourBatch(std::vector<KernelResource>* pending = nullptr);
    DetourBatch(const DetourBatch&) = delete;
    DetourBatch& operator=(const DetourBatch&) = delete;
    ~DetourBatch();

    template <class Entry> void attach(Entry& original, Entry hook) {
        change(reinterpret_cast<void**>(&original), reinterpret_cast<void*>(hook), true);
    }
    template <class Entry> void detach(Entry& original, Entry hook) {
        change(reinterpret_cast<void**>(&original), reinterpret_cast<void*>(hook), false);
    }

  private:
    friend bool run_detour_batch(DetourBatch&, void (*)(DetourBatch&, void*), void*);

    struct TrackedThread {
        KernelResource handle;
        bool in_module = false;
    };

    bool begin();
    bool enlist_threads();
    void change(void** original, void* hook, bool attach);
    bool finish();
    void release();
    bool collect_threads();

    std::vector<TrackedThread> threads_;
    std::vector<KernelResource>* pending_;
    ModuleRange module_{};
    HANDLE heap_ = nullptr;
    bool heap_held_ = false;
    bool started_ = false;
    bool failed_ = false;
    bool prepared_ = false;
};

// fill이 attach/detach를 부른 뒤 한 번에 확정한다. 하나라도 실패하면 아무것도 바꾸지 않고 false다.
// 오류가 나도 __finally에서 트랜잭션을 취소하고 힙 잠금을 푼다. 하드웨어 오류는 호출자에게 그대로 간다.
bool run_detour_batch(DetourBatch& batch, void (*fill)(DetourBatch&, void*), void* context);

} // namespace purplex_hostkit
