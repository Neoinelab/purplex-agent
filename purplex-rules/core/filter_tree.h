// 의미로 비교하는 LDAP `filter`(RULE-002 3.6). 검색 필터는 고정 작업 영역의 정규화된 트리가 되고(BR-31)
// 규칙 트리는 요청 트리 안에서 찾는다(BR-32).
// 만들기와 비교는 할당하지 않는다. 재귀는 중첩을 따르며 32로 제한된다.
#pragma once

#include <array>
#include <cstdint>
#include <string_view>

#include "filter_syntax.h"

namespace purplex_rules {

inline constexpr std::uint16_t kNoFilterNode = 0xFFFF;

enum class FilterKind : std::uint8_t {
    Item,
    And,
    Or,
    Not,
};

// 멤버 초기화자 없음: 결정마다 512개 노드 작업 영역을 지우지 않으며 빌더가 가져가는
// 노드마다 모든 필드를 직접 채운다.
struct FilterNode {
    std::uint64_t hash;  // 같은 필터로 정규화되는 노드는 값이 같다.
    std::uint32_t begin; // Item: 괄호 사이의 텍스트.
    std::uint32_t length;
    std::uint16_t first; // 첫 자식. 자식은 정규화된 순서다.
    std::uint16_t next;  // 다음 형제.
    std::uint16_t count;
    FilterKind kind;
};

struct FilterTree {
    std::string_view text;
    const FilterNode* nodes = nullptr;
    std::uint16_t root = kNoFilterNode; // 없음: 텍스트가 검색 필터가 아니다(BR-33).
    std::uint16_t used = 0;             // 작업 영역에서 가져간 노드 수이며 닿지 않는 노드도 포함한다.

    bool parsed() const noexcept {
        return root != kNoFilterNode;
    }
};

// 괄호 필터마다 노드 하나이며 RULE-001 BR-35가 512개로 제한한다.
struct FilterWorkspace {
    std::array<FilterNode, kMaxFilterItems> nodes;
    std::array<std::uint16_t, kMaxFilterItems> order;
};

FilterTree build_filter_tree(std::string_view text, FilterWorkspace& space) noexcept;

// 파싱된 두 트리에 대한 BR-32.
bool filter_contains(const FilterTree& rule, const FilterTree& request) noexcept;

} // namespace purplex_rules
