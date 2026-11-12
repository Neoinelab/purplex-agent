#include <array>
#include <cstdint>
#include <optional>
#include <string>
#include <vector>

#include "call_decode.h"
#include "call_input.h"
#include "native_test.h"
#include "peer_address.h"

namespace {

using purplex_rpc::PeerText;

constexpr std::uint16_t kAfInet = 2;
constexpr std::uint16_t kAfInet6 = 23;

// 128바이트 주소 버퍼에 구조체 앞부분을 채운다. 포트는 네트워크 순서(큰 쪽 바이트 먼저)다.
std::array<std::uint8_t, 128> address_buffer(std::uint16_t family, std::uint16_t port) {
    std::array<std::uint8_t, 128> buffer{};
    buffer[0] = static_cast<std::uint8_t>(family & 0xFF);
    buffer[1] = static_cast<std::uint8_t>(family >> 8);
    buffer[2] = static_cast<std::uint8_t>(port >> 8);
    buffer[3] = static_cast<std::uint8_t>(port & 0xFF);
    return buffer;
}

PeerText text_of(const std::array<std::uint8_t, 128>& buffer, std::size_t length) {
    const purplex_rpc::PeerAddress peer = purplex_rpc::decode_socket_address(buffer.data(), length);
    const std::optional<PeerText> text = purplex_rpc::format_peer(peer);
    return text ? *text : PeerText{"", "0"};
}

// 인터페이스 정보 구조: 앞 4바이트 길이 칸 뒤에 GUID 16바이트가 온다.
std::vector<std::uint8_t> interface_info(std::uint32_t length_field) {
    std::vector<std::uint8_t> bytes(96, 0);
    bytes[0] = static_cast<std::uint8_t>(length_field & 0xFF);
    bytes[1] = static_cast<std::uint8_t>(length_field >> 8);
    const std::array<std::uint8_t, 16> drs = {
            0x35, 0x42, 0x51, 0xe3, 0x06, 0x4b, 0xd1, 0x11, 0xab, 0x04, 0x00, 0xc0, 0x4f, 0xc2, 0xdc, 0xd2
    };
    for (std::size_t at = 0; at < drs.size(); ++at) {
        bytes[4 + at] = drs[at];
    }
    return bytes;
}

std::u16string with_terminator(const std::u16string& text) {
    std::u16string units = text;
    units.push_back(u'\0');
    return units;
}

std::optional<std::string> name_for(bool lookup_ok, std::uint32_t service, const std::u16string& units) {
    return purplex_rpc::select_client_name(purplex_rpc::AuthQuery{lookup_ok, service, units});
}

std::optional<std::string> sid_text(const std::vector<std::uint8_t>& bytes) {
    return purplex_rpc::sid_to_text(bytes);
}

} // namespace

// Scenario: RPC-003/S-16 연결 주소 구조를 주소 글자와 포트로 바꾼다.
PURPLEX_TEST(an_ipv4_address_buffer_becomes_dotted_text_and_port) {
    auto buffer = address_buffer(kAfInet, 49731);
    buffer[4] = 10;
    buffer[7] = 5;
    const PeerText text = text_of(buffer, 16);
    check_that(text.address == "10.0.0.5");
    check_that(text.port == "49731");
}

// Scenario: RPC-003/S-16 연결 주소 구조를 주소 글자와 포트로 바꾼다.
PURPLEX_TEST(an_ipv6_address_buffer_becomes_standard_text_and_port) {
    auto buffer = address_buffer(kAfInet6, 49731);
    buffer[8] = 0xfe;
    buffer[9] = 0x80;
    buffer[23] = 1;
    const PeerText text = text_of(buffer, 28);
    check_that(text.address == "fe80::1");
    check_that(text.port == "49731");
}

// Scenario: RPC-003/S-16 연결 주소 구조를 주소 글자와 포트로 바꾼다.
PURPLEX_TEST(an_unknown_address_family_gives_an_empty_address_and_port_zero) {
    const PeerText text = text_of(address_buffer(17, 49731), 16);
    check_that(text.address.empty());
    check_that(text.port == "0");
}

// Scenario: RPC-003/S-16 연결 주소 구조를 주소 글자와 포트로 바꾼다.
PURPLEX_TEST(an_ipv6_buffer_shorter_than_its_structure_gives_an_empty_address) {
    auto buffer = address_buffer(kAfInet6, 49731);
    buffer[8] = 0xfe;
    const PeerText text = text_of(buffer, 16);
    check_that(text.address.empty());
    check_that(text.port == "0");
}

// Scenario: RPC-003/S-17 인터페이스 번호를 읽지 못하면 판정 전 오류가 된다.
PURPLEX_TEST(a_valid_interface_info_yields_the_sixteen_uuid_bytes_and_the_opnum) {
    const std::vector<std::uint8_t> info = interface_info(96);
    const auto call = purplex_rpc::read_interface_call(info.data(), 3);
    check_that(call.has_value());
    check_that(call.has_value() && call->opnum == 3);
    check_that(
            call.has_value() && purplex_rpc::format_uuid(call->uuid) == "e3514235-4b06-11d1-ab04-00c04fc2dcd2"
    );
}

// Scenario: RPC-003/S-17 인터페이스 번호를 읽지 못하면 판정 전 오류가 된다.
PURPLEX_TEST(a_length_field_below_twenty_is_a_pre_judgement_error) {
    const std::vector<std::uint8_t> info = interface_info(19);
    check_that(!purplex_rpc::read_interface_call(info.data(), 3).has_value());
}

// Scenario: RPC-003/S-17 인터페이스 번호를 읽지 못하면 판정 전 오류가 된다.
PURPLEX_TEST(a_null_interface_info_pointer_is_a_pre_judgement_error) {
    check_that(!purplex_rpc::read_interface_call(nullptr, 3).has_value());
}

// Scenario: RPC-003/S-18 클라이언트 이름은 문자열을 주는 인증 서비스에서만 읽는다.
PURPLEX_TEST(ntlm_kerberos_and_negotiate_names_are_read_as_text) {
    check_that(
            name_for(true, 10, with_terminator(u"CORP\\alice")) == std::optional<std::string>("CORP\\alice")
    );
    check_that(
            name_for(true, 16, with_terminator(u"alice@CORP.EXAMPLE")) ==
            std::optional<std::string>("alice@CORP.EXAMPLE")
    );
    check_that(
            name_for(true, 9, with_terminator(u"CORP\\alice")) == std::optional<std::string>("CORP\\alice")
    );
}

// Scenario: RPC-003/S-18 클라이언트 이름은 문자열을 주는 인증 서비스에서만 읽는다.
PURPLEX_TEST(schannel_value_is_a_certificate_pointer_so_the_name_is_unknown) {
    check_that(!name_for(true, 14, with_terminator(u"not-a-name")).has_value());
}

// Scenario: RPC-003/S-18 클라이언트 이름은 문자열을 주는 인증 서비스에서만 읽는다.
PURPLEX_TEST(a_name_without_terminator_within_1024_units_is_unknown) {
    check_that(!name_for(true, 10, std::u16string(1025, u'a')).has_value());
}

// Scenario: RPC-003/S-18 클라이언트 이름은 문자열을 주는 인증 서비스에서만 읽는다.
PURPLEX_TEST(a_failed_auth_lookup_gives_an_unknown_name) {
    check_that(!name_for(false, 10, with_terminator(u"CORP\\alice")).has_value());
}

// Scenario: RPC-003/S-19 SID를 글자로 바꾸지 못하면 빈 포인터 대신 모름이 된다.
PURPLEX_TEST(a_well_formed_sid_becomes_its_text) {
    const std::vector<std::uint8_t> sid = {1, 5, 0, 0, 0, 0, 0, 5, 21, 0, 0,    0,    1, 0,
                                           0, 0, 2, 0, 0, 0, 3, 0, 0,  0, 0xf4, 0x01, 0, 0};
    check_that(sid_text(sid) == std::optional<std::string>("S-1-5-21-1-2-3-500"));
}

// Scenario: RPC-003/S-19 SID를 글자로 바꾸지 못하면 빈 포인터 대신 모름이 된다.
PURPLEX_TEST(a_sid_whose_sub_authority_count_exceeds_its_length_is_unknown) {
    const std::vector<std::uint8_t> sid = {1, 15, 0, 0, 0, 0, 0, 5, 21, 0, 0, 0};
    check_that(!sid_text(sid).has_value());
}
