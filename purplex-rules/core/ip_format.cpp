// IP와 CIDR 값(RULE-001 BR-36 ~ BR-40).
#include <array>
#include <cstddef>
#include <cstdio>
#include <string>

#include "ip_address.h"
#include "value_formats.h"

namespace purplex_rules {

namespace {

bool all_digits(std::string_view text) {
    if (text.empty()) {
        return false;
    }
    for (const char letter : text) {
        if (letter < '0' || letter > '9') {
            return false;
        }
    }
    return true;
}

// 최대 세 자리 십진 값이다(호출자가 먼저 숫자인지 확인한다).
int small_decimal(std::string_view digits) {
    int value = 0;
    for (const char letter : digits) {
        value = value * 10 + (letter - '0');
    }
    return value;
}

// RFC 5952: 소문자, 앞자리 0 없음, 0 그룹이 둘 이상 이어진 가장 긴 구간(같으면 앞쪽)을 "::"로 한다.
std::string ipv6_text(const Ipv6Groups& groups) {
    std::size_t best_start = 8;
    std::size_t best_length = 1;
    for (std::size_t start = 0; start < 8; ++start) {
        std::size_t length = 0;
        while (start + length < 8 && groups[start + length] == 0) {
            ++length;
        }
        if (length > best_length) {
            best_start = start;
            best_length = length;
        }
    }
    std::string text;
    for (std::size_t index = 0; index < 8; ++index) {
        if (index == best_start) {
            text += "::";
            index += best_length - 1;
            continue;
        }
        if (!text.empty() && text.back() != ':') {
            text.push_back(':');
        }
        char digits[8] = {};
        std::snprintf(digits, sizeof(digits), "%x", static_cast<unsigned>(groups[index]));
        text += digits;
    }
    return text;
}

std::string ipv4_text(const std::array<std::uint8_t, 4>& bytes) {
    return std::to_string(bytes[0]) + "." + std::to_string(bytes[1]) + "." + std::to_string(bytes[2]) + "." +
           std::to_string(bytes[3]);
}

// 빅엔디언 바이트 배열에서 앞 `prefix` 비트 뒤의 비트를 지운다.
template <std::size_t Size> void clear_host_bits(std::array<std::uint8_t, Size>& bytes, int prefix) {
    for (std::size_t index = 0; index < Size; ++index) {
        const int kept = prefix - static_cast<int>(index) * 8;
        if (kept <= 0) {
            bytes[index] = 0;
        } else if (kept < 8) {
            bytes[index] = static_cast<std::uint8_t>(bytes[index] & (0xFF << (8 - kept)));
        }
    }
}

std::array<std::uint8_t, 16> ipv6_bytes(const Ipv6Groups& groups) {
    std::array<std::uint8_t, 16> bytes{};
    for (std::size_t index = 0; index < 8; ++index) {
        bytes[index * 2] = static_cast<std::uint8_t>(groups[index] >> 8);
        bytes[index * 2 + 1] = static_cast<std::uint8_t>(groups[index] & 0xFF);
    }
    return bytes;
}

Ipv6Groups ipv6_groups(const std::array<std::uint8_t, 16>& bytes) {
    Ipv6Groups groups{};
    for (std::size_t index = 0; index < 8; ++index) {
        groups[index] = static_cast<std::uint16_t>((bytes[index * 2] << 8) | bytes[index * 2 + 1]);
    }
    return groups;
}

// 앞자리 0 없는 순수 십진수가 아니면 -1. 큰 값은 어떤 한도보다 위로 자른다.
int prefix_length(std::string_view text) {
    if (!all_digits(text) || (text.size() > 1 && text[0] == '0')) {
        return -1;
    }
    return text.size() > 3 ? 1000 : small_decimal(text);
}

IpReading problem_only(IpProblem problem) {
    return IpReading{problem, {}};
}

} // namespace

IpReading read_ip_or_cidr(std::string_view text) {
    const std::size_t percent = text.find('%');
    if (percent != std::string_view::npos) {
        return problem_only(read_ipv6(text.substr(0, percent)) ? IpProblem::Zone : IpProblem::Format);
    }
    const std::size_t slash = text.find('/');
    const std::string_view address = text.substr(0, slash);
    std::array<std::uint8_t, 4> v4{};
    const Ipv4Status v4_status = read_ipv4(address, v4);
    const bool is_v4 = v4_status != Ipv4Status::Invalid;
    if (v4_status == Ipv4Status::LeadingZero) {
        return problem_only(IpProblem::LeadingZero);
    }
    const std::optional<Ipv6Groups> v6 = is_v4 ? std::nullopt : read_ipv6(address);
    if (!is_v4 && !v6) {
        return problem_only(IpProblem::Format);
    }
    if (v6 && is_ipv4_mapped(*v6)) {
        return problem_only(IpProblem::Mapped);
    }
    if (slash == std::string_view::npos) {
        return IpReading{IpProblem::None, is_v4 ? ipv4_text(v4) : ipv6_text(*v6)};
    }
    const int prefix = prefix_length(text.substr(slash + 1));
    if (prefix < 0) {
        return problem_only(IpProblem::Format);
    }
    if (prefix > (is_v4 ? 32 : 128)) {
        return problem_only(IpProblem::PrefixRange);
    }
    std::string network;
    if (is_v4) {
        clear_host_bits(v4, prefix);
        network = ipv4_text(v4);
    } else {
        std::array<std::uint8_t, 16> bytes = ipv6_bytes(*v6);
        clear_host_bits(bytes, prefix);
        network = ipv6_text(ipv6_groups(bytes));
    }
    return IpReading{IpProblem::None, network + "/" + std::to_string(prefix)};
}

std::string_view ip_problem_reason(IpProblem problem) {
    switch (problem) {
    case IpProblem::LeadingZero:
        return "IPv4 주소에 앞자리 0을 쓸 수 없습니다";
    case IpProblem::Zone:
        return "IPv6 존(%) 표기는 쓸 수 없습니다";
    case IpProblem::Mapped:
        return "IPv4 대응 IPv6 주소는 IPv4로 쓰세요";
    case IpProblem::PrefixRange:
        return "CIDR 접두 길이가 범위를 벗어났습니다";
    default:
        return "IP 주소나 CIDR 형식이 아닙니다";
    }
}

} // namespace purplex_rules
