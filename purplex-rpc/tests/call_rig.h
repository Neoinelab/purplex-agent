// RPC-003 테스트 지원: 가짜 환경과 DLL 상태 위에 호출 처리(CallFlow)를 조립하고 호출 한 번을 돌리는 도구입니다.
#pragma once

#include <cstdint>
#include <string>
#include <string_view>
#include <vector>

#include "call_flow.h"
#include "fake_call_environment.h"
#include "line_probe.h"
#include "rule_docs.h"
#include "state_rig.h"

namespace rpc_test {

class CallRig {
  public:
    explicit CallRig(
            std::uint32_t process_id = 812, const std::string& image_path = "C:\\Windows\\System32\\lsass.exe"
    ) :
        rig_(process_id, image_path),
        flow_(env, rig_.state()) {}

    FakeCallEnvironment env;
    int original_calls = 0;

    purplex_rpc::ProtectionState& state() {
        return rig_.state();
    }

    // 정책을 넣고 보호 시작 표시를 켠다.
    void use_rules(const std::vector<std::string>& rules) {
        state().policy.replace(compile_policy(canonical_document(rules)));
        state().protection_started.store(true);
    }

    // 보호 시작 표시만 켜지고 정책이 없는 상태. 정상 흐름에서는 생기지 않는 방어 경우다.
    void use_started_without_policy() {
        state().protection_started.store(true);
    }

    // 원격 호출 하나를 처리한다. 원래 함수는 부른 횟수만 센다.
    RunOutcome call(std::string_view function_name = "NdrServerCallAll") {
        return run_catching([&] {
            return flow_.run(function_name, [&] {
                ++original_calls;
                return 0;
            });
        });
    }

    purplex_rpc::CallFlow& flow() {
        return flow_;
    }

    std::vector<std::string> events() {
        return drain(state().events);
    }

    std::uint64_t faults() {
        return state().counters.snapshot(state().events).faults_caught;
    }

  private:
    StateRig rig_;
    purplex_rpc::CallFlow flow_;
};

} // namespace rpc_test
