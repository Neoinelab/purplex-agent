#include <algorithm>
#include <cstdint>
#include <string>

#include "call_event_line.h"
#include "contract_samples.h"
#include "event_fields.h"
#include "management_line.h"
#include "native_test.h"

namespace {

using purplex_rpc::CallEvent;

constexpr std::size_t kMaxLineBytes = 4194304;

// 역슬래시는 글자 코드로 만들어 소스 변환에서 줄어들지 않게 합니다.
const std::string kSlash(1, static_cast<char>(92));

// 이벤트 예시: 필드 값으로 줄을 만들어 .jsonl과 바이트까지 비교합니다.
void check_sample_line(const std::string& id) {
    // Given contracts/rpc-event/<id>.fields.tsv와 <id>.jsonl.
    const rpc_test::FieldMap fields = rpc_test::read_fields(id);
    const std::string expected = contract_samples::read_text("rpc-event/" + id + ".jsonl");
    // When 네이티브가 그 필드로 줄을 만든다.
    const std::string line =
            rpc_test::is_call(fields)
                    ? purplex_rpc::build_call_line(rpc_test::call_from(fields))
                    : purplex_hostkit::build_management_line(rpc_test::management_from(fields));
    // Then 만든 줄은 .jsonl과 바이트까지 같고 끝에 줄바꿈이 하나만 있다.
    check_that(line == expected + "\n");
    check_that(std::count(line.begin(), line.end(), '\n') == 1);
}

CallEvent plain_call() {
    CallEvent event;
    event.process_id = 1;
    event.action = "Allowed";
    return event;
}

// ClientName 값이 줄에서 어떻게 적혔는지 따옴표를 포함해 다음 키 앞까지 잘라 냅니다.
std::string written_client_name(const std::string& input) {
    CallEvent event = plain_call();
    event.client_name = input;
    const std::string line = purplex_rpc::build_call_line(event);
    const std::string head = "\"ClientName\":";
    const std::size_t from = line.find(head);
    const std::size_t to = line.find(",\"AuthnLevel\":");
    if (from == std::string::npos || to == std::string::npos) {
        return "<no ClientName>";
    }
    return line.substr(from + head.size(), to - from - head.size());
}

std::string quoted(const std::string& text) {
    return "\"" + text + "\"";
}

void check_single_line_end(const std::string& input) {
    CallEvent event = plain_call();
    event.client_name = input;
    const std::string line = purplex_rpc::build_call_line(event);
    check_that(!line.empty() && line.back() == '\n');
    check_that(std::count(line.begin(), line.end(), '\n') == 1);
}

// 줄바꿈을 포함해 size바이트가 되도록 ClientName을 채웁니다.
CallEvent event_of_line_size(std::size_t size) {
    CallEvent event = plain_call();
    const std::size_t base = purplex_rpc::build_call_line(event).size();
    event.client_name.assign(size - base, 'x');
    return event;
}

} // namespace

// Scenario: RPC-001/S-16 RPC 이벤트 예시 파일을 양쪽이 같게 만들고 읽는다.
PURPLEX_TEST(call_blocked_tcp_sample_line_matches_byte_for_byte) {
    check_sample_line("call-blocked-tcp");
}

// Scenario: RPC-001/S-16 RPC 이벤트 예시 파일을 양쪽이 같게 만들고 읽는다.
PURPLEX_TEST(call_allowed_np_sample_line_matches_byte_for_byte) {
    check_sample_line("call-allowed-np");
}

// Scenario: RPC-001/S-16 RPC 이벤트 예시 파일을 양쪽이 같게 만들고 읽는다.
PURPLEX_TEST(call_ipv6_sample_line_matches_byte_for_byte) {
    check_sample_line("call-ipv6");
}

// Scenario: RPC-001/S-16 RPC 이벤트 예시 파일을 양쪽이 같게 만들고 읽는다.
PURPLEX_TEST(call_minimal_sample_line_matches_byte_for_byte) {
    check_sample_line("call-minimal");
}

// Scenario: RPC-001/S-16 RPC 이벤트 예시 파일을 양쪽이 같게 만들고 읽는다.
PURPLEX_TEST(protection_added_sample_line_matches_byte_for_byte) {
    check_sample_line("protection-added");
}

// Scenario: RPC-001/S-16 RPC 이벤트 예시 파일을 양쪽이 같게 만들고 읽는다.
PURPLEX_TEST(protection_removed_sample_line_matches_byte_for_byte) {
    check_sample_line("protection-removed");
}

// Scenario: PORTAL-004/S-40 해제 사유 예시 파일을 네이티브와 에이전트가 함께 읽는다.
PURPLEX_TEST(protection_removed_timeout_sample_line_matches_byte_for_byte) {
    check_sample_line("protection-removed-timeout");
}

// Scenario: RPC-001/S-16 RPC 이벤트 예시 파일을 양쪽이 같게 만들고 읽는다.
PURPLEX_TEST(config_updated_sample_line_matches_byte_for_byte) {
    check_sample_line("config-updated");
}

// Scenario: RPC-001/S-16 RPC 이벤트 예시 파일을 양쪽이 같게 만들고 읽는다.
PURPLEX_TEST(config_rejected_sample_line_matches_byte_for_byte) {
    check_sample_line("config-rejected");
}

// Scenario: RPC-001/S-16 RPC 이벤트 예시 파일을 양쪽이 같게 만들고 읽는다.
PURPLEX_TEST(escape_sample_line_matches_byte_for_byte) {
    check_sample_line("escape");
}

// Scenario: RPC-001/S-17 문자열 값의 특수 문자와 잘못된 UTF-8을 이스케이프한다.
PURPLEX_TEST(a_backslash_in_client_name_is_doubled) {
    // Given ClientName이 CORP, 역슬래시, alice인 call 이벤트.
    // Then 줄의 ClientName 값은 역슬래시 두 개를 쓴다.
    check_that(written_client_name("CORP" + kSlash + "alice") == quoted("CORP" + kSlash + kSlash + "alice"));
    check_single_line_end("CORP" + kSlash + "alice");
}

// Scenario: RPC-001/S-17 문자열 값의 특수 문자와 잘못된 UTF-8을 이스케이프한다.
PURPLEX_TEST(a_double_quote_in_client_name_is_written_with_a_backslash) {
    check_that(written_client_name("say \"hi\"") == quoted("say " + kSlash + "\"hi" + kSlash + "\""));
    check_single_line_end("say \"hi\"");
}

// Scenario: RPC-001/S-17 문자열 값의 특수 문자와 잘못된 UTF-8을 이스케이프한다.
PURPLEX_TEST(a_line_feed_in_client_name_is_written_as_backslash_n_and_the_line_ends_once) {
    check_that(written_client_name("a\nb") == quoted("a" + kSlash + "nb"));
    check_single_line_end("a\nb");
}

// Scenario: RPC-001/S-17 문자열 값의 특수 문자와 잘못된 UTF-8을 이스케이프한다.
PURPLEX_TEST(a_control_character_in_client_name_is_written_as_a_lowercase_unicode_escape) {
    check_that(written_client_name("\x01") == quoted(kSlash + "u0001"));
    check_single_line_end("\x01");
}

// Scenario: RPC-001/S-17 문자열 값의 특수 문자와 잘못된 UTF-8을 이스케이프한다.
PURPLEX_TEST(an_invalid_utf8_sequence_in_client_name_becomes_the_replacement_character) {
    // Given ClientName 입력 바이트 0xC3 0x28.
    // Then 값은 U+FFFD(UTF-8 EF BF BD)와 여는 괄호이고 줄은 버려지지 않는다.
    check_that(written_client_name("\xC3(") == quoted("\xEF\xBF\xBD("));
    check_single_line_end("\xC3(");
}

// Scenario: RPC-001/S-18 줄 하나는 줄바꿈을 포함해 4194304바이트까지 만든다.
PURPLEX_TEST(a_line_of_exactly_4194304_bytes_including_the_newline_is_built) {
    const std::string line = purplex_rpc::build_call_line(event_of_line_size(kMaxLineBytes));
    check_that(line.size() == kMaxLineBytes);
}

// Scenario: RPC-001/S-18 줄 하나는 줄바꿈을 포함해 4194304바이트까지 만든다.
PURPLEX_TEST(a_line_of_4194305_bytes_is_not_built) {
    const std::string line = purplex_rpc::build_call_line(event_of_line_size(kMaxLineBytes + 1));
    check_that(line.empty());
}
