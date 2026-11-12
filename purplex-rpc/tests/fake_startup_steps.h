// RPC-003 테스트 지원: DLL 시작 판단(DllStartup)이 부르는 Windows 쪽 일을 시나리오가 정한 결과로 돌려주는 가짜입니다.
#pragma once

#include <windows.h>

#include <cstddef>
#include <cstdint>

#include "dll_startup.h"
#include "protection_state.h"

namespace rpc_test {

enum class Attach {
    confirmed,
    rolled_back,
    hardware_fault
};

// 시계는 기다린 만큼만 갑니다.
class FakeSteps : public purplex_rpc::StartupSteps {
  public:
    explicit FakeSteps(purplex_rpc::ProtectionState& state) : state_(state) {
    }

    bool release = true;
    bool rules_ready = true;
    std::size_t entry_points = 6;
    bool channel_opens = true;
    Attach attach = Attach::confirmed;

    int attach_calls = 0;
    std::size_t management_lines_at_attach = 99;
    bool protection_flag_at_attach = true;

    bool is_release_build() override {
        return release;
    }
    bool prepare_rules_library() override {
        return rules_ready;
    }
    std::size_t select_entry_points() override {
        return entry_points;
    }
    bool open_trusted_channel() override {
        return channel_opens;
    }
    bool attach_hooks() override {
        ++attach_calls;
        management_lines_at_attach = state_.events.management_line_count();
        protection_flag_at_attach = state_.protection_started.load();
        if (attach == Attach::hardware_fault) {
            RaiseException(0xC0000005, 0, 0, nullptr);
        }
        return attach == Attach::confirmed;
    }
    std::int64_t elapsed_ms() override {
        return elapsed_;
    }
    void wait_ms(std::int64_t milliseconds) override {
        elapsed_ += milliseconds > 0 ? milliseconds : 1;
    }

    std::int64_t elapsed_at_end() const {
        return elapsed_;
    }

  private:
    purplex_rpc::ProtectionState& state_;
    std::int64_t elapsed_ = 0;
};

} // namespace rpc_test
