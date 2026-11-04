#include "ip_address.h"

#include <cstddef>

namespace purplex_rules {

namespace {

bool all_digits(std::string_view text) noexcept {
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

int hex_digit(char letter) noexcept {
    if (letter >= '0' && letter <= '9') {
        return letter - '0';
    }
    if (letter >= 'a' && letter <= 'f') {
        return letter - 'a' + 10;
    }
    if (letter >= 'A' && letter <= 'F') {
        return letter - 'A' + 10;
    }
    return -1;
}

// "::" 한쪽의 그룹 수는 최대 여덟 개다(더 많으면 유효한 주소가 될 수 없다).
struct GroupRun {
    Ipv6Groups values{};
    std::size_t count = 0;

    bool push(std::uint16_t value) noexcept {
        if (count == values.size()) {
            return false;
        }
        values[count++] = value;
        return true;
    }
};

bool read_hex_group(std::string_view piece, GroupRun& run) noexcept {
    if (piece.empty() || piece.size() > 4) {
        return false;
    }
    std::uint16_t value = 0;
    for (const char letter : piece) {
        const int digit = hex_digit(letter);
        if (digit < 0) {
            return false;
        }
        value = static_cast<std::uint16_t>((value << 4) | digit);
    }
    return run.push(value);
}

// 전체 주소의 마지막 조각은 점으로 구분한 IPv4 꼬리일 수 있다.
bool read_groups(std::string_view text, bool may_end_with_ipv4, GroupRun& run) noexcept {
    std::size_t start = 0;
    while (!text.empty()) {
        const std::size_t colon = text.find(':', start);
        const std::size_t end = colon == std::string_view::npos ? text.size() : colon;
        const std::string_view piece = text.substr(start, end - start);
        const bool last = end == text.size();
        if (last && may_end_with_ipv4 && piece.find('.') != std::string_view::npos) {
            Ipv4Bytes tail{};
            return read_ipv4(piece, tail) == Ipv4Status::Valid &&
                   run.push(static_cast<std::uint16_t>((tail[0] << 8) | tail[1])) &&
                   run.push(static_cast<std::uint16_t>((tail[2] << 8) | tail[3]));
        }
        if (!read_hex_group(piece, run)) {
            return false;
        }
        if (last) {
            return true;
        }
        start = end + 1;
    }
    return true;
}

IpAddress from_ipv4(const Ipv4Bytes& bytes) noexcept {
    IpAddress address;
    for (std::size_t index = 0; index < bytes.size(); ++index) {
        address.bytes[index] = bytes[index];
    }
    return address;
}

// IPv4 매핑 주소는 IPv4로 비교한다(RULE-002 FR-RULE-33).
IpAddress from_ipv6(const Ipv6Groups& groups) noexcept {
    IpAddress address;
    if (is_ipv4_mapped(groups)) {
        return from_ipv4(
                Ipv4Bytes{
                        static_cast<std::uint8_t>(groups[6] >> 8),
                        static_cast<std::uint8_t>(groups[6] & 0xFF),
                        static_cast<std::uint8_t>(groups[7] >> 8),
                        static_cast<std::uint8_t>(groups[7] & 0xFF)
                }
        );
    }
    address.v6 = true;
    for (std::size_t index = 0; index < groups.size(); ++index) {
        address.bytes[index * 2] = static_cast<std::uint8_t>(groups[index] >> 8);
        address.bytes[index * 2 + 1] = static_cast<std::uint8_t>(groups[index] & 0xFF);
    }
    return address;
}

} // namespace

Ipv4Status read_ipv4(std::string_view text, Ipv4Bytes& bytes) noexcept {
    bool leading_zero = false;
    std::size_t start = 0;
    for (std::size_t part = 0; part < 4; ++part) {
        const std::size_t dot = part < 3 ? text.find('.', start) : text.size();
        if (dot == std::string_view::npos) {
            return Ipv4Status::Invalid;
        }
        const std::string_view digits = text.substr(start, dot - start);
        if (!all_digits(digits) || digits.size() > 3) {
            return Ipv4Status::Invalid;
        }
        int value = 0;
        for (const char letter : digits) {
            value = value * 10 + (letter - '0');
        }
        if (value > 255) {
            return Ipv4Status::Invalid;
        }
        leading_zero = leading_zero || (digits.size() > 1 && digits[0] == '0');
        bytes[part] = static_cast<std::uint8_t>(value);
        start = dot + 1;
    }
    return leading_zero ? Ipv4Status::LeadingZero : Ipv4Status::Valid;
}

std::optional<Ipv6Groups> read_ipv6(std::string_view text) noexcept {
    const std::size_t gap = text.find("::");
    GroupRun head;
    GroupRun tail;
    if (gap == std::string_view::npos) {
        if (!read_groups(text, true, head) || head.count != 8) {
            return std::nullopt;
        }
    } else {
        const std::string_view after = text.substr(gap + 2);
        if (after.find("::") != std::string_view::npos || !read_groups(text.substr(0, gap), false, head) ||
            !read_groups(after, true, tail) || head.count + tail.count > 7) {
            return std::nullopt;
        }
    }
    Ipv6Groups groups{};
    for (std::size_t index = 0; index < head.count; ++index) {
        groups[index] = head.values[index];
    }
    for (std::size_t index = 0; index < tail.count; ++index) {
        groups[8 - tail.count + index] = tail.values[index];
    }
    return groups;
}

bool is_ipv4_mapped(const Ipv6Groups& groups) noexcept {
    for (std::size_t index = 0; index < 5; ++index) {
        if (groups[index] != 0) {
            return false;
        }
    }
    return groups[5] == 0xFFFF;
}

std::optional<IpAddress> request_address(std::string_view text) noexcept {
    const std::size_t percent = text.find('%');
    if (percent != std::string_view::npos) {
        // Q9: Windows는 링크 로컬 주소에 존을 붙일 수 있으나 규칙 값에는 존이 없다.
        const std::optional<Ipv6Groups> groups = read_ipv6(text.substr(0, percent));
        if (!groups || percent + 1 == text.size()) {
            return std::nullopt;
        }
        return from_ipv6(*groups);
    }
    Ipv4Bytes v4{};
    const Ipv4Status status = read_ipv4(text, v4);
    if (status == Ipv4Status::Valid) {
        return from_ipv4(v4);
    }
    if (status == Ipv4Status::LeadingZero) {
        return std::nullopt; // Q9: 앞자리 0을 8진수로 읽는 구현이 있다.
    }
    const std::optional<Ipv6Groups> groups = read_ipv6(text);
    if (!groups) {
        return std::nullopt;
    }
    return from_ipv6(*groups);
}

std::optional<IpNetwork> rule_network(std::string_view text) noexcept {
    const std::size_t slash = text.find('/');
    const std::string_view address_text = text.substr(0, slash);
    IpNetwork network;
    Ipv4Bytes v4{};
    if (read_ipv4(address_text, v4) == Ipv4Status::Valid) {
        network.address = from_ipv4(v4);
    } else if (const std::optional<Ipv6Groups> groups = read_ipv6(address_text)) {
        network.address = from_ipv6(*groups);
    } else {
        return std::nullopt;
    }
    const int total = network.address.v6 ? 128 : 32;
    network.prefix = total;
    if (slash != std::string_view::npos) {
        const std::string_view digits = text.substr(slash + 1);
        if (!all_digits(digits) || digits.size() > 3) {
            return std::nullopt;
        }
        network.prefix = 0;
        for (const char letter : digits) {
            network.prefix = network.prefix * 10 + (letter - '0');
        }
    }
    if (network.prefix > total) {
        return std::nullopt;
    }
    network.address = network_part(network.address, network.prefix);
    return network;
}

IpAddress network_part(const IpAddress& address, int prefix) noexcept {
    IpAddress part = address;
    for (std::size_t index = 0; index < part.bytes.size(); ++index) {
        const int kept = prefix - static_cast<int>(index) * 8;
        if (kept <= 0) {
            part.bytes[index] = 0;
        } else if (kept < 8) {
            part.bytes[index] = static_cast<std::uint8_t>(part.bytes[index] & (0xFF << (8 - kept)));
        }
    }
    return part;
}

} // namespace purplex_rules
