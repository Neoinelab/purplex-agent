// RPC DLL 시작 순서의 판단입니다. Windows 쪽 일은 StartupSteps가 하고, 여기서는 순서와 실패 사유만 정합니다
// (RPC-003 BR-8~BR-11, BR-67).
#pragma once

#include <cstddef>
#include <cstdint>
#include <string_view>

#include "protection_state.h"

namespace purplex_rpc {

class StartupSteps {
  public:
    virtual ~StartupSteps() = default;
    virtual bool is_release_build() = 0;
    virtual bool prepare_rules_library() = 0;
    // 후킹할 진입점 수입니다.
    virtual std::size_t select_entry_points() = 0;
    virtual bool open_trusted_channel() = 0;
    // 모두 걸렸으면 true, 되돌려 아무것도 걸리지 않았으면 false입니다.
    virtual bool attach_hooks() = 0;
    virtual std::int64_t elapsed_ms() = 0;
    virtual void wait_ms(std::int64_t milliseconds) = 0;
};

// keep_dll은 걸기 도중 오류를 잡은 경우입니다. 걸린 것이 남았을 수 있어 DLL을 내리지 않습니다(BR-67).
enum class StartupVerdict {
    hooked,
    not_hooked_unload,
    not_hooked_keep_dll
};

inline constexpr std::int64_t kChannelWaitLimitMs = 25000;
inline constexpr std::int64_t kChannelRetryMs = 250;

class DllStartup {
  public:
    DllStartup(StartupSteps& steps, ProtectionState& state) : steps_(steps), state_(state) {}

    StartupVerdict run();

  private:
    // 후킹 전 단계를 차례로 하고 실패 사유를 돌려줍니다. 성공이면 nullptr입니다.
    const char* prepare();
    StartupVerdict attach();
    void announce_protection();
    StartupVerdict removed(std::string_view reason, StartupVerdict verdict);

    StartupSteps& steps_;
    ProtectionState& state_;
};

} // namespace purplex_rpc
