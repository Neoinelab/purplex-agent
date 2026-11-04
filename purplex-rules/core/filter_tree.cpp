#include "filter_tree.h"

#include <algorithm>
#include <cstddef>
#include <limits>

#include "filter_order.h"

namespace purplex_rules {

namespace {

// 만들기와 정규화를 한 번에 한다. 닫는 괄호를 읽으면 노드가 끝나므로 부모가 자식을 정렬하기 전에
// 자식은 항상 정규화되어 있다. 텍스트는 유효한 검색 필터여야 한다.
class TreeBuilder {
  public:
    TreeBuilder(std::string_view text, FilterWorkspace& space) noexcept :
        text_(text),
        space_(space),
        tree_{text, space.nodes.data(), kNoFilterNode, 0} {}

    FilterTree build() noexcept {
        const std::uint16_t root = node();
        if (!overflow_) {
            tree_.root = root;
        }
        tree_.used = used_;
        return tree_;
    }

  private:
    std::uint16_t node() noexcept {
        ++at_; // '('.
        const char letter = text_[at_];
        std::uint16_t id = 0;
        if (letter == '&' || letter == '|' || letter == '!') {
            ++at_;
            id = composite(
                    letter == '&' ? FilterKind::And : (letter == '|' ? FilterKind::Or : FilterKind::Not)
            );
        } else {
            id = item();
        }
        ++at_; // ')'.
        return id;
    }

    std::uint16_t item() noexcept {
        const std::uint16_t id = make(FilterKind::Item);
        const std::size_t close = text_.find(')', at_);
        FilterNode& node = nodes()[id];
        node.begin = static_cast<std::uint32_t>(at_);
        node.length = static_cast<std::uint32_t>(close - at_);
        node.hash = filter_item_hash(text_.substr(at_, close - at_));
        at_ = close;
        return id;
    }

    std::uint16_t composite(FilterKind kind) noexcept {
        const std::uint16_t id = make(kind);
        std::uint16_t tail = kNoFilterNode;
        while (at_ < text_.size() && text_[at_] == '(') {
            const std::uint16_t child = node();
            if (kind == FilterKind::Not || nodes()[child].kind != kind) {
                append(id, child, tail);
                continue;
            }
            // 같은 연산자가 중첩되면 자식을 위로 올린다(평탄화).
            for (std::uint16_t moved = nodes()[child].first; moved != kNoFilterNode;) {
                const std::uint16_t after = nodes()[moved].next;
                append(id, moved, tail);
                moved = after;
            }
        }
        if (kind == FilterKind::Not) {
            nodes()[id].hash = filter_list_hash(tree_, id);
            return id;
        }
        return finish_list(id);
    }

    void append(std::uint16_t parent, std::uint16_t child, std::uint16_t& tail) noexcept {
        nodes()[child].next = kNoFilterNode;
        if (tail == kNoFilterNode) {
            nodes()[parent].first = child;
        } else {
            nodes()[tail].next = child;
        }
        tail = child;
        ++nodes()[parent].count;
    }

    // 정렬하고 중복을 없애며, 자식이 하나면 부모 대신 그 자식을 쓴다.
    std::uint16_t finish_list(std::uint16_t id) noexcept {
        std::uint16_t* order = space_.order.data();
        std::size_t count = 0;
        for (std::uint16_t child = nodes()[id].first; child != kNoFilterNode; child = nodes()[child].next) {
            order[count++] = child;
        }
        const auto same_tree = [this](std::uint16_t a, std::uint16_t b) {
            return compare_filter_nodes(FilterRef{&tree_, a}, FilterRef{&tree_, b});
        };
        std::sort(order, order + count, [&](std::uint16_t a, std::uint16_t b) {
            return same_tree(a, b) < 0;
        });
        count = static_cast<std::size_t>(
                std::unique(
                        order,
                        order + count,
                        [&](std::uint16_t a, std::uint16_t b) { return same_tree(a, b) == 0; }
                ) -
                order
        );
        if (count == 1) {
            return order[0];
        }
        nodes()[id].first = count > 0 ? order[0] : kNoFilterNode;
        for (std::size_t at = 0; at < count; ++at) {
            nodes()[order[at]].next = at + 1 < count ? order[at + 1] : kNoFilterNode;
        }
        nodes()[id].count = static_cast<std::uint16_t>(count);
        nodes()[id].hash = filter_list_hash(tree_, id);
        return id;
    }

    std::uint16_t make(FilterKind kind) noexcept {
        if (used_ == space_.nodes.size()) {
            overflow_ = true; // 문법 검사를 거치면 일어날 수 없다. 마지막 노드를 재사용한다.
            --used_;
        }
        space_.nodes[used_] = FilterNode{0, 0, 0, kNoFilterNode, kNoFilterNode, 0, kind};
        return used_++;
    }

    FilterNode* nodes() noexcept {
        return space_.nodes.data();
    }

    std::string_view text_;
    FilterWorkspace& space_;
    FilterTree tree_;
    std::size_t at_ = 0;
    std::uint16_t used_ = 0;
    bool overflow_ = false;
};

bool same_or_holds(const FilterTree& rule, const FilterTree& request, std::uint16_t node) noexcept {
    const FilterRef wanted{&rule, rule.root};
    if (compare_filter_nodes(wanted, FilterRef{&request, node}) == 0) {
        return true;
    }
    // BR-32 (2): `&` 규칙의 모든 자식은 요청의 `&` 자식이어야 한다. 두 목록 모두 정렬되어 있다.
    if (rule.nodes[rule.root].kind != FilterKind::And || request.nodes[node].kind != FilterKind::And) {
        return false;
    }
    std::uint16_t want = rule.nodes[rule.root].first;
    std::uint16_t have = request.nodes[node].first;
    while (want != kNoFilterNode) {
        if (have == kNoFilterNode) {
            return false;
        }
        const int order = compare_filter_nodes(FilterRef{&rule, want}, FilterRef{&request, have});
        if (order < 0) {
            return false;
        }
        if (order == 0) {
            want = rule.nodes[want].next;
        }
        have = request.nodes[have].next;
    }
    return true;
}

// BR-32 (3): `!`를 포함해 아래의 아무 노드.
bool contained_at(const FilterTree& rule, const FilterTree& request, std::uint16_t node) noexcept {
    if (same_or_holds(rule, request, node)) {
        return true;
    }
    for (std::uint16_t child = request.nodes[node].first; child != kNoFilterNode;
         child = request.nodes[child].next) {
        if (contained_at(rule, request, child)) {
            return true;
        }
    }
    return false;
}

} // namespace

FilterTree build_filter_tree(std::string_view text, FilterWorkspace& space) noexcept {
    if (text.empty() || text.size() > std::numeric_limits<std::uint32_t>::max() || !is_search_filter(text)) {
        return FilterTree{text, space.nodes.data(), kNoFilterNode, 0};
    }
    TreeBuilder builder(text, space);
    return builder.build();
}

bool filter_contains(const FilterTree& rule, const FilterTree& request) noexcept {
    return rule.parsed() && request.parsed() && contained_at(rule, request, request.root);
}

} // namespace purplex_rules
