#include <string>

#include "core_bridge.h"
#include "native_test.h"
#include "rule_text.h"

using namespace rules_test;

// Scenario: RULE-001/S-29 FNV-1a 64비트 기준 벡터.
PURPLEX_TEST(core_document_hash_matches_the_fnv_1a_64_reference_vectors) {
    // Given 공개된 FNV-1a 64 벡터.
    // When 코어 해시 함수를 적용하면, Then 값이 일치한다.
    expect_equal("empty input", hex16(core_hash("")), "cbf29ce484222325");
    expect_equal("a", hex16(core_hash("a")), "af63dc4c8601ec8c");
    expect_equal("foobar", hex16(core_hash("foobar")), "85944171f73967e8");
}

// Scenario: RULE-001/S-30 결과 해시는 정규화 바이트 전체의 FNV-1a이고 16자리 소문자로 적는다.
PURPLEX_TEST(result_hash_is_fnv_1a_of_the_whole_canonical_bytes_written_as_16_lowercase_hex_digits) {
    // Given 빈 LDAP fixture와 공유 컨텍스트.
    // When 정규화하면, Then 해시는 정규화 바이트 149개를 따로 계산한 FNV-1a와 같다.
    const Outcome outcome = run_normalize(fixture("ldap-empty.json"), standard_context());
    expect_errors("ldap-empty", outcome, "");
    expect_equal("canonical length", std::to_string(outcome.canonical.size()), "149");
    expect_equal("hash value", hex16(outcome.hash), hex16(reference_fnv1a(outcome.canonical)));
    expect_equal("hash text", hex16(outcome.hash), fixture("ldap-empty.hash"));
}
