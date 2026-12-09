// 결정 하나의 요청자 SID 목록(RULE-002 3.7)과 규칙을 비교하는 이진 SID 형태.
#pragma once

#include <optional>
#include <string>
#include <string_view>

#include "passing_rules.h"
#include "purplex_rules.h"
#include "value_index.h"

namespace purplex_rules {

// 결정당 SID 제공 콜백 함수에게 최대 한 번 묻는다(BR-35, BR-36). 답은 결정이 도는 동안에만
// 읽는다(BR-37).
class RequesterSids {
  public:
    explicit RequesterSids(const PurplexRulesIdentity& identity) noexcept : identity_(identity) {}

    // SID 제공 콜백 함수가 없거나 실패하면 없음이며 그때 요청자는 SID가 없다(Q15).
    const PurplexRulesSidSet* get();

  private:
    PurplexRulesIdentity identity_;
    bool asked_ = false;
    bool known_ = false;
    PurplexRulesSidSet set_{};
};

// BR-37: 리비전 1, 하위 기관 최대 15개, 필요한 길이와 정확히 같을 것.
bool is_well_formed_sid(const PurplexRulesSid& sid) noexcept;

// 활성화된 그룹(SE_GROUP_USE_FOR_DENY_ONLY 없는 SE_GROUP_ENABLED)에 나열된 규칙을 더한다.
void unite_enabled_groups(const PurplexRulesSidSet& set, const ValueIndex& index, PassingRules& rules) noexcept;

// 사용자 SID에 나열된 규칙을 더한다(RPC `sid`, BR-30).
void unite_user(const PurplexRulesSidSet& set, const ValueIndex& index, PassingRules& rules) noexcept;

// 요청자 SID를 SID 항목으로 나열한 규칙. 비었거나 형식이 틀리면 없음이다(LDAP-007 BR-9).
const RuleSet* user_listed(const PurplexRulesSidSet& set, const ValueIndex& index) noexcept;

// 정규 SID 문자열("S-1-5-32-544")의 이진 형태.
std::optional<std::string> binary_sid(std::string_view text);

} // namespace purplex_rules
