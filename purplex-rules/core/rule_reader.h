// 머리를 통과한 문서에 대한 RULE-001 3단계와, 값 하나가 주는 경고(deny, 반복 이름,
// 파싱 불가 필터). 경고는 문서가 통과할 때만 센다.
#pragma once

#include <string_view>

#include "document_head.h"
#include "json_tree.h"
#include "rule_messages.h"
#include "rule_model.h"

namespace purplex_rules {

struct ReadDocument {
    RuleDocument document;
    MessageList errors;
    MessageList warnings;
};

// `source`는 트리를 읽은 입력이며 메시지에서 컨테이너 값을 인용할 때 보여 준다.
struct ReadInput {
    const JsonTree& tree;
    std::string_view source;
    DocumentHead head;
};

ReadDocument read_rule_document(const ReadInput& input);

} // namespace purplex_rules
