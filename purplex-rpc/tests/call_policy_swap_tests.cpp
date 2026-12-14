#include <cstdint>
#include <string>
#include <vector>

#include "call_rig.h"
#include "native_test.h"
#include "rule_intake.h"
#include "shared_image.h"

namespace {

using rpc_test::CallRig;
using rpc_test::drain;
using rpc_test::number_of;
using rpc_test::rule;
using rpc_test::text_of;

// Intake refuses allow rules (PRD FR-RULE-07), so the baseline is a block rule that does not match the call.
std::string unmatched_block() {
    return rule("other-block", "block", "{\"opnum\":9}", true);
}

// 호출 처리 도중(원래 함수 안, 또는 판정 안)에 새 문서를 count개 차례로 적용하고 그 보고 줄을 모은다.
class SwapDuringCall {
  public:
    explicit SwapDuringCall(CallRig& rig) : rig_(rig), intake_(rig.state()) {}

    // 첫 문서(일련번호 1)를 호출 전에 적용해 정책이 이미 있게 한다.
    void apply_baseline() {
        image_.publish(1, rpc_test::canonical_document({unmatched_block()}));
        intake_.check(image_.window());
        rig_.state().protection_started.store(true);
        drain(rig_.state().events);
    }

    void apply_documents(int count) {
        for (int at = 0; at < count; ++at) {
            image_.publish(static_cast<std::uint64_t>(at) + 2, rpc_test::numbered_document(at));
            intake_.check(image_.window());
        }
    }

  private:
    CallRig& rig_;
    hostkit_test::SharedImage image_;
    purplex_rpc::RuleIntake intake_;
};

int count_operation(const std::vector<std::string>& lines, const std::string& operation) {
    int count = 0;
    for (const std::string& line : lines) {
        count += text_of(line, "Operation") == operation ? 1 : 0;
    }
    return count;
}

} // namespace

// Scenario: RPC-003/S-11 원래 함수가 돌아오지 않아도 규칙 변경은 계속 적용된다.
PURPLEX_TEST(seventy_policy_swaps_during_a_stuck_original_function_are_all_applied) {
    // Given 판정을 마치고 원래 함수 안에서 멈춰 있는 호출 하나.
    CallRig t;
    SwapDuringCall swap(t);
    swap.apply_baseline();
    // When 원래 함수가 멈춘 동안 규칙 받기 판단이 새 문서 70개를 차례로 적용한다.
    const rpc_test::RunOutcome outcome = rpc_test::run_catching([&] {
        return t.flow().run("NdrServerCallAll", [&] {
            swap.apply_documents(70);
            return 0;
        });
    });
    // Then 70개 모두 config_updated가 된다.
    check_that(!outcome.raised);
    const std::vector<std::string> lines = t.events();
    check_that(count_operation(lines, "config_updated") == 70);
    check_that(count_operation(lines, "config_rejected") == 0);
    // And 보관 중인 이전 정책은 0개이다.
    check_that(t.state().policy.retained() == 0);
}

// Scenario: RPC-003/S-12 정책을 쓰는 중인 호출이 있으면 이전 정책 보관은 64개에서 멈춘다.
PURPLEX_TEST(sixty_five_swaps_while_a_call_uses_the_policy_stop_the_last_one_at_the_retention_limit) {
    // Given 판정 도중에 멈춰 정책 사용 중 표시를 켠 호출 하나.
    CallRig t;
    SwapDuringCall swap(t);
    swap.apply_baseline();
    t.env.on_judge = [&] {
        swap.apply_documents(65);
    };
    // When 규칙 받기 판단이 새 문서 65개를 차례로 적용한다.
    t.call();
    // Then 앞의 64개는 적용된다.
    std::vector<std::string> management;
    for (const std::string& line : t.events()) {
        if (text_of(line, "Operation").rfind("config_", 0) == 0) {
            management.push_back(line);
        }
    }
    check_that(count_operation(management, "config_updated") == 64);
    // And 65번째는 보관 상한 초과 사유의 config_rejected가 된다.
    check_that(count_operation(management, "config_rejected") == 1);
    check_that(text_of(management.back(), "Operation") == "config_rejected");
    check_that(number_of(management.back(), "ConfigSequence") == 66);
    check_that(text_of(management.back(), "Reason") == "진행 중인 요청의 이전 정책 보관 상한 초과");
}
