// RPC DLL이 로드된 뒤 버린 이벤트 수와 잡은 오류 수입니다. 관리 이벤트 dll_counters로 보냅니다(RPC-003 BR-71).
#pragma once

#include <atomic>
#include <cstdint>

#include "event_queue.h"
#include "fault_barrier.h"
#include "management_line.h"

namespace purplex_rpc {

class RpcCounters {
  public:
    // 줄 만들기 실패, 보고를 만들지 못함, 배경 작업 오류처럼 큐 상한이 아닌 이유로 버린 것.
    void other_lost() {
        other_lost_.fetch_add(1, std::memory_order_relaxed);
    }
    void diagnostics_lost() {
        diagnostics_lost_.fetch_add(1, std::memory_order_relaxed);
    }
    // 전송 스레드처럼 원자 칸을 직접 받는 공용 부품에 넘깁니다. 이 칸의 값도 OtherLost에 들어갑니다.
    std::atomic<std::uint64_t>& other_lost_cell() {
        return other_lost_;
    }
    purplex_hostkit::FaultCounter& faults() {
        return faults_;
    }

    // RPC DLL에는 연결 표가 없어 ConnectionsDropped는 언제나 0이다. 관리 줄 차선이 차서 버린 줄은 OtherLost로 센다.
    purplex_hostkit::DllCounters snapshot(const purplex_hostkit::EventQueue& queue) const {
        return purplex_hostkit::DllCounters{
                0,
                queue.general_lost_count(),
                other_lost_.load(std::memory_order_relaxed) + queue.management_lost_count(),
                diagnostics_lost_.load(std::memory_order_relaxed),
                faults_.caught()
        };
    }

  private:
    std::atomic<std::uint64_t> other_lost_{0};
    std::atomic<std::uint64_t> diagnostics_lost_{0};
    purplex_hostkit::FaultCounter faults_;
};

} // namespace purplex_rpc
