// RULE-002용 테스트 지원: 기준 엔진을 위한 RFC 4515 필터의 의도적으로 작고 독립적인 해석.
// 생성기가 만드는 모양(항목, &, |, !)과 명세 3.6절의 포함 규칙을 다룬다.
#pragma once

#include <algorithm>
#include <cstddef>
#include <optional>
#include <string>
#include <vector>

namespace rules_test {

struct FilterNode {
    char kind = 'i'; // 'i'는 항목, 나머지는 '&', '|', '!'.
    std::string item;
    std::vector<FilterNode> kids;
};

inline std::string folded(std::string text) {
    for (char& letter : text) {
        if (letter >= 'A' && letter <= 'Z') {
            letter = static_cast<char>(letter - 'A' + 'a');
        }
    }
    return text;
}

class FilterReader {
  public:
    explicit FilterReader(const std::string& text) : text_(text) {}

    std::optional<FilterNode> read_all() {
        std::optional<FilterNode> node = read_node();
        if (!node.has_value() || at_ != text_.size()) {
            return std::nullopt;
        }
        return node;
    }

  private:
    std::optional<FilterNode> read_node() {
        if (at_ >= text_.size() || text_[at_] != '(') {
            return std::nullopt;
        }
        ++at_;
        FilterNode node;
        const char first = at_ < text_.size() ? text_[at_] : '\0';
        if (first == '&' || first == '|' || first == '!') {
            node.kind = first;
            ++at_;
            while (at_ < text_.size() && text_[at_] == '(') {
                std::optional<FilterNode> kid = read_node();
                if (!kid.has_value()) {
                    return std::nullopt;
                }
                node.kids.push_back(*kid);
            }
            if (node.kids.empty() || (first == '!' && node.kids.size() != 1)) {
                return std::nullopt;
            }
        } else {
            const std::size_t close = text_.find(')', at_);
            if (close == std::string::npos || text_.find('=', at_) >= close) {
                return std::nullopt;
            }
            node.item = folded(text_.substr(at_, close - at_));
            at_ = close;
        }
        if (at_ >= text_.size() || text_[at_] != ')') {
            return std::nullopt;
        }
        ++at_;
        return node;
    }

    const std::string& text_;
    std::size_t at_ = 0;
};

inline std::string shape_of(const FilterNode& node) {
    if (node.kind == 'i') {
        return "(" + node.item + ")";
    }
    std::string text = std::string("(") + node.kind;
    for (const FilterNode& kid : node.kids) {
        text += shape_of(kid);
    }
    return text + ")";
}

// 중첩된 & / |를 평탄화하고 자식을 정렬·중복 제거하며 자식이 하나인 & / |를 벗긴다.
inline FilterNode normalized(const FilterNode& node) {
    if (node.kind == 'i') {
        return node;
    }
    FilterNode result;
    result.kind = node.kind;
    for (const FilterNode& kid : node.kids) {
        const FilterNode inner = normalized(kid);
        if (node.kind != '!' && inner.kind == node.kind) {
            result.kids.insert(result.kids.end(), inner.kids.begin(), inner.kids.end());
        } else {
            result.kids.push_back(inner);
        }
    }
    if (node.kind != '!') {
        std::sort(result.kids.begin(), result.kids.end(), [](const FilterNode& a, const FilterNode& b) {
            return shape_of(a) < shape_of(b);
        });
        result.kids.erase(
                std::unique(
                        result.kids.begin(),
                        result.kids.end(),
                        [](const FilterNode& a, const FilterNode& b) { return shape_of(a) == shape_of(b); }
                ),
                result.kids.end()
        );
        if (result.kids.size() == 1) {
            return result.kids[0];
        }
    }
    return result;
}

inline bool contains_node(const FilterNode& rule, const FilterNode& request) {
    const std::string wanted = shape_of(rule);
    if (wanted == shape_of(request)) {
        return true;
    }
    if (rule.kind == '&' && request.kind == '&') {
        const bool all_present = std::all_of(rule.kids.begin(), rule.kids.end(), [&](const FilterNode& kid) {
            return std::any_of(request.kids.begin(), request.kids.end(), [&](const FilterNode& other) {
                return shape_of(other) == shape_of(kid);
            });
        });
        if (all_present) {
            return true;
        }
    }
    return std::any_of(request.kids.begin(), request.kids.end(), [&](const FilterNode& kid) {
        return contains_node(rule, kid);
    });
}

// 명세 3.6절: 양쪽이 해석되면 해석한 뜻으로, 아니면 대소문자 무시 글 포함으로.
inline bool filter_matches(const std::string& rule_text, const std::string& request_text) {
    if (request_text.empty()) {
        return false;
    }
    const std::optional<FilterNode> rule = FilterReader(rule_text).read_all();
    const std::optional<FilterNode> request = FilterReader(request_text).read_all();
    if (rule.has_value() && request.has_value()) {
        return contains_node(normalized(*rule), normalized(*request));
    }
    return folded(request_text).find(folded(rule_text)) != std::string::npos;
}

} // namespace rules_test
