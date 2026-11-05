// 결정 하나가 조건 종류별로 작업 집합을 좁힌다(RULE-002 BR-13). 규칙은 그 종류를 쓰지 않거나
// 요청의 값을 나열하면 통과한다. 정책을 읽기만 하며 할당하지 않는다.
#pragma once

#include <optional>
#include <string_view>

#include "ip_address.h"
#include "passing_rules.h"
#include "policy_model.h"
#include "requester_sids.h"
#include "rule_bits.h"

namespace purplex_rules {

class AxisNarrowing {
  public:
    explicit AxisNarrowing(std::size_t words) noexcept : passing_(words) {}

    // 빈 값은 "요청에 값이 없다"는 뜻이라 그 조건이 없는 규칙만 통과한다(BR-18, BR-22).
    void by_value(const ValueAxis& axis, std::string_view value, RuleBits& rules) noexcept;
    void
    by_address(const AddressAxis& axis, const std::optional<IpAddress>& address, RuleBits& rules) noexcept;
    void by_suffix(const SuffixAxis& axis, std::string_view value, RuleBits& rules) noexcept;
    // BR-19, BR-35: `rules`에 남은 규칙 중 축을 쓰는 규칙이 있을 때만 SID 제공 콜백 함수에게 묻는다.
    void by_groups(const ValueAxis& axis, RequesterSids& sids, RuleBits& rules);
    // BR-30: 사용자 SID도 센다.
    void by_requester(const ValueAxis& axis, RequesterSids& sids, RuleBits& rules);

    // 다른 방식으로 비교하는 종류용: 호출자가 통과하는 규칙을 더한 뒤 좁힌다.
    PassingRules& start(const RuleWords& open) noexcept {
        passing_.reset(open);
        return passing_;
    }
    void finish(RuleBits& rules) noexcept {
        passing_.narrow(rules);
    }

  private:
    PassingRules passing_;
};

} // namespace purplex_rules
