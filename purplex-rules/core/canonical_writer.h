// RULE-001 6단계: SID 표를 적용하고 스펙 4.3의 정규 바이트를 쓴다(BR-52 ~ BR-57).
#pragma once

#include <cstddef>
#include <string>

#include "normalize_context.h"
#include "rule_messages.h"
#include "rule_model.h"

namespace purplex_rules {

struct CanonicalOutput {
    std::string bytes; // errors가 비어 있지 않으면 비어 있다.
    MessageList errors;
    MessageList warnings; // 이름으로 남는 그룹이며 문서 순서다.
};

CanonicalOutput write_canonical(const RuleDocument& document, const NormalizeContext& context);

} // namespace purplex_rules
