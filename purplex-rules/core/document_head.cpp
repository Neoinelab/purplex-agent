#include "document_head.h"

#include <array>
#include <string>
#include <string_view>

#include "document_limits.h"
#include "rule_kinds.h"

namespace purplex_rules {

namespace {

constexpr std::string_view kApiVersion = "purplex/v1";
constexpr std::array<std::string_view, 3> kHeadKeys = {"apiVersion", "kind", "rules"};

// 머리 키 하나의 첫 값과 뒤따르는 중복 개수.
struct HeadMember {
    bool present = false;
    NodeIndex value = 0;
    std::size_t copies = 0;
};

std::array<HeadMember, 3> find_head_members(const JsonTree& tree) {
    std::array<HeadMember, 3> members{};
    const NodeIndex root = 0;
    for (NodeIndex key = first_child(root); key < tree.at(root).next; key = tree.at(key + 1).next) {
        for (std::size_t slot = 0; slot < kHeadKeys.size(); ++slot) {
            if (tree.text(key) != kHeadKeys[slot]) {
                continue;
            }
            HeadMember& member = members[slot];
            if (member.present) {
                ++member.copies;
            } else {
                member = HeadMember{true, key + 1, 0};
            }
        }
    }
    return members;
}

std::string_view kind_mismatch(std::int32_t expected_kind) {
    switch (expected_kind) {
    case kKindLdap:
        return "LDAP 규칙 배포에는 LdapRuleSet 문서가 필요합니다";
    case kKindRpc:
        return "RPC 규칙 배포에는 RpcRuleSet 문서가 필요합니다";
    default:
        return "Windows 내장 RPC 필터 파일에는 RpcPlatformFilterSet 문서가 필요합니다";
    }
}

class HeadChecker {
  public:
    HeadChecker(const JsonTree& tree, MessageList& errors) : tree_(tree), errors_(errors) {}

    void check_api_version(const HeadMember& member) {
        if (!string_value(kHeadKeys[0], member)) {
            return;
        }
        if (tree_.text(member.value) != kApiVersion) {
            add(kHeadKeys[0], with_value("알 수 없는 형식 버전입니다", tree_.text(member.value)));
        }
    }

    std::int32_t check_kind(const HeadMember& member, std::int32_t expected_kind) {
        if (!string_value(kHeadKeys[1], member)) {
            return kKindAny;
        }
        const std::string_view written = tree_.text(member.value);
        const std::int32_t kind = kind_from_name(written);
        if (kind == kKindAny) {
            add(kHeadKeys[1], with_value("알 수 없는 문서 종류입니다", written));
        } else if (expected_kind != kKindAny && kind != expected_kind) {
            add(kHeadKeys[1], with_value(kind_mismatch(expected_kind), written));
        }
        return kind;
    }

    void check_rules(const HeadMember& member) {
        if (!present(kHeadKeys[2], member)) {
            return;
        }
        const JsonType type = tree_.at(member.value).type;
        if (type != JsonType::Array) {
            add(kHeadKeys[2], type_mismatch("배열", type));
        } else if (tree_.child_count(member.value) > kMaxRuleCount) {
            add(kHeadKeys[2],
                "규칙 수가 상한 " + std::to_string(kMaxRuleCount) + "개를 넘었습니다 (" +
                        std::to_string(tree_.child_count(member.value)) + "개)");
        }
    }

    void report_copies(std::string_view key, const HeadMember& member) {
        for (std::size_t copy = 0; copy < member.copies; ++copy) {
            add(key, "같은 객체 안에 키가 두 번 있습니다");
        }
    }

  private:
    bool present(std::string_view key, const HeadMember& member) {
        if (!member.present) {
            add(key, "필수 키가 없습니다");
        }
        return member.present;
    }

    bool string_value(std::string_view key, const HeadMember& member) {
        if (!present(key, member)) {
            return false;
        }
        const JsonType type = tree_.at(member.value).type;
        if (type != JsonType::String) {
            add(key, type_mismatch("문자열", type));
            return false;
        }
        return true;
    }

    void add(std::string_view key, std::string_view reason) {
        errors_.add(0, at_path(key, reason));
    }

    const JsonTree& tree_;
    MessageList& errors_;
};

} // namespace

DocumentHead read_document_head(const JsonTree& tree, std::int32_t expected_kind, MessageList& errors) {
    DocumentHead head;
    const JsonType top = tree.at(0).type;
    if (top != JsonType::Object) {
        errors.add(0, std::string("문서: 최상위는 JSON 객체여야 합니다 (") + type_name(top) + ")");
        return head;
    }
    const std::array<HeadMember, 3> members = find_head_members(tree);
    HeadChecker checker(tree, errors);
    checker.check_api_version(members[0]);
    checker.report_copies(kHeadKeys[0], members[0]);
    head.kind = checker.check_kind(members[1], expected_kind);
    checker.report_copies(kHeadKeys[1], members[1]);
    checker.check_rules(members[2]);
    checker.report_copies(kHeadKeys[2], members[2]);
    head.rules = members[2].value;
    return head;
}

} // namespace purplex_rules
