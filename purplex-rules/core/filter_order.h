// 정규화된 필터 노드의 전순서(RULE-002 BR-31): 자식을 이 순서로 정렬하고 중복을 없애며,
// 두 트리도 이 순서로 비교하므로 양쪽이 노드를 같은 방식으로 정렬해야 한다.
#pragma once

#include <cstdint>
#include <string_view>

#include "filter_tree.h"

namespace purplex_rules {

// 항목의 해시: 속성과 값은 접고, `\xx`는 그 바이트로 읽으며, `*`는 `\2a`와 구분한다.
std::uint64_t filter_item_hash(std::string_view item) noexcept;

// 합성 노드의 해시: 종류와 정규화된 순서의 자식 해시로 만든다.
std::uint64_t filter_list_hash(const FilterTree& tree, std::uint16_t node) noexcept;

// 한 트리의 노드 하나.
struct FilterRef {
    const FilterTree* tree = nullptr;
    std::uint16_t node = kNoFilterNode;
};

// 세 방향 비교처럼 음수, 0, 양수를 돌려준다. 0은 같은 필터다.
int compare_filter_nodes(FilterRef a, FilterRef b) noexcept;

} // namespace purplex_rules
