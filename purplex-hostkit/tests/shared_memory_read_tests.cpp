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

constexpr const char* kFormatReason = "공유 메모리 형식이 다릅니다 (식별자 또는 버전)";
constexpr const char* kSlotInfoReason = "공유 메모리 칸 정보가 머리말과 다릅니다";
constexpr const char* kValidDocument = "{\"hello\":\"document\"}";
// 일련번호 1이면 칸 1이고, 칸 1의 정보는 위치 64에 있다.
constexpr std::size_t kSlotOneInfo = 64;
constexpr std::size_t kSlotOneDocument = 1048704;

SharedReadResult
read_image(const SharedImage& image, std::uint64_t last_sequence, std::vector<std::uint8_t>& buffer) {
    const purplex_hostkit::SharedReadRequest request{image.window(), last_sequence, nullptr};
    return purplex_hostkit::read_shared_document(request, buffer);
}

SharedImage valid_image_at_sequence_one() {
    SharedImage image;
    image.publish(1, kValidDocument);
    return image;
}

void expect_rejected(const SharedImage& image, const std::string& reason) {
    std::vector<std::uint8_t> buffer;
    const SharedReadResult result = read_image(image, 0, buffer);
    check_that(result.kind == SharedReadKind::rejected);
    check_that(result.reason == reason);
}

struct SampleCase {
    const char* name;
    std::uint64_t sequence;
    unsigned slot;
    std::size_t document_offset;
};

void check_sample(const SampleCase& sample) {
    // Given 예시 머리말(.hex)과 문서(.doc)로 채운 메모리 구간.
    const std::string base = std::string("shared-rule-memory/") + sample.name;
    const std::string document = contract_samples::read_text(base + ".doc");
    SharedImage image;
    image.load_header_hex(contract_samples::read_text(base + ".hex"));
    image.put(sample.document_offset, document);
    // When 마지막 일련번호 0으로 읽는다.
    std::vector<std::uint8_t> buffer;
    const SharedReadResult result = read_image(image, 0, buffer);
    // Then 일련번호, 칸, 문서 위치, 길이, 해시, 확인 주기, 줄 상한을 얻는다.
    check_that(result.kind == SharedReadKind::document);
    check_that(result.sequence == sample.sequence);
    check_that(result.slot == sample.slot);
    check_that(result.document_offset == sample.document_offset);
    check_that(result.document_length == document.size());
    check_that(result.document_hash == hostkit_test::reference_fnv1a(document));
    check_that(result.check_interval_sec == 1);
    check_that(result.queue_line_limit == 65536);
    check_that(std::string(buffer.begin(), buffer.end()) == document);
}

} // namespace

// Scenario: LDAP-001/S-01 머리말 예시 파일을 양쪽이 같게 만들고 읽는다.
PURPLEX_TEST(sequence_one_sample_header_is_read_as_slot_one) {
    check_sample(SampleCase{"sample-seq1", 1, 1, 1048704});
}

// Scenario: LDAP-001/S-01 머리말 예시 파일을 양쪽이 같게 만들고 읽는다.
PURPLEX_TEST(sequence_two_sample_header_is_read_as_slot_zero) {
    check_sample(SampleCase{"sample-seq2", 2, 0, 128});
}

// Scenario: LDAP-001/S-01 머리말 예시 파일을 양쪽이 같게 만들고 읽는다.
PURPLEX_TEST(layout_sample_matches_the_exported_layout_constants) {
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
    // When 같은 값을 헤더가 내보내는 상수와 함수로 구한다.
    // Then 표와 같다.
    check_that(layout["magic"] == purplex_hostkit::kSharedMagic);
    check_that(layout["format_version"] == std::to_string(purplex_hostkit::kSharedFormatVersion));
    check_that(layout["header_size"] == std::to_string(purplex_hostkit::kSharedHeaderSize));
    check_that(layout["slot_size"] == std::to_string(purplex_hostkit::kSharedSlotSize));
    check_that(layout["total_size"] == std::to_string(purplex_hostkit::kSharedTotalSize));
    check_that(layout["sequence_offset"] == std::to_string(purplex_hostkit::kSharedSequenceOffset));
    check_that(layout["slot_info_size"] == std::to_string(purplex_hostkit::kSharedSlotInfoSize));
    check_that(layout["slot0_info_offset"] == std::to_string(purplex_hostkit::slot_info_offset(0)));
    check_that(layout["slot1_info_offset"] == std::to_string(purplex_hostkit::slot_info_offset(1)));
    check_that(layout["slot0_document_offset"] == std::to_string(purplex_hostkit::slot_document_offset(0)));
    check_that(layout["slot1_document_offset"] == std::to_string(purplex_hostkit::slot_document_offset(1)));
    check_that(purplex_hostkit::slot_of(1) == 1);
    check_that(purplex_hostkit::slot_of(2) == 0);
}

// Scenario: LDAP-001/S-02 읽을 문서가 없으면 거부하지 않는다.
PURPLEX_TEST(sequence_zero_means_there_is_no_document) {
    // Given 머리말 일련번호가 0인 메모리 구간과 값이 든 호출자 버퍼.
    const SharedImage image;
    std::vector<std::uint8_t> buffer{7, 7, 7};
    // When 마지막 일련번호 0으로 읽는다.
    const SharedReadResult result = read_image(image, 0, buffer);
    // Then 결과는 문서 없음이고 호출자의 버퍼는 바뀌지 않는다.
    check_that(result.kind == SharedReadKind::no_document);
    check_that((buffer == std::vector<std::uint8_t>{7, 7, 7}));
}

// Scenario: LDAP-001/S-02 읽을 문서가 없으면 거부하지 않는다.
PURPLEX_TEST(the_same_sequence_as_last_time_means_unchanged_without_checking_the_format) {
    // Given 일련번호만 3이고 나머지는 모두 0인 메모리 구간(형식 확인이 먼저 일어나면 거부가 된다).
    SharedImage image;
    image.put_u64(hostkit_test::kImageSequenceOffset, 3);
    std::vector<std::uint8_t> buffer{7, 7, 7};
    // When 마지막 일련번호 3으로 읽는다.
    const SharedReadResult result = read_image(image, 3, buffer);
    // Then 결과는 바뀜 없음이고 호출자의 버퍼는 바뀌지 않는다.
    check_that(result.kind == SharedReadKind::unchanged);
    check_that((buffer == std::vector<std::uint8_t>{7, 7, 7}));
}

// Scenario: LDAP-001/S-03 머리말이나 칸 정보가 틀리면 이유를 들어 거부한다.
PURPLEX_TEST(a_wrong_magic_is_rejected_as_a_format_mismatch) {
    SharedImage image = valid_image_at_sequence_one();
    image.put(0, "XXRULMEM");
    expect_rejected(image, kFormatReason);
}

// Scenario: LDAP-001/S-03 머리말이나 칸 정보가 틀리면 이유를 들어 거부한다.
PURPLEX_TEST(a_wrong_format_version_is_rejected_as_a_format_mismatch) {
    SharedImage image = valid_image_at_sequence_one();
    image.put_u32(8, 2);
    expect_rejected(image, kFormatReason);
}

// Scenario: LDAP-001/S-03 머리말이나 칸 정보가 틀리면 이유를 들어 거부한다.
PURPLEX_TEST(a_wrong_slot_size_is_rejected_as_a_format_mismatch) {
    SharedImage image = valid_image_at_sequence_one();
    image.put_u32(12, 1024);
    expect_rejected(image, kFormatReason);
}

// Scenario: LDAP-001/S-03 머리말이나 칸 정보가 틀리면 이유를 들어 거부한다.
PURPLEX_TEST(a_slot_info_with_another_sequence_is_rejected) {
    SharedImage image = valid_image_at_sequence_one();
    image.put_u64(kSlotOneInfo, 9);
    expect_rejected(image, kSlotInfoReason);
}

// Scenario: LDAP-001/S-03 머리말이나 칸 정보가 틀리면 이유를 들어 거부한다.
PURPLEX_TEST(a_zero_check_interval_is_rejected) {
    SharedImage image = valid_image_at_sequence_one();
    image.put_u32(kSlotOneInfo + 24, 0);
    expect_rejected(image, kSlotInfoReason);
}

// Scenario: LDAP-001/S-03 머리말이나 칸 정보가 틀리면 이유를 들어 거부한다.
PURPLEX_TEST(a_zero_document_length_is_rejected_with_the_length) {
    SharedImage image = valid_image_at_sequence_one();
    image.put_u64(kSlotOneInfo + 8, 0);
    expect_rejected(image, "문서 길이가 범위를 벗어났습니다 (0바이트)");
}

// Scenario: LDAP-001/S-03 머리말이나 칸 정보가 틀리면 이유를 들어 거부한다.
PURPLEX_TEST(a_document_length_over_the_slot_size_is_rejected_with_the_length) {
    SharedImage image = valid_image_at_sequence_one();
    image.put_u64(kSlotOneInfo + 8, 1048577);
    expect_rejected(image, "문서 길이가 범위를 벗어났습니다 (1048577바이트)");
}

// Scenario: LDAP-001/S-04 문서 바이트가 칸 정보의 해시와 다르면 거부한다.
PURPLEX_TEST(a_changed_first_document_byte_is_rejected_by_the_hash_check) {
    // Given 일련번호 1의 올바른 메모리 구간에서 문서 첫 바이트를 바꾼다.
    SharedImage image = valid_image_at_sequence_one();
    image.data()[kSlotOneDocument] ^= 0x01;
    // When 마지막 일련번호 0으로 읽는다.
    // Then 결과는 거부이고 이유는 문서 해시 불일치이다.
    expect_rejected(image, "문서 해시가 머리말과 다릅니다");
}

// Scenario: DIAG-001/S-04 DLL은 머리말의 진단 표시를 읽는다.
PURPLEX_TEST(the_debug_flag_is_on_only_when_the_header_word_is_one) {
    // Given 모두 0인 공유 메모리.
    std::vector<std::uint8_t> image(purplex_hostkit::kSharedTotalSize, 0);
    const purplex_hostkit::MemoryWindow window{image.data(), image.size()};
    check_that(!purplex_hostkit::debug_logging_requested(window));
    // When 진단 표시에 1을 적는다. Then 켬이다.
    image[purplex_hostkit::kSharedDebugOffset] = 1;
    check_that(purplex_hostkit::debug_logging_requested(window));
    // 1이 아닌 값은 끔이다.
    image[purplex_hostkit::kSharedDebugOffset] = 2;
    check_that(!purplex_hostkit::debug_logging_requested(window));
}
