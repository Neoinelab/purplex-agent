// 컴파일된 정책의 LDAP 조건 종류(RULE-002 3.4).
#include <array>
#include <cstdint>
#include <optional>
#include <string>
#include <string_view>
#include <vector>

#include "axis_builders.h"
#include "policy_compile.h"
#include "requester_sids.h"
#include "value_formats.h"

namespace purplex_rules {

namespace {

constexpr std::array<std::string_view, 8> kOperationCodes = {
        "", "add", "delete", "modify", "modifydn", "search", "compare", "extended"
};
constexpr std::array<std::string_view, 4> kScopeCodes = {"", "base", "one", "subtree"};

template <std::size_t Size>
std::size_t code_of(const std::array<std::string_view, Size>& names, std::string_view name) {
    for (std::size_t code = 1; code < Size; ++code) {
        if (names[code] == name) {
            return code;
        }
    }
    return 0;
}

// BR-16과 BR-24: 각각 작은 닫힌 목록이라 값마다 그것을 통과하는 전체 규칙 집합을 가진다.
class ChoiceAxisBuilder {
  public:
    explicit ChoiceAxisBuilder(std::size_t rule_count) : uses_(rule_count), listed_(8, RuleMarks(rule_count)) {}

    void add(std::uint16_t rule, std::size_t code) {
        uses_.mark(rule);
        listed_[code].mark(rule);
    }
    bool used() const {
        return uses_.any();
    }
    std::array<RuleWords, 8> finish(std::size_t words) const {
        std::array<RuleWords, 8> passing;
        const RuleWords open = uses_.unmarked(words);
        for (std::size_t code = 0; code < passing.size(); ++code) {
            passing[code] = listed_[code].marked(words);
            for (std::size_t word = 0; word < words; ++word) {
                passing[code][word] |= open[word];
            }
        }
        return passing;
    }

  private:
    RuleMarks uses_;
    std::vector<RuleMarks> listed_; // 코드별이며 0은 쓰지 않는다.
};

// BR-5: 이진 형태의 SID 문자열. 에이전트가 풀지 못한 이름은 누구와도 일치하지 않는다(FR-RULE-34).
void add_groups(ValueAxisBuilder& axis, std::uint16_t rule, const std::vector<GroupValue>& groups) {
    for (const GroupValue& group : groups) {
        const std::optional<std::string> binary = group.is_sid ? binary_sid(group.text) : std::nullopt;
        if (binary) {
            axis.add(rule, *binary);
        } else {
            axis.mark(rule);
        }
    }
}

// LDAP-007 BR-7: 모든 항목은 글자로, SID 글자인 항목은 이진 SID로도 색인한다.
class UserAxisBuilder {
  public:
    explicit UserAxisBuilder(std::size_t count) :
        text_(KeyMatch::Folded, count),
        sids_(KeyMatch::Exact, count),
        by_sid_(count) {}

    void add(std::uint16_t rule, const std::vector<std::string>& users) {
        for (const std::string& user : users) {
            text_.add(rule, user);
            const std::optional<std::string> sid = canonical_sid(user);
            const std::optional<std::string> binary = sid ? binary_sid(*sid) : std::nullopt;
            if (binary) {
                sids_.add(rule, *binary);
                by_sid_.mark(rule);
            }
        }
    }

    UserAxis finish(std::size_t words) {
        UserAxis axis;
        axis.text = text_.finish(words);
        axis.sid_used = by_sid_.any();
        axis.sids = sids_.finish(words).values;
        if (axis.sid_used) {
            axis.by_sid = by_sid_.marked(words);
            axis.kept = axis.text.open;
            for (std::size_t word = 0; word < words; ++word) {
                axis.kept[word] |= axis.by_sid[word];
            }
        }
        return axis;
    }

  private:
    ValueAxisBuilder text_;
    ValueAxisBuilder sids_;
    RuleMarks by_sid_;
};

struct LdapBuilders {
    explicit LdapBuilders(std::size_t count) :
        operations(count),
        scopes(count),
        oid(KeyMatch::Exact, count),
        users(count),
        dn(count),
        ips(count),
        attributes(KeyMatch::Folded, count),
        filter(count),
        groups(KeyMatch::Exact, count),
        with_except(count),
        except_users(count),
        except_ips(count),
        except_groups(KeyMatch::Exact, count) {}

    ChoiceAxisBuilder operations;
    ChoiceAxisBuilder scopes;
    ValueAxisBuilder oid;
    UserAxisBuilder users;
    SuffixAxisBuilder dn;
    AddressAxisBuilder ips;
    ValueAxisBuilder attributes;
    FilterAxisBuilder filter;
    ValueAxisBuilder groups;
    RuleMarks with_except;
    UserAxisBuilder except_users;
    AddressAxisBuilder except_ips;
    ValueAxisBuilder except_groups;
};

void add_match(LdapBuilders& axes, std::uint16_t rule, const RuleEntry& entry) {
    const LdapMatch& match = entry.ldap;
    for (const std::string& operation : match.operations) {
        axes.operations.add(rule, code_of(kOperationCodes, operation));
    }
    if (match.scope) {
        axes.scopes.add(rule, code_of(kScopeCodes, *match.scope));
    }
    if (match.oid) {
        axes.oid.add(rule, *match.oid);
    }
    axes.users.add(rule, match.users);
    if (match.dn) {
        axes.dn.add(rule, *match.dn);
    }
    for (const std::string& ip : match.ips) {
        axes.ips.add(rule, ip);
    }
    // BR-17 (Q4): 알 수 없는 요청 주소는 차단 쪽이다.
    if (!match.ips.empty() && !entry.allow) {
        axes.ips.match_unknown(rule);
    }
    for (const std::string& attribute : match.attributes) {
        axes.attributes.add(rule, attribute);
    }
    if (match.filter) {
        axes.filter.add(rule, *match.filter);
    }
    add_groups(axes.groups, rule, match.groups);
}

// BR-25: 알 수 없는 요청 주소는 예외를 만들지 않으므로 except_ips는 알 수 없음 집합을 갖지 않는다.
void add_except(LdapBuilders& axes, std::uint16_t rule, const LdapExcept& except) {
    if (except.empty()) {
        return;
    }
    axes.with_except.mark(rule);
    axes.except_users.add(rule, except.users);
    for (const std::string& ip : except.ips) {
        axes.except_ips.add(rule, ip);
    }
    add_groups(axes.except_groups, rule, except.groups);
}

} // namespace

void compile_ldap_axes(const RuleDocument& document, CompiledRules& rules) {
    LdapBuilders axes(document.rules.size());
    for (std::size_t index = 0; index < document.rules.size(); ++index) {
        const auto rule = static_cast<std::uint16_t>(index);
        add_match(axes, rule, document.rules[index]);
        add_except(axes, rule, document.rules[index].except);
    }
    const std::size_t words = rules.words;
    LdapAxes& out = rules.ldap;
    out.operations = axes.operations.finish(words);
    out.scope_used = axes.scopes.used();
    std::array<RuleWords, 8> scopes = axes.scopes.finish(words);
    for (std::size_t code = 0; code < out.scopes.size(); ++code) {
        out.scopes[code] = std::move(scopes[code]);
    }
    out.oid = axes.oid.finish(words);
    out.users = axes.users.finish(words);
    out.dn = axes.dn.finish(words);
    out.ips = axes.ips.finish(words);
    out.attributes = axes.attributes.finish(words);
    out.filter = axes.filter.finish(words);
    out.groups = axes.groups.finish(words);
    out.with_except = axes.with_except.marked(words);
    out.except_users = axes.except_users.finish(words);
    out.except_ips = axes.except_ips.finish(words);
    out.except_groups = axes.except_groups.finish(words);
}

} // namespace purplex_rules
