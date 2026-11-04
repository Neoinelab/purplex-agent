// RULE-001 6단계: SID 표를 적용하고 스펙 4.3의 정규 바이트를 쓴다(BR-52 ~ BR-57).
#pragma once

#include <cstddef>
#include <string>
#include <vector>

#include "normalize_context.h"
#include "rule_messages.h"
#include "rule_model.h"

namespace purplex_rules {

// 규칙 객체 하나가 정규 바이트의 어디에 있는지(RULE-002 BR-6).
struct TextSpan {
    std::size_t begin = 0;
    std::size_t length = 0;
};

struct CanonicalOutput {
    std::string bytes; // errors가 비어 있지 않으면 비어 있다.
    std::vector<TextSpan> rule_spans;
    MessageList errors;
    MessageList warnings; // 이름으로 남는 그룹이며 문서 순서다.
};

CanonicalOutput write_canonical(const RuleDocument& document, const NormalizeContext& context);

} // namespace purplex_rules
