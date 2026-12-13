// DLL 시작 판단(core의 DllStartup)이 부르는 Windows 쪽 일입니다(RPC-003 BR-9, BR-14~BR-16, BR-24~BR-26, BR-66).
#pragma once

#include <cstdint>
#include <optional>

#include "dll_startup.h"
#include "kernel_handles.h"
#include "rule_channel.h"
#include "runtime_calls.h"

namespace purplex_rpc {

// 시작 단계가 만든 자원입니다. 후킹을 확정하면 프로세스가 끝날 때까지 그대로 둡니다(BR-13).
struct SessionResources {
    purplex_hostkit::LoadedModule rules;
    std::optional<purplex_hostkit::OpenedChannel> channel;
    RuntimeCalls calls;
};

class StartupActions final : public StartupSteps {
  public:
    StartupActions(HMODULE module, ProtectionState& state, SessionResources& resources);

    bool is_release_build() override;
    bool prepare_rules_library() override;
    std::size_t select_entry_points() override;
    bool open_trusted_channel() override;
    purplex_hostkit::MemoryWindow rules_window() override;
    bool attach_hooks() override;
    std::int64_t elapsed_ms() override;
    void wait_ms(std::int64_t milliseconds) override;

  private:
    HMODULE module_;
    ProtectionState& state_;
    SessionResources& resources_;
    std::int64_t started_ms_;
};

} // namespace purplex_rpc
