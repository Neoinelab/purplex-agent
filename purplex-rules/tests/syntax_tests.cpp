#include <string>

#include "native_test.h"
#include "rule_text.h"

using namespace rules_test;

namespace {

const std::string kTrailingComma = "후행 쉼표는 사용할 수 없습니다";
const std::string kComment = "주석은 사용할 수 없습니다";
const std::string kTruncated = "문서가 중간에 끝났습니다";
const std::string kLiteral = "잘못된 리터럴입니다 (true, false, null만 쓸 수 있습니다)";
const std::string kInvalidUtf8 = "offset 2: 잘못된 UTF-8 바이트입니다";
const std::string kUtf16Bom = "offset 0: UTF-8 문서가 아닙니다 (UTF-16 BOM)";
const std::string kTooDeep = "offset 32: 중첩 깊이가 상한 32를 넘었습니다";

std::string block_rules(std::size_t count) {
    return repeat(R"j({"action":"block"},)j", count - 1) + R"j({"action":"block"})j";
}

} // namespace

// Scenario: RULE-001/S-01 RFC 8259 밖의 표기는 위치와 이유 하나로 거부된다.
PURPLEX_TEST(notation_outside_rfc_8259_is_rejected_with_one_positioned_error) {
    // Given 엄격한 JSON이 허용하지 않는 입력.
    // When 각각 검증하면, Then 오류 하나가 처음 어긋난 바이트를 짚는다.
    check_validate_cases({
            {R"j({"a":1,})j", "offset 6: " + kTrailingComma},
            {R"j(["search",])j", "offset 9: " + kTrailingComma},
            {"{} // x", "offset 3: " + kComment},
            {"# x\n{}", "offset 0: " + kComment},
            {"{} /* x */", "offset 3: " + kComment},
            {"{'a':1}", "offset 1: 문자열은 큰따옴표로 감싸야 합니다"},
            {R"j(["CORP\alice"])j", "offset 6: 잘못된 이스케이프입니다 (\\a)"},
            {R"j(["\ud800"])j", "offset 2: 짝이 없는 서로게이트 이스케이프입니다"},
            {R"j(["\u0000"])j", "offset 2: 문자열 안에 U+0000을 쓸 수 없습니다"},
            {"[\"a\tb\"]", "offset 3: 문자열 안에 제어 문자를 그대로 쓸 수 없습니다"},
            {"[010]", "offset 1: 숫자 앞자리에 0을 쓸 수 없습니다"},
            {"[NaN]", "offset 1: NaN·Infinity는 사용할 수 없습니다"},
            {"[-Infinity]", "offset 1: NaN·Infinity는 사용할 수 없습니다"},
            {"[1.]", "offset 1: 잘못된 숫자 표기입니다"},
            {"[tru]", "offset 1: " + kLiteral},
            {"[True]", "offset 1: " + kLiteral},
            {"[1 2]", "offset 3: 예상하지 못한 문자입니다 (2)"},
            {"{}{}", "offset 2: 문서 뒤에 다른 내용이 있습니다"},
            {R"j({"a":)j", "offset 5: " + kTruncated},
            {"   ", "offset 3: " + kTruncated},
    });
}

// Scenario: RULE-001/S-02 UTF-8 BOM은 받고, 그 밖의 인코딩 문제는 위치와 함께 거부된다.
PURPLEX_TEST(utf8_bom_is_accepted_and_other_encoding_problems_are_rejected_with_position) {
    // Given 올바른 문서 앞의 BOM, 다른 인코딩의 BOM, 깨진 바이트열.
    const std::string bom = bytes_of({0xEF, 0xBB, 0xBF});
    // When 검증하면, Then 위치는 BOM 바이트를 포함해 세고 문제마다 고유한 이유가 있다.
    check_validate_cases({
            {bom + fixture("ldap-empty.json"), ""},
            {bom + R"j({"a":1,})j", "offset 9: " + kTrailingComma},
            {bytes_of({0xFF, 0xFE, 0x7B, 0x00, 0x7D, 0x00}), kUtf16Bom},
            {bytes_of({0xFE, 0xFF, 0x00, 0x7B, 0x00, 0x7D}), kUtf16Bom},
            {bytes_of({0x5B, 0x22, 0xC3, 0x28, 0x22, 0x5D}), kInvalidUtf8},
            {bytes_of({0x5B, 0x22, 0xC0, 0xAF, 0x22, 0x5D}), kInvalidUtf8},
            {bytes_of({0x5B, 0x22, 0xED, 0xA0, 0x80, 0x22, 0x5D}), kInvalidUtf8},
            {bytes_of({0x5B, 0x22, 0xF4, 0x90, 0x80, 0x80, 0x22, 0x5D}), kInvalidUtf8},
            {bytes_of({0x5B, 0x22, 0xE2, 0x82}), kInvalidUtf8},
            {bytes_of({0x7B, 0x7D, 0xFF}), "offset 2: 잘못된 UTF-8 바이트입니다"},
    });
}

// Scenario: RULE-001/S-03 깊이·규칙 수 상한의 경계.
PURPLEX_TEST(depth_and_rule_count_limits_hold_at_the_boundary) {
    // Given 각 상한에 딱 맞거나 하나 넘는 문서.
    const std::string head = R"j({"apiVersion":"purplex/v1","kind":"LdapRuleSet","metadata":{"description":")j";
    const std::string tail = R"j("},"rules":[]})j";
    const std::string padded = head + std::string(1048576 - head.size() - tail.size(), 'a') + tail;
    // When 검증하면, Then 깊이 32는 깊이 검사를 통과하고 깊이 33은 33번째 괄호에서 멈춘다.
    check_validate_cases({
            {repeat("[", 32) + repeat("]", 32), "문서: 최상위는 JSON 객체여야 합니다 (배열)"},
            {repeat("[", 33) + repeat("]", 33), kTooDeep},
            {repeat("[", 1048576), kTooDeep},
            {ldap(block_rules(8192)), ""},
            {ldap(block_rules(8193)), "rules: 규칙 수가 상한 8192개를 넘었습니다 (8193개)"},
            {padded, ""},
    });
    check_that(padded.size() == 1048576);
    expect_equal("rule count of 8192 rules", std::to_string(run_validate(ldap(block_rules(8192))).rule_count), "8192");
}
