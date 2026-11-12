#include "call_decode.h"

#include <cstdio>
#include <cstring>

namespace purplex_rpc {

namespace {

constexpr std::uint16_t kFamilyIpv4 = 2;
constexpr std::uint16_t kFamilyIpv6 = 23;
constexpr std::size_t kIpv4StructBytes = 16;
constexpr std::size_t kIpv6StructBytes = 28;
constexpr std::uint32_t kInterfaceInfoMinBytes = 20;
constexpr std::size_t kSidHeadBytes = 8;

std::uint32_t little_u32(const std::uint8_t* bytes) {
    return static_cast<std::uint32_t>(bytes[0]) | (static_cast<std::uint32_t>(bytes[1]) << 8) |
           (static_cast<std::uint32_t>(bytes[2]) << 16) | (static_cast<std::uint32_t>(bytes[3]) << 24);
}

void append_code_point(std::string& text, std::uint32_t code) {
    if (code < 0x80) {
        text.push_back(static_cast<char>(code));
    } else if (code < 0x800) {
        text.push_back(static_cast<char>(0xC0 | (code >> 6)));
        text.push_back(static_cast<char>(0x80 | (code & 0x3F)));
    } else if (code < 0x10000) {
        text.push_back(static_cast<char>(0xE0 | (code >> 12)));
        text.push_back(static_cast<char>(0x80 | ((code >> 6) & 0x3F)));
        text.push_back(static_cast<char>(0x80 | (code & 0x3F)));
    } else {
        text.push_back(static_cast<char>(0xF0 | (code >> 18)));
        text.push_back(static_cast<char>(0x80 | ((code >> 12) & 0x3F)));
        text.push_back(static_cast<char>(0x80 | ((code >> 6) & 0x3F)));
        text.push_back(static_cast<char>(0x80 | (code & 0x3F)));
    }
}

} // namespace

PeerAddress decode_socket_address(const std::uint8_t* buffer, std::size_t received_length) {
    PeerAddress peer;
    if (buffer == nullptr || received_length < 4) {
        return peer;
    }
    const auto family = static_cast<std::uint16_t>(buffer[0] | (buffer[1] << 8));
    const auto port = static_cast<std::uint16_t>((buffer[2] << 8) | buffer[3]);
    if (family == kFamilyIpv4 && received_length >= kIpv4StructBytes) {
        peer.family = AddressFamily::ipv4;
        std::memcpy(peer.bytes.data(), buffer + 4, 4);
        peer.port = port;
    } else if (family == kFamilyIpv6 && received_length >= kIpv6StructBytes) {
        peer.family = AddressFamily::ipv6;
        std::memcpy(peer.bytes.data(), buffer + 8, 16);
        peer.port = port;
    }
    return peer;
}

std::optional<InterfaceCall> read_interface_call(const std::uint8_t* interface_info, std::uint32_t opnum) {
    if (interface_info == nullptr || little_u32(interface_info) < kInterfaceInfoMinBytes) {
        return std::nullopt;
    }
    InterfaceCall call{};
    std::memcpy(call.uuid.data(), interface_info + 4, call.uuid.size());
    call.opnum = opnum;
    return call;
}

bool client_name_is_text(std::uint32_t service) {
    return service == 9 || service == 10 || service == 16;
}

std::optional<std::string> select_client_name(const AuthQuery& query) {
    if (!query.lookup_ok || !client_name_is_text(query.service)) {
        return std::nullopt;
    }
    return terminated_text(query.units, kClientNameUnitLimit);
}

std::optional<std::string> terminated_text(std::u16string_view units, std::size_t limit) {
    const std::u16string_view bounded = units.substr(0, limit);
    const std::size_t end = bounded.find(u'\0');
    if (end == std::u16string_view::npos) {
        return std::nullopt;
    }
    return utf8_from_units(bounded.substr(0, end));
}

std::string utf8_from_units(std::u16string_view units) {
    std::string text;
    text.reserve(units.size());
    for (std::size_t at = 0; at < units.size(); ++at) {
        const std::uint32_t unit = units[at];
        const bool high = unit >= 0xD800 && unit <= 0xDBFF;
        const bool low = unit >= 0xDC00 && unit <= 0xDFFF;
        if (high && at + 1 < units.size() && units[at + 1] >= 0xDC00 && units[at + 1] <= 0xDFFF) {
            const std::uint32_t next = units[++at];
            append_code_point(text, 0x10000 + ((unit - 0xD800) << 10) + (next - 0xDC00));
        } else if (high || low) {
            append_code_point(text, 0xFFFD);
        } else {
            append_code_point(text, unit);
        }
    }
    return text;
}

std::optional<std::string> sid_to_text(std::span<const std::uint8_t> sid) {
    if (sid.size() < kSidHeadBytes || sid[0] != 1) {
        return std::nullopt;
    }
    const std::size_t count = sid[1];
    if (sid.size() < kSidHeadBytes + count * 4) {
        return std::nullopt;
    }
    std::uint64_t authority = 0;
    for (std::size_t at = 2; at < kSidHeadBytes; ++at) {
        authority = (authority << 8) | sid[at];
    }
    char buffer[32];
    // 권한 값이 32비트를 넘으면 Windows와 같이 16진수로 씁니다.
    if (authority >= 0x100000000ULL) {
        std::snprintf(buffer, sizeof(buffer), "S-1-0x%012llX", static_cast<unsigned long long>(authority));
    } else {
        std::snprintf(buffer, sizeof(buffer), "S-1-%llu", static_cast<unsigned long long>(authority));
    }
    std::string text = buffer;
    for (std::size_t index = 0; index < count; ++index) {
        text += '-';
        text += std::to_string(little_u32(sid.data() + kSidHeadBytes + index * 4));
    }
    return text;
}

} // namespace purplex_rpc
