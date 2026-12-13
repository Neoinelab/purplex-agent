// RPC-003 테스트 지원: 공유 메모리 이미지에 문서를 올리고 규칙 받기 판단(RuleIntake)이 한 번씩 읽게 하는 도구입니다.
#pragma once

#include <cstdint>
#include <stdexcept>
#include <string>

#include "dll_startup.h"
#include "fake_startup_steps.h"
#include "line_probe.h"
#include "rule_docs.h"
#include "rule_intake.h"
#include "shared_image.h"
#include "state_rig.h"

namespace rpc_test {

inline constexpr std::size_t kSlotZeroInfo = 32;
inline constexpr std::size_t kSlotOneInfo = 64;

// 문서 파이프라인: 공유 메모리 이미지에 문서를 올리고 규칙 받기 판단이 한 번씩 읽는다.
class IntakeRig {
  public:
    explicit IntakeRig(purplex_rpc::IntakeObserver* observer = nullptr) : intake_(rig_.state(), observer) {}

    purplex_rpc::ProtectionState& state() {
        return rig_.state();
    }
    hostkit_test::SharedImage& image() {
        return image_;
    }
    purplex_rpc::IntakeResult check() {
        return intake_.check(image_.window());
    }
    void apply(std::uint64_t sequence, const std::string& document) {
        image_.publish(sequence, document);
        check();
    }
    purplex_rpc::RuleIntake& intake() {
        return intake_;
    }
    // 일련번호 1의 문서를 첫 문서로 적용해 보호를 시작하고 시작 관리 줄을 비운다.
    void start_protection() {
        image_.publish(1, numbered_document(1));
        rpc_test::FakeSteps steps(rig_.state());
        steps.source = &image_;
        purplex_rpc::DllStartup(steps, rig_.state(), intake_).run();
        drain(rig_.state().events);
    }
    std::uint64_t policy_hash() {
        const purplex_rpc::RpcPolicy* policy = rig_.state().policy.get();
        return policy == nullptr ? 0 : policy->hash();
    }

  private:
    rpc_test::StateRig rig_;
    hostkit_test::SharedImage image_;
    purplex_rpc::RuleIntake intake_;
};

inline std::string three_rule_document() {
    return rpc_test::canonical_document(
            {rpc_test::rule("a", "block", rpc_test::drs_match()),
             rpc_test::rule("b", "allow", rpc_test::drs_match(",\"protocol\":\"ncacn_np\"")),
             rpc_test::rule("c", "block", "{\"opnum\":9}")}
    );
}

inline std::uint64_t hash_of(const std::string& document) {
    return rpc_test::compile_policy(document)->hash();
}

class ThrowAt : public purplex_rpc::IntakeObserver {
  public:
    explicit ThrowAt(purplex_rpc::IntakeStage stage) : stage_(stage) {}
    void reached(purplex_rpc::IntakeStage stage) override {
        if (armed && stage == stage_) {
            throw std::runtime_error("injected");
        }
    }
    bool armed = false;

  private:
    purplex_rpc::IntakeStage stage_;
};

} // namespace rpc_test
