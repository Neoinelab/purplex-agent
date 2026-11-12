// RPC-003 테스트 지원: 가짜 시계와 DLL 상태(ProtectionState)를 한 번에 만듭니다.
#pragma once

#include <cstdint>
#include <string>

#include "fake_clock.h"
#include "protection_state.h"

namespace rpc_test {

class StateRig {
  public:
    explicit StateRig(
            std::uint32_t process_id = 812, const std::string& image_path = "C:\\Windows\\System32\\lsass.exe"
    ) :
        clock_(1700000000000),
        state_(purplex_rpc::ProcessIdentity{process_id, image_path}, clock_) {}

    purplex_rpc::ProtectionState& state() {
        return state_;
    }

    hostkit_test::FakeClock& clock() {
        return clock_;
    }

  private:
    hostkit_test::FakeClock clock_;
    purplex_rpc::ProtectionState state_;
};

} // namespace rpc_test
