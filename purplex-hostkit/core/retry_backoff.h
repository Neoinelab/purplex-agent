// 전송 재시도 간격 계산입니다(BR-39). 잠들기는 호출자(host/)가 합니다.
#pragma once

#include <cstdint>

namespace purplex_hostkit {

class RetryBackoff {
  public:
    void record_failure() {
        // 상한에 닿은 뒤로는 간격이 그대로이므로 세지 않습니다. 횟수 제한 없이 재시도해도 넘치지 않습니다.
        if (failures_ < kFailuresAtCap) {
            ++failures_;
        }
    }

    void record_success() {
        failures_ = 0;
    }

    std::uint32_t failure_delay_ms() {
        record_failure();
        return next_delay_ms();
    }

    std::uint32_t next_delay_ms() const {
        if (failures_ == kFailuresAtCap) {
            return kMaxDelayMs;
        }
        return failures_ == 0 ? kFirstDelayMs : kFirstDelayMs << (failures_ - 1);
    }

  private:
    static constexpr std::uint32_t kFirstDelayMs = 100;
    static constexpr std::uint32_t kMaxDelayMs = 3000;
    static constexpr std::uint32_t kFailuresAtCap = 6;

    std::uint32_t failures_ = 0;
};

} // namespace purplex_hostkit
