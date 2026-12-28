#include <string>
#include <vector>

#include "fixture_catalog.h"
#include "native_test.h"

using namespace rules_test;

// Scenario: RPC-008/S-08 opnum 목록 예시는 기록된 바이트와 해시와 필터 계획을 낸다.
PURPLEX_TEST(opnum_list_example_gives_the_recorded_bytes_and_hash_without_lookups) {
    // Given opnum-list와 표준 문맥.
    const std::string document = fixture("extra/rpc-opnum-list.json");
    // When 문서를 정규화한다.
    const Outcome outcome = run_normalize(document, standard_context());
    // Then 바이트와 해시가 기록된 파일과 같고 조회 목록은 비어 있다.
    expect_errors("opnum-list", outcome, "");
    expect_equal("bytes", outcome.canonical, fixture("extra/rpc-opnum-list.canonical.json"));
    expect_equal("hash", hex16(outcome.hash), fixture("extra/rpc-opnum-list.hash"));
    expect_equal("lookups", joined(lookup_lines(outcome.lookups)), "");
}

// Scenario: RPC-008/S-09 틀린 opnum 목록 예시는 기록된 오류를 모두 순서대로 낸다.
PURPLEX_TEST(rejected_opnum_list_example_gives_every_recorded_error_in_order) {
    // Given rpc-opnum-list-rejected.json.
    const std::vector<std::string> recorded = fixture_lines("rules/extra/rpc-opnum-list-rejected.errors.txt");
    expect_equal("recorded error count", std::to_string(recorded.size()), "8");
    // When 문서를 검증한다.
    const Outcome outcome = run_validate(fixture("extra/rpc-opnum-list-rejected.json"));
    // Then 거부이고 오류는 여덟 줄과 순서까지 같다.
    expect_errors("opnum-list-rejected", outcome, joined(recorded));
}
