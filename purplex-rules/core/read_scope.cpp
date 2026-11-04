#include "read_scope.h"

#include <algorithm>

#include "rule_kinds.h"

namespace purplex_rules {

namespace {

constexpr std::size_t kLinearKeyLimit = 16;

} // namespace

bool require_type(const ReadScope& scope, const Slot& slot, JsonType expected) {
    const JsonType actual = scope.tree.at(slot.value).type;
    if (actual == expected) {
        return true;
    }
    scope.error(slot.value, slot.path, type_mismatch(type_name(expected), actual));
    return false;
}

std::string written_value(const ReadScope& scope, NodeIndex value) {
    const JsonNode& node = scope.tree.at(value);
    switch (node.type) {
    case JsonType::String:
    case JsonType::Number:
        return std::string(scope.tree.text(value));
    case JsonType::Boolean:
        return node.truth ? "true" : "false";
    case JsonType::Null:
        return "null";
    default:
        return std::string(scope.source.substr(node.offset, node.text_size));
    }
}

bool KeyTracker::seen_before(std::string_view key) {
    if (!many_.empty()) {
        return !many_.insert(key).second;
    }
    if (std::find(few_.begin(), few_.end(), key) != few_.end()) {
        return true;
    }
    few_.push_back(key);
    if (few_.size() > kLinearKeyLimit) {
        many_.insert(few_.begin(), few_.end());
        few_.clear();
    }
    return false;
}

std::string other_kind_reason(std::int32_t kind) {
    std::string reason(kind_name(kind));
    reason += "에서는 사용할 수 없는 키입니다";
    return reason;
}

bool contains_key(std::span<const std::string_view> keys, std::string_view key) {
    return std::find(keys.begin(), keys.end(), key) != keys.end();
}

} // namespace purplex_rules
