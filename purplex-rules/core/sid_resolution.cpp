#include "sid_resolution.h"

#include <string>
#include <vector>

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
