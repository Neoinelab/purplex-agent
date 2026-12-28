// RpcRuleSet의 "target"(RPC-006 BR-1 ~ BR-5)과 "match" 값(RULE-001 BR-30, BR-41 ~ BR-46).
#include <bitset>

#include "condition_reader.h"
#include "document_limits.h"
#include "rule_kinds.h"
#include "utf8_text.h"
#include "value_formats.h"

namespace purplex_rules {

namespace {

// Windows 층이 받는 protocol 값이다.
constexpr std::array<std::string_view, 5> kPlatformProtocols = {
        "ncacn_ip_tcp", "ncacn_np", "ncacn_http", "ncalrpc", "remote"};

bool has_space(std::string_view text) {
    return text.find_first_of(" \t\n\r") != std::string_view::npos;
}

// 문자열 값 하나. BR-24, BR-30, BR-43의 모든 오류는 없음이다.
std::optional<std::string_view> rpc_value(const ReadScope& scope, const Slot& slot) {
    if (!require_type(scope, slot, JsonType::String)) {
        return std::nullopt;
    }
    const std::string_view text = scope.tree.text(slot.value);
    if (text.empty()) {
        scope.error(slot.value, slot.path, "빈 문자열은 사용할 수 없습니다 (조건이 없으면 키를 빼세요)");
    } else if (text == "*") {
        scope.error(slot.value, slot.path, "RPC 조건에는 \"*\"를 쓸 수 없습니다 (조건이 없으면 키를 빼세요)");
    } else if (has_space(text)) {
        scope.error(slot.value, slot.path, with_value("값 안에 공백을 쓸 수 없습니다", text));
    } else {
        return text;
    }
    return std::nullopt;
}

// 문자열 조건. 조건 자리의 null은 "조건 없음"이다.
std::optional<std::string_view> rpc_text(const ReadScope& scope, const Slot& slot) {
    if (scope.tree.at(slot.value).type == JsonType::Null) {
        return std::nullopt;
    }
    return rpc_value(scope, slot);
}

void read_uuid(const ReadScope& scope, const Slot& slot, RpcMatch& match) {
    if (const std::optional<std::string_view> text = rpc_text(scope, slot)) {
        match.uuid = canonical_uuid(*text);
        if (!match.uuid) {
            scope.error(slot.value, slot.path, "UUID 형식이 아닙니다");
        }
    }
}

void read_ip(const ReadScope& scope, const Slot& slot, RpcMatch& match) {
    if (const std::optional<std::string_view> text = rpc_text(scope, slot)) {
        IpReading reading = read_ip_or_cidr(*text);
        if (reading.problem == IpProblem::None) {
            match.ip = std::move(reading.canonical);
        } else {
            scope.error(slot.value, slot.path, with_value(ip_problem_reason(reading.problem), *text));
        }
    }
}

std::optional<RuleTarget> target_from(std::string_view text) {
    const std::string lowered = ascii_lower(text);
    if (lowered == "dll") {
        return RuleTarget::Dll;
    }
    if (lowered == "platform") {
        return RuleTarget::Platform;
    }
    if (lowered == "both") {
        return RuleTarget::Both;
    }
    return std::nullopt;
}

void read_protocol(const ReadScope& scope, const Slot& slot, RuleEntry& rule) {
    const std::optional<std::string_view> text = rpc_text(scope, slot);
    if (!text) {
        return;
    }
    std::string lowered = ascii_lower(*text);
    if (rule.target != RuleTarget::Dll && !contains_key(kPlatformProtocols, lowered)) {
        scope.error(
                slot.value,
                slot.path,
                with_value("ncacn_ip_tcp, ncacn_np, ncacn_http, ncalrpc, remote 중 하나여야 합니다", *text)
        );
        return;
    }
    // BR-5: DLL은 호출의 프로토콜 이름에서 값을 찾으므로 remote는 어떤 호출에도 맞지 않는다.
    if (rule.target == RuleTarget::Both && lowered == "remote") {
        scope.error(slot.value, slot.path, "target이 both인 규칙에는 remote를 쓸 수 없습니다 (platform으로 쓰세요)");
        return;
    }
    rule.rpc.protocol = std::move(lowered);
}

// 목록을 받는 조건마다 다른 것은 Windows 대상 규칙의 상한과 오류 문구의 이름뿐이다.
struct ListLimit {
    std::size_t platform_items;
    std::string_view counted; // 조사까지 적는다.
};

// 배열 값의 항목 노드이다. 비었거나 상한을 넘으면 오류를 내고 빈 목록을 돌려준다.
std::vector<NodeIndex> listed_items(const ReadScope& scope, const Slot& slot, RuleTarget target, const ListLimit& limit) {
    std::vector<NodeIndex> items;
    for (NodeIndex item = first_child(slot.value); item < scope.tree.at(slot.value).next;
         item = scope.tree.at(item).next) {
        items.push_back(item);
    }
    // 빈 목록을 "조건 없음"으로 보면 목록을 비운 block 규칙이 더 넓게 막는다(RPC-007 BR-3, RPC-008 BR-3).
    if (items.empty()) {
        scope.error(slot.value, slot.path, "빈 배열은 사용할 수 없습니다 (조건이 없으면 키를 빼세요)");
    } else if (target != RuleTarget::Dll && items.size() > limit.platform_items) {
        scope.error(
                slot.value,
                slot.path,
                "Windows 필터로 옮기는 규칙에는 " + std::string(limit.counted) + " " +
                        std::to_string(limit.platform_items) + "개까지 쓸 수 있습니다 (" +
                        std::to_string(items.size()) + "개)"
        );
        items.clear();
    }
    return items;
}

// 정수 하나 또는 배열 항목 하나. 틀리면 오류를 내고 없음이다.
std::optional<std::uint32_t> opnum_value(const ReadScope& scope, const Slot& slot) {
    const JsonType type = scope.tree.at(slot.value).type;
    if (type != JsonType::Number) {
        scope.error(slot.value, slot.path, type_mismatch("정수", type));
        return std::nullopt;
    }
    const std::string_view token = scope.tree.text(slot.value);
    const OpnumReading reading = read_opnum(token);
    if (reading.problem == OpnumProblem::NotInteger) {
        scope.error(slot.value, slot.path, with_value("정수가 아닙니다", token));
    } else if (reading.problem == OpnumProblem::OutOfRange) {
        scope.error(slot.value, slot.path, with_value("0~65535 범위를 벗어났습니다", token));
    } else {
        return reading.value;
    }
    return std::nullopt;
}

void read_opnum_list(const ReadScope& scope, const Slot& slot, RuleEntry& rule) {
    const std::vector<NodeIndex> items =
            listed_items(scope, slot, rule.target, ListLimit{kMaxPlatformOpnums, "opnum을"});
    // dll 규칙은 항목 수에 상한이 없으므로 값(65536가지)마다 한 비트로 중복을 거른다.
    std::bitset<65536> seen;
    for (std::size_t position = 0; position < items.size(); ++position) {
        const std::string path = element_path(slot.path, position);
        const std::optional<std::uint32_t> value = opnum_value(scope, Slot{items[position], path});
        if (value && !seen.test(*value)) {
            seen.set(*value);
            rule.rpc.opnums.push_back(*value);
        }
    }
}

void read_opnum_condition(const ReadScope& scope, const Slot& slot, RuleEntry& rule) {
    const JsonType type = scope.tree.at(slot.value).type;
    if (type == JsonType::Number) {
        if (const std::optional<std::uint32_t> value = opnum_value(scope, slot)) {
            rule.rpc.opnums.push_back(*value);
        }
    } else if (type == JsonType::Array) {
        read_opnum_list(scope, slot, rule);
    } else if (type != JsonType::Null) {
        scope.error(slot.value, slot.path, type_mismatch("정수 또는 배열", type));
    }
}

void add_sid(const ReadScope& scope, const Slot& slot, std::uint32_t position, RpcMatch& match) {
    const std::optional<std::string_view> text = rpc_value(scope, slot);
    if (!text) {
        return;
    }
    if (std::optional<std::string> sid = canonical_sid(*text)) {
        match.sids.push_back(SidValue{std::move(*sid), false, position});
    } else if (is_sddl_alias(*text)) {
        match.sids.push_back(SidValue{std::string(*text), true, position});
    } else {
        scope.error(slot.value, slot.path, with_value("SID 문자열이나 알려진 SDDL 별칭이 아닙니다", *text));
    }
}

void read_sid_list(const ReadScope& scope, const Slot& slot, RuleEntry& rule) {
    const std::vector<NodeIndex> items =
            listed_items(scope, slot, rule.target, ListLimit{kMaxPlatformSids, "SID를"});
    if (items.empty()) {
        return;
    }
    rule.rpc.sid_listed = true;
    for (std::size_t position = 0; position < items.size(); ++position) {
        const std::string path = element_path(slot.path, position);
        add_sid(scope, Slot{items[position], path}, static_cast<std::uint32_t>(position), rule.rpc);
    }
}

void read_sid(const ReadScope& scope, const Slot& slot, RuleEntry& rule) {
    const JsonType type = scope.tree.at(slot.value).type;
    if (type == JsonType::String) {
        add_sid(scope, slot, 0, rule.rpc);
    } else if (type == JsonType::Array) {
        read_sid_list(scope, slot, rule);
    } else if (type != JsonType::Null) {
        scope.error(slot.value, slot.path, type_mismatch("문자열 또는 배열", type));
    }
}

} // namespace

RuleTarget peek_rule_target(const JsonTree& tree, NodeIndex rule) {
    for (NodeIndex key = first_child(rule); key < tree.at(rule).next; key = tree.at(key + 1).next) {
        if (tree.text(key) != "target") {
            continue;
        }
        // 키가 겹치면 visit_members처럼 첫 값만 본다.
        if (tree.at(key + 1).type != JsonType::String) {
            break;
        }
        return target_from(tree.text(key + 1)).value_or(RuleTarget::Dll);
    }
    return RuleTarget::Dll;
}

void check_rule_target(const ReadScope& scope, const Slot& slot) {
    if (!require_type(scope, slot, JsonType::String)) {
        return;
    }
    const std::string_view text = scope.tree.text(slot.value);
    if (!target_from(text)) {
        scope.error(slot.value, slot.path, with_value("dll, platform, both 중 하나여야 합니다", text));
    }
}

void read_rpc_match(const ReadScope& scope, const Slot& slot, RuleEntry& rule) {
    RpcMatch& match = rule.rpc;
    const MemberWalk walk{slot, KeyRules{kRpcMatchKeys, kLdapMatchKeys}};
    visit_members(scope, walk, [&](std::string_view key, const Slot& member) {
        if (key == "uuid") {
            read_uuid(scope, member, match);
        } else if (key == "opnum") {
            read_opnum_condition(scope, member, rule);
        } else if (key == "ip") {
            read_ip(scope, member, match);
        } else if (key == "protocol") {
            read_protocol(scope, member, rule);
        } else {
            read_sid(scope, member, rule);
        }
    });
}

} // namespace purplex_rules
