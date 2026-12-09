#include <string>
#include <vector>

#include "native_test.h"
#include "rule_text.h"

using namespace rules_test;

namespace {

struct SummaryCase {
    std::string fixture_path;
    std::int32_t kind;
    std::string version; // 비어 있으면 version 조회 함수가 NULL을 돌려줘야 한다는 뜻.
    std::size_t rule_count;
};

struct LookupCase {
    std::string document;
    std::string lookups;
};

std::string group_rule(const std::string& groups) {
    return R"j({"action":"block","match":{"groups":[)j" + groups + "]}}";
}

} // namespace

// Scenario: RULE-001/S-21 요약(kind·version·규칙 수).
PURPLEX_TEST(result_summary_reports_kind_version_and_rule_count) {
    // Given 모든 종류의 fixture, 빈 문서, 거부된 문서.
    const std::vector<SummaryCase> cases = {
            {"appendix-b/b1-1.json", PURPLEX_RULES_KIND_LDAP_RULE_SET, "2026.11.02-1", 2},
            {"appendix-b/b2-1.json", PURPLEX_RULES_KIND_RPC_RULE_SET, "2026.11.02-1", 2},
            {"appendix-b/b3.json", PURPLEX_RULES_KIND_RPC_PLATFORM_FILTER_SET, "", 3},
            {"ldap-empty.json", PURPLEX_RULES_KIND_LDAP_RULE_SET, "", 0},
            {"appendix-b/b4-3.json", PURPLEX_RULES_KIND_ANY, "", 0},
    };
    for (const SummaryCase& row : cases) {
        // When 기대 kind 0으로 검증하면, Then kind, version, 규칙 수가 목록과 같다.
        const Outcome outcome = run_validate(fixture(row.fixture_path));
        expect_equal(row.fixture_path + " kind", std::to_string(outcome.kind), std::to_string(row.kind));
        expect_equal(
                row.fixture_path + " has version",
                outcome.has_version ? "yes" : "no",
                row.version.empty() ? "no" : "yes"
        );
        expect_equal(row.fixture_path + " version", outcome.version, row.version);
        expect_equal(
                row.fixture_path + " rules",
                std::to_string(outcome.rule_count),
                std::to_string(row.rule_count)
        );
    }
}

// Scenario: RULE-001/S-22 조회 목록은 문서 순서, 같은 값은 한 번.
PURPLEX_TEST(lookup_list_follows_document_order_and_lists_each_value_once) {
    // Given 이름이 반복되는 문서, SID 글, 별칭, 거부된 문서.
    const std::vector<LookupCase> cases = {
            {ldap(R"j({"action":"block","match":{"groups":["CORP\\A","S-1-5-32-544","CORP\\A","corp\\a"]},"except":{"groups":["CORP\\B"]}},)j" +
                  group_rule(R"j("CORP\\B","BA")j")),
             R"j(1:CORP\A | 1:corp\a | 1:CORP\B | 1:BA)j"},
            {rpc(R"j({"action":"block","match":{"sid":"DA"}},{"action":"block","match":{"sid":"S-1-5-18"}},)j"
                 R"j({"action":"block","match":{"sid":"DD"}},{"action":"block","match":{"sid":"DA"}})j"),
             "2:DA | 2:DD"},
            {fixture("appendix-b/b1-1.json"), R"j(1:CORP\LAPS Readers | 1:CORP\svc-entraconnect)j"},
            {ldap(R"j({"action":"allow","match":{"groups":["CORP\\A"]}},{"action":"allow"})j"), ""},
    };
    for (const LookupCase& row : cases) {
        // When 검증하면, Then 조회 목록이 정확히 그것이다(kind 1 = 계정 이름, 2 = SDDL 별칭).
        expect_equal(row.document, lookups_text(run_validate(row.document).lookups), row.lookups);
    }
}

// Scenario: RULE-001/S-23 SID 표 반영.
PURPLEX_TEST(sid_table_replaces_resolved_names_and_keeps_unresolved_ones_with_a_warning) {
    // Given 컨텍스트 표, 빈 표, 아무도 묻지 않은 표 항목.
    const NormalizeContext context = standard_context();
    const NormalizeContext empty{kContextUpdatedAt, {}};
    const std::string ghost_warning =
            "rules[0].match.groups[0]: 그룹 이름을 SID로 바꾸지 못해 아무에게도 맞지 않습니다 (";
    // When 정규화하면, Then 이름은 바이트가 같을 때만 SID가 된다.
    const Outcome resolved = run_normalize(ldap(group_rule(R"j("CORP\\Domain Admins")j")), context);
    expect_warnings("resolved", resolved, "");
    expect_equal(
            "resolved groups",
            rules_of(resolved.canonical),
            R"j({"action":"block","audit":true,"match":{"groups":[")j" + sid_of(512) + R"j("]}})j"
    );
    const Outcome other_case = run_normalize(ldap(group_rule(R"j("corp\\domain admins")j")), context);
    expect_warnings("case differs", other_case, ghost_warning + R"j(corp\domain admins))j");
    expect_equal(
            "case differs groups",
            rules_of(other_case.canonical),
            R"j({"action":"block","audit":true,"match":{"groups":["corp\\domain admins"]}})j"
    );
    const Outcome numeric = run_normalize(ldap(group_rule(R"j("s-1-5-32-544")j")), empty);
    expect_warnings("numeric sid", numeric, "");
    expect_equal(
            "numeric sid groups",
            rules_of(numeric.canonical),
            R"j({"action":"block","audit":true,"match":{"groups":["S-1-5-32-544"]}})j"
    );
    const Outcome alias = run_normalize(rpc(R"j({"action":"block","match":{"sid":"DD"}})j"), context);
    expect_equal(
            "alias",
            rules_of(alias.canonical),
            R"j({"action":"block","audit":true,"verbose":false,"match":{"sid":")j" + sid_of(516) + R"j("}})j"
    );
}

// Scenario: RULE-001/S-23 SID 표 반영.
PURPLEX_TEST(rpc_alias_missing_from_the_table_rejects_the_document_without_bytes_or_hash) {
    // Given CA 항목이 없는 컨텍스트 표.
    // When RPC 규칙이 sid CA를 쓰고 정규화하면.
    const Outcome outcome =
            run_normalize(rpc(R"j({"action":"block","match":{"sid":"CA"}})j"), standard_context());
    // Then 문서는 거부되고 바이트도 해시도 내놓지 않는다.
    expect_errors("CA", outcome, "rules[0].match.sid: SID로 바꾸지 못했습니다 (CA)");
    expect_that("no canonical bytes", !outcome.has_canonical && outcome.canonical.empty());
    expect_that("no hash", outcome.hash == 0);
}

// Scenario: RULE-001/S-23 SID 표 반영.
PURPLEX_TEST(table_entries_nobody_asked_for_do_not_change_the_result) {
    // Given 컨텍스트 표와 조회 목록에 없는 추가 항목.
    NormalizeContext extended = standard_context();
    extended.sids.push_back(SidPair{"CORP\\Unused", "S-1-5-21-1-2-3-9"});
    const std::string document = ldap(group_rule(R"j("CORP\\Domain Admins")j"));
    // When 각 표로 정규화하면, Then 바이트와 해시가 같다.
    const Outcome plain = run_normalize(document, standard_context());
    const Outcome padded = run_normalize(document, extended);
    expect_that("normalized", plain.has_canonical && padded.has_canonical);
    expect_equal("bytes", padded.canonical, plain.canonical);
    expect_that("hash", padded.hash == plain.hash);
}
