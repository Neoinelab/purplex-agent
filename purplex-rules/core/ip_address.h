// 규칙 값(RULE-001 BR-36 ~ BR-40)과 요청 주소(RULE-002 4.2)가 공유하는 IP 주소 문법.
// 읽기는 할당하지 않으므로 결정 경로에서 쓸 수 있다.
#pragma once

#include <array>
#include <cstdint>
#include <optional>
#include <string_view>

namespace purplex_rules {

using Ipv4Bytes = std::array<std::uint8_t, 4>;
using Ipv6Groups = std::array<std::uint16_t, 8>;

enum class Ipv4Status : std::uint8_t {
    Valid,
    LeadingZero,
    Invalid,
};

// 점으로 구분한 십진수 네 부분이며 각각 0 ~ 255다.
Ipv4Status read_ipv4(std::string_view text, Ipv4Bytes& bytes) noexcept;

// "::"는 많아야 하나, 선택적으로 점 IPv4 꼬리가 붙는 RFC 4291 텍스트. 글자 대소문자는 가리지 않는다.
std::optional<Ipv6Groups> read_ipv6(std::string_view text) noexcept;

bool is_ipv4_mapped(const Ipv6Groups& groups) noexcept;

// 숫자 주소. IPv4 주소는 앞 네 바이트를 쓴다.
struct IpAddress {
    bool v6 = false;
    std::array<std::uint8_t, 16> bytes{};
};

// 스펙 4.2: 아무것도 없으면 "IP 모름"이다(빈 값, 앞자리 0, 포트나 대괄호 잔존, 호스트 이름).
// 존은 버리고 IPv4 매핑 IPv6 주소는 IPv4가 된다.
std::optional<IpAddress> request_address(std::string_view text) noexcept;

struct IpNetwork {
    IpAddress address;
    int prefix = 0;
};

// 정규 규칙 값: 주소(전체 접두) 또는 CIDR.
std::optional<IpNetwork> rule_network(std::string_view text) noexcept;

// 주소의 앞 `prefix` 비트이며 나머지는 0으로 지운다.
IpAddress network_part(const IpAddress& address, int prefix) noexcept;

} // namespace purplex_rules
