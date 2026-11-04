// "규칙 i가 값 v를 나열한다"를 policy_model.h의 축으로 바꾸는 컴파일 시점 도우미.
// 컴파일러만 쓴다. 마음껏 할당하며 내보내기 울타리 안에서 돈다.
#pragma once

#include <cstddef>
#include <cstdint>
#include <string>
#include <string_view>
#include <unordered_map>
#include <vector>

#include "address_index.h"
#include "policy_model.h"
#include "value_index.h"

namespace purplex_rules {

// 컴파일하는 동안의 규칙 소속 정보이며 마지막에 워드로 바뀐다.
class RuleMarks {
  public:
    explicit RuleMarks(std::size_t rule_count) : marks_(rule_count, false) {}

    void mark(std::uint16_t rule) {
        marks_[rule] = true;
        any_ = true;
    }
    bool any() const {
        return any_;
    }
    RuleWords marked(std::size_t words) const;
    RuleWords unmarked(std::size_t words) const;

  private:
    std::vector<bool> marks_;
    bool any_ = false;
};

class ValueAxisBuilder {
  public:
    ValueAxisBuilder(KeyMatch match, std::size_t rule_count) :
        match_(match),
        uses_(rule_count),
        values_(match) {}

    void add(std::uint16_t rule, std::string_view value);
    // 어떤 요청도 가질 수 없는 값(에이전트가 풀지 못한 그룹)을 쓰는 규칙이다.
    void mark(std::uint16_t rule) {
        uses_.mark(rule);
    }
    ValueAxis finish(std::size_t words);

  private:
    KeyMatch match_;
    RuleMarks uses_;
    ValueCollector values_;
};

class SuffixAxisBuilder {
  public:
    explicit SuffixAxisBuilder(std::size_t rule_count) : uses_(rule_count) {}

    void add(std::uint16_t rule, std::string_view value);
    SuffixAxis finish(std::size_t words);

  private:
    RuleMarks uses_;
    ValueCollector values_{KeyMatch::Folded};
};

class AddressAxisBuilder {
  public:
    explicit AddressAxisBuilder(std::size_t rule_count) : uses_(rule_count), unknown_(rule_count) {}

    // RULE-001이 받아들인 값은 항상 읽힌다. 받아들이지 않은 값도 규칙이 축을 쓰는 것으로는 친다.
    void add(std::uint16_t rule, std::string_view value);
    void match_unknown(std::uint16_t rule) {
        unknown_.mark(rule);
    }
    AddressAxis finish(std::size_t words);

  private:
    RuleMarks uses_;
    RuleMarks unknown_;
    AddressCollector values_;
};

// 자기 데이터와 함께 보관하는 서로 다른 규칙 값(검색 필터, RPC 프로토콜).
template <typename Value> class DistinctValues {
  public:
    Value& at(std::string_view text, bool& added) {
        const auto [found, fresh] = by_text_.try_emplace(std::string(text), values_.size());
        added = fresh;
        if (fresh) {
            values_.emplace_back();
            members_.emplace_back();
        }
        return values_[found->second];
    }
    void add_rule(std::string_view text, std::uint16_t rule) {
        members_[by_text_.at(std::string(text))].push_back(rule);
    }
    std::vector<Value> take(std::size_t words) {
        for (std::size_t at = 0; at < values_.size(); ++at) {
            values_[at].rules = RuleSet(std::move(members_[at]), words);
        }
        return std::move(values_);
    }

  private:
    std::unordered_map<std::string, std::size_t> by_text_;
    std::vector<Value> values_;
    std::vector<std::vector<std::uint16_t>> members_;
};

class FilterAxisBuilder {
  public:
    explicit FilterAxisBuilder(std::size_t rule_count) : uses_(rule_count) {}

    void add(std::uint16_t rule, std::string_view filter);
    FilterAxis finish(std::size_t words);

  private:
    RuleMarks uses_;
    DistinctValues<FilterValue> values_;
};

class PatternAxisBuilder {
  public:
    explicit PatternAxisBuilder(std::size_t rule_count) : uses_(rule_count) {}

    void add(std::uint16_t rule, std::string_view value);
    PatternAxis finish(std::size_t words);

  private:
    RuleMarks uses_;
    DistinctValues<PatternValue> values_;
};

} // namespace purplex_rules
