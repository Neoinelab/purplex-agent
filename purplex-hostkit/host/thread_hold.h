// 코드를 바꾸는 동안 이 프로세스의 다른 스레드를 모두 멈추고 재개합니다. 후킹 묶음(DetourBatch)만 씁니다.
#pragma once

#include <cstdint>
#include <span>
#include <vector>

#include "kernel_handles.h"
#include "module_range.h"

namespace purplex_hostkit {

// 멈춘 스레드가 힙의 내부 잠금을 쥐고 있을 수 있다. 그래서 hold_all부터 resume까지 부른 스레드는 할당하면 안 된다.
// 그사이의 operator delete는 재개한 뒤로 미룬다(thread_hold.cpp).
class ThreadHold {
  public:
    ThreadHold() = default;
    ThreadHold(const ThreadHold&) = delete;
    ThreadHold& operator=(const ThreadHold&) = delete;
    ~ThreadHold();

    // 멈추기 전에 부른다. 스레드 목록과 여유 자리를 준비한다.
    bool prepare();
    // forbidden 안에 있는 스레드가 하나라도 있으면 false다. 실패해도 resume을 불러야 한다.
    bool hold_all(std::span<const ModuleRange> forbidden);
    void resume();

    // 스레드가 바뀌거나 막힌 자리에 있어 실패했으면 true다. 새로 하면 될 수 있다.
    bool changed() const {
        return changed_;
    }

  private:
    struct TrackedThread {
        KernelResource handle;
        DWORD id = 0;
        bool held = false;
    };

    bool hold(TrackedThread& thread, std::span<const ModuleRange> forbidden);
    bool track(KernelResource&& thread, DWORD id);
    bool tracked(DWORD id) const;
    bool collect_first();
    bool collect_new();

    std::vector<TrackedThread> threads_;
    bool changed_ = false;
    bool holding_ = false;
};

// 부른 스레드가 다른 스레드를 멈춘 동안이면 메모리를 나중에 놓도록 맡고 true를 돌려준다.
bool release_memory_later(void* block);

} // namespace purplex_hostkit
