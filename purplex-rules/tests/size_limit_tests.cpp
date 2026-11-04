#include <cstddef>
#include <cstdint>
#include <string>
#include <vector>

#include "native_test.h"
#include "rules_call.h"

namespace {

const char* const kSizeErrorMarker = "문서 크기가 상한";

rules_test::Validation validate_spaces(size_t length) {
    const std::vector<uint8_t> bytes(length, 0x20);
    return rules_test::validate_bytes(bytes.data(), bytes.size());
}

bool has_size_error(const rules_test::Validation& outcome) {
    for (const std::string& error : outcome.errors) {
        if (error.find(kSizeErrorMarker) != std::string::npos) {
            return true;
        }
    }
    return false;
}

std::string oversize_message(size_t length) {
    return "offset 1048576: 문서 크기가 상한 1048576바이트를 넘었습니다 (" + std::to_string(length) +
           "바이트)";
}

void check_oversize_is_rejected_with_one_error(size_t length) {
    // Given 상한을 넘는 문서.
    // When
    const rules_test::Validation outcome = validate_spaces(length);
    // Then
    check_that(outcome.status == PURPLEX_RULES_OK);
    check_that(outcome.verdict == PURPLEX_RULES_VERDICT_REJECTED);
    check_that(outcome.errors.size() == 1);
    check_that(!outcome.errors.empty() && outcome.errors[0] == oversize_message(length));
}

} // namespace

// Scenario: AGT-001/S-05 1MB 상한의 경계.
PURPLEX_TEST(document_of_exactly_one_mebibyte_has_no_size_error) {
    // Given
    // When
    const rules_test::Validation outcome = validate_spaces(1048576);
    // Then
    check_that(outcome.status == PURPLEX_RULES_OK);
    check_that(!has_size_error(outcome));
}

// Scenario: AGT-001/S-05 1MB 상한의 경계.
PURPLEX_TEST(document_one_byte_over_the_limit_is_rejected_with_size_error) {
    check_oversize_is_rejected_with_one_error(1048577);
}

// Scenario: AGT-001/S-05 1MB 상한의 경계.
PURPLEX_TEST(document_of_two_mebibytes_is_rejected_with_size_error) {
    check_oversize_is_rejected_with_one_error(2097152);
}
