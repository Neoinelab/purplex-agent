#include "json_line.h"

#include <algorithm>
#include <array>
#include <charconv>

namespace purplex_hostkit {

namespace {

constexpr std::string_view kReplacementCharacter = "\xEF\xBF\xBD";
constexpr char kHexDigits[] = "0123456789abcdef";

bool in_range(std::uint8_t byte, std::uint8_t low, std::uint8_t high) {
    return byte >= low && byte <= high;
}

// 올바른 시퀀스의 길이, 잘못됐으면 0입니다. 과잉 인코딩, 서로게이트, U+10FFFF 초과는 잘못된 것입니다.
std::size_t valid_sequence_length(std::string_view text, std::size_t at) {
    const auto byte_at = [&](std::size_t index) {
        return static_cast<std::uint8_t>(text[index]);
    };
    const std::uint8_t lead = byte_at(at);
    std::size_t length = 0;
    std::uint8_t second_low = 0x80;
    std::uint8_t second_high = 0xBF;
    if (in_range(lead, 0xC2, 0xDF)) {
        length = 2;
    } else if (in_range(lead, 0xE0, 0xEF)) {
        length = 3;
        second_low = lead == 0xE0 ? 0xA0 : second_low;
        second_high = lead == 0xED ? 0x9F : second_high;
    } else if (in_range(lead, 0xF0, 0xF4)) {
        length = 4;
        second_low = lead == 0xF0 ? 0x90 : second_low;
        second_high = lead == 0xF4 ? 0x8F : second_high;
    }
    if (length == 0 || at + length > text.size() || !in_range(byte_at(at + 1), second_low, second_high)) {
        return 0;
    }
    for (std::size_t follow = 2; follow < length; ++follow) {
        if (!in_range(byte_at(at + follow), 0x80, 0xBF)) {
            return 0;
        }
    }
    return length;
}

// RULE-001 4.3절의 두 글자 표기입니다. 이벤트는 규칙 코어를 링크하지 않아 표기표를 따로 두고,
// 같은 바이트가 되는지는 contracts/ldap-event/의 escape 예시로 확인합니다.
std::string_view short_escape(char letter) {
    switch (letter) {
    case '"':
        return "\\\"";
    case '\\':
        return "\\\\";
    case '\b':
        return "\\b";
    case '\t':
        return "\\t";
    case '\n':
        return "\\n";
    case '\f':
        return "\\f";
    case '\r':
        return "\\r";
    default:
        return {};
    }
}

} // namespace

JsonLine::JsonLine(std::size_t expected_bytes) {
    line_.reserve(std::min(expected_bytes, kMaxEventLineBytes));
    line_.push_back('{');
}

void JsonLine::append(std::string_view part) {
    if (part.size() > kMaxEventLineBytes - line_.size()) {
        overflowed_ = true;
        return;
    }
    line_.append(part);
}

void JsonLine::key_of(std::string_view key) {
    if (!first_) {
        append(",");
    }
    first_ = false;
    append("\"");
    append(key);
    append("\":");
}

void JsonLine::append_quoted(std::string_view value) {
    append("\"");
    std::size_t at = 0;
    std::size_t run_start = 0;
    const auto flush_run = [&] {
        append(value.substr(run_start, at - run_start));
    };
    while (at < value.size() && !overflowed_) {
        const auto byte = static_cast<std::uint8_t>(value[at]);
        if (byte >= 0x20 && byte < 0x80 && byte != '"' && byte != '\\') {
            ++at;
            continue;
        }
        const std::size_t sequence = byte >= 0x80 ? valid_sequence_length(value, at) : 0;
        if (sequence > 0) {
            at += sequence;
            continue;
        }
        flush_run();
        if (byte >= 0x80) {
            // 줄을 버리는 것보다 감사 기록을 남기는 편이 낫습니다(BR-27).
            append(kReplacementCharacter);
        } else if (const std::string_view escape = short_escape(value[at]); !escape.empty()) {
            append(escape);
        } else {
            const std::array<char, 6> unicode = {
                    '\\', 'u', '0', '0', kHexDigits[byte >> 4], kHexDigits[byte & 0xF]
            };
            append(std::string_view(unicode.data(), unicode.size()));
        }
        run_start = ++at;
    }
    flush_run();
    append("\"");
}

void JsonLine::text(std::string_view key, std::string_view value) {
    key_of(key);
    append_quoted(value);
}

void JsonLine::text_list(std::string_view key, const std::vector<std::string>& values) {
    key_of(key);
    append("[");
    for (std::size_t index = 0; index < values.size(); ++index) {
        append(index == 0 ? "" : ",");
        append_quoted(values[index]);
    }
    append("]");
}

void JsonLine::unsigned_number(std::string_view key, std::uint64_t value) {
    std::array<char, 24> digits{};
    const std::to_chars_result written = std::to_chars(digits.data(), digits.data() + digits.size(), value);
    key_of(key);
    append(std::string_view(digits.data(), static_cast<std::size_t>(written.ptr - digits.data())));
}

void JsonLine::signed_number(std::string_view key, std::int64_t value) {
    std::array<char, 24> digits{};
    const std::to_chars_result written = std::to_chars(digits.data(), digits.data() + digits.size(), value);
    key_of(key);
    append(std::string_view(digits.data(), static_cast<std::size_t>(written.ptr - digits.data())));
}

void JsonLine::boolean(std::string_view key, bool value) {
    key_of(key);
    append(value ? "true" : "false");
}

void JsonLine::hash(std::string_view key, std::uint64_t value) {
    std::array<char, 16> digits{};
    for (std::size_t index = digits.size(); index > 0; --index) {
        digits[index - 1] = kHexDigits[value & 0xF];
        value >>= 4;
    }
    key_of(key);
    append("\"");
    append(std::string_view(digits.data(), digits.size()));
    append("\"");
}

void JsonLine::no_hash(std::string_view key) {
    key_of(key);
    append("\"\"");
}

std::string JsonLine::finish() {
    append("}\n");
    if (overflowed_) {
        return {};
    }
    return std::move(line_);
}

} // namespace purplex_hostkit
