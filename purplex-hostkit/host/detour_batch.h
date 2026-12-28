// Detours 걸기·풀기를 한 트랜잭션으로 묶는 공용 부품입니다(RPC-003 BR-1·BR-26·BR-61, LDAP-003 BR-7).
// 어느 함수를 어느 본문과 짝지을지는 부르는 DLL이 정합니다. 하드웨어 오류는 잡지 않고 부르는 쪽 울타리로 보냅니다.
#pragma once

#include <vector>

#include "kernel_handles.h"
#include "module_range.h"
#include "thread_hold.h"

namespace purplex_hostkit {

// 실제 후킹은 정적 CRT의 Release DLL에서만 한다(LDAP-003 BR-28, RPC-003 BR-7).
bool hooking_build();

// 크기를 읽지 못하면 빈 범위({0, 0})다.
ModuleRange module_range(HMODULE module);

class DetourBatch {
  public:
    DetourBatch();
    DetourBatch(const DetourBatch&) = delete;
    DetourBatch& operator=(const DetourBatch&) = delete;
    ~DetourBatch();

    // 스레드가 바뀌거나 위험한 위치에 있어 실패했으면 true다. 새 묶음으로 다시 하면 될 수 있다.
    bool threads_changed() const {
        return threads_.changed();
    }

    template <class Entry> void attach(Entry& original, Entry hook) {
        change(reinterpret_cast<void**>(&original), reinterpret_cast<void*>(hook), true);
    }
    template <class Entry> void detach(Entry& original, Entry hook) {
        change(reinterpret_cast<void**>(&original), reinterpret_cast<void*>(hook), false);
    }

  private:
    friend bool run_detour_batch(DetourBatch&, void (*)(DetourBatch&, void*), void*);

    bool begin();
    void change(void** original, void* hook, bool attach);
    bool commit();
    void release();

    ThreadHold threads_;
    // 걸거나 푸는 순간 스레드가 있으면 안 되는 자리.
    std::vector<ModuleRange> zones_;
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

// 걸기 전용. 스레드가 바뀌어 실패하면 새 묶음으로 몇 번 더 한다(core/attach_retry.h).
bool attach_detours(void (*fill)(DetourBatch&, void*), void* context);

} // namespace purplex_hostkit
