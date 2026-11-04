// 엄격한 JSON 리더의 스칼라 토큰: 이스케이프가 있는 문자열, 숫자, 리터럴 셋.
#include <string_view>

#include "json_cursor.h"
#include "utf8_text.h"

namespace purplex_rules {

namespace {

bool is_digit(std::uint8_t byte) {
    return byte >= '0' && byte <= '9';
}

bool is_word_letter(std::uint8_t byte) {
    return (byte >= 'a' && byte <= 'z') || (byte >= 'A' && byte <= 'Z') || is_digit(byte) || byte == '_';
}

int hex_value(std::uint8_t byte) {
    if (is_digit(byte)) {
        return byte - '0';
    }
    if (byte >= 'a' && byte <= 'f') {
        return byte - 'a' + 10;
    }
    if (byte >= 'A' && byte <= 'F') {
        return byte - 'A' + 10;
    }
    return -1;
}

bool is_high_surrogate(std::uint32_t unit) {
    return unit >= 0xD800 && unit <= 0xDBFF;
}

bool is_low_surrogate(std::uint32_t unit) {
    return unit >= 0xDC00 && unit <= 0xDFFF;
}

char simple_escape(std::uint8_t letter) {
    switch (letter) {
    case '"':
        return '"';
    case '\\':
        return '\\';
    case '/':
        return '/';
    case 'b':
        return '\b';
    case 'f':
        return '\f';
    case 'n':
        return '\n';
    case 'r':
        return '\r';
    case 't':
        return '\t';
    default:
        return 0;
    }
}

} // namespace

bool JsonCursor::read_string() {
    const NodeIndex index = open_node(JsonType::String, at_);
    const std::size_t pool_start = tree_.pool.size();
    ++at_;
    while (true) {
        if (at_end()) {
            return fail(bytes_.size(), syntax_reason::kTruncated);
        }
        const std::uint8_t byte = peek();
        if (byte == '"') {
            ++at_;
            break;
        }
        if (byte == '\\') {
            if (!read_escape()) {
                return false;
            }
            continue;
        }
        if (byte < 0x20) {
            return fail(at_, syntax_reason::kControl);
        }
        // 평문 구간을 한 번에 복사한다. 입력이 유효한 UTF-8임은 이미 알려져 있다.
        const std::size_t run_start = at_;
        while (!at_end() && peek() != '"' && peek() != '\\' && peek() >= 0x20) {
            ++at_;
        }
        tree_.pool.append(reinterpret_cast<const char*>(bytes_.data()) + run_start, at_ - run_start);
    }
    JsonNode& node = tree_.nodes[index];
    node.text_at = static_cast<std::uint32_t>(pool_start);
    node.text_size = static_cast<std::uint32_t>(tree_.pool.size() - pool_start);
    return true;
}

bool JsonCursor::read_escape() {
    const std::size_t escape_at = at_;
    ++at_;
    if (at_end()) {
        return fail(bytes_.size(), syntax_reason::kTruncated);
    }
    const std::uint8_t letter = peek();
    if (letter == 'u') {
        return read_unicode_escape(escape_at);
    }
    const char decoded = simple_escape(letter);
    if (decoded == 0) {
        const std::string_view text(reinterpret_cast<const char*>(bytes_.data()), bytes_.size());
        const CodePoint point = code_point_at(text, at_);
        return fail(
                escape_at, "잘못된 이스케이프입니다 (\\" + shown_value(text.substr(at_, point.length)) + ")"
        );
    }
    tree_.pool.push_back(decoded);
    ++at_;
    return true;
}

// `from`은 네 개 16진수 자리의 첫 자리다. 없으면 맞는 사유로 실패한다.
bool JsonCursor::read_hex4(std::size_t from, std::uint32_t& unit) {
    unit = 0;
    for (std::size_t digit = 0; digit < 4; ++digit) {
        if (from + digit >= bytes_.size()) {
            return fail(bytes_.size(), syntax_reason::kTruncated);
        }
        const int value = hex_value(bytes_[from + digit]);
        if (value < 0) {
            return fail(from - 2, "잘못된 이스케이프입니다 (\\u)");
        }
        unit = (unit << 4) | static_cast<std::uint32_t>(value);
    }
    return true;
}

// `at_`은 `escape_at`에서 시작하는 이스케이프의 'u'에 있다.
bool JsonCursor::read_unicode_escape(std::size_t escape_at) {
    std::uint32_t unit = 0;
    if (!read_hex4(at_ + 1, unit)) {
        return false;
    }
    at_ += 5;
    if (unit == 0) {
        return fail(escape_at, syntax_reason::kNullEscape);
    }
    if (is_low_surrogate(unit)) {
        return fail(escape_at, syntax_reason::kLoneSurrogate);
    }
    if (is_high_surrogate(unit)) {
        const bool paired_escape = at_ + 1 < bytes_.size() && peek() == '\\' && bytes_[at_ + 1] == 'u';
        std::uint32_t low = 0;
        if (!paired_escape || !read_hex4(at_ + 2, low) || !is_low_surrogate(low)) {
            return fail(escape_at, syntax_reason::kLoneSurrogate);
        }
        at_ += 6;
        unit = 0x10000 + ((unit - 0xD800) << 10) + (low - 0xDC00);
    }
    append_utf8(tree_.pool, unit);
    return true;
}

bool JsonCursor::read_number() {
    const std::size_t start = at_;
    if (peek() == '-') {
        ++at_;
    }
    if (at_end()) {
        return fail(start, syntax_reason::kBadNumber);
    }
    if (peek() == 'I' || peek() == 'N') {
        const std::size_t word = at_;
        while (!at_end() && is_word_letter(peek())) {
            ++at_;
        }
        const std::string_view spelled(reinterpret_cast<const char*>(bytes_.data()) + word, at_ - word);
        const bool named = spelled == "Infinity" || spelled == "NaN";
        return fail(start, named ? syntax_reason::kNotANumber : syntax_reason::kBadNumber);
    }
    if (peek() == '0') {
        ++at_;
        if (!at_end() && is_digit(peek())) {
            return fail(start, syntax_reason::kLeadingZero);
        }
    } else if (is_digit(peek())) {
        while (!at_end() && is_digit(peek())) {
            ++at_;
        }
    } else {
        return fail(start, syntax_reason::kBadNumber);
    }
    if (!at_end() && peek() == '.') {
        ++at_;
        if (at_end() || !is_digit(peek())) {
            return fail(start, syntax_reason::kBadNumber);
        }
        while (!at_end() && is_digit(peek())) {
            ++at_;
        }
    }
    if (!at_end() && (peek() == 'e' || peek() == 'E')) {
        ++at_;
        if (!at_end() && (peek() == '+' || peek() == '-')) {
            ++at_;
        }
        if (at_end() || !is_digit(peek())) {
            return fail(start, syntax_reason::kBadNumber);
        }
        while (!at_end() && is_digit(peek())) {
            ++at_;
        }
    }
    const NodeIndex index = open_node(JsonType::Number, start);
    JsonNode& node = tree_.nodes[index];
    node.text_at = static_cast<std::uint32_t>(tree_.pool.size());
    node.text_size = static_cast<std::uint32_t>(at_ - start);
    tree_.pool.append(reinterpret_cast<const char*>(bytes_.data()) + start, at_ - start);
    return true;
}

bool JsonCursor::read_word() {
    const std::size_t start = at_;
    while (!at_end() && is_word_letter(peek())) {
        ++at_;
    }
    const std::string_view word(reinterpret_cast<const char*>(bytes_.data()) + start, at_ - start);
    if (word == "NaN" || word == "Infinity") {
        return fail(start, syntax_reason::kNotANumber);
    }
    if (word != "true" && word != "false" && word != "null") {
        return fail(start, syntax_reason::kBadLiteral);
    }
    const NodeIndex index = open_node(word == "null" ? JsonType::Null : JsonType::Boolean, start);
    tree_.nodes[index].truth = word == "true";
    return true;
}

} // namespace purplex_rules
