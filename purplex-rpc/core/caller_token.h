// 호출 하나에서 호출자 토큰을 읽는 일입니다. 가장은 최대 한 번이고 언제나 복귀합니다(RPC-003 BR-35~BR-38).
#pragma once

#include <cstdint>
#include <optional>
#include <string>
#include <vector>

#include "call_environment.h"
#include "fault_barrier.h"
#include "purplex_rules.h"

namespace purplex_rpc {

inline constexpr std::size_t kTokenInfoLimit = 1048576;

class CallerToken {
  public:
    CallerToken(CallEnvironment& env, purplex_hostkit::FaultCounter& faults) : env_(env), faults_(faults) {}
    CallerToken(const CallerToken&) = delete;
    CallerToken& operator=(const CallerToken&) = delete;

    // 판정 함수가 SID를 요구할 때만 콜백을 부르므로, 그때 사용자와 그룹을 함께 읽습니다.
    PurplexRulesIdentity identity() {
        return PurplexRulesIdentity{&supply, this};
    }

    // 이벤트의 ClientSID입니다. 판정 때 읽지 않았으면 이때 사용자 SID만 읽습니다.
    std::optional<std::string> user_sid_text();

  private:
    static std::int32_t PURPLEX_RULES_CALL supply(void* context, PurplexRulesSidSet* out);

    // 토큰을 못 열었으면 nullptr입니다. 두 번째 부름부터는 처음 결과를 그대로 돌려줍니다.
    const TokenFetch* fetch(TokenScope scope);
    bool fill_sid_set(PurplexRulesSidSet& out);

    CallEnvironment& env_;
    purplex_hostkit::FaultCounter& faults_;
    bool attempted_ = false;
    std::optional<TokenFetch> fetched_;
    std::vector<PurplexRulesSid> groups_;
};

} // namespace purplex_rpc
