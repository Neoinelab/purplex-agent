// RPC DLL 시작 순서의 판단입니다. Windows 쪽 일은 StartupSteps가 하고, 여기서는 순서와 실패 사유만 정합니다.
// 첫 규칙 문서를 적용한 뒤에만 후킹합니다(RPC-003 BR-8~BR-11, BR-67, BR-77).
#pragma once

#include <cstddef>
#include <cstdint>
#include <string_view>

#include "protection_state.h"
#include "rule_intake.h"
#include "shared_rule_header.h"

namespace purplex_rpc {

class StartupSteps {
  public:
    virtual ~StartupSteps() = default;
    virtual bool is_release_build() = 0;
    virtual bool prepare_rules_library() = 0;
    // 후킹할 진입점 수입니다.
    virtual std::size_t select_entry_points() = 0;
    virtual bool open_trusted_channel() = 0;
    // 규칙 공유 메모리입니다. open_trusted_channel()이 true를 돌려준 뒤에만 부릅니다.
    virtual purplex_hostkit::MemoryWindow rules_window() = 0;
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

// 통로 열기와 첫 문서 확인을 한 시도로 묶어 이 간격으로 되풀이하고, 이 시간이 지나면 끝냅니다(BR-9).
inline constexpr std::int64_t kFirstDocumentWaitLimitMs = 25000;
inline constexpr std::int64_t kFirstDocumentRetryMs = 250;

class DllStartup {
  public:
    // intake는 후킹 뒤 작업 주기도 그대로 씁니다. 첫 문서의 번호와 칸 정보를 이어받기 위해서입니다(BR-77).
    DllStartup(StartupSteps& steps, ProtectionState& state, RuleIntake& intake) :
        steps_(steps),
        state_(state),
        intake_(intake) {}

    StartupVerdict run();

  private:
    // 후킹 전 단계를 차례로 하고 실패 사유를 돌려줍니다. 성공이면 빈 글자입니다.
    std::string_view prepare();
    std::string_view wait_first_document();
    StartupVerdict attach();
    void announce_protection();
    void report_first_rejection();
    StartupVerdict removed(std::string_view reason, StartupVerdict verdict);

    StartupSteps& steps_;
    ProtectionState& state_;
    RuleIntake& intake_;
    bool channel_open_ = false;
    bool first_rejected_ = false;
};

} // namespace purplex_rpc
