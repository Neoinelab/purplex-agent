#include "native_test.h"
#include "purplex_rules.h"

// Scenario: AGT-001/S-01 ABI 버전은 1이다.
PURPLEX_TEST(abi_version_is_one) {
    // Given 라이브러리가 링크되어 있다.
    // When
    const uint32_t version = purplex_rules_abi_version();
    // Then
    check_that(version == 1u);
}
