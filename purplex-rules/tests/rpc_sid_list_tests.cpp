#include <algorithm>
#include <string>
#include <vector>

#include "core_bridge.h"
#include "native_test.h"
#include "rule_text.h"

using namespace rules_test;

namespace {

const std::string kReg = "338cd001-2244-31f1-aaaa-900038001003";

struct SidCase {
    std::string input;
    std::string expected;
};

// R(<값>): uuid가 REG이고 sid 자리에 값을 그대로 넣은 block 규칙.
std::string sid_rule(const std::string& sid) {
    return R"j({"action":"block","match":{"uuid":")j" + kReg + R"j(","sid":)j" + sid + "}}";
}

std::string quoted_sid(int rid) {
    return "\"" + sid_of(rid) + "\"";
}

std::string distinct_sid_array(int count) {
    std::string values = "[";
    for (int number = 1; number <= count; ++number) {
        values += (number == 1 ? "" : ",") + quoted_sid(10000 + number);
    }
    return values + "]";
}

std::string targeted_document(const std::string& target, const std::string& sid) {
    const std::string key = target.empty() ? "" : R"j("target":")j" + target + R"j(",)j";
    return rpc(R"j({"action":"block",)j" + key + R"j("match":{"sid":)j" + sid + "}}");
}

std::string too_many(int count) {
    return "rules[0].match.sid: Windows 필터로 옮기는 규칙에는 SID를 800개까지 쓸 수 있습니다 (" +
           std::to_string(count) + "개)";
}

// "정규화 모양": 빈 RPC 정규화 문서의 rules에 sid 규칙 하나를 넣은 바이트.
std::string canonical_shape(const std::string& sid) {
    std::string text = fixture("rpc-empty.canonical.json");
    const std::string empty_rules = R"j("rules":[])j";
    text.replace(
            text.find(empty_rules),
            empty_rules.size(),
            R"j("rules":[{"action":"block","audit":true,"match":{"sid":)j" + sid + "}}]"
    );
    return text;
}

std::size_t sid_value_offset(const std::string& document) {
    const std::string key = R"j("sid":)j";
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

// Scenario: RPC-007/S-01 sid는 문자열과 배열을 받고 중복을 없앤 결과가 하나면 문자열로 적는다.
PURPLEX_TEST(rpc_sid_accepts_a_string_or_a_list_and_writes_one_distinct_value_as_a_string) {
    // Given 문자열, 배열, null로 적은 sid와 표준 문맥.
    const std::vector<SidCase> cases = {
            {R"j("S-1-5-18")j", R"j(,"sid":"S-1-5-18")j"},
            {R"j(["S-1-5-18"])j", R"j(,"sid":"S-1-5-18")j"},
            {R"j(["S-1-5-19","s-1-5-18"])j", R"j(,"sid":["S-1-5-19","S-1-5-18"])j"},
            {R"j(["S-1-5-18","S-1-5-19","s-1-5-18"])j", R"j(,"sid":["S-1-5-18","S-1-5-19"])j"},
            {R"j(["DD","S-1-5-18","DA"])j",
             R"j(,"sid":[)j" + quoted_sid(516) + R"j(,"S-1-5-18",)j" + quoted_sid(512) + "]"},
            {R"j(["DA",)j" + quoted_sid(512) + "]", R"j(,"sid":)j" + quoted_sid(512)},
            {"null", ""},
    };
    const NormalizeContext context = standard_context();
    for (const SidCase& row : cases) {
        // When 문서를 정규화한다.
        const Outcome outcome = run_normalize(rpc(sid_rule(row.input)), context);
        // Then match는 기대한 모양이다.
        expect_errors(row.input, outcome, "");
        expect_equal(
                row.input,
                rules_of(outcome.canonical),
                R"j({"action":"block","audit":true,"match":{"uuid":")j" + kReg + "\"" + row.expected + "}}"
        );
    }
}

// Scenario: RPC-007/S-02 틀린 sid 모양과 틀린 항목은 위치와 함께 거부한다.
PURPLEX_TEST(rpc_sid_wrong_shapes_and_items_are_rejected_with_their_location) {
    // Given 틀린 모양이나 틀린 항목을 적은 sid.
    const std::string whole = "rules[0].match.sid: ";
    const std::string empty_value = "빈 문자열은 사용할 수 없습니다 (조건이 없으면 키를 빼세요)";
    const std::vector<SidCase> cases = {
            {"[]", whole + "빈 배열은 사용할 수 없습니다 (조건이 없으면 키를 빼세요)"},
            {"true", whole + "타입이 맞지 않습니다 (기대 문자열 또는 배열, 실제 불리언)"},
            {"{}", whole + "타입이 맞지 않습니다 (기대 문자열 또는 배열, 실제 객체)"},
            {R"j(["*"])j", "rules[0].match.sid[0]: RPC 조건에는 \"*\"를 쓸 수 없습니다 (조건이 없으면 키를 빼세요)"},
            {R"j(["S-1-5-18",["S-1-5-19"]])j",
             "rules[0].match.sid[1]: 타입이 맞지 않습니다 (기대 문자열, 실제 배열)"},
            {R"j(["S-1-5-18","da"])j",
             "rules[0].match.sid[1]: SID 문자열이나 알려진 SDDL 별칭이 아닙니다 (da)"},
            {R"j("")j", whole + empty_value},
    };
    for (const SidCase& row : cases) {
        // When 문서를 검증한다.
        const Outcome outcome = run_validate(rpc(sid_rule(row.input)));
        // Then 거부이고 오류는 정확히 한 줄이다.
        expect_errors(row.input, outcome, row.expected);
    }
}

// Scenario: RPC-007/S-03 SID로 바꾸지 못한 별칭은 적힌 자리와 함께 문서를 거부한다.
PURPLEX_TEST(rpc_sid_list_reports_every_unresolved_alias_at_its_written_position) {
    // Given 중복 SID 뒤에 SID 표에 없는 별칭 CA를 두 번 적은 목록.
    const std::string document = rpc(sid_rule(R"j(["S-1-5-18","S-1-5-18","CA","DA","CA"])j"));
    // When 문서를 정규화한다.
    const Outcome outcome = run_normalize(document, standard_context());
    // Then 중복을 없애기 전 자리를 두 줄로 알리고 바이트와 해시는 없다.
    expect_errors(
            "CA",
            outcome,
            "rules[0].match.sid[2]: SID로 바꾸지 못했습니다 (CA) / "
            "rules[0].match.sid[4]: SID로 바꾸지 못했습니다 (CA)"
    );
    expect_that("no canonical bytes", !outcome.has_canonical && outcome.hash == 0);
}

// Scenario: RPC-007/S-04 조회 목록은 배열의 별칭을 적힌 순서로 한 번씩 담는다.
PURPLEX_TEST(rpc_sid_list_aliases_are_looked_up_once_in_written_order) {
    // Given 배열과 문자열에 별칭을 겹쳐 적은 규칙 세 개.
    const std::string document =
            rpc(sid_rule(R"j(["DD","S-1-5-18","DA","DD"])j") + "," + sid_rule(R"j("DA")j") + "," +
                sid_rule(R"j(["BA"])j"));
    // When 문서를 검증한다.
    const Outcome outcome = run_validate(document);
    // Then 조회 목록은 적힌 순서대로 한 번씩이다.
    expect_errors("lookups", outcome, "");
    expect_equal("lookups", lookups_text(outcome.lookups), "2:DD | 2:DA | 2:BA");
}

// Scenario: RPC-007/S-05 Windows로 옮기는 규칙의 sid는 800개까지다.
PURPLEX_TEST(windows_target_rules_accept_up_to_800_sids) {
    // Given target과 서로 다른 SID 수를 달리한 block 규칙 하나인 문서.
    struct LimitCase {
        std::string target;
        int count;
        std::string expected;
    };
    const std::vector<LimitCase> cases = {
            {"platform", 800, ""},
            {"both", 800, ""},
            {"platform", 801, too_many(801)},
            {"both", 801, too_many(801)},
            {"", 801, ""},
    };
    for (const LimitCase& row : cases) {
        // When 문서를 검증한다.
        const Outcome outcome = run_validate(targeted_document(row.target, distinct_sid_array(row.count)));
        // Then 800개까지만 통과하고 dll 규칙에는 상한이 없다.
        expect_errors(row.target + " " + std::to_string(row.count), outcome, row.expected);
    }
}

// Scenario: RPC-007/S-05 Windows로 옮기는 규칙의 sid는 800개까지다.
PURPLEX_TEST(sid_limit_counts_written_items_and_stops_checking_them) {
    // Given 같은 틀린 항목 801개를 적은 platform 규칙.
    const std::string items = "[" + repeat(R"j("XX",)j", 800) + R"j("XX"])j";
    // When 문서를 검증한다.
    const Outcome outcome = run_validate(targeted_document("platform", items));
    // Then 적힌 수를 세는 상한 오류 한 줄만 있고 항목은 더 검사하지 않는다.
    expect_errors("801 items", outcome, too_many(801));
}

// Scenario: RPC-007/S-06 정규화 문서를 다시 정규화해도 바이트와 해시가 그대로다.
PURPLEX_TEST(normalized_sid_list_document_is_a_fixed_point) {
    // Given sid-list를 표준 문맥으로 정규화한 바이트.
    const Outcome first = run_normalize(fixture("extra/rpc-sid-list.json"), standard_context());
    expect_errors("first", first, "");
    // When 그 바이트를 빈 SID 표와 기본 시각 0으로 다시 정규화한다.
    const Outcome second = run_normalize(first.canonical, NormalizeContext{0, {}});
    // Then 바이트와 해시가 처음 결과와 같다.
    expect_errors("second", second, "");
    expect_that("has bytes", first.has_canonical && second.has_canonical);
    expect_equal("bytes", second.canonical, first.canonical);
    expect_equal("hash", hex16(second.hash), hex16(first.hash));
}

// Scenario: RPC-007/S-07 재읽기는 정규화되지 않은 sid 배열을 거부한다.
PURPLEX_TEST(re_read_refuses_sid_lists_that_are_not_canonical) {
    // Given sid 자리에 배열을 적은 정규화 모양.
    const std::string valid = canonical_shape(R"j(["S-1-5-18","S-1-5-19"])j");
    const std::string single = canonical_shape(R"j(["S-1-5-18"])j");
    const std::string repeated = canonical_shape(R"j(["S-1-5-18","S-1-5-19","S-1-5-18"])j");
    const std::string alias = canonical_shape(R"j(["S-1-5-18","DD"])j");
    const std::size_t first_comma = repeated.find(',', sid_value_offset(repeated));
    const std::size_t second_comma = repeated.find(',', first_comma + 1);
    // When 기대 kind 2로 다시 읽는다.
    // Then 정규화된 배열만 적용 가능하고 나머지는 처음 다른 자리나 별칭 자리를 알린다.
    expect_reread_reason(valid, "");
    expect_reread_reason(single, different_at(sid_value_offset(single)));
    expect_reread_reason(repeated, different_at(second_comma));
    expect_reread_reason(alias, "rules[0].match.sid[1]: SID로 바꾸지 못했습니다 (DD)");
}
