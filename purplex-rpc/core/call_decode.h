// RPC 런타임이 준 원시 값(주소 구조, 인터페이스 정보, 인증 이름, SID)을 판정·기록용 값으로 바꿉니다(RPC-003 BR-27~BR-36).
// 호스트는 Windows 구조를 바이트로 넘기므로 이 코드는 운영체제에 의존하지 않습니다.
#pragma once

#include <array>
#include <cstddef>
#include <cstdint>
#include <optional>
#include <span>
#include <string>
#include <string_view>

#include "peer_address.h"

namespace purplex_rpc {

// 주소 구조의 앞부분입니다. 종류 2는 16바이트, 23은 28바이트 이상이어야 하고 그 밖은 종류 모름입니다.
PeerAddress decode_socket_address(const std::uint8_t* buffer, std::size_t received_length);

struct InterfaceCall {
    std::array<std::uint8_t, 16> uuid;
    std::uint32_t opnum;
};

// 앞 4바이트 길이 칸이 20보다 작거나 포인터가 비면 판정 전 오류로 볼 수 있게 nullopt입니다.
std::optional<InterfaceCall> read_interface_call(const std::uint8_t* interface_info, std::uint32_t opnum);

struct AuthQuery {
    bool lookup_ok;
    std::uint32_t service;
    std::u16string_view units; // 끝 표시까지 포함할 수 있는 원시 단위입니다.
};

inline constexpr std::size_t kClientNameUnitLimit = 1024;

// 이름을 글자로 주는 인증 서비스(9 Negotiate, 10 NTLM, 16 Kerberos)만 읽습니다. 다른 서비스의 값은 글자가 아닐 수 있습니다.
std::optional<std::string> select_client_name(const AuthQuery& query);
// host는 이 값이 참일 때만 인증 값을 글자로 읽습니다. 다른 서비스의 값은 글자가 아닌 구조를 가리킵니다.
bool client_name_is_text(std::uint32_t service);

std::optional<std::string> sid_to_text(std::span<const std::uint8_t> sid);

// 앞 limit 단위 안에서 끝 표시를 찾아 그 앞까지를 UTF-8로 바꿉니다. 찾지 못하면 자르지 않고 nullopt입니다(BR-33).
std::optional<std::string> terminated_text(std::u16string_view units, std::size_t limit);

// UTF-16 단위를 UTF-8로 바꿉니다. 짝이 없는 대리 단위는 U+FFFD가 됩니다.
std::string utf8_from_units(std::u16string_view units);

} // namespace purplex_rpc
