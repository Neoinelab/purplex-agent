// 컴파일된 정책(RULE-002 3.1): 다시 읽은 정규화 문서에서 한 번 만들고 바꾸지 않으므로
// 여러 스레드가 동시에 이것으로 결정해도 된다(BR-38). 쓰는 모든 바이트를 직접 소유한다(BR-4).
#pragma once

#include <array>
#include <cstddef>
#include <cstdint>
#include <string>
#include <vector>

#include "address_index.h"
#include "filter_tree.h"
#include "folded_text.h"
#include "input_limit_table.h"
#include "rule_bits.h"
#include "suffix_index.h"
#include "value_index.h"

namespace purplex_rules {

struct RuleFacts {
    std::string name; // 이름이 없으면 "".
    bool audit = true;
    bool verbose = false;
};

// 모든 조건 종류는 그것을 쓰지 않는 규칙을 가진다. 요청 값과 무관하게 통과한다.
struct ValueAxis {
    bool used = false;
    RuleWords open;
    ValueIndex values;
};

struct SuffixAxis {
    bool used = false;
    RuleWords open;
    SuffixIndex values;
};

struct AddressAxis {
    bool used = false;
    RuleWords open;
    AddressIndex values;
    RuleWords unknown; // 알 수 없는 요청 주소가 일치하는 규칙(BR-17, BR-28).
};

// 서로 다른 규칙 검색 필터: 파싱되면 그 트리, 되돌아가기용 접힌 텍스트(BR-33).
struct FilterValue {
    std::string text;
    std::vector<FilterNode> nodes;
    std::uint16_t root = kNoFilterNode;
    FoldedPattern pattern;
    RuleSet rules;

    FilterTree tree() const noexcept {
        return FilterTree{text, nodes.data(), root, static_cast<std::uint16_t>(nodes.size())};
    }
};

struct FilterAxis {
    bool used = false;
    RuleWords open;
    std::vector<FilterValue> values;
};

// RPC `protocol`: 요청 텍스트에서 찾는 서로 다른 규칙 값(BR-29).
struct PatternValue {
    FoldedPattern pattern;
    RuleSet rules;
};

struct PatternAxis {
    bool used = false;
    RuleWords open;
    std::vector<PatternValue> values;
};

// users·except.users(LDAP-007 BR-7): 사용자 글자로 맞거나, SID 항목이면 요청자 SID로도 맞는다.
struct UserAxis {
    ValueAxis text; // 모든 항목을 대소문자 무시 글자로 비교한다(BR-11).
    bool sid_used = false;
    RuleWords by_sid; // SID 항목이 하나라도 있는 규칙. 글자로 못 맞아도 SID 비교까지 남는다.
    RuleWords kept;   // 글자 비교에서 늘 남는 규칙: users를 쓰지 않거나 SID 항목이 있는 규칙.
    ValueIndex sids;  // 이진 SID -> 그 SID 항목을 가진 규칙.
};

struct LdapAxes {
    std::array<RuleWords, 8> operations; // [operation]: 그것을 통과하는 규칙(열린 규칙 포함).
    bool scope_used = false;
    std::array<RuleWords, 4> scopes; // [scope]: 그것을 통과하는 규칙.
    ValueAxis oid;
    UserAxis users;
    SuffixAxis dn;
    AddressAxis ips;
    ValueAxis attributes;
    FilterAxis filter;
    ValueAxis groups;
    RuleWords with_except;
    UserAxis except_users;
    AddressAxis except_ips;
    ValueAxis except_groups;
};

// 0 ~ 65535 opnum을 색인하는 두 바이트이며 리틀엔디언이다.
inline std::array<char, 2> opnum_key(std::uint32_t opnum) noexcept {
    return {static_cast<char>(opnum & 0xFF), static_cast<char>((opnum >> 8) & 0xFF)};
}

struct RpcAxes {
    ValueAxis uuid;
    ValueAxis opnum;
    AddressAxis ip;
    PatternAxis protocol;
    ValueAxis sid;
};

struct CompiledRules {
    std::int32_t kind = 0;
    bool debug = false;
    InputLimitValues input_limits = default_input_limits(); // LDAP 유효 상한(LDAP-008 BR-15).
    std::uint64_t hash = 0;
    std::size_t words = 0;
    std::vector<RuleFacts> rules;
    RuleWords allow;
    RuleWords block;
    LdapAxes ldap;
    RpcAxes rpc;
};

} // namespace purplex_rules

// purplex_rules.h의 불투명 C 타입.
struct PurplexRulesPolicy {
    purplex_rules::CompiledRules rules;
};
