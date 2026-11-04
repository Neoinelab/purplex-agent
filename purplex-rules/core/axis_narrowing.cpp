#include "axis_narrowing.h"

namespace purplex_rules {

void AxisNarrowing::by_value(const ValueAxis& axis, std::string_view value, RuleBits& rules) noexcept {
    if (!axis.used) {
        return;
    }
    rules.keep_open_or(axis.open, value.empty() ? nullptr : axis.values.find(value));
}

void AxisNarrowing::by_address(
        const AddressAxis& axis, const std::optional<IpAddress>& address, RuleBits& rules
) noexcept {
    if (!axis.used) {
        return;
    }
    if (!address) {
        rules.keep_either(axis.open, axis.unknown);
        return;
    }
    PassingRules& passing = start(axis.open);
    axis.values.unite_networks_of(*address, passing);
    finish(rules);
}

void AxisNarrowing::by_suffix(const SuffixAxis& axis, std::string_view value, RuleBits& rules) noexcept {
    if (!axis.used) {
        return;
    }
    PassingRules& passing = start(axis.open);
    axis.values.unite_suffixes_of(value, passing);
    finish(rules);
}

void AxisNarrowing::by_groups(const ValueAxis& axis, RequesterSids& sids, RuleBits& rules) {
    if (!axis.used || !rules.has_outside(axis.open)) {
        return;
    }
    const PurplexRulesSidSet* set = sids.get();
    PassingRules& passing = start(axis.open);
    if (set != nullptr) {
        unite_enabled_groups(*set, axis.values, passing);
    }
    finish(rules);
}

void AxisNarrowing::by_requester(const ValueAxis& axis, RequesterSids& sids, RuleBits& rules) {
    if (!axis.used || !rules.has_outside(axis.open)) {
        return;
    }
    const PurplexRulesSidSet* set = sids.get();
    PassingRules& passing = start(axis.open);
    if (set != nullptr) {
        unite_user(*set, axis.values, passing);
        unite_enabled_groups(*set, axis.values, passing);
    }
    finish(rules);
}

} // namespace purplex_rules
