// 이벤트 번호와 시각 찍기입니다(BR-38). 큐에 넣기 전에 찍어, 재전송해도 값이 같습니다.
#pragma once

#include <atomic>
#include <cstdint>

namespace purplex_hostkit {

class UnixClock {
  public:
    virtual ~UnixClock() = default;
    virtual std::int64_t now_unix_ms() const = 0;
};

struct EventStamp {
    std::uint64_t event_id;
    std::int64_t timestamp_ms;
};

class EventStamper {
  public:
    explicit EventStamper(const UnixClock& clock) : clock_(clock) {}

    // 후킹 스레드들이 동시에 부릅니다. 번호만 겹치지 않으면 되므로 순서 제약이 필요 없습니다.
    EventStamp next() {
        return EventStamp{next_id_.fetch_add(1, std::memory_order_relaxed), clock_.now_unix_ms()};
    }

  private:
    const UnixClock& clock_;
    std::atomic<std::uint64_t> next_id_{1};
};

} // namespace purplex_hostkit
