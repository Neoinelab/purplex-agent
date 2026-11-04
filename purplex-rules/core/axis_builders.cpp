#include "axis_builders.h"

#include <memory>
#include <utility>

#include "ip_address.h"

namespace purplex_rules {

namespace {

RuleWords words_of(const std::vector<bool>& marks, bool wanted, std::size_t words) {
    RuleWords set(words, 0);
    for (std::size_t rule = 0; rule < marks.size(); ++rule) {
        if (marks[rule] == wanted) {
            set[rule / 64] |= std::uint64_t{1} << (rule % 64);
        }
    }
    return set;
}

// 작업 영역에서 규칙의 트리를 복사해 와 정책이 직접 소유하게 한다(BR-4).
void parse_rule_filter(FilterValue& value) {
    auto space = std::make_unique<FilterWorkspace>();
    const FilterTree tree = build_filter_tree(value.text, *space);
    if (tree.parsed()) {
        value.nodes.assign(space->nodes.begin(), space->nodes.begin() + tree.used);
        value.root = tree.root;
    }
}

} // namespace

RuleWords RuleMarks::marked(std::size_t words) const {
    return words_of(marks_, true, words);
}

RuleWords RuleMarks::unmarked(std::size_t words) const {
    return words_of(marks_, false, words);
}

void ValueAxisBuilder::add(std::uint16_t rule, std::string_view value) {
    uses_.mark(rule);
    values_.add(value, rule);
}

ValueAxis ValueAxisBuilder::finish(std::size_t words) {
    return ValueAxis{uses_.any(), uses_.unmarked(words), ValueIndex(match_, values_.take(words))};
}

void SuffixAxisBuilder::add(std::uint16_t rule, std::string_view value) {
    uses_.mark(rule);
    values_.add(value, rule);
}

SuffixAxis SuffixAxisBuilder::finish(std::size_t words) {
    return SuffixAxis{uses_.any(), uses_.unmarked(words), SuffixIndex(values_.take(words))};
}

void AddressAxisBuilder::add(std::uint16_t rule, std::string_view value) {
    uses_.mark(rule);
    if (const std::optional<IpNetwork> network = rule_network(value)) {
        values_.add(*network, rule);
    }
}

AddressAxis AddressAxisBuilder::finish(std::size_t words) {
    return AddressAxis{
            uses_.any(), uses_.unmarked(words), AddressIndex(values_, words), unknown_.marked(words)
    };
}

void FilterAxisBuilder::add(std::uint16_t rule, std::string_view filter) {
    uses_.mark(rule);
    bool added = false;
    FilterValue& value = values_.at(filter, added);
    if (added) {
        value.text = std::string(filter);
        value.pattern = FoldedPattern(filter);
        parse_rule_filter(value);
    }
    values_.add_rule(filter, rule);
}

FilterAxis FilterAxisBuilder::finish(std::size_t words) {
    return FilterAxis{uses_.any(), uses_.unmarked(words), values_.take(words)};
}

void PatternAxisBuilder::add(std::uint16_t rule, std::string_view value) {
    uses_.mark(rule);
    bool added = false;
    PatternValue& pattern = values_.at(value, added);
    if (added) {
        pattern.pattern = FoldedPattern(value);
    }
    values_.add_rule(value, rule);
}

PatternAxis PatternAxisBuilder::finish(std::size_t words) {
    return PatternAxis{uses_.any(), uses_.unmarked(words), values_.take(words)};
}

} // namespace purplex_rules
