#include "passing_rules.h"

namespace purplex_rules {

void PassingRules::reset(const RuleWords& open) noexcept {
    open_ = &open;
    first_ = nullptr;
    second_ = nullptr;
    spilled_ = false;
}

void PassingRules::unite(const RuleSet& set) noexcept {
    if (set.empty()) {
        return;
    }
    if (spilled_) {
        spill_.unite(set);
    } else if (first_ == nullptr) {
        first_ = &set;
    } else if (second_ == nullptr) {
        second_ = &set;
    } else {
        spill();
        spill_.unite(set);
    }
}

void PassingRules::narrow(RuleBits& rules) noexcept {
    if (!spilled_ && second_ == nullptr) {
        rules.keep_open_or(*open_, first_);
        return;
    }
    if (!spilled_ && rules.keep_open_or_both(*open_, *first_, *second_)) {
        return;
    }
    if (!spilled_) {
        spill();
    }
    rules.keep(spill_);
}

void PassingRules::spill() noexcept {
    spill_.assign(*open_);
    spill_.unite(*first_);
    spill_.unite(*second_);
    spilled_ = true;
}

} // namespace purplex_rules
