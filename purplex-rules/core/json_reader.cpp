#include "json_reader.h"

#include <cstdio>

#include "document_limits.h"
#include "json_cursor.h"
#include "utf8_text.h"

namespace purplex_rules {

namespace {

bool is_space(std::uint8_t byte) {
    return byte == ' ' || byte == '\t' || byte == '\n' || byte == '\r';
}

bool is_letter(std::uint8_t byte) {
    return (byte >= 'a' && byte <= 'z') || (byte >= 'A' && byte <= 'Z');
}

bool is_number_start(std::uint8_t byte) {
    return byte == '-' || (byte >= '0' && byte <= '9');
}

std::string offset_message(std::size_t at, std::string_view reason) {
    std::string message = "offset " + std::to_string(at) + ": ";
    message.append(reason);
    return message;
}

// 인쇄 가능한 ASCII는 그대로, 그 밖은 U+XXXX로 보여 준다(스펙 4.4.1).
std::string shown_letter(std::span<const std::uint8_t> bytes, std::size_t at) {
    const std::uint8_t byte = bytes[at];
    if (byte > 0x20 && byte < 0x7F) {
        return std::string(1, static_cast<char>(byte));
    }
    const std::string_view text(reinterpret_cast<const char*>(bytes.data()), bytes.size());
    const CodePoint point = code_point_at(text, at);
    char digits[16] = {};
    std::snprintf(digits, sizeof(digits), "U+%04X", static_cast<unsigned>(point.value));
    return digits;
}

bool has_utf16_bom(std::span<const std::uint8_t> bytes) {
    return bytes.size() >= 2 &&
           ((bytes[0] == 0xFF && bytes[1] == 0xFE) || (bytes[0] == 0xFE && bytes[1] == 0xFF));
}

bool has_utf8_bom(std::span<const std::uint8_t> bytes) {
    return bytes.size() >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
}

// 구문을 보기 전에 결정되는 오류(AGT-001 BR-4/BR-5, BR-6, BR-7).
std::string encoding_error(std::span<const std::uint8_t> bytes) {
    if (bytes.empty()) {
        return "offset 0: 문서가 비어 있습니다";
    }
    if (bytes.size() > kMaxDocumentBytes) {
        return offset_message(
                kMaxDocumentBytes,
                "문서 크기가 상한 " + std::to_string(kMaxDocumentBytes) + "바이트를 넘었습니다 (" +
                        std::to_string(bytes.size()) + "바이트)"
        );
    }
    if (has_utf16_bom(bytes)) {
        return offset_message(0, "UTF-8 문서가 아닙니다 (UTF-16 BOM)");
    }
    if (const auto invalid = first_invalid_utf8(bytes)) {
        return offset_message(*invalid, "잘못된 UTF-8 바이트입니다");
    }
    return {};
}

} // namespace

JsonReadResult read_json_document(std::span<const std::uint8_t> bytes) {
    JsonReadResult result;
    result.error = encoding_error(bytes);
    if (!result.error.empty()) {
        return result;
    }
    JsonCursor cursor(bytes, result.tree);
    result.ok = cursor.read_document(has_utf8_bom(bytes) ? 3 : 0);
    if (!result.ok) {
        result.error = cursor.error();
        result.tree = JsonTree{};
    }
    return result;
}

bool JsonCursor::read_document(std::size_t from) {
    at_ = from;
    skip_space();
    if (!read_value(1)) {
        return false;
    }
    skip_space();
    if (at_end()) {
        return true;
    }
    return looks_like_comment(at_) ? fail(at_, syntax_reason::kComment)
                                   : fail(at_, syntax_reason::kTrailingContent);
}

bool JsonCursor::read_value(int depth) {
    if (at_end()) {
        return fail(bytes_.size(), syntax_reason::kTruncated);
    }
    const std::uint8_t byte = peek();
    if (byte == '{' || byte == '[') {
        if (depth > kMaxNestingDepth) {
            return fail(at_, syntax_reason::kTooDeep);
        }
        return byte == '{' ? read_object(depth) : read_array(depth);
    }
    if (byte == '"') {
        return read_string();
    }
    if (is_number_start(byte)) {
        return read_number();
    }
    if (is_letter(byte)) {
        return read_word();
    }
    return fail_unexpected(at_);
}

bool JsonCursor::read_object(int depth) {
    const NodeIndex object = open_node(JsonType::Object, at_);
    ++at_;
    skip_space();
    std::size_t members = 0;
    if (!at_end() && peek() == '}') {
        ++at_;
        close_container(object, members);
        return true;
    }
    std::size_t comma_at = 0;
    while (true) {
        if (!read_member(depth, comma_at)) {
            return false;
        }
        ++members;
        skip_space();
        if (!at_end() && peek() == ',') {
            comma_at = at_;
            ++at_;
            skip_space();
            continue;
        }
        if (!at_end() && peek() == '}') {
            ++at_;
            close_container(object, members);
            return true;
        }
        return fail_unexpected(at_);
    }
}

// "key": value 쌍 하나. `comma_at`은 그 앞의 쉼표 위치다(첫 멤버는 0).
bool JsonCursor::read_member(int depth, std::size_t comma_at) {
    if (!at_end() && peek() == '}' && comma_at != 0) {
        return fail(comma_at, syntax_reason::kTrailingComma);
    }
    if (at_end() || peek() != '"') {
        return fail_unexpected(at_);
    }
    if (!read_string()) {
        return false;
    }
    skip_space();
    if (at_end() || peek() != ':') {
        return fail_unexpected(at_);
    }
    ++at_;
    skip_space();
    return read_value(depth + 1);
}

bool JsonCursor::read_array(int depth) {
    const NodeIndex array = open_node(JsonType::Array, at_);
    ++at_;
    skip_space();
    std::size_t elements = 0;
    if (!at_end() && peek() == ']') {
        ++at_;
        close_container(array, elements);
        return true;
    }
    while (true) {
        if (!read_value(depth + 1)) {
            return false;
        }
        ++elements;
        skip_space();
        if (!at_end() && peek() == ',') {
            const std::size_t comma_at = at_;
            ++at_;
            skip_space();
            if (!at_end() && peek() == ']') {
                return fail(comma_at, syntax_reason::kTrailingComma);
            }
            continue;
        }
        if (!at_end() && peek() == ']') {
            ++at_;
            close_container(array, elements);
            return true;
        }
        return fail_unexpected(at_);
    }
}

bool JsonCursor::fail(std::size_t at, std::string_view reason) {
    error_ = offset_message(at, reason);
    return false;
}

bool JsonCursor::looks_like_comment(std::size_t at) const {
    if (bytes_[at] == '#') {
        return true;
    }
    return bytes_[at] == '/' && at + 1 < bytes_.size() && (bytes_[at + 1] == '/' || bytes_[at + 1] == '*');
}

bool JsonCursor::fail_unexpected(std::size_t at) {
    if (at >= bytes_.size()) {
        return fail(bytes_.size(), syntax_reason::kTruncated);
    }
    if (looks_like_comment(at)) {
        return fail(at, syntax_reason::kComment);
    }
    if (bytes_[at] == '\'') {
        return fail(at, syntax_reason::kSingleQuote);
    }
    return fail(at, "예상하지 못한 문자입니다 (" + shown_letter(bytes_, at) + ")");
}

void JsonCursor::skip_space() {
    while (!at_end() && is_space(peek())) {
        ++at_;
    }
}

NodeIndex JsonCursor::open_node(JsonType type, std::size_t offset) {
    const auto index = static_cast<NodeIndex>(tree_.nodes.size());
    JsonNode node;
    node.type = type;
    node.offset = static_cast<std::uint32_t>(offset);
    node.next = index + 1;
    tree_.nodes.push_back(node);
    return index;
}

void JsonCursor::close_container(NodeIndex index, std::size_t children) {
    JsonNode& node = tree_.nodes[index];
    node.next = static_cast<NodeIndex>(tree_.nodes.size());
    node.text_at = static_cast<std::uint32_t>(children);
    node.text_size = static_cast<std::uint32_t>(at_ - node.offset);
}

} // namespace purplex_rules
