// RPC-003 테스트 지원: DLL 시작 판단(DllStartup)이 부르는 Windows 쪽 일을 시나리오가 정한 결과로 돌려주는 가짜입니다.
#pragma once

#include <windows.h>

#include <cstddef>
#include <cstdint>
#include <functional>
#include <vector>

#include "dll_startup.h"
#include "protection_state.h"
#include "shared_image.h"

namespace rpc_test {

enum class Attach {
    confirmed,
    rolled_back,
    hardware_fault
};

// 기다림 한 번과 그때까지 관찰한 값입니다.
struct WaitRecord {
    std::int64_t at_ms;
    std::int64_t duration_ms;
    std::size_t management_lines;
    int attach_calls;
};

// 시계는 start_at으로 정한 때부터 기다린 만큼만 갑니다.
class FakeSteps : public purplex_rpc::StartupSteps {
  public:
    explicit FakeSteps(purplex_rpc::ProtectionState& state) : state_(state) {
    }

    bool release = true;
    bool rules_ready = true;
    std::size_t entry_points = 6;
    bool channel_opens = true;
    Attach attach = Attach::confirmed;
    // 처음에는 문서가 없는(일련번호 0) 공유 메모리입니다. 다른 이미지를 쓰려면 source를 바꿉니다.
    hostkit_test::SharedImage image;
    const hostkit_test::SharedImage* source = &image;
    // 기다림이 끝날 때마다 부릅니다. 기다리는 동안 문서가 올라오는 상황을 만듭니다.
    std::function<void()> on_wait;

    int attach_calls = 0;
    int channel_open_calls = 0;
    std::size_t management_lines_at_attach = 99;
    bool protection_flag_at_attach = true;
    // 후킹 요청 때 지금 정책의 해시입니다. 정책이 없으면 0입니다.
    std::uint64_t policy_hash_at_attach = 0;
    std::vector<WaitRecord> waits;

    void start_at(std::int64_t now_ms) {
        elapsed_ = now_ms;
    }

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
        ++channel_open_calls;
        return channel_opens;
    }
    purplex_hostkit::MemoryWindow rules_window() override {
        return source->window();
    }
    bool attach_hooks() override {
        ++attach_calls;
        management_lines_at_attach = state_.events.management_line_count();
        protection_flag_at_attach = state_.protection_started.load();
        const purplex_rpc::RpcPolicy* policy = state_.policy.get();
        policy_hash_at_attach = policy == nullptr ? 0 : policy->hash();
        if (attach == Attach::hardware_fault) {
            RaiseException(0xC0000005, 0, 0, nullptr);
        }
        return attach == Attach::confirmed;
    }
    std::int64_t elapsed_ms() override {
        return elapsed_;
    }
    void wait_ms(std::int64_t milliseconds) override {
        waits.push_back({elapsed_, milliseconds, state_.events.management_line_count(), attach_calls});
        elapsed_ += milliseconds > 0 ? milliseconds : 1;
        if (on_wait) {
            on_wait();
        }
    }

    std::int64_t elapsed_at_end() const {
        return elapsed_;
    }

  private:
    purplex_rpc::ProtectionState& state_;
    std::int64_t elapsed_ = 0;
};

} // namespace rpc_test
