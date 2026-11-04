#include <chrono>
#include <string>
#include <vector>

#include "core_bridge.h"
#include "native_test.h"
#include "rule_text.h"

using namespace rules_test;

namespace {

constexpr std::size_t kMebibyte = 1048576;

struct WorstCase {
    std::string label;
    std::string document;
};

std::string description_document(const std::string& filler_unit, std::size_t unit_bytes) {
    const std::string head =
            R"j({"apiVersion":"purplex/v1","kind":"LdapRuleSet","metadata":{"description":")j";
    const std::string tail = R"j("},"rules":[]})j";
    const std::size_t units = (kMebibyte - head.size() - tail.size()) / unit_bytes;
    return head + repeat(filler_unit, units) + tail;
}

std::string many_rules(const std::string& rule, std::size_t count) {
    return ldap(repeat(rule + ",", count - 1) + rule);
}

// 깊이 32와 정확히 항목 512개: 부정 30개, AND 하나, 리프 481개.
std::string deepest_filter() {
    return repeat("(!", 30) + "(&" + repeat("(a=1)", 481) + ")" + repeat(")", 30);
}

std::string filter_rules_filling_a_mebibyte() {
    const std::string rule = R"j({"action":"block","match":{"filter":")j" + deepest_filter() + R"j("}})j";
    const std::size_t count = (kMebibyte - 100) / (rule.size() + 1);
    return many_rules(rule, count);
}

std::vector<WorstCase> worst_cases() {
    const std::string attributes =
            R"j({"action":"block","match":{"attributes":["a0","a1","a2","a3","a4","a5","a6","a7","a8","a9"]}})j";
    const std::string cidrs =
            R"j({"action":"block","match":{"ips":["fd00:1::/64","fd00:2::/64","fd00:3::/64","fd00:4::/64"]}})j";
    return {
            {"1048576 open brackets", repeat("[", kMebibyte)},
            {"description of 'a'", description_document("a", 1)},
            {"description of two-byte letters", description_document("\xC3\xA9", 2)},
            {"spaces then a brace", std::string(kMebibyte - 1, ' ') + "{"},
            {"8192 rules with 10 attributes", many_rules(attributes, 8192)},
            {"8192 rules with 4 IPv6 CIDRs", many_rules(cidrs, 8192)},
            {"deepest filters filling the document", filter_rules_filling_a_mebibyte()},
    };
}

// 호출 하나를 실행하고 1초 이상 걸리면 케이스를 실패시킵니다(시간은 최적화 빌드에서만 판정합니다).
template <typename Call> void expect_fast(const std::string& label, Call call) {
    const auto started = std::chrono::steady_clock::now();
    call();
    const auto elapsed = std::chrono::steady_clock::now() - started;
#if defined(NDEBUG)
    expect_that(label + " finishes within one second", elapsed < std::chrono::seconds(1));
#else
    static_cast<void>(elapsed);
    static_cast<void>(label);
#endif
}

} // namespace

// Scenario: RULE-001/S-39 최악 입력도 1초 안에 끝난다.
PURPLEX_TEST(worst_case_one_mebibyte_inputs_are_handled_within_one_second_per_call) {
    // Given 깊이, 문자열 길이, 규칙 수, 필터 해석을 압박하도록 만든 문서 일곱 개.
    const NormalizeContext context = standard_context();
    for (const WorstCase& worst : worst_cases()) {
        check_that(worst.document.size() <= kMebibyte);
        // When validate, normalize, 재읽기를 각각 한 번 돌리면.
        expect_fast(worst.label + " validate", [&] {
            const Outcome outcome = run_validate(worst.document);
            expect_equal(worst.label + " validate status", std::to_string(outcome.status), "0");
            expect_that(worst.label + " validate result", outcome.has_result);
        });
        expect_fast(worst.label + " normalize", [&] {
            const Outcome outcome = run_normalize(worst.document, context);
            expect_equal(worst.label + " normalize status", std::to_string(outcome.status), "0");
            expect_that(worst.label + " normalize result", outcome.has_result);
        });
        expect_fast(worst.label + " re-read", [&] {
            const RereadOutcome outcome = core_reread(worst.document, PURPLEX_RULES_KIND_LDAP_RULE_SET);
            expect_that(
                    worst.label + " re-read has a verdict", outcome.applicable || !outcome.reasons.empty()
            );
        });
    }
}
