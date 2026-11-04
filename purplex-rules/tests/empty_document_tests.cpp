#include <string>

#include "native_test.h"
#include "rules_call.h"

// Scenario: AGT-001/S-03 길이 0 문서는 거부되고 오류 하나를 낸다.
PURPLEX_TEST(zero_length_document_is_rejected_with_one_error) {
    // Given
    const PurplexRulesInput input{nullptr, 0, PURPLEX_RULES_KIND_ANY};
    rules_test::OwnedResult owned;
    // When
    const int32_t status = purplex_rules_validate(&input, owned.out());
    // Then
    check_that(status == PURPLEX_RULES_OK);
    check_that(owned.get() != nullptr);
    check_that(purplex_rules_result_verdict(owned.get()) == PURPLEX_RULES_VERDICT_REJECTED);
    check_that(purplex_rules_result_error_count(owned.get()) == 1);
    const char* error = purplex_rules_result_error(owned.get(), 0);
    check_that(error != nullptr);
    check_that(std::string(error != nullptr ? error : "") == "offset 0: 문서가 비어 있습니다");
}
