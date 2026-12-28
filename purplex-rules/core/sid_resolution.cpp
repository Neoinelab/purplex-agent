#include "sid_resolution.h"

#include <algorithm>
#include <optional>
#include <string>
#include <unordered_set>
#include <vector>

#include "value_formats.h"

namespace purplex_rules {

namespace {

struct GroupList {
    const std::vector<GroupValue>& groups;
    std::string path;
};

void warn_unresolved(const GroupList& list, const NormalizeContext& context, MessageList& warnings) {
    for (const GroupValue& group : list.groups) {
        if (group.is_sid || context.sids.contains(group.text)) {
            continue;
        }
        warnings.add(
                group.offset,
                list.path + "[" + std::to_string(group.index) + "]: " +
                        with_value("그룹 이름을 SID로 바꾸지 못해 아무에게도 맞지 않습니다", group.text)
        );
    }
}

} // namespace

std::string_view resolved_group(const GroupValue& group, const NormalizeContext& context) {
    if (group.is_sid) {
        return group.text;
    }
    const auto found = context.sids.find(group.text);
    return found != context.sids.end() ? std::string_view(found->second) : std::string_view(group.text);
}

std::vector<std::string_view> resolved_users(const std::vector<std::string>& users, const NormalizeContext& context) {
    std::vector<std::string_view> written;
    for (const std::string& user : users) {
        const auto found = context.sids.find(user);
        const std::string_view sid = canonical_sid(user) ? std::string_view(user)
            : found == context.sids.end() ? std::string_view{} : std::string_view(found->second);
        if (!sid.empty() && std::find(written.begin(), written.end(), sid) == written.end()) {
            written.push_back(sid);
        }
    }
    return written;
}

std::vector<std::string_view> resolved_sids(
        const RpcMatch& match, std::size_t rule, const NormalizeContext& context, MessageList& errors
) {
    std::vector<std::string_view> written;
    // 문서 1MB에는 SID가 수만 개 들어가므로 앞 항목을 매번 훑지 않는다.
    std::unordered_set<std::string_view> seen;
    for (const SidValue& value : match.sids) {
        std::string_view sid = value.text;
        if (value.is_alias) {
            const auto found = context.sids.find(value.text);
            if (found == context.sids.end()) {
                std::string path = element_path("rules", rule) + ".match.sid";
                if (match.sid_listed) {
                    path = element_path(path, value.position);
                }
                errors.add(0, at_path(path, with_value("SID로 바꾸지 못했습니다", value.text)));
                continue;
            }
            sid = found->second;
        }
        if (seen.insert(sid).second) {
            written.push_back(sid);
        }
    }
    return written;
}

void check_resolved_users(const RuleDocument& document, const NormalizeContext& context, MessageList& errors) {
    for (std::size_t index = 0; index < document.rules.size(); ++index) {
        const auto& rule = document.rules[index];
        const std::string path = "rules[" + std::to_string(index) + "]";
        const auto check = [&](const std::vector<std::string>& users, std::string_view section) {
            for (std::size_t at = 0; at < users.size(); ++at) {
                if (!canonical_sid(users[at]) && !context.sids.contains(users[at])) {
                    errors.add(0, path + std::string(section) + ".users[" + std::to_string(at) + "]: " +
                        with_value("사용자 이름을 SID로 바꾸지 못했습니다", users[at]));
                }
            }
        };
        check(rule.ldap.users, ".match");
        check(rule.except.users, ".except");
    }
}

void add_unresolved_group_warnings(
        const RuleDocument& document, const NormalizeContext& context, MessageList& warnings
) {
    for (std::size_t index = 0; index < document.rules.size(); ++index) {
        const RuleEntry& rule = document.rules[index];
        const std::string path = "rules[" + std::to_string(index) + "]";
        const GroupList match{rule.ldap.groups, path + ".match.groups"};
        const GroupList except{rule.except.groups, path + ".except.groups"};
        // match와 except는 별개 객체라 한 목록은 입력에서 다른 목록보다 온전히 앞에 있다.
        const bool except_first = !match.groups.empty() && !except.groups.empty() &&
                                  except.groups.front().offset < match.groups.front().offset;
        warn_unresolved(except_first ? except : match, context, warnings);
        warn_unresolved(except_first ? match : except, context, warnings);
    }
}

} // namespace purplex_rules
