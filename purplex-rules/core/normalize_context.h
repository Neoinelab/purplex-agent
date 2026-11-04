// 정규화에 쓰는 문서 외 입력(RULE-001 4.1 PurplexRulesNormalizeInput).
#pragma once

#include <cstdint>
#include <string>
#include <unordered_map>

namespace purplex_rules {

struct NormalizeContext {
    std::int64_t default_updated_at = 0;               // Unix 초이며 metadata.updatedAt이 없을 때 쓴다.
    std::unordered_map<std::string, std::string> sids; // 계정 이름 또는 별칭 -> 정규 SID 문자열.
};

} // namespace purplex_rules
