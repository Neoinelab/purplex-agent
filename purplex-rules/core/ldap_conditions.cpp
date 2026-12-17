// LDAP "match"와 "except" 값(RULE-001 BR-27 ~ BR-35, ips는 BR-36 ~ BR-40).
#include <vector>

#include "condition_reader.h"
#include "filter_syntax.h"
#include "utf8_text.h"
#include "value_formats.h"

namespace purplex_rules {

namespace {

constexpr std::array<std::string_view, 3> kExceptKeys = {"users", "groups", "ips"};
constexpr std::array<std::string_view, 7> kOperations = {
        "add", "delete", "modify", "modifydn", "search", "compare", "extended"};
constexpr std::array<std::string_view, 3> kScopes = {"base", "one", "subtree"};
constexpr std::string_view kStarMixed = "\"*\"는 다른 값과 함께 쓸 수 없습니다 (\"*\"만 쓰거나 키를 빼세요)";
constexpr std::string_view kEmpty = "빈 문자열은 사용할 수 없습니다";
constexpr std::string_view kEmptyCondition = "빈 문자열은 사용할 수 없습니다 (조건이 없으면 키를 빼세요)";

// 목록 조건의 비어 있지 않은 문자열 하나.
struct ListItem {
    NodeIndex node;
    std::string_view text;
    std::string_view path;
    std::uint32_t index;
};

// 목록의 문자열 항목. 목록이 없거나 "조건 없음" 표기이거나 깨졌으면 없다.
std::vector<NodeIndex> list_items(const ReadScope& scope, const Slot& slot) {
    const JsonTree& tree = scope.tree;
    if (tree.at(slot.value).type == JsonType::Null || !require_type(scope, slot, JsonType::Array)) {
        return {};
    }
    std::vector<NodeIndex> items;
    bool all_strings = true;
    bool has_star = false;
    std::size_t index = 0;
    for (NodeIndex item = first_child(slot.value); item < tree.at(slot.value).next; item = tree.at(item).next) {
        if (tree.at(item).type != JsonType::String) {
            const std::string path = element_path(slot.path, index);
            require_type(scope, Slot{item, path}, JsonType::String);
            all_strings = false;
        } else {
            has_star = has_star || tree.text(item) == "*";
        }
        items.push_back(item);
        ++index;
    }
    if (!all_strings) {
        return {};
    }
    if (has_star) {
        if (items.size() > 1) {
            scope.error(slot.value, slot.path, kStarMixed);
        }
        return {};
    }
    return items;
}

// 비어 있지 않은 모든 항목에 `each(item)`을 부른다. 빈 항목은 오류다(BR-24).
template <typename Each> void each_item(const ReadScope& scope, const Slot& slot, Each&& each) {
    std::uint32_t index = 0;
    for (const NodeIndex node : list_items(scope, slot)) {
        const std::string path = element_path(slot.path, index);
        const std::string_view text = scope.tree.text(node);
        if (text.empty()) {
            scope.error(node, path, kEmpty);
        } else {
            each(ListItem{node, text, path, index});
        }
        ++index;
    }
}

void read_plain_list(const ReadScope& scope, const Slot& slot, std::vector<std::string>& values) {
    each_item(scope, slot, [&](const ListItem& item) { values.emplace_back(item.text); });
}

void read_users(const ReadScope& scope, const Slot& slot, std::vector<std::string>& values) {
    each_item(scope, slot, [&](const ListItem& item) {
        const auto sid = canonical_sid(item.text);
        values.push_back(sid ? *sid : std::string(item.text));
    });
}

void read_operations(const ReadScope& scope, const Slot& slot, std::vector<std::string>& values) {
    each_item(scope, slot, [&](const ListItem& item) {
        std::string lowered = ascii_lower(item.text);
        if (contains_key(kOperations, lowered)) {
            values.push_back(std::move(lowered));
        } else {
            scope.error(item.node, item.path, with_value("알 수 없는 작업입니다", item.text));
        }
    });
}

void read_ips(const ReadScope& scope, const Slot& slot, std::vector<std::string>& values) {
    each_item(scope, slot, [&](const ListItem& item) {
        IpReading reading = read_ip_or_cidr(item.text);
        if (reading.problem == IpProblem::None) {
            values.push_back(std::move(reading.canonical));
        } else {
            scope.error(item.node, item.path, with_value(ip_problem_reason(reading.problem), item.text));
        }
    });
}

// BR-34: SID 문자열은 정규형으로 두고 그 밖은 조회할 계정 이름이다.
void read_groups(const ReadScope& scope, const Slot& slot, std::vector<GroupValue>& values) {
    each_item(scope, slot, [&](const ListItem& item) {
        const std::uint32_t offset = scope.tree.at(item.node).offset;
        if (std::optional<std::string> sid = canonical_sid(item.text)) {
            values.push_back(GroupValue{std::move(*sid), true, offset, item.index});
        } else {
            values.push_back(GroupValue{std::string(item.text), false, offset, item.index});
        }
    });
}

// 문자열 조건. null, "*", 오류는 없음이다(BR-24, BR-27).
std::optional<std::string> ldap_text(const ReadScope& scope, const Slot& slot) {
    if (scope.tree.at(slot.value).type == JsonType::Null || !require_type(scope, slot, JsonType::String)) {
        return std::nullopt;
    }
    const std::string_view text = scope.tree.text(slot.value);
    if (text.empty()) {
        scope.error(slot.value, slot.path, kEmptyCondition);
        return std::nullopt;
    }
    if (text == "*") {
        return std::nullopt;
    }
    return std::string(text);
}

void read_scope_value(const ReadScope& scope, const Slot& slot, LdapMatch& match) {
    const std::optional<std::string> text = ldap_text(scope, slot);
    if (!text) {
        return;
    }
    std::string lowered = ascii_lower(*text);
    if (contains_key(kScopes, lowered)) {
        match.scope = std::move(lowered);
    } else {
        scope.error(slot.value, slot.path, with_value("base, one, subtree 중 하나여야 합니다", *text));
    }
}

void read_filter(const ReadScope& scope, const Slot& slot, LdapMatch& match) {
    match.filter = ldap_text(scope, slot);
    if (match.filter && !is_search_filter(*match.filter)) {
        scope.warn(slot.value, slot.path, "검색 조건식을 해석하지 못해 글자 포함 비교로 대신합니다");
    }
}

} // namespace

void read_ldap_match(const ReadScope& scope, const Slot& slot, LdapMatch& match) {
    visit_members(scope, MemberWalk{slot, KeyRules{kLdapMatchKeys, kRpcMatchKeys}}, [&](std::string_view key, const Slot& member) {
        if (key == "operations") {
            read_operations(scope, member, match.operations);
        } else if (key == "ips") {
            read_ips(scope, member, match.ips);
        } else if (key == "users") {
            read_users(scope, member, match.users);
        } else if (key == "groups") {
            read_groups(scope, member, match.groups);
        } else if (key == "attributes") {
            read_plain_list(scope, member, match.attributes);
        } else if (key == "dn") {
            match.dn = ldap_text(scope, member);
        } else if (key == "oid") {
            match.oid = ldap_text(scope, member);
        } else if (key == "filter") {
            read_filter(scope, member, match);
        } else {
            read_scope_value(scope, member, match);
        }
    });
}

void read_ldap_except(const ReadScope& scope, const Slot& slot, LdapExcept& except) {
    visit_members(scope, MemberWalk{slot, KeyRules{kExceptKeys, {}}}, [&](std::string_view key, const Slot& member) {
        if (key == "users") {
            read_users(scope, member, except.users);
        } else if (key == "groups") {
            read_groups(scope, member, except.groups);
        } else {
            read_ips(scope, member, except.ips);
        }
    });
}

} // namespace purplex_rules
