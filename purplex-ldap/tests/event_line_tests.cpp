#include <algorithm>
#include <cstdint>
#include <string>

#include "contract_samples.h"
#include "event_fields.h"
#include "event_line.h"
#include "native_test.h"

namespace {

using purplex_ldap::LineResult;
using purplex_ldap::LineStatus;
using purplex_ldap::RequestEvent;

constexpr std::size_t kMaxLineBytes = 4194304;

// 이벤트 예시: 필드 값으로 줄을 만들어 .jsonl과 바이트까지 비교합니다.
void check_sample_line(const std::string& id) {
    // Given contracts/ldap-event/<id>.jsonl과 <id>.fields.tsv.
    const ldap_test::FieldMap fields = ldap_test::read_fields(id);
    const std::string expected = contract_samples::read_text("ldap-event/" + id + ".jsonl");
    // When 네이티브가 필드 값으로 줄을 만든다.
    std::string line;
    if (ldap_test::is_management(fields)) {
        line = purplex_ldap::build_management_line(ldap_test::management_from(fields));
    } else {
        const LineResult result = purplex_ldap::build_request_line(ldap_test::request_from(fields));
        check_that(result.status == LineStatus::built);
        line = result.line;
    }
    // Then 바이트는 .jsonl과 같고 끝에 줄바꿈이 하나만 있다.
    check_that(line == expected + "\n");
    check_that(std::count(line.begin(), line.end(), '\n') == 1);
}

RequestEvent plain_search() {
    RequestEvent event;
    event.operation = "search";
    event.action = "Allowed";
    return event;
}

// Dn 값이 줄에서 어떻게 적혔는지 다음 키(Filter) 앞까지 잘라 냅니다.
std::string written_dn(const RequestEvent& event) {
    const LineResult result = purplex_ldap::build_request_line(event);
    const std::string head = "\"Dn\":\"";
    const std::size_t from = result.line.find(head);
    const std::size_t to = result.line.find("\",\"Filter\":");
    if (from == std::string::npos || to == std::string::npos) {
        return "<no Dn>";
    }
    return result.line.substr(from + head.size(), to - from - head.size());
}

std::string with_dn(const std::string& dn) {
    RequestEvent event = plain_search();
    event.dn = dn;
    return written_dn(event);
}

// 줄바꿈을 포함해 size바이트가 되는 이벤트: 긴 글을 문자열 여섯 곳에 나눠 담습니다.
RequestEvent event_of_line_size(std::size_t size) {
    RequestEvent event = plain_search();
    const std::size_t base = purplex_ldap::build_request_line(event).line.size();
    const std::size_t filler = size - base;
    const std::size_t share = filler / 6;
    event.dn = std::string(share, 'x');
    event.filter = std::string(share, 'x');
    event.new_dn = std::string(share, 'x');
    event.oid = std::string(share, 'x');
    event.matched_rule_json = std::string(share, 'x');
    event.exempted_rule_name = std::string(filler - share * 5, 'x');
    return event;
}

RequestEvent event_with_attributes(std::size_t count) {
    RequestEvent event = plain_search();
    event.attributes.assign(count, "a");
    return event;
}

} // namespace

// Scenario: LDAP-001/S-19 이벤트 예시를 양쪽이 같게 만들고 읽는다.
PURPLEX_TEST(search_blocked_sample_line_matches_byte_for_byte) {
    check_sample_line("search-blocked");
}

// Scenario: LDAP-001/S-19 이벤트 예시를 양쪽이 같게 만들고 읽는다.
PURPLEX_TEST(add_allowed_sample_line_matches_byte_for_byte) {
    check_sample_line("add-allowed");
}

// Scenario: LDAP-001/S-19 이벤트 예시를 양쪽이 같게 만들고 읽는다.
PURPLEX_TEST(modifydn_sample_line_matches_byte_for_byte) {
    check_sample_line("modifydn");
}

// Scenario: LDAP-001/S-19 이벤트 예시를 양쪽이 같게 만들고 읽는다.
PURPLEX_TEST(extended_sample_line_matches_byte_for_byte) {
    check_sample_line("extended");
}

// Scenario: LDAP-001/S-19 이벤트 예시를 양쪽이 같게 만들고 읽는다.
PURPLEX_TEST(protection_added_sample_line_matches_byte_for_byte) {
    check_sample_line("protection-added");
}

// Scenario: LDAP-001/S-19 이벤트 예시를 양쪽이 같게 만들고 읽는다.
PURPLEX_TEST(protection_removed_sample_line_matches_byte_for_byte) {
    check_sample_line("protection-removed");
}

// Scenario: LDAP-001/S-19 이벤트 예시를 양쪽이 같게 만들고 읽는다.
PURPLEX_TEST(config_updated_sample_line_matches_byte_for_byte) {
    check_sample_line("config-updated");
}

// Scenario: LDAP-001/S-19 이벤트 예시를 양쪽이 같게 만들고 읽는다.
PURPLEX_TEST(config_rejected_sample_line_matches_byte_for_byte) {
    check_sample_line("config-rejected");
}

// Scenario: LDAP-001/S-19 이벤트 예시를 양쪽이 같게 만들고 읽는다.
PURPLEX_TEST(escape_sample_line_matches_byte_for_byte) {
    check_sample_line("escape");
}

// Scenario: LDAP-004/S-06 상한 초과 이벤트 예시를 양쪽이 같게 만들고 읽는다.
PURPLEX_TEST(search_limit_exceeded_sample_line_matches_byte_for_byte_with_input_limit_after_exempted_rule_name) {
    check_sample_line("search-limit-exceeded");
    // InputLimit 키는 ExemptedRuleName 바로 뒤, NativeEventId 앞에 있다.
    const std::string line = purplex_ldap::build_request_line(ldap_test::request_from(ldap_test::read_fields("search-limit-exceeded"))).line;
    check_that(line.find("\"ExemptedRuleName\":\"\",\"InputLimit\":\"filter_depth\",\"NativeEventId\":") != std::string::npos);
}

// Scenario: LDAP-004/S-06 상한 초과 이벤트 예시를 양쪽이 같게 만들고 읽는다.
PURPLEX_TEST(a_judged_request_writes_an_empty_input_limit) {
    RequestEvent event = plain_search();
    const std::string line = purplex_ldap::build_request_line(event).line;
    check_that(line.find("\"ExemptedRuleName\":\"\",\"InputLimit\":\"\",\"NativeEventId\":") != std::string::npos);
}

// Scenario: LDAP-001/S-20 문자열을 RULE-001 표기로 쓰고 잘못된 UTF-8은 대체 문자로 바꾼다.
PURPLEX_TEST(a_double_quote_in_dn_is_written_with_a_backslash) {
    check_that(with_dn("a\"b") == "a\\\"b");
}

// Scenario: LDAP-001/S-20 문자열을 RULE-001 표기로 쓰고 잘못된 UTF-8은 대체 문자로 바꾼다.
PURPLEX_TEST(a_backslash_in_dn_is_doubled) {
    check_that(with_dn("a\\b") == "a\\\\b");
}

// Scenario: LDAP-001/S-20 문자열을 RULE-001 표기로 쓰고 잘못된 UTF-8은 대체 문자로 바꾼다.
PURPLEX_TEST(a_line_feed_in_dn_is_written_as_backslash_n) {
    check_that(with_dn("\n") == "\\n");
}

// Scenario: LDAP-001/S-20 문자열을 RULE-001 표기로 쓰고 잘못된 UTF-8은 대체 문자로 바꾼다.
PURPLEX_TEST(a_control_character_in_dn_is_written_as_a_lowercase_unicode_escape) {
    check_that(with_dn("\x01") == "\\u0001");
}

// Scenario: LDAP-001/S-20 문자열을 RULE-001 표기로 쓰고 잘못된 UTF-8은 대체 문자로 바꾼다.
PURPLEX_TEST(korean_text_in_dn_stays_as_utf8) {
    check_that(with_dn("한글") == "한글");
}

// Scenario: LDAP-001/S-20 문자열을 RULE-001 표기로 쓰고 잘못된 UTF-8은 대체 문자로 바꾼다.
PURPLEX_TEST(an_invalid_utf8_byte_in_dn_becomes_the_replacement_character_without_dropping_the_line) {
    // Given Dn 입력 바이트 0x61 0xFF 0x62.
    RequestEvent event = plain_search();
    event.dn = std::string("a\xFF") + "b";
    // When 줄을 만든다.
    const LineResult result = purplex_ldap::build_request_line(event);
    // Then 줄은 만들어지고 Dn 값은 a, U+FFFD(UTF-8 EF BF BD), b이다.
    check_that(result.status == LineStatus::built);
    check_that(
            written_dn(event) == "a\xEF\xBF\xBD"
                                 "b"
    );
}

// Scenario: LDAP-001/S-21 속성 개수 상한의 경계.
PURPLEX_TEST(an_event_with_1024_attributes_becomes_a_line) {
    const LineResult result = purplex_ldap::build_request_line(event_with_attributes(1024));
    check_that(result.status == LineStatus::built);
    check_that(!result.line.empty());
}

// Scenario: LDAP-001/S-21 속성 개수 상한의 경계.
PURPLEX_TEST(an_event_with_1025_attributes_is_dropped_without_a_line) {
    const LineResult result = purplex_ldap::build_request_line(event_with_attributes(1025));
    check_that(result.status == LineStatus::dropped);
    check_that(result.line.empty());
}

// Scenario: LDAP-001/S-22 줄 크기 상한의 경계.
PURPLEX_TEST(a_line_of_exactly_4194304_bytes_including_the_newline_is_built) {
    const LineResult result = purplex_ldap::build_request_line(event_of_line_size(kMaxLineBytes));
    check_that(result.status == LineStatus::built);
    check_that(result.line.size() == kMaxLineBytes);
}

// Scenario: LDAP-001/S-22 줄 크기 상한의 경계.
PURPLEX_TEST(a_line_of_4194305_bytes_is_dropped_without_a_line) {
    const LineResult result = purplex_ldap::build_request_line(event_of_line_size(kMaxLineBytes + 1));
    check_that(result.status == LineStatus::dropped);
    check_that(result.line.empty());
}
