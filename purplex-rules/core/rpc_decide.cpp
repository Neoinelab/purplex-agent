// RPC 결정(RULE-002 3.5): uuid, opnum, 주소는 표 조회이고 protocol은 요청 텍스트
// 검색이며 요청자 SID는 마지막이다. RPC에는 예외가 없다.
#include <array>
#include <optional>
#include <string_view>

#include "axis_narrowing.h"
#include "policy_decide.h"
#include "requester_sids.h"

namespace purplex_rules {

namespace {

constexpr std::uint32_t kMaxOpnum = 65535;

class RpcDecider {
  public:
    RpcDecider(const CompiledRules& rules, const PurplexRulesRpcCall& call) noexcept :
        rules_(rules),
        axes_(rules.rpc),
        call_(call),
        sids_(call.identity),
        narrowing_(rules.words),
        matched_(rules.words, UnsetBits{}) {}

    PurplexRulesDecision decide() {
        const auto* uuid_bytes = reinterpret_cast<const char*>(call_.interface_uuid);
        const std::string_view uuid(uuid_bytes, sizeof call_.interface_uuid);
        if (axes_.uuid.used) {
            // 모든 규칙으로 채운 뒤 uuid 로 좁히는 것과 같지만 단어를 한 번만 씁니다.
            matched_.assign_open_or(axes_.uuid.open, axes_.uuid.values.find(uuid));
        } else {
            matched_.fill(rules_.rules.size());
        }
        // BR-27: 65535를 넘는 opnum은 어떤 opnum 조건과도 일치하지 않는다.
        const std::array<char, 2> opnum = opnum_key(call_.opnum);
        const bool opnum_fits = call_.opnum <= kMaxOpnum;
        narrowing_.by_value(
                axes_.opnum,
                opnum_fits ? std::string_view(opnum.data(), opnum.size()) : std::string_view{},
                matched_
        );
        if (axes_.ip.used) {
            narrowing_.by_address(axes_.ip, request_address(text_of(call_.client_address)), matched_);
        }
        narrow_by_protocol();
        narrowing_.by_requester(axes_.sid, sids_, matched_);
        return fold_decision(rules_, matched_, nullptr);
    }

  private:
    // BR-29: 요청 protocol 안의 규칙 값이며 대소문자는 무시한다. protocol이 없으면 아무것도 일치하지 않는다.
    void narrow_by_protocol() noexcept {
        const PatternAxis& axis = axes_.protocol;
        if (!axis.used || !matched_.has_outside(axis.open)) {
            return;
        }
        const std::string_view protocol = text_of(call_.protocol);
        PassingRules& passing = narrowing_.start(axis.open);
        for (const PatternValue& value : axis.values) {
            if (!protocol.empty() && matched_.meets(value.rules) && value.pattern.found_in(protocol)) {
                passing.unite(value.rules);
            }
        }
        narrowing_.finish(matched_);
    }

    const CompiledRules& rules_;
    const RpcAxes& axes_;
    const PurplexRulesRpcCall& call_;
    RequesterSids sids_;
    AxisNarrowing narrowing_;
    RuleBits matched_;
};

} // namespace

PurplexRulesDecision decide_rpc(const CompiledRules& rules, const PurplexRulesRpcCall& call) {
    RpcDecider decider(rules, call);
    return decider.decide();
}

} // namespace purplex_rules
