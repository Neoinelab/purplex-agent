#include <string>
#include <vector>

#include "fixture_catalog.h"
#include "native_test.h"

using namespace rules_test;

// Scenario: RPC-007/S-12 sid 목록 예시는 기록된 바이트와 해시와 조회 목록을 낸다.
PURPLEX_TEST(sid_list_example_gives_the_recorded_bytes_hash_and_lookups) {
    // Given sid-list와 표준 문맥.
    const std::string document = fixture("extra/rpc-sid-list.json");
    // When 문서를 정규화한다.
    const Outcome outcome = run_normalize(document, standard_context());
    // Then 바이트, 해시, 조회 목록이 기록된 파일과 같다.
    expect_errors("sid-list", outcome, "");
    expect_equal("bytes", outcome.canonical, fixture("extra/rpc-sid-list.canonical.json"));
    expect_equal("hash", hex16(outcome.hash), fixture("extra/rpc-sid-list.hash"));
    expect_equal(
            "lookups",
            joined(lookup_lines(outcome.lookups)),
            joined(fixture_lines("rules/extra/rpc-sid-list.lookups.txt"))
    );
}

// Scenario: RPC-007/S-13 틀린 sid 목록 예시는 기록된 오류를 모두 순서대로 낸다.
PURPLEX_TEST(rejected_sid_list_example_gives_every_recorded_error_in_order) {
    // Given rpc-sid-list-rejected.json.
    const std::vector<std::string> recorded = fixture_lines("rules/extra/rpc-sid-list-rejected.errors.txt");
    expect_equal("recorded error count", std::to_string(recorded.size()), "8");
    // When 문서를 검증한다.
    const Outcome outcome = run_validate(fixture("extra/rpc-sid-list-rejected.json"));
    // Then 거부이고 오류는 여덟 줄과 순서까지 같다.
    expect_errors("sid-list-rejected", outcome, joined(recorded));
}
