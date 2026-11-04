#include <string>
#include <vector>

#include "fixture_catalog.h"
#include "native_test.h"

using namespace rules_test;

namespace {

const std::string kDenyWarning = "deny를 block으로 바꿔 적용합니다";

// 입력이 deny라고 해서만 생기는 경고를 뺀 첫 경고들.
std::string without_deny_warning(const std::vector<std::string>& warnings) {
    std::vector<std::string> kept;
    for (const std::string& warning : warnings) {
        if (warning.find(kDenyWarning) == std::string::npos) {
            kept.push_back(warning);
        }
    }
    return joined(kept);
}

} // namespace

// Scenario: RULE-001/S-27 정규화는 고정점이다.
PURPLEX_TEST(normalizing_normalized_bytes_again_gives_the_same_bytes_and_hash) {
    // Given 통과하는 모든 fixture의 정규화 바이트 C, 해시 H, 경고 W.
    const NormalizeContext context = standard_context();
    NormalizeContext later = context;
    later.default_updated_at = 0;
    int checked = 0;
    for (const std::string& path : accepted_fixture_paths()) {
        const Outcome first = run_normalize(fixture(path), context);
        expect_errors(path, first, "");
        // When C를 같은 SID 표와 다른 기본 시각으로 다시 정규화한다.
        const Outcome again = run_normalize(first.canonical, later);
        // Then 바이트와 해시는 바뀌지 않고 경고에서는 deny 경고만 사라진다.
        expect_errors(path + " again", again, "");
        expect_equal(path + " bytes", again.canonical, first.canonical);
        expect_equal(path + " hash", hex16(again.hash), hex16(first.hash));
        expect_equal(path + " warnings", joined(again.warnings), without_deny_warning(first.warnings));
        ++checked;
    }
    expect_equal("fixtures checked", std::to_string(checked), "24");
}
