#include <string>
#include <vector>

#include "fixture_catalog.h"
#include "native_test.h"

using namespace rules_test;

namespace {

struct RejectedExample {
    std::string id;
    std::string errors;
};

const std::string kStarMixed = "\"*\"는 다른 값과 함께 쓸 수 없습니다 (\"*\"만 쓰거나 키를 빼세요)";

std::string base_path(const std::string& id) {
    return "appendix-b/" + id;
}

} // namespace

// Scenario: RULE-001/S-44 부록 B의 통과 예시.
// Scenario: RPC-005/S-01 부록 B.3의 정규화 문서로 판정 필터 3개와 기록 필터 3개를 계획한다.
// Scenario: RPC-007/S-08 sid를 문자열로 쓴 기존 예시는 바이트와 해시가 그대로다.
// Scenario: RPC-008/S-06 opnum을 정수로 쓴 기존 예시는 바이트와 해시가 그대로다.
PURPLEX_TEST(appendix_b_accepted_examples_give_the_recorded_bytes_hash_summary_and_lookups) {
    // Given 목록의 받아야 할 모든 행과 공유 정규화 컨텍스트.
    const NormalizeContext context = standard_context();
    int checked = 0;
    for (const ManifestRow& row : manifest_rows()) {
        if (!row.accepted) {
            continue;
        }
        ++checked;
        const std::string stem = base_path(row.id);
        const std::string document = fixture(stem + ".json");
        // When C ABI로 검증하고 정규화하면, Then 둘 다 오류 없이 받는다.
        const Outcome validated = run_validate(document, row.expected_kind);
        const Outcome normalized = run_normalize(document, context, row.expected_kind);
        expect_errors(row.id + " validate", validated, "");
        expect_errors(row.id + " normalize", normalized, "");
        // And 경고, 바이트, 해시, 요약, 조회 목록이 기록된 파일과 같다.
        const std::string warnings = joined(fixture_lines("rules/" + stem + ".warnings.txt"));
        expect_equal(row.id + " validate warnings", joined(validated.warnings), warnings);
        expect_equal(row.id + " normalize warnings", joined(normalized.warnings), warnings);
        expect_equal(row.id + " bytes", normalized.canonical, fixture(stem + ".canonical.json"));
        expect_equal(row.id + " hash", hex16(normalized.hash), fixture(stem + ".hash"));
        expect_equal(row.id + " summary", summary_text(validated), fixture(stem + ".summary.txt"));
        expect_equal(row.id + " normalize summary", summary_text(normalized), fixture(stem + ".summary.txt"));
        const std::string lookups = joined(fixture_lines("rules/" + stem + ".lookups.txt"));
        expect_equal(row.id + " lookups", joined(lookup_lines(validated.lookups)), lookups);
        expect_equal(row.id + " normalize lookups", joined(lookup_lines(normalized.lookups)), lookups);
    }
    expect_equal("accepted example count", std::to_string(checked), "20");
}

// Scenario: RULE-001/S-45 부록 B.4의 거부 예시.
PURPLEX_TEST(appendix_b_rejected_examples_give_the_recorded_errors) {
    // Given 거부 예시 아홉 개와 명세가 그것들에 약속한 오류 목록.
    const std::vector<RejectedExample> promised = {
            {"b4-1", "rules[0]: 조건 없는 allow 규칙은 모든 block을 무력화하므로 허용하지 않습니다"},
            {"b4-2", "rules[0]: LDAP allow 규칙에는 users·groups·ips 중 하나 이상이 필요합니다"},
            {"b4-2a", "rules[0].except: except는 block 규칙에서만 사용할 수 있습니다"},
            {"b4-3", "rules[0].match.atributes: 알 수 없는 키입니다"},
            {"b4-4", "rules[0].match.users[0]: 빈 문자열은 사용할 수 없습니다 / "
                     "rules[0].match.ips[0]: IPv4 주소에 앞자리 0을 쓸 수 없습니다 (10.0.0.01)"},
            {"b4-4a", "rules[0].match.users: " + kStarMixed + " / "
                      "rules[0].match.dn: 빈 문자열은 사용할 수 없습니다 (조건이 없으면 키를 빼세요)"},
            {"b4-5", "rules[0].match.uuid: UUID 형식이 아닙니다 / "
                     "rules[0].match.opnum: 0~65535 범위를 벗어났습니다 (70000) / "
                     "rules[0].except: RpcRuleSet에서는 사용할 수 없는 키입니다"},
            {"b4-6", "offset 60: 후행 쉼표는 사용할 수 없습니다"},
            {"b4-7", "kind: LDAP 규칙 배포에는 LdapRuleSet 문서가 필요합니다 (RpcRuleSet)"},
    };
    std::vector<ManifestRow> rejected;
    for (const ManifestRow& row : manifest_rows()) {
        if (!row.accepted) {
            rejected.push_back(row);
        }
    }
    expect_equal("rejected example count", std::to_string(rejected.size()), std::to_string(promised.size()));
    for (std::size_t index = 0; index < rejected.size() && index < promised.size(); ++index) {
        // When 목록의 기대 kind로 검증하면, Then 오류 목록이 파일과 약속 둘 다와 같다.
        const ManifestRow& row = rejected[index];
        const Outcome outcome = run_validate(fixture(base_path(row.id) + ".json"), row.expected_kind);
        const std::string recorded = joined(fixture_lines("rules/" + base_path(row.id) + ".errors.txt"));
        expect_equal(row.id + " promise", promised[index].id, row.id);
        expect_equal(row.id + " recorded file", recorded, promised[index].errors);
        expect_errors(row.id, outcome, recorded);
    }
}

// Scenario: RULE-001/S-46 추가 예시(표기 변형·경고·정규화 거부).
PURPLEX_TEST(extra_examples_give_the_recorded_variants_warnings_and_rejection) {
    // Given 추가 fixture들과 공유 정규화 컨텍스트.
    const NormalizeContext context = standard_context();
    const auto normalized = [&context](const std::string& name) {
        return run_normalize(fixture("extra/" + name + ".json"), context);
    };
    // When 표기 변형 둘을 정규화하면, Then 둘 다 기록된 바이트와 해시와 같다.
    for (const char* name : {"ldap-variant-a", "ldap-variant-b"}) {
        const Outcome outcome = normalized(name);
        expect_errors(name, outcome, "");
        expect_equal(std::string(name) + " bytes", outcome.canonical, fixture("extra/ldap-variant.canonical.json"));
        expect_equal(std::string(name) + " hash", hex16(outcome.hash), fixture("extra/ldap-variant.hash"));
    }
    // And 풀리지 않은 그룹은 경고와 함께 이름을 유지하고, deny와 중복 이름은 경고만 낸다.
    const Outcome unresolved = normalized("ldap-unresolved-group");
    expect_warnings("unresolved warnings", unresolved, joined(fixture_lines("rules/extra/ldap-unresolved-group.warnings.txt")));
    expect_equal("unresolved bytes", unresolved.canonical, fixture("extra/ldap-unresolved-group.canonical.json"));
    expect_warnings("warnings fixture", normalized("ldap-warnings"),
                    joined(fixture_lines("rules/extra/ldap-warnings.warnings.txt")));
    // And 표에 없는 RPC 별칭은 문서를 거부한다.
    expect_errors("alias", normalized("rpc-alias-unresolved"),
                  joined(fixture_lines("rules/extra/rpc-alias-unresolved.errors.txt")));
    expect_equal("alias errors file", joined(fixture_lines("rules/extra/rpc-alias-unresolved.errors.txt")),
                 "rules[0].match.sid: SID로 바꾸지 못했습니다 (CA)");
}
