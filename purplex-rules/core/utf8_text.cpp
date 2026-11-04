#include "utf8_text.h"

namespace purplex_rules {

namespace {

constexpr std::size_t kShownCodePoints = 64;

bool is_continuation(std::uint8_t byte) {
    return (byte & 0xC0) == 0x80;
}

// 선행 바이트별 둘째 바이트의 허용 범위이며 과잉 인코딩, 서로게이트,
// U+10FFFF 초과 값을 한곳에서 배제한다.
struct LeadRule {
    std::size_t length;
    std::uint8_t second_low;
    std::uint8_t second_high;
};

LeadRule lead_rule(std::uint8_t lead) {
    if (lead < 0x80) {
        return {1, 0, 0};
    }
    if (lead >= 0xC2 && lead <= 0xDF) {
        return {2, 0x80, 0xBF};
    }
    if (lead == 0xE0) {
        return {3, 0xA0, 0xBF};
    }
    if (lead == 0xED) {
        return {3, 0x80, 0x9F};
    }
    if (lead >= 0xE1 && lead <= 0xEF) {
        return {3, 0x80, 0xBF};
    }
    if (lead == 0xF0) {
        return {4, 0x90, 0xBF};
    }
    if (lead >= 0xF1 && lead <= 0xF3) {
        return {4, 0x80, 0xBF};
    }
    if (lead == 0xF4) {
        return {4, 0x80, 0x8F};
    }
    return {0, 0, 0};
}

bool sequence_is_valid(std::span<const std::uint8_t> bytes, std::size_t at, const LeadRule& rule) {
    if (rule.length == 0 || at + rule.length > bytes.size()) {
        return false;
    }
    if (rule.length == 1) {
        return true;
    }
    const std::uint8_t second = bytes[at + 1];
    if (second < rule.second_low || second > rule.second_high) {
        return false;
    }
    for (std::size_t follow = 2; follow < rule.length; ++follow) {
        if (!is_continuation(bytes[at + follow])) {
            return false;
        }
    }
    return true;
}

void append_hex_escape(std::string& out, std::uint32_t value) {
    static constexpr char kDigits[] = "0123456789abcdef";
    out += "\\u00";
    out.push_back(kDigits[(value >> 4) & 0xF]);
    out.push_back(kDigits[value & 0xF]);
}

} // namespace

std::optional<std::size_t> first_invalid_utf8(std::span<const std::uint8_t> bytes) {
    std::size_t at = 0;
    while (at < bytes.size()) {
        const LeadRule rule = lead_rule(bytes[at]);
        if (!sequence_is_valid(bytes, at, rule)) {
            return at;
        }
        at += rule.length;
    }
    return std::nullopt;
}

CodePoint code_point_at(std::string_view text, std::size_t at) {
    const auto lead = static_cast<std::uint8_t>(text[at]);
    const LeadRule rule = lead_rule(lead);
    if (rule.length <= 1 || at + rule.length > text.size()) {
        return {lead, 1};
    }
    std::uint32_t value = lead & (0xFFU >> (rule.length + 1));
    for (std::size_t follow = 1; follow < rule.length; ++follow) {
        value = (value << 6) | (static_cast<std::uint8_t>(text[at + follow]) & 0x3FU);
    }
    return {value, rule.length};
}

Utf8Step utf8_step(std::string_view text, std::size_t at) noexcept {
    const auto lead = static_cast<std::uint8_t>(text[at]);
    if (lead < 0x80) {
        return {lead, 1, true};
    }
    const std::span<const std::uint8_t> bytes(
            reinterpret_cast<const std::uint8_t*>(text.data()), text.size()
    );
    const LeadRule rule = lead_rule(lead);
    if (!sequence_is_valid(bytes, at, rule)) {
        return {lead, 1, false};
    }
    const CodePoint point = code_point_at(text, at);
    return {point.value, point.length, true};
}

Utf8Step utf8_step_back(std::string_view text, std::size_t end) noexcept {
    for (std::size_t length = 2; length <= 4 && length <= end; ++length) {
        const auto byte = static_cast<std::uint8_t>(text[end - length]);
        if (is_continuation(byte)) {
            continue;
        }
        const Utf8Step step = utf8_step(text, end - length);
        if (step.valid && step.length == length) {
            return step;
        }
        break;
    }
    const auto last = static_cast<std::uint8_t>(text[end - 1]);
    return {last, 1, last < 0x80};
}

void append_utf8(std::string& out, std::uint32_t value) {
    if (value < 0x80) {
        out.push_back(static_cast<char>(value));
    } else if (value < 0x800) {
        out.push_back(static_cast<char>(0xC0 | (value >> 6)));
        out.push_back(static_cast<char>(0x80 | (value & 0x3F)));
    } else if (value < 0x10000) {
        out.push_back(static_cast<char>(0xE0 | (value >> 12)));
        out.push_back(static_cast<char>(0x80 | ((value >> 6) & 0x3F)));
        out.push_back(static_cast<char>(0x80 | (value & 0x3F)));
    } else {
        out.push_back(static_cast<char>(0xF0 | (value >> 18)));
        out.push_back(static_cast<char>(0x80 | ((value >> 12) & 0x3F)));
        out.push_back(static_cast<char>(0x80 | ((value >> 6) & 0x3F)));
        out.push_back(static_cast<char>(0x80 | (value & 0x3F)));
    }
}

std::string shown_value(std::string_view text) {
    std::string shown;
    std::size_t at = 0;
    std::size_t count = 0;
    while (at < text.size()) {
        if (count == kShownCodePoints) {
            shown += "\xE2\x80\xA6";
            break;
        }
        const CodePoint point = code_point_at(text, at);
        if (point.value < 0x20 || point.value == 0x7F) {
            append_hex_escape(shown, point.value);
        } else {
            shown.append(text.substr(at, point.length));
        }
        at += point.length;
        ++count;
    }
    return shown;
}

std::string ascii_lower(std::string_view text) {
    std::string lowered(text);
    for (char& letter : lowered) {
        if (letter >= 'A' && letter <= 'Z') {
            letter = static_cast<char>(letter - 'A' + 'a');
        }
    }
    return lowered;
}

} // namespace purplex_rules
