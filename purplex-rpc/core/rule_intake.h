// 공유 메모리의 RPC 규칙 문서를 읽어 정책을 바꾸고 적용 보고를 만드는 판단입니다(RPC-003 BR-17~BR-21, BR-70, BR-77).
// 규칙 받기 스레드 하나만 부릅니다.
#pragma once

#include <cstdint>
#include <optional>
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

inline constexpr std::int64_t kNoDocumentWaitMs = 1000;

class RuleIntake {
  public:
    explicit RuleIntake(ProtectionState& state, IntakeObserver* observer = nullptr) :
        state_(state),
        observer_(observer) {}

    // 한 번 확인합니다. 오류가 나도 밖으로 내보내지 않고 잡은 오류 수를 올린 뒤 보고합니다(BR-70).
    IntakeResult check(const purplex_hostkit::MemoryWindow& window);

  private:
    // 이번 확인에서 다루는 문서입니다. 오류가 나면 이 값으로 보고를 만듭니다.
    struct Attempt {
        std::uint64_t sequence = 0;
        std::optional<std::uint64_t> slot_hash;
        std::uint32_t interval_sec = 0;
        std::uint32_t line_limit = 0;
        std::uint32_t report_interval_sec = purplex_hostkit::kDefaultReportIntervalSec;
        bool applied = false;
        bool reported = false;
    };

    IntakeResult check_once(const purplex_hostkit::MemoryWindow& window);
    void apply();
    void adopt_slot_settings();
    void report_after_fault();
    void report_updated();
    void report_rejected(std::string_view reason);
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
