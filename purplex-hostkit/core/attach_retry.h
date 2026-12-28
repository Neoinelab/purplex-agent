// 후킹을 걸다가 스레드가 바뀌어 실패했을 때 다시 걸지 정합니다. 잠들기와 거는 일은 호출자(host/)가 합니다.
#pragma once

#include <cstdint>

namespace purplex_hostkit {

// 걸 때마다 대상 프로세스의 모든 스레드를 잠깐 멈추므로 횟수를 작게 둡니다.
inline constexpr int kAttachAttempts = 5;
inline constexpr std::uint32_t kAttachRetryMs = 50;

// 스레드 변화가 아닌 실패(함수 앞부분을 바꿀 수 없음 등)는 다시 해도 같으므로 바로 포기합니다.
constexpr bool retry_attach(int attempts_made, bool threads_changed) {
    return threads_changed && attempts_made < kAttachAttempts;
}

} // namespace purplex_hostkit
