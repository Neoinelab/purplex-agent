// 3단계 리더들이 공유한다: 메시지를 어디에 쓰는지와 객체 하나의 멤버를 어떻게 훑는지
// (중복, 알 수 없는 키, 다른 종류의 키, RULE-001 BR-17, BR-18).
#pragma once

#include <cstdint>
#include <span>
#include <string>
#include <string_view>
#include <unordered_set>
#include <vector>

#include "json_tree.h"
#include "rule_messages.h"

namespace purplex_rules {

struct ReadScope {
    const JsonTree& tree;
    std::string_view source; // 입력 바이트이며 컨테이너 값을 쓴 그대로 보여 줄 때 쓴다.
    std::int32_t kind;
    MessageList& errors;
    MessageList& warnings;

    void error(NodeIndex at, std::string_view path, std::string_view reason) const {
        errors.add(tree.at(at).offset, at_path(path, reason));
    }
    void warn(NodeIndex at, std::string_view path, std::string_view reason) const {
        warnings.add(tree.at(at).offset, at_path(path, reason));
    }
};

// 값 하나와 메시지에서 그것을 가리키는 경로.
struct Slot {
    NodeIndex value;
    std::string_view path;
};

// 같은 위치의 이 종류 키와, 같은 위치에서 다른 종류만 가진 키.
struct KeyRules {
    std::span<const std::string_view> own;
    std::span<const std::string_view> others;
};

// 타입 불일치를 보고하고(기대 타입은 type_name) `slot`이 다른 타입이면 false를 돌려준다.
bool require_type(const ReadScope& scope, const Slot& slot, JsonType expected);

// 사용자가 쓴 그대로의 값: 디코딩된 문자열, 숫자 토큰, 리터럴, 또는 원시 컨테이너 텍스트.
std::string written_value(const ReadScope& scope, NodeIndex value);

// 한 객체에서 본 키를 기억한다. 작은 객체는 벡터를 훑고 큰 객체는 해시 집합으로 바꿔
// 키가 많은 악의적 객체도 선형으로 유지한다.
class KeyTracker {
  public:
    // `key`를 이 객체에서 앞서 본 적이 있으면 참이다.
    bool seen_before(std::string_view key);

  private:
    std::vector<std::string_view> few_;
    std::unordered_set<std::string_view> many_;
};

std::string other_kind_reason(std::int32_t kind);
bool contains_key(std::span<const std::string_view> keys, std::string_view key);

// 훑을 객체와 거기서 허용하는 키.
struct MemberWalk {
    Slot object;
    KeyRules keys;
};

// 이 종류에 속하고 반복이 아닌 멤버마다 `on_member(key, slot)`을 부른다.
// 다른 멤버는 여기서 오류를 받으며 값은 살펴보지 않는다.
template <typename OnMember>
void visit_members(const ReadScope& scope, const MemberWalk& walk, OnMember&& on_member) {
    KeyTracker tracker;
    const JsonTree& tree = scope.tree;
    const NodeIndex object = walk.object.value;
    for (NodeIndex key = first_child(object); key < tree.at(object).next; key = tree.at(key + 1).next) {
        const std::string_view name = tree.text(key);
        const std::string path = member_path(walk.object.path, name);
        if (tracker.seen_before(name)) {
            scope.error(key, path, "같은 객체 안에 키가 두 번 있습니다");
        } else if (contains_key(walk.keys.own, name)) {
            on_member(name, Slot{key + 1, path});
        } else if (contains_key(walk.keys.others, name)) {
            scope.error(key, path, other_kind_reason(scope.kind));
        } else {
            scope.error(key, path, "알 수 없는 키입니다");
        }
    }
}

} // namespace purplex_rules
