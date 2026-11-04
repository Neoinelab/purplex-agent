#include <string>

#include "native_test.h"
#include "rule_text.h"

using namespace rules_test;

// Scenario: RULE-001/S-40 Phase 0 임시 규칙(크기만 보고 통과)이 없어졌다.
PURPLEX_TEST(the_phase_0_size_only_rule_is_gone_so_non_rule_text_is_rejected) {
    // Given Phase 0 규칙이 통과시키던 입력과, 문서화된 빈 경우·초과 경우.
    // When 기대 kind 0으로 검증하면, Then 진짜 규칙 문서만 통과한다.
    check_validate_cases({
            {"hello", "offset 0: 잘못된 리터럴입니다 (true, false, null만 쓸 수 있습니다)"},
            {"{}", "apiVersion: 필수 키가 없습니다 / kind: 필수 키가 없습니다 / rules: 필수 키가 없습니다"},
            {std::string(1048576, ' '), "offset 1048576: 문서가 중간에 끝났습니다"},
            {"", "offset 0: 문서가 비어 있습니다"},
            {fixture("ldap-empty.json"), ""},
    });
}
