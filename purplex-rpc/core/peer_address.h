// RPC 호출 상대(클라이언트)의 주소를 글자로 만듭니다(RPC-001 3.4절).
// Win32 소켓 구조체는 host/ 에서 이 값으로 옮겨 담아 오므로 core 는 운영체제에 의존하지 않습니다.
#pragma once

#include <array>
#include <cstdint>
#include <optional>
#include <string>

namespace purplex_rpc {

enum class AddressFamily {
    unknown,
    ipv4,
    ipv6
};

struct PeerAddress {
    AddressFamily family = AddressFamily::unknown;
    std::array<std::uint8_t, 16> bytes{}; // ipv4는 앞 4바이트, ipv6는 16바이트 모두 네트워크 순서입니다.
    std::uint16_t port = 0;
};

struct PeerText {
    std::string address;
    std::string port;
};

// 주소 종류를 모르면 상대 주소가 없는 것이므로 nullopt입니다.
// IPv6는 소문자 16진수, 가장 긴(같으면 앞쪽) 0 두 칸 이상 연속을 "::"로 줄입니다. IPv4-mapped는 IPv4 글자입니다.
std::optional<PeerText> format_peer(const PeerAddress& peer);

} // namespace purplex_rpc
