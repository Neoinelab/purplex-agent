// DLL의 두 시계입니다(RPC-003 BR-1). 이벤트 시각은 벽시계, 주기와 제한 시간은 단조 시계로 잽니다.
#pragma once

#include <cstdint>

#include "event_stamp.h"
#include "kernel_handles.h"

namespace purplex_hostkit {

class SystemUnixClock : public UnixClock {
  public:
    std::int64_t now_unix_ms() const override;
};

// 벽시계 조정이 주기와 만료를 앞당기거나 미루지 않게 한다(LDAP-004 BR-18).
class TickClock : public UnixClock {
  public:
    std::int64_t now_unix_ms() const override {
        return static_cast<std::int64_t>(GetTickCount64());
    }
};

inline std::int64_t tick_now() {
    return static_cast<std::int64_t>(GetTickCount64());
}

} // namespace purplex_hostkit
