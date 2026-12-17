// LDAP 결정(RULE-002 3.4): 값싼 조건 종류를 먼저, 검색 필터를 그다음, 요청자 SID를
// 마지막에 본다. 비싼 일은 아직 가능한 규칙에만 한다(FR-RULE-24).
#include <optional>
#include <string_view>

#include "axis_narrowing.h"
#include "filter_tree.h"
#include "policy_decide.h"
#include "requester_sids.h"

namespace purplex_rules {

namespace {

class LdapDecider {
  public:
    LdapDecider(const CompiledRules& rules, const PurplexRulesLdapRequest& request) noexcept :
        rules_(rules),
        axes_(rules.ldap),
        request_(request),
        sids_(request.identity),
        narrowing_(rules.words),
        matched_(rules.words, UnsetBits{}),
        exempted_(rules.words, UnsetBits{}) {}

    PurplexRulesDecision decide() {
        matched_.assign(axes_.operations[static_cast<std::size_t>(request_.operation)]);
        if (axes_.scope_used && request_.scope != PURPLEX_RULES_SCOPE_NONE) {
            matched_.keep(axes_.scopes[static_cast<std::size_t>(request_.scope)]); // BR-24.
        }
        narrowing_.by_value(axes_.oid, text_of(request_.oid), matched_);
        narrowing_.by_suffix(axes_.dn, text_of(request_.dn), matched_);
        if (axes_.ips.used || axes_.except_ips.used) {
            address_ = request_address(text_of(request_.client_address));
        }
        narrowing_.by_address(axes_.ips, address_, matched_);
        narrow_by_attributes();
        narrow_by_filter();
        narrowing_.by_groups(axes_.groups, sids_, matched_);
        narrow_by_user_sid(axes_.users, matched_);
        return fold_decision(rules_, matched_, find_exempted() ? &exempted_ : nullptr);
    }

  private:
    // BR-21 (FR-RULE-35, D-26, Q5).
    void narrow_by_attributes() noexcept {
        const std::int32_t operation = request_.operation;
        if (!axes_.attributes.used || operation == PURPLEX_RULES_LDAP_DELETE ||
            operation == PURPLEX_RULES_LDAP_EXTENDED || operation == PURPLEX_RULES_LDAP_MODIFYDN) {
            return;
        }
        if (operation == PURPLEX_RULES_LDAP_SEARCH && asks_for_every_attribute()) {
            return;
        }
        PassingRules& passing = narrowing_.start(axes_.attributes.open);
        for (std::size_t at = 0; at < request_.attribute_count; ++at) {
            const std::string_view name = text_of(request_.attributes[at]);
            if (const RuleSet* listed = name.empty() ? nullptr : axes_.attributes.values.find(name)) {
                passing.unite(*listed);
            }
        }
        narrowing_.finish(matched_);
    }

    bool asks_for_every_attribute() const noexcept {
        if (request_.attribute_count == 0) {
            return true;
        }
        for (std::size_t at = 0; at < request_.attribute_count; ++at) {
            if (text_of(request_.attributes[at]) == "*") {
                return true;
            }
        }
        return false;
    }

    // BR-23, 3.6: 요청 필터는 한 번만 읽고(BR-34) 남은 규칙에 필터가 있을 때만 읽는다.
    void narrow_by_filter() noexcept {
        const FilterAxis& axis = axes_.filter;
        if (!axis.used || !matched_.has_outside(axis.open)) {
            return;
        }
        const std::string_view text = text_of(request_.filter);
        FilterWorkspace space;
        std::optional<FilterTree> request_tree;
        PassingRules& passing = narrowing_.start(axis.open);
        for (const FilterValue& value : axis.values) {
            if (text.empty() || !matched_.meets(value.rules)) {
                continue;
            }
            if (!request_tree) {
                request_tree = build_filter_tree(text, space);
            }
            const bool both_parse = value.root != kNoFilterNode && request_tree->parsed();
            // BR-33: 어느 쪽이든 문법이나 한도를 벗어나면 "규칙 텍스트를 포함한다"로 되돌아간다.
            const bool holds =
                    both_parse ? filter_contains(value.tree(), *request_tree) : value.pattern.found_in(text);
            if (holds) {
                passing.unite(value.rules);
            }
        }
        narrowing_.finish(matched_);
    }

    // LDAP-009: 표시 이름 대신 요청자 SID만 비교한다.
    void narrow_by_user_sid(const ValueAxis& axis, RuleBits& rules) {
        if (!axis.used || !rules.has_outside(axis.open)) { return; }
        PassingRules& passing = narrowing_.start(axis.open);
        if (const PurplexRulesSidSet* set = sids_.get()) {
            if (const RuleSet* listed = user_listed(*set, axis.values)) {
                passing.unite(*listed);
            }
        }
        narrowing_.finish(rules);
    }

    // BR-25, BR-13: 매치된 규칙은 except의 모든 항목이 성립하면 예외 처리된다. except가 있는
    // 매치 규칙이 없으면 거짓이다.
    bool find_exempted() {
        if (!matched_.meets(axes_.with_except)) {
            return false;
        }
        exempted_.assign(axes_.with_except);
        exempted_.keep(matched_);
        narrowing_.by_address(axes_.except_ips, address_, exempted_);
        narrowing_.by_groups(axes_.except_groups, sids_, exempted_);
        narrow_by_user_sid(axes_.except_users, exempted_);
        return true;
    }

    const CompiledRules& rules_;
    const LdapAxes& axes_;
    const PurplexRulesLdapRequest& request_;
    RequesterSids sids_;
    AxisNarrowing narrowing_;
    std::optional<IpAddress> address_;
    RuleBits matched_;
    RuleBits exempted_;
};

} // namespace

PurplexRulesDecision decide_ldap(const CompiledRules& rules, const PurplexRulesLdapRequest& request) {
    LdapDecider decider(rules, request);
    return decider.decide();
}

} // namespace purplex_rules
