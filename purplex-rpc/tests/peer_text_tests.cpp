#include <array>
#include <cstdint>
#include <optional>
#include <string>

#include "native_test.h"
#include "peer_address.h"

namespace {

using purplex_rpc::AddressFamily;
using purplex_rpc::PeerAddress;
using purplex_rpc::PeerText;

PeerAddress ipv4(std::uint8_t a, std::uint8_t b, std::uint8_t c, std::uint8_t d, std::uint16_t port) {
    PeerAddress peer;
    peer.family = AddressFamily::ipv4;
    peer.bytes[0] = a;
    peer.bytes[1] = b;
    peer.bytes[2] = c;
    peer.bytes[3] = d;
    peer.port = port;
    return peer;
}

// 여덟 칸(16비트 값)을 네트워크 바이트 순서로 펼칩니다.
PeerAddress ipv6(const std::array<std::uint16_t, 8>& groups, std::uint16_t port) {
    PeerAddress peer;
    peer.family = AddressFamily::ipv6;
    for (std::size_t index = 0; index < 8; ++index) {
        peer.bytes[index * 2] = static_cast<std::uint8_t>(groups[index] >> 8);
        peer.bytes[index * 2 + 1] = static_cast<std::uint8_t>(groups[index] & 0xff);
    }
    peer.port = port;
    return peer;
}

void check_text(const PeerAddress& peer, const std::string& address, const std::string& port) {
    // When 상대 주소를 글자로 만든다.
    const std::optional<PeerText> text = purplex_rpc::format_peer(peer);
    // Then 주소 글자와 포트 글자가 표와 같다.
    check_that(text.has_value());
    check_that(text.has_value() && text->address == address);
    check_that(text.has_value() && text->port == port);
}

} // namespace

// Scenario: RPC-001/S-12 상대 주소를 글자로 만든다.
PURPLEX_TEST(ipv4_peer_is_written_in_dotted_form_with_a_decimal_port)
{
    // Given 주소 종류 IPv4, 주소 10.0.0.5, 포트 50123인 상대 주소.
    check_text(ipv4(10, 0, 0, 5, 50123), "10.0.0.5", "50123");
}

// Scenario: RPC-001/S-12 상대 주소를 글자로 만든다.
PURPLEX_TEST(ipv6_peer_collapses_its_longest_zero_run)
{
    check_text(ipv6({0x2001, 0x0db8, 0, 0, 0, 0, 0, 1}, 445), "2001:db8::1", "445");
}

// Scenario: RPC-001/S-12 상대 주소를 글자로 만든다.
PURPLEX_TEST(ipv6_peer_collapses_the_first_of_two_equally_long_zero_runs)
{
    check_text(ipv6({0x2001, 0x0db8, 0, 0, 1, 0, 0, 1}, 445), "2001:db8::1:0:0:1", "445");
}

// Scenario: RPC-001/S-12 상대 주소를 글자로 만든다.
PURPLEX_TEST(ipv4_mapped_ipv6_peer_is_written_as_ipv4)
{
    check_text(ipv6({0, 0, 0, 0, 0, 0xffff, 0x0a00, 0x0005}, 50123), "10.0.0.5", "50123");
}

// Scenario: RPC-001/S-12 상대 주소를 글자로 만든다.
PURPLEX_TEST(ipv6_peer_does_not_collapse_a_single_zero_group)
{
    check_text(ipv6({0x2001, 0x0db8, 0, 1, 1, 1, 1, 1}, 0), "2001:db8:0:1:1:1:1:1", "0");
}

// Scenario: RPC-001/S-12 상대 주소를 글자로 만든다.
PURPLEX_TEST(ipv6_loopback_is_written_as_double_colon_one)
{
    check_text(ipv6({0, 0, 0, 0, 0, 0, 0, 1}, 135), "::1", "135");
}

// Scenario: RPC-001/S-12 상대 주소를 글자로 만든다.
PURPLEX_TEST(ipv6_unspecified_address_is_written_as_double_colon)
{
    check_text(ipv6({0, 0, 0, 0, 0, 0, 0, 0}, 135), "::", "135");
}

// Scenario: RPC-001/S-12 상대 주소를 글자로 만든다.
PURPLEX_TEST(unknown_family_means_there_is_no_peer_address)
{
    // Given 주소 종류가 모름이고 포트 0인 상대 주소.
    const PeerAddress peer;
    // When 상대 주소를 글자로 만든다.
    const std::optional<PeerText> text = purplex_rpc::format_peer(peer);
    // Then 상대 주소 없음이다.
    check_that(!text.has_value());
}
