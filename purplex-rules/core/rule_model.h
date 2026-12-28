// 3단계 뒤의 규칙 문서: 모든 값이 이미 정규 표기이고 "조건 없음" 표기는 사라졌으므로(RULE-001 BR-27)
// 4단계와 정규 작성기는 남은 것만 본다.
#pragma once

#include <cstdint>
#include <optional>
#include <string>
#include <vector>

#include "input_limit_table.h"

namespace purplex_rules {

// LDAP 그룹: SID 문자열(이미 정규형) 또는 에이전트가 풀어야 하는 계정 이름.
struct GroupValue {
    std::string text;
    bool is_sid = false;
    std::uint32_t offset = 0; // 입력 오프셋이며 다른 경고 사이에서 SID 경고의 순서를 정한다.
    std::uint32_t index = 0;  // 쓴 목록에서의 위치이며 경고 경로의 일부다.
};

struct LdapMatch {
    std::vector<std::string> operations;
    std::vector<std::string> ips;
    std::vector<std::string> users;
    std::vector<GroupValue> groups;
    std::optional<std::string> dn;
    std::vector<std::string> attributes;
    std::optional<std::string> oid;
    std::optional<std::string> filter;
    std::optional<std::string> scope;

    bool has_target() const {
        return !users.empty() || !groups.empty() || !ips.empty();
    }
    bool empty() const {
        return operations.empty() && !has_target() && !dn && attributes.empty() && !oid && !filter && !scope;
    }
};

struct LdapExcept {
    std::vector<std::string> users;
    std::vector<GroupValue> groups;
    std::vector<std::string> ips;

    bool empty() const {
        return users.empty() && groups.empty() && ips.empty();
    }
};

// RPC sid 항목: 정규 SID 문자열 또는 에이전트가 풀어야 하는 SDDL 별칭.
struct SidValue {
    std::string text;
    bool is_alias = false;
    std::uint32_t position = 0; // 목록에 적힌 자리이며 오류 경로의 일부다.
};

struct RpcMatch {
    std::optional<std::string> uuid;
    std::vector<std::uint32_t> opnums; // 비어 있으면 조건 없음. 적힌 순서이고 중복이 없다.
    std::optional<std::string> ip;
    std::optional<std::string> protocol;
    std::vector<SidValue> sids; // 비어 있으면 조건 없음. 하나만 맞으면 된다.
    bool sid_listed = false;    // 배열로 적었으면 오류 경로에 자리가 붙는다.

    bool empty() const {
        return !uuid && opnums.empty() && !ip && !protocol && sids.empty();
    }
};

// RPC 규칙을 어느 층이 쓰는지 정한다(RPC-006 BR-1). LDAP 규칙은 언제나 dll이다.
enum class RuleTarget : std::uint8_t { Dll, Platform, Both };

struct RuleEntry {
    std::optional<std::string> name;
    std::optional<std::string> description;
    bool allow = true;
    bool audit = true;
    RuleTarget target = RuleTarget::Dll;
    LdapMatch ldap;
    LdapExcept except;
    RpcMatch rpc;
};

struct RuleDocument {
    std::int32_t kind = 0;
    std::optional<std::string> version;
    std::optional<std::int64_t> updated_at; // 문서가 썼으면 Unix 초(UTC).
    std::optional<std::string> description;
    InputLimitValues input_limits = default_input_limits(); // LDAP 만 쓴다(LDAP-008 BR-1).
    std::vector<RuleEntry> rules;
};

} // namespace purplex_rules
