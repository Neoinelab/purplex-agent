#include <string>
#include <vector>

#include "core_bridge.h"
#include "native_test.h"
#include "rule_text.h"

using namespace rules_test;

namespace {

const std::string kScm = "367abb81-9844-35f1-ad32-98f038001003";

struct OpnumCase {
    std::string input;
    std::string expected;
};

// R(<값>): uuid가 SCM이고 opnum 자리에 값을 그대로 넣은 block 규칙.
std::string opnum_rule(const std::string& opnum) {
    return R"j({"action":"block","match":{"uuid":")j" + kScm + R"j(","opnum":)j" + opnum + "}}";
}

// 0부터 count개의 값을 적은 배열.
std::string counting_array(int count) {
    std::string values = "[";
    for (int number = 0; number < count; ++number) {
        values += (number == 0 ? "" : ",") + std::to_string(number);
    }
    return values + "]";
}

std::string targeted_document(const std::string& target, const std::string& opnum) {
    const std::string key = target.empty() ? "" : R"j("target":")j" + target + R"j(",)j";
    return rpc(R"j({"action":"block",)j" + key + R"j("match":{"uuid":")j" + kScm + R"j(","opnum":)j" + opnum + "}}");
}

std::string too_many(int count) {
    return "rules[0].match.opnum: Windows 필터로 옮기는 규칙에는 opnum을 256개까지 쓸 수 있습니다 (" +
           std::to_string(count) + "개)";
}

// "정규화 모양": 빈 RPC 정규화 문서의 rules에 opnum 규칙 하나를 넣은 바이트.
std::string canonical_shape(const std::string& opnum) {
    std::string text = fixture("rpc-empty.canonical.json");
    const std::string empty_rules = R"j("rules":[])j";
    text.replace(
            text.find(empty_rules),
            empty_rules.size(),
            R"j("rules":[{"action":"block","audit":true,"match":{"opnum":)j" + opnum + "}}]"
    );
    return text;
}

std::size_t opnum_value_offset(const std::string& document) {
    const std::string key = R"j("opnum":)j";
    return document.find(key) + key.size();
}

void expect_reread_reason(const std::string& document, const std::string& reason) {
    const RereadOutcome outcome = core_reread(document, PURPLEX_RULES_KIND_RPC_RULE_SET);
    expect_equal(document + " (적용 가능)", outcome.applicable ? "yes" : "no", reason.empty() ? "yes" : "no");
    expect_equal(document + " (이유)", joined(outcome.reasons), reason);
}

std::string different_at(std::size_t offset) {
    return "문서: 정규화 문서가 아닙니다 (offset " + std::to_string(offset) + "에서 다름)";
}

} // namespace

// Scenario: RPC-008/S-01 opnum은 정수와 배열을 받고 중복을 없앤 결과가 하나면 정수로 적는다.
PURPLEX_TEST(rpc_opnum_accepts_an_integer_or_a_list_and_writes_one_distinct_value_as_an_integer) {
    // Given 정수, 배열, null로 적은 opnum과 표준 문맥.
    const std::vector<OpnumCase> cases = {
            {"3", R"j(,"opnum":3)j"},
            {"[3]", R"j(,"opnum":3)j"},
            {"[12, 3, 4]", R"j(,"opnum":[12,3,4])j"},
            {"[12, 3, 12, 3]", R"j(,"opnum":[12,3])j"},
            {"[3, 3]", R"j(,"opnum":3)j"},
            {"[-0, 65535, 0]", R"j(,"opnum":[0,65535])j"},
            {"null", ""},
    };
    const NormalizeContext context = standard_context();
    for (const OpnumCase& row : cases) {
        // When 문서를 정규화한다.
        const Outcome outcome = run_normalize(rpc(opnum_rule(row.input)), context);
        // Then match는 기대한 모양이다.
        expect_errors(row.input, outcome, "");
        expect_equal(
                row.input,
                rules_of(outcome.canonical),
                R"j({"action":"block","audit":true,"match":{"uuid":")j" + kScm + "\"" + row.expected + "}}"
        );
    }
}

// Scenario: RPC-008/S-02 틀린 opnum 모양과 틀린 항목은 위치와 함께 거부한다.
PURPLEX_TEST(rpc_opnum_wrong_shapes_and_items_are_rejected_with_their_location) {
    // Given 틀린 모양이나 틀린 항목을 적은 opnum.
    const std::string whole = "rules[0].match.opnum: ";
    const std::string wrong_type = whole + "타입이 맞지 않습니다 (기대 정수 또는 배열, 실제 ";
    const std::vector<OpnumCase> cases = {
            {"[]", whole + "빈 배열은 사용할 수 없습니다 (조건이 없으면 키를 빼세요)"},
            {R"j("3,4")j", wrong_type + "문자열)"},
            {"true", wrong_type + "불리언)"},
            {"{}", wrong_type + "객체)"},
            {"[3, null]", "rules[0].match.opnum[1]: 타입이 맞지 않습니다 (기대 정수, 실제 null)"},
            {"[3, 1e2]", "rules[0].match.opnum[1]: 정수가 아닙니다 (1e2)"},
            {"[65536, 3]", "rules[0].match.opnum[0]: 0~65535 범위를 벗어났습니다 (65536)"},
            {"70000", whole + "0~65535 범위를 벗어났습니다 (70000)"},
    };
    for (const OpnumCase& row : cases) {
        // When 문서를 검증한다.
        const Outcome outcome = run_validate(rpc(opnum_rule(row.input)));
        // Then 거부이고 오류는 정확히 한 줄이다.
        expect_errors(row.input, outcome, row.expected);
    }
}

// Scenario: RPC-008/S-03 Windows로 옮기는 규칙의 opnum은 적힌 항목 256개까지다.
PURPLEX_TEST(windows_target_rules_accept_up_to_256_written_opnums) {
    // Given target과 적힌 항목을 달리한 block 규칙 하나인 문서.
    struct LimitCase {
        std::string target;
        std::string opnum;
        std::string expected;
    };
    const std::string repeated = "[" + repeat("3,", 256) + "3]";
    const std::vector<LimitCase> cases = {
            {"platform", counting_array(256), ""},
            {"both", counting_array(256), ""},
            {"platform", counting_array(257), too_many(257)},
            {"both", repeated, too_many(257)},
            {"", counting_array(257), ""},
    };
    for (const LimitCase& row : cases) {
        // When 문서를 검증한다.
        const Outcome outcome = run_validate(targeted_document(row.target, row.opnum));
        // Then 256개까지만 통과하고 dll 규칙에는 상한이 없다.
        expect_errors(row.target + " " + row.opnum.substr(0, 16), outcome, row.expected);
    }
}

// Scenario: RPC-008/S-03 Windows로 옮기는 규칙의 opnum은 적힌 항목 256개까지다.
PURPLEX_TEST(opnum_limit_stops_checking_the_items) {
    // Given 같은 틀린 항목 257개를 적은 platform 규칙.
    const std::string items = "[" + repeat("70000,", 256) + "70000]";
    // When 문서를 검증한다.
    const Outcome outcome = run_validate(targeted_document("platform", items));
    // Then 상한 오류 한 줄만 있고 항목은 더 검사하지 않는다.
    expect_errors("257 items", outcome, too_many(257));
}

// Scenario: RPC-008/S-04 opnum 목록의 정규화 문서를 다시 정규화해도 바이트와 해시가 그대로다.
PURPLEX_TEST(normalized_opnum_list_document_is_a_fixed_point) {
    // Given opnum-list를 표준 문맥으로 정규화한 바이트.
    const Outcome first = run_normalize(fixture("extra/rpc-opnum-list.json"), standard_context());
    expect_errors("first", first, "");
    // When 그 바이트를 빈 SID 표와 기본 시각 0으로 다시 정규화한다.
    const Outcome second = run_normalize(first.canonical, NormalizeContext{0, {}});
    // Then 바이트와 해시가 처음 결과와 같다.
    expect_errors("second", second, "");
    expect_that("has bytes", first.has_canonical && second.has_canonical);
    expect_equal("bytes", second.canonical, first.canonical);
    expect_equal("hash", hex16(second.hash), hex16(first.hash));
}

// Scenario: RPC-008/S-05 재읽기는 정규화되지 않은 opnum 배열을 거부한다.
PURPLEX_TEST(re_read_refuses_opnum_lists_that_are_not_canonical) {
    // Given opnum 자리에 배열을 적은 정규화 모양.
    const std::string valid = canonical_shape("[4,3]");
    const std::string single = canonical_shape("[3]");
    const std::string repeated = canonical_shape("[3,4,3]");
    const std::string text_item = canonical_shape(R"j([3,"4"])j");
    const std::size_t first_comma = repeated.find(',', opnum_value_offset(repeated));
    const std::size_t second_comma = repeated.find(',', first_comma + 1);
    // When 기대 kind 2로 다시 읽는다.
    // Then 정규화된 배열만 적용 가능하고 나머지는 처음 다른 자리나 항목 자리를 알린다.
    expect_reread_reason(valid, "");
    expect_reread_reason(single, different_at(opnum_value_offset(single)));
    expect_reread_reason(repeated, different_at(second_comma));
    expect_reread_reason(text_item, "rules[0].match.opnum[1]: 타입이 맞지 않습니다 (기대 정수, 실제 문자열)");
}
