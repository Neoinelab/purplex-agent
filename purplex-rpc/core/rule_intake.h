// 공유 메모리의 RPC 규칙 문서를 읽어 정책을 바꾸고 적용 보고를 만드는 판단입니다(RPC-003 BR-17~BR-21, BR-70, BR-77).
// 규칙 받기 스레드 하나만 부릅니다. 후킹 전에는 시작 판단이, 후킹 뒤에는 작업 주기가 같은 객체를 씁니다.
#pragma once

#include <cstdint>
#include <optional>
#include <string>
#include <string_view>
#include <vector>

#include "protection_state.h"
#include "shared_rule_header.h"

namespace purplex_rpc {

enum class IntakeStage {
    before_policy_swap,
    after_policy_swap
};

// 시험이 정책 교체 앞뒤에서 오류를 일으키려고 쓰는 관찰 지점입니다. 실제 DLL은 nullptr을 넘깁니다.
class IntakeObserver {
  public:
    virtual ~IntakeObserver() = default;
    virtual void reached(IntakeStage stage) = 0;
};

struct IntakeResult {
    std::int64_t next_wait_ms;
    std::uint32_t queue_line_limit;
    std::uint32_t report_interval_sec;
};

// 문서 한 번 확인의 결과입니다. 보고는 이 결과를 보고 따로 만듭니다.
enum class IntakeOutcome {
    no_new_document,
    applied,
    rejected
};

inline constexpr std::int64_t kNoDocumentWaitMs = 1000;

class RuleIntake {
  public:
    explicit RuleIntake(ProtectionState& state, IntakeObserver* observer = nullptr) :
        state_(state),
        observer_(observer) {}

    // 후킹 뒤 한 번 확인합니다. 오류가 나도 밖으로 내보내지 않고 잡은 오류 수를 올린 뒤 보고합니다(BR-70).
    IntakeResult check(const purplex_hostkit::MemoryWindow& window);

    // 후킹 전 첫 문서를 한 번 확인합니다. 보고를 만들지 않고, 오류는 부른 쪽의 울타리로 그대로 올립니다.
    // 첫 문서 확인 중의 오류는 거부가 아니라 DLL 작업 오류이기 때문입니다(BR-77, 9절 Q22).
    IntakeOutcome check_first(const purplex_hostkit::MemoryWindow& window);
    // 방금 적용한 첫 문서의 값으로 protection_added 또는 config_updated 한 줄을 넣습니다(BR-11).
    void report_first_applied(purplex_hostkit::ManagementKind kind);
    // 방금 거부한 첫 문서의 config_rejected 한 줄을 넣습니다. protection_removed 뒤에 부릅니다(BR-77).
    void report_first_rejected();
    // 마지막으로 거부한 문서의 사유입니다. 다음 확인 전까지 같은 글자를 가리킵니다.
    std::string_view rejection_reason() const {
        return attempt_.reason;
    }

  private:
    // 이번 확인에서 다루는 문서입니다. 오류가 나면 이 값으로 보고를 만듭니다.
    struct Attempt {
        std::uint64_t sequence = 0;
        std::optional<std::uint64_t> slot_hash;
        std::uint32_t interval_sec = 0;
        std::uint32_t line_limit = 0;
        std::uint32_t report_interval_sec = purplex_hostkit::kDefaultReportIntervalSec;
        std::string reason;
        bool applied = false;
        bool reported = false;
    };

    IntakeResult check_once(const purplex_hostkit::MemoryWindow& window);
    IntakeOutcome take(const purplex_hostkit::MemoryWindow& window);
    IntakeOutcome apply();
    IntakeOutcome reject(std::string_view reason);
    void adopt_slot_settings();
    void report_after_fault();
    void report_applied(purplex_hostkit::ManagementKind kind);
    void report_rejected();
    IntakeResult current_wait() const {
        return IntakeResult{interval_ms_, line_limit_, report_interval_sec_};
    }

    ProtectionState& state_;
    IntakeObserver* observer_;
    std::vector<std::uint8_t> document_;
    std::uint64_t last_sequence_ = 0;
    std::int64_t interval_ms_ = kNoDocumentWaitMs;
    std::uint32_t line_limit_ = static_cast<std::uint32_t>(purplex_hostkit::EventQueueLimits{}.max_lines);
    std::uint32_t report_interval_sec_ = purplex_hostkit::kDefaultReportIntervalSec;
    Attempt attempt_;
};

} // namespace purplex_rpc
