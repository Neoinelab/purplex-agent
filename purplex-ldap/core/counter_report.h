// 누적 수 보고(dll_counters)를 보낼 때와 보호 해제 알림 앞에 두는 순서입니다(LDAP-004 BR-27).
#pragma once

#include <cstdint>
#include <string>
#include <string_view>
#include <vector>

#include "event_stamp.h"
#include "management_line.h"

namespace purplex_ldap {

inline constexpr std::int64_t kCounterReportIntervalMs = 60000;

// 늦게 확인해도 한 번만 보내고 기준을 그때로 옮긴다. 밀린 주기를 몰아서 보내지 않는다.
class CounterReportSchedule {
  public:
    explicit CounterReportSchedule(std::int64_t protection_added_ms) : last_ms_(protection_added_ms) {}
    bool due(std::int64_t now_ms) const {
        return now_ms - last_ms_ >= kCounterReportIntervalMs;
    }
    std::int64_t wait_ms(std::int64_t now_ms) const {
        const std::int64_t left = kCounterReportIntervalMs - (now_ms - last_ms_);
        return left > 0 ? left : 0;
    }
    void reported(std::int64_t now_ms) {
        last_ms_ = now_ms;
    }

  private:
    std::int64_t last_ms_;
};

// 두 줄을 차례로 찍어 번호가 이어지게 한다. 만들지 못한 줄은 빈 문자열이고 호출자가 유실로 센다(BR-28).
std::vector<std::string> build_removal_lines(
        const purplex_hostkit::DllCounters& counters,
        std::string_view reason,
        purplex_hostkit::EventStamper& stamper
);

} // namespace purplex_ldap
