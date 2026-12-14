#include "rule_reader.h"

#include <array>
#include <optional>
#include <string>
#include <unordered_map>

#include "condition_reader.h"
#include "input_limit_reader.h"
#include "read_scope.h"
#include "rule_kinds.h"
#include "time_format.h"
#include "utf8_text.h"

namespace purplex_rules {

namespace {

constexpr std::array<std::string_view, 5> kTopKeys = {"apiVersion", "kind", "metadata", "settings", "rules"};
constexpr std::array<std::string_view, 3> kMetadataKeys = {"version", "updatedAt", "description"};
constexpr std::array<std::string_view, 2> kSettingsKeys = {"debug", "inputLimits"};
constexpr std::array<std::string_view, 6> kLdapRuleKeys = {"name", "description", "action", "audit", "match", "except"};
constexpr std::array<std::string_view, 6> kRpcRuleKeys = {"name", "description", "action", "audit", "match", "verbose"};
constexpr std::array<std::string_view, 5> kFilterRuleKeys = {"name", "description", "action", "audit", "match"};
constexpr std::array<std::string_view, 1> kVerboseOnly = {"verbose"};
constexpr std::array<std::string_view, 1> kExceptOnly = {"except"};
constexpr std::array<std::string_view, 2> kExceptAndVerbose = {"except", "verbose"};
constexpr std::string_view kEmpty = "빈 문자열은 사용할 수 없습니다";

KeyRules rule_keys(std::int32_t kind) {
    if (kind == kKindLdap) {
        return KeyRules{kLdapRuleKeys, kVerboseOnly};
    }
    if (kind == kKindRpc) {
        return KeyRules{kRpcRuleKeys, kExceptOnly};
    }
    return KeyRules{kFilterRuleKeys, kExceptAndVerbose};
}

KeyRules settings_keys(std::int32_t kind) {
    return kind == kKindLdap ? KeyRules{kSettingsKeys, {}} : KeyRules{{}, kSettingsKeys};
}

bool has_line_break(std::string_view text) {
    return text.find_first_of("\n\r") != std::string_view::npos;
}

class DocumentReader {
  public:
    DocumentReader(const ReadScope& scope, RuleDocument& document) : scope_(scope), document_(document) {}

    void read() {
        visit_members(scope_, MemberWalk{Slot{0, ""}, KeyRules{kTopKeys, {}}}, [&](std::string_view key, const Slot& slot) {
            if (key == "metadata") {
                read_metadata(slot);
            } else if (key == "settings") {
                read_settings(slot);
            } else if (key == "rules") {
                read_rules(slot);
            }
        });
    }

  private:
    // null은 선택적 객체에서만 "쓰지 않음"이다(BR-20).
    bool optional_object(const Slot& slot) const {
        return scope_.tree.at(slot.value).type != JsonType::Null && require_type(scope_, slot, JsonType::Object);
    }

    std::optional<std::string_view> required_text(const Slot& slot) const {
        if (!require_type(scope_, slot, JsonType::String)) {
            return std::nullopt;
        }
        return scope_.tree.text(slot.value);
    }

    std::optional<std::string_view> non_empty_text(const Slot& slot) const {
        const std::optional<std::string_view> text = required_text(slot);
        if (text && text->empty()) {
            scope_.error(slot.value, slot.path, kEmpty);
            return std::nullopt;
        }
        return text;
    }

    void read_metadata(const Slot& slot) {
        if (!optional_object(slot)) {
            return;
        }
        visit_members(scope_, MemberWalk{slot, KeyRules{kMetadataKeys, {}}}, [&](std::string_view key, const Slot& member) {
            if (key == "description") {
                if (const auto text = required_text(member)) {
                    document_.description = std::string(*text);
                }
                return;
            }
            // 정규형은 없는 version을 null로 쓰므로(스펙 4.3) 정규화가 고정점이 되려면 null을
            // 없음으로 다시 읽어야 한다(BR-58, BR-61).
            if (key == "version" && scope_.tree.at(member.value).type == JsonType::Null) {
                return;
            }
            const std::optional<std::string_view> text = non_empty_text(member);
            if (!text) {
                return;
            }
            if (key == "version") {
                document_.version = std::string(*text);
                return;
            }
            document_.updated_at = read_rfc3339_seconds(*text);
            if (!document_.updated_at) {
                scope_.error(member.value, member.path, with_value("ISO 8601 시각 형식이 아닙니다", *text));
            }
        });
    }

    void read_settings(const Slot& slot) {
        if (!optional_object(slot)) {
            return;
        }
        visit_members(scope_, MemberWalk{slot, settings_keys(scope_.kind)}, [&](std::string_view key, const Slot& member) {
            if (key == "inputLimits") {
                // null 과 {} 는 모든 항목이 기본값인 문서와 같다(LDAP-008 BR-4).
                if (optional_object(member)) {
                    read_input_limits(scope_, member, document_.input_limits);
                }
            } else if (require_type(scope_, member, JsonType::Boolean)) {
                document_.debug = scope_.tree.at(member.value).truth;
            }
        });
    }

    void read_rules(const Slot& slot) {
        const JsonTree& tree = scope_.tree;
        document_.rules.reserve(tree.child_count(slot.value));
        for (NodeIndex item = first_child(slot.value); item < tree.at(slot.value).next; item = tree.at(item).next) {
            const std::string path = element_path("rules", document_.rules.size());
            document_.rules.emplace_back();
            read_rule(Slot{item, path}, document_.rules.back());
        }
    }

    void read_rule(const Slot& slot, RuleEntry& rule) {
        if (!require_type(scope_, slot, JsonType::Object)) {
            return;
        }
        visit_members(scope_, MemberWalk{slot, rule_keys(scope_.kind)}, [&](std::string_view key, const Slot& member) {
            read_rule_member(key, member, rule);
        });
    }

    void read_rule_member(std::string_view key, const Slot& slot, RuleEntry& rule) {
        if (key == "name") {
            read_name(slot, rule);
        } else if (key == "description") {
            if (const auto text = required_text(slot)) {
                rule.description = std::string(*text);
            }
        } else if (key == "action") {
            read_action(slot, rule);
        } else if (key == "audit") {
            read_audit(slot, rule);
        } else if (key == "verbose") {
            if (require_type(scope_, slot, JsonType::Boolean)) {
                rule.verbose = scope_.tree.at(slot.value).truth;
            }
        } else if (key == "match" && optional_object(slot)) {
            if (scope_.kind == kKindLdap) {
                read_ldap_match(scope_, slot, rule.ldap);
            } else {
                read_rpc_match(scope_, slot, rule.rpc);
            }
        } else if (key == "except" && optional_object(slot)) {
            read_ldap_except(scope_, slot, rule.except);
        }
    }

    // BR-23: 줄바꿈은 오류이고 반복은 경고만 하며 그 이름의 첫 규칙을 가리킨다.
    void read_name(const Slot& slot, RuleEntry& rule) {
        const std::optional<std::string_view> text = non_empty_text(slot);
        if (!text) {
            return;
        }
        if (has_line_break(*text)) {
            scope_.error(slot.value, slot.path, "이름에 줄바꿈을 쓸 수 없습니다");
            return;
        }
        rule.name = std::string(*text);
        const auto [first, inserted] = first_names_.emplace(*rule.name, document_.rules.size() - 1);
        if (!inserted) {
            scope_.warn(
                    slot.value,
                    slot.path,
                    "'" + shown_value(*text) + "' 이름이 rules[" + std::to_string(first->second) + "]과 겹칩니다"
            );
        }
    }

    void read_action(const Slot& slot, RuleEntry& rule) {
        const std::optional<std::string_view> text = required_text(slot);
        if (!text) {
            return;
        }
        const std::string lowered = ascii_lower(*text);
        if (lowered == "allow" || lowered == "block") {
            rule.allow = lowered == "allow";
        } else if (lowered == "deny") {
            rule.allow = false;
            scope_.warn(slot.value, slot.path, "deny를 block으로 바꿔 적용합니다");
        } else {
            scope_.error(slot.value, slot.path, with_value("allow 또는 block이어야 합니다", *text));
        }
    }

    // BR-22: boolean 또는 정확히 "on"/"off".
    void read_audit(const Slot& slot, RuleEntry& rule) {
        const JsonNode& node = scope_.tree.at(slot.value);
        const std::string_view text = node.type == JsonType::String ? scope_.tree.text(slot.value) : "";
        if (node.type == JsonType::Boolean) {
            rule.audit = node.truth;
        } else if (text == "on" || text == "off") {
            rule.audit = text == "on";
        } else {
            scope_.error(
                    slot.value,
                    slot.path,
                    with_value("true, false, \"on\", \"off\" 중 하나여야 합니다", written_value(scope_, slot.value))
            );
        }
    }

    const ReadScope& scope_;
    RuleDocument& document_;
    std::unordered_map<std::string, std::size_t> first_names_;
};

} // namespace

ReadDocument read_rule_document(const ReadInput& input) {
    ReadDocument read;
    read.document.kind = input.head.kind;
    const ReadScope scope{input.tree, input.source, input.head.kind, read.errors, read.warnings};
    DocumentReader reader(scope, read.document);
    reader.read();
    return read;
}

} // namespace purplex_rules
