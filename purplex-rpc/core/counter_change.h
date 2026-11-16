// 보호 중 누적 수 보고(dll_counters)의 시점입니다. 정해진 주기(기본 30초)마다 확인하고 값이 바뀌었을 때만 보냅니다(RPC-003 BR-72).
#pragma once

#include <cstdint>

#include "counter_report.h"
#include "management_line.h"

namespace purplex_rpc {

class CounterChangeSchedule {
  public:
    explicit CounterChangeSchedule(std::int64_t protection_added_ms) : schedule_(protection_added_ms) {}

    // 보낼 때면 그 값을 보낸 값으로 기억하고 true다. 확인 시점은 값이 같아도 now로 옮긴다.
    bool check(std::int64_t now_ms, const purplex_hostkit::DllCounters& current);

    std::int64_t wait_ms(std::int64_t now_ms) const {
        return schedule_.wait_ms(now_ms);
    }

    void set_interval_ms(std::int64_t interval_ms) {
        schedule_.set_interval_ms(interval_ms);
    }

  private:
    purplex_hostkit::CounterReportSchedule schedule_;
    purplex_hostkit::DllCounters sent_{};
};

} // namespace purplex_rpc
