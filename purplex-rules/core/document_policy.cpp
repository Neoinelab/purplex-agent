#include "document_policy.h"

#include <unordered_set>

#include "rule_kinds.h"
#include "rule_messages.h"
#include "value_formats.h"

namespace purplex_rules {

namespace {

bool has_condition(const RuleEntry& rule, std::int32_t kind) {
    return kind == kKindLdap ? !rule.ldap.empty() : !rule.rpc.empty();
}

class LookupCollector {
  public:
    void add(const std::string& value, std::int32_t kind) {
        if (seen_.insert(std::to_string(kind) + ":" + value).second) {
            entries_.push_back(LookupEntry{value, kind});
        }
    }

    // LDAP-007 BR-1: SID 글자가 아닌 users 항목은 계정 이름으로 조회한다.
    void add_users(const std::vector<std::string>& users) {
        for (const std::string& user : users) {
            if (!canonical_sid(user)) {
                add(user, kLookupUserName);
            }
        }
    }

    void add_groups(const std::vector<GroupValue>& groups) {
        for (const GroupValue& group : groups) {
            if (!group.is_sid) {
                add(group.text, kLookupAccountName);
            }
        }
    }

    void add_aliases(const std::vector<SidValue>& sids) {
        for (const SidValue& sid : sids) {
            if (sid.is_alias) {
                add(sid.text, kLookupSddlAlias);
            }
        }
    }

    std::vector<LookupEntry> take() {
        return std::move(entries_);
    }

  private:
    std::unordered_set<std::string> seen_;
    std::vector<LookupEntry> entries_;
};

} // namespace

void check_policy(const RuleDocument& document, MessageList& errors) {
    for (std::size_t index = 0; index < document.rules.size(); ++index) {
        const RuleEntry& rule = document.rules[index];
        if (!rule.allow) {
            continue;
        }
        const std::string position = "rules[" + std::to_string(index) + "]: ";
        if (!has_condition(rule, document.kind)) {
            errors.add(0, position + "조건 없는 allow 규칙은 모든 block을 무력화하므로 허용하지 않습니다");
        } else if (document.kind == kKindLdap && !rule.ldap.has_target()) {
            errors.add(0, position + "LDAP allow 규칙에는 users·groups·ips 중 하나 이상이 필요합니다");
        } else if (!rule.except.empty()) {
            const std::string except_path = element_path("rules", index) + ".except";
            errors.add(0, at_path(except_path, "except는 block 규칙에서만 사용할 수 있습니다"));
        }
    }
}

void check_enforceable_rules(const RuleDocument& document, MessageList& errors) {
    for (std::size_t index = 0; index < document.rules.size(); ++index) {
        const RuleEntry& rule = document.rules[index];
        const std::string position = "rules[" + std::to_string(index) + "]: ";
        if (rule.allow) {
            // 임시 차단(PRD FR-RULE-07). action 을 안 쓴 규칙도 allow 다.
            errors.add(0, position + "allow 규칙은 지금 사용할 수 없습니다. action을 block으로 쓰세요");
        } else if (!has_condition(rule, document.kind)) {
            errors.add(0, position + "조건 없는 block 규칙은 모든 요청을 막으므로 허용하지 않습니다");
        }
    }
}

std::vector<LookupEntry> lookup_list(const RuleDocument& document) {
    LookupCollector collector;
    for (const RuleEntry& rule : document.rules) {
        collector.add_users(rule.ldap.users);
        collector.add_groups(rule.ldap.groups);
        collector.add_users(rule.except.users);
        collector.add_groups(rule.except.groups);
        collector.add_aliases(rule.rpc.sids);
    }
    return collector.take();
}

} // namespace purplex_rules
