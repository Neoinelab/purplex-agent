// 후킹 DLL의 재읽기(RULE-001 3.9): 이 바이트를 그대로 적용해도 되는가?
// 순수 함수이며 OS 조회, 파일, 락이 없다. 거부 시 이전 정책을 유지하는 일은 호출자 몫이다.
#pragma once

#include <cstdint>
#include <span>
#include <string>
#include <vector>

#include "document_check.h"

namespace purplex_rules {

struct RereadVerdict {
    bool applicable = false;
    std::vector<std::string> reasons;
};

// 빈 SID 표와 기본 시각 0으로 정규화하고(BR-61) 결과가 입력과 바이트 단위로
// 같아야 한다. `expected_kind`는 1(LdapRuleSet) 또는 2(RpcRuleSet)다.
// std::bad_alloc만 밖으로 나갈 수 있다. 내보낸 호출자는 이를 내보내기 울타리 안에서 돌린다.
RereadVerdict reread_document(std::span<const std::uint8_t> document, std::int32_t expected_kind);

// RULE-002 BR-1, BR-2의 재읽기: 판정, 컴파일 결과가 보여 주는 보고서(거부는 사유와 함께,
// 그 외에는 사유 없는 바이트 정규화), 모델, 규칙 범위.
struct RereadDocument {
    RereadVerdict verdict;
    NormalizedDocument normalized;
};

RereadDocument reread_keeping_model(std::span<const std::uint8_t> document, std::int32_t expected_kind);

// 입력이 다시 만든 바이트와 다르면 그 첫 위치를 담은 거부 사유를, 같으면 빈 문자열을 돌려준다.
std::string canonical_mismatch(std::span<const std::uint8_t> document, const std::string& rebuilt);

} // namespace purplex_rules
