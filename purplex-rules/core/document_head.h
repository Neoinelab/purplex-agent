// RULE-001 2단계: 최상위 객체, apiVersion, kind, rules(BR-13 ~ BR-16).
#pragma once

#include <cstdint>

#include "json_tree.h"
#include "rule_messages.h"

namespace purplex_rules {

struct DocumentHead {
    std::int32_t kind = 0;
    NodeIndex rules = 0;
};

// 2단계 오류를 정해진 순서로 더한다. 오류가 하나도 없을 때만 머리가 의미 있다.
DocumentHead read_document_head(const JsonTree& tree, std::int32_t expected_kind, MessageList& errors);

} // namespace purplex_rules
