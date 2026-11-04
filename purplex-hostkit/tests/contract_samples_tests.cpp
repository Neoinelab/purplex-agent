#include <filesystem>
#include <string>
#include <string_view>

#include "contract_samples.h"
#include "native_test.h"
#include "temp_tree.h"

namespace {

// 시작 폴더 두 단계 위에 contracts/sample/a.txt 를 두고 다시 읽어 본문을 비교합니다.
void check_sample_reads_as(std::string_view raw, std::string_view expected) {
    // Given
    hostkit_test::TempTree tree;
    tree.write_file("contracts/sample/a.txt", raw);
    const std::filesystem::path start = tree.make_directory("work/deep");
    // When
    const contract_samples::Result result = contract_samples::try_read_text(start, "sample/a.txt");
    // Then
    check_that(result.ok);
    check_that(result.text == expected);
}

} // namespace

// Scenario: AGT-001/S-31 네이티브 fixture 리더의 정리 규칙.
PURPLEX_TEST(crlf_line_ends_become_lf_and_the_final_newline_is_dropped) {
    check_sample_reads_as("x\r\ny\r\n", "x\ny");
}

// Scenario: AGT-001/S-31 네이티브 fixture 리더의 정리 규칙.
PURPLEX_TEST(every_trailing_newline_is_dropped) {
    check_sample_reads_as("x\ny\n\n", "x\ny");
}

// Scenario: AGT-001/S-31 네이티브 fixture 리더의 정리 규칙.
PURPLEX_TEST(text_without_a_final_newline_is_unchanged) {
    check_sample_reads_as("x\ny", "x\ny");
}

// Scenario: AGT-001/S-31 네이티브 fixture 리더의 정리 규칙.
PURPLEX_TEST(missing_contracts_folder_fails_with_the_start_location_in_the_message) {
    // Given 시작 위치 위로 contracts 폴더가 전혀 없는 트리.
    hostkit_test::TempTree tree;
    const std::filesystem::path start = tree.make_directory("work/deep");
    // When
    const contract_samples::Result result = contract_samples::try_read_text(start, "sample/a.txt");
    // Then
    check_that(!result.ok);
    check_that(result.error == "contracts/ 폴더를 찾지 못했습니다 (시작: " + start.string() + ")");
}
