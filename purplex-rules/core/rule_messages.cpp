#include "rule_messages.h"

#include "document_limits.h"
#include "utf8_text.h"

namespace purplex_rules {

void MessageList::add(std::uint32_t offset, std::string line) {
    ++total_;
    if (kept_.size() < kMaxListedMessages) {
        kept_.push_back(Entry{offset, std::move(line)});
    }
}

std::vector<std::string> MessageList::lines(std::string_view list_word) const {
    std::vector<std::string> out;
    out.reserve(kept_.size() + 1);
    for (const Entry& entry : kept_) {
        out.push_back(entry.line);
    }
    if (total_ > kept_.size()) {
        std::string overflow = "문서: ";
        overflow.append(list_word);
        overflow += "가 100개를 넘어 나머지를 생략했습니다 (모두 " + std::to_string(total_) + "개)";
        out.push_back(std::move(overflow));
    }
    return out;
}

// 합집합의 처음 100개는 항상 각 목록의 처음 100개 안에 있으므로 보관한 항목만으로 충분하다.
MessageList MessageList::merged(const MessageList& first, const MessageList& second) {
    MessageList result;
    std::size_t left = 0;
    std::size_t right = 0;
    while (left < first.kept_.size() || right < second.kept_.size()) {
        const bool take_left = right >= second.kept_.size() ||
                               (left < first.kept_.size() &&
                                first.kept_[left].offset <= second.kept_[right].offset);
        const Entry& entry = take_left ? first.kept_[left++] : second.kept_[right++];
        if (result.kept_.size() < kMaxListedMessages) {
            result.kept_.push_back(entry);
        }
    }
    result.total_ = first.total_ + second.total_;
    return result;
}

const char* type_name(JsonType type) {
    switch (type) {
    case JsonType::Object:
        return "객체";
    case JsonType::Array:
        return "배열";
    case JsonType::String:
        return "문자열";
    case JsonType::Number:
        return "숫자";
    case JsonType::Boolean:
        return "불리언";
    default:
        return "null";
    }
}

std::string member_path(std::string_view parent, std::string_view key) {
    std::string path(parent);
    if (!path.empty()) {
        path.push_back('.');
    }
    path += shown_value(key);
    return path;
}

std::string element_path(std::string_view parent, std::size_t index) {
    std::string path(parent);
    path += "[" + std::to_string(index) + "]";
    return path;
}

std::string at_path(std::string_view path, std::string_view reason) {
    std::string line(path);
    line += ": ";
    line.append(reason);
    return line;
}

std::string with_value(std::string_view reason, std::string_view value) {
    std::string text(reason);
    text += " (" + shown_value(value) + ")";
    return text;
}

std::string type_mismatch(std::string_view expected, JsonType actual) {
    std::string text = "타입이 맞지 않습니다 (기대 ";
    text.append(expected);
    text += ", 실제 ";
    text += type_name(actual);
    text += ")";
    return text;
}

} // namespace purplex_rules
