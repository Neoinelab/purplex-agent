// LDAP-001 테스트 지원: 테스트가 시간을 직접 옮기는 Unix 밀리초 시계입니다.
#pragma once

#include <cstdint>

#include "event_stamp.h"

namespace hostkit_test {

class FakeClock : public purplex_hostkit::UnixClock {
  public:
    explicit FakeClock(std::int64_t start_ms) : now_ms_(start_ms) {
    }

    void set(std::int64_t now_ms) {
        now_ms_ = now_ms;
    }

    std::int64_t now_unix_ms() const override {
        return now_ms_;
    }

  private:
    std::int64_t now_ms_;
};

} // namespace hostkit_test
