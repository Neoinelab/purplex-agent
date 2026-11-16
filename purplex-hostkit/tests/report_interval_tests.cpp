// LDAP-005 머리말 +24의 보고 주기: 예시 파일 읽기, 값 바꾸기(0과 3601 이상은 30초), 거부 사유가 되지 않음.
#include <cstdint>
#include <map>
#include <string>
#include <vector>

#include "contract_samples.h"
#include "native_test.h"
#include "shared_image.h"
#include "shared_rule_header.h"

namespace {

using hostkit_test::SharedImage;
using purplex_hostkit::SharedReadKind;
using purplex_hostkit::SharedReadResult;

// 일련번호 1이면 칸 1이고 문서는 위치 1048704에 놓인다.
constexpr std::size_t kSlotOneDocument = 1048704;
constexpr const char* kHashReason = "문서 해시가 머리말과 다릅니다";

SharedReadResult read_image(const SharedImage& image) {
    std::vector<std::uint8_t> buffer;
    const purplex_hostkit::SharedReadRequest request{image.window(), 0, nullptr};
    return purplex_hostkit::read_shared_document(request, buffer);
}

// 예시 머리말(.hex)과 문서(.doc)로 채운 메모리를 만든다.
SharedImage
sample_image(const std::string& header_name, const std::string& document_name, std::size_t offset) {
    SharedImage image;
    image.load_header_hex(contract_samples::read_text("shared-rule-memory/" + header_name + ".hex"));
    image.put(offset, contract_samples::read_text("shared-rule-memory/" + document_name + ".doc"));
    return image;
}

// 새 sample-seq1 예시에서 머리말 +24만 header로 바꾼 메모리를 읽는다.
SharedReadResult read_sample_one_with_header(std::uint32_t header) {
    SharedImage image = sample_image("sample-seq1", "sample-seq1", kSlotOneDocument);
    image.put_report_interval(header);
    return read_image(image);
}

void check_header_means_seconds(std::uint32_t header, std::uint32_t seconds) {
    // Given 새 sample-seq1.hex와 sample-seq1.doc로 채우고 머리말 +24만 바꾼 메모리.
    // When 마지막 일련번호 0으로 문서를 읽는다.
    const SharedReadResult result = read_sample_one_with_header(header);
    // Then 읽은 결과는 문서이고 DLL이 쓸 보고 주기는 기대한 초이다.
    check_that(result.kind == SharedReadKind::document);
    check_that(result.report_interval_sec == seconds);
}

void check_sample_reports(const std::string& name, std::size_t offset, std::uint32_t seconds) {
    // Given 예시 머리말과 문서로 채운 메모리.
    const SharedImage image = sample_image(name, name, offset);
    // When 마지막 일련번호 0으로 읽는다.
    const SharedReadResult result = read_image(image);
    // Then 읽은 결과는 문서이고 보고 주기는 기대한 초이다.
    check_that(result.kind == SharedReadKind::document);
    check_that(result.report_interval_sec == seconds);
}

// 문서를 읽고도 거부되지 않아야 하는 머리말 값이다.
void check_header_does_not_reject(std::uint32_t header) {
    SharedImage image = sample_image("sample-seq1", "sample-seq1", kSlotOneDocument);
    image.put_report_interval(header);
    check_that(read_image(image).kind == SharedReadKind::document);
}

} // namespace

// Scenario: LDAP-005/S-06 LDAP 예시는 기본 보고 주기 30을 담고 양쪽이 같게 쓰고 읽는다.
PURPLEX_TEST(sequence_one_sample_header_carries_the_default_report_interval_of_30) {
    check_sample_reports("sample-seq1", 1048704, 30);
}

// Scenario: LDAP-005/S-06 LDAP 예시는 기본 보고 주기 30을 담고 양쪽이 같게 쓰고 읽는다.
PURPLEX_TEST(sequence_two_sample_header_carries_the_default_report_interval_of_30) {
    check_sample_reports("sample-seq2", 128, 30);
}

// Scenario: LDAP-005/S-06 LDAP 예시는 기본 보고 주기 30을 담고 양쪽이 같게 쓰고 읽는다.
PURPLEX_TEST(layout_sample_lists_the_report_interval_offset_and_default_matching_the_exported_constants) {
    // Given contracts/shared-rule-memory/layout.tsv.
    std::map<std::string, std::string> layout;
    const std::string text = contract_samples::read_text("shared-rule-memory/layout.tsv");
    std::size_t from = 0;
    while (from < text.size()) {
        const std::size_t end = text.find('\n', from);
        const std::string line = text.substr(from, end == std::string::npos ? end : end - from);
        const std::size_t tab = line.find('\t');
        layout[line.substr(0, tab)] = line.substr(tab + 1);
        from = end == std::string::npos ? text.size() : end + 1;
    }
    // When 같은 값을 헤더가 내보내는 상수로 구한다.
    // Then 표의 두 행과 같다.
    check_that(layout["report_interval_offset"] == "24");
    check_that(
            layout["report_interval_offset"] == std::to_string(purplex_hostkit::kSharedReportIntervalOffset)
    );
    check_that(layout["report_interval_default_sec"] == "30");
    check_that(
            layout["report_interval_default_sec"] ==
            std::to_string(purplex_hostkit::kDefaultReportIntervalSec)
    );
}

// Scenario: LDAP-005/S-08 설정한 보고 주기 10이 머리말을 거쳐 그대로 읽힌다.
PURPLEX_TEST(report10_sample_header_carries_a_report_interval_of_10_and_the_sample_one_document) {
    // Given sample-seq1-report10.hex와 문서 sample-seq1.doc로 채운 메모리.
    const std::string document = contract_samples::read_text("shared-rule-memory/sample-seq1.doc");
    const SharedImage image = sample_image("sample-seq1-report10", "sample-seq1", kSlotOneDocument);
    // When 마지막 일련번호 0으로 읽는다.
    const SharedReadResult result = read_image(image);
    // Then 읽은 결과는 문서이고 보고 주기는 10이다.
    check_that(result.kind == SharedReadKind::document);
    check_that(result.document_length == document.size());
    check_that(result.report_interval_sec == 10);
}

// Scenario: LDAP-005/S-09 머리말 값이 0이거나 3600을 넘으면 보고 주기는 30초이다.
PURPLEX_TEST(header_value_0_from_an_old_agent_means_30_seconds) {
    check_header_means_seconds(0, 30);
}

// Scenario: LDAP-005/S-09 머리말 값이 0이거나 3600을 넘으면 보고 주기는 30초이다.
PURPLEX_TEST(header_value_1_means_1_second) {
    check_header_means_seconds(1, 1);
}

// Scenario: LDAP-005/S-09 머리말 값이 0이거나 3600을 넘으면 보고 주기는 30초이다.
PURPLEX_TEST(header_value_30_means_30_seconds) {
    check_header_means_seconds(30, 30);
}

// Scenario: LDAP-005/S-09 머리말 값이 0이거나 3600을 넘으면 보고 주기는 30초이다.
PURPLEX_TEST(header_value_3600_means_3600_seconds) {
    check_header_means_seconds(3600, 3600);
}

// Scenario: LDAP-005/S-09 머리말 값이 0이거나 3600을 넘으면 보고 주기는 30초이다.
PURPLEX_TEST(header_value_3601_is_treated_as_the_default_30_seconds) {
    check_header_means_seconds(3601, 30);
}

// Scenario: LDAP-005/S-09 머리말 값이 0이거나 3600을 넘으면 보고 주기는 30초이다.
PURPLEX_TEST(header_value_4294967295_is_treated_as_the_default_30_seconds) {
    check_header_means_seconds(4294967295U, 30);
}

// Scenario: LDAP-005/S-10 머리말 값은 문서 거부 사유가 되지 않는다.
PURPLEX_TEST(header_value_0_with_a_matching_hash_is_not_rejected) {
    check_header_does_not_reject(0);
}

// Scenario: LDAP-005/S-10 머리말 값은 문서 거부 사유가 되지 않는다.
PURPLEX_TEST(header_value_4294967295_with_a_matching_hash_is_not_rejected) {
    check_header_does_not_reject(4294967295U);
}

// Scenario: LDAP-005/S-10 머리말 값은 문서 거부 사유가 되지 않는다.
PURPLEX_TEST(header_value_10_with_a_wrong_document_hash_is_rejected_for_the_hash_only) {
    // Given 머리말 +24가 10이고 문서 첫 바이트를 바꿔 해시가 틀린 메모리.
    SharedImage image = sample_image("sample-seq1", "sample-seq1", kSlotOneDocument);
    image.put_report_interval(10);
    image.data()[kSlotOneDocument] ^= 0x01;
    // When 마지막 일련번호 0으로 읽는다.
    const SharedReadResult result = read_image(image);
    // Then 읽은 결과는 거부이고 사유는 문서 해시 불일치이다.
    check_that(result.kind == SharedReadKind::rejected);
    check_that(result.reason == kHashReason);
}
