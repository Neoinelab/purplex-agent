#include "peer_address.h"

#include <array>
#include <cstddef>
#include <string>

namespace purplex_rpc {

namespace {

constexpr std::size_t kGroupCount = 8;

std::string ipv4_text(const std::uint8_t* octets) {
    std::string text;
    for (std::size_t index = 0; index < 4; ++index) {
        if (index != 0) {
            text.push_back('.');
        }
        text += std::to_string(static_cast<unsigned>(octets[index]));
    }
    return text;
}

bool is_ipv4_mapped(const std::array<std::uint16_t, kGroupCount>& groups) {
    for (std::size_t index = 0; index < 5; ++index) {
        if (groups[index] != 0) {
            return false;
        }
    }
    return groups[5] == 0xffff;
}

void append_group(std::string& text, std::uint16_t value) {
    constexpr char kDigits[] = "0123456789abcdef";
    bool started = false;
    for (int shift = 12; shift >= 0; shift -= 4) {
        const unsigned nibble = (value >> shift) & 0xfu;
        if (nibble != 0 || started || shift == 0) {
            text.push_back(kDigits[nibble]);
            started = true;
        }
    }
}

std::string ipv6_text(const std::array<std::uint16_t, kGroupCount>& groups) {
    std::size_t best_start = 0;
    std::size_t best_length = 0;
    for (std::size_t start = 0; start < kGroupCount;) {
        if (groups[start] != 0) {
            ++start;
            continue;
        }
        std::size_t end = start;
        while (end < kGroupCount && groups[end] == 0) {
            ++end;
        }
        if (end - start > best_length) {
            best_start = start;
            best_length = end - start;
        }
        start = end;
    }
    const bool collapse = best_length >= 2;
    std::string text;
    for (std::size_t index = 0; index < kGroupCount; ++index) {
        if (collapse && index == best_start) {
            text += "::";
            index += best_length - 1;
            continue;
        }
        if (!text.empty() && text.back() != ':') {
            text.push_back(':');
        }
        append_group(text, groups[index]);
    }
    return text;
}

} // namespace

std::optional<PeerText> format_peer(const PeerAddress& peer) {
    if (peer.family == AddressFamily::unknown) {
        return std::nullopt;
    }
    PeerText text;
    text.port = std::to_string(static_cast<unsigned>(peer.port));
    if (peer.family == AddressFamily::ipv4) {
        text.address = ipv4_text(peer.bytes.data());
        return text;
    }
    std::array<std::uint16_t, kGroupCount> groups{};
    for (std::size_t index = 0; index < kGroupCount; ++index) {
        groups[index] = static_cast<std::uint16_t>((peer.bytes[index * 2] << 8) | peer.bytes[index * 2 + 1]);
    }
    text.address = is_ipv4_mapped(groups) ? ipv4_text(peer.bytes.data() + 12) : ipv6_text(groups);
    return text;
}

} // namespace purplex_rpc
