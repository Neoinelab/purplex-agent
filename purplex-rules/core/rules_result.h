// 불투명 결과 객체의 실제 모양이며 DLL의 내보내기 소스 파일만 공유한다.
#pragma once

#include "document_check.h"
#include "purplex_rules.h"

// 접근자가 내주는 문자열과 바이트는 이 객체를 가리키므로 purplex_rules_result_free까지
// 유효하다(RULE-001 BR-67). 전역 가변 상태는 없다.
struct PurplexRulesResult {
    purplex_rules::DocumentReport report;
};
