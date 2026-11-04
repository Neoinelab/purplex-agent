// RULE-002용 테스트 지원: 요청 설명과 scenarios.md의 짧은 표기를 해석한다.
// (예: "op=search user=CORP\alice groups=[-512 deny]").
#pragma once

#include <array>
#include <cstddef>
#include <cstdint>
#include <string>
#include <vector>

#include "eval_identity.h"

namespace rules_test {

struct LdapSpec {
    std::int32_t operation = PURPLEX_RULES_LDAP_SEARCH;
    std::int32_t scope = PURPLEX_RULES_SCOPE_NONE;
    std::string ip;
    std::string user;
    std::string dn;
    std::string filter;
    std::string oid;
    std::vector<std::string> attributes;
    IdentitySpec identity;
};

struct RpcSpec {
    std::array<std::uint8_t, 16> uuid{};
    std::uint32_t opnum = 0;
    std::string ip;
    std::string protocol;
    IdentitySpec identity;
};

inline std::string trimmed(const std::string& text) {
    const std::size_t first = text.find_first_not_of(' ');
    if (first == std::string::npos) {
        return "";
    }
    return text.substr(first, text.find_last_not_of(' ') - first + 1);
}

// [...] 안이 아닌 공백에서 나눈다.
inline std::vector<std::string> split_tokens(const std::string& text) {
    std::vector<std::string> tokens;
    std::string current;
    int depth = 0;
    for (const char letter : text) {
        depth += letter == '[' ? 1 : (letter == ']' ? -1 : 0);
        if (letter == ' ' && depth == 0) {
            if (!current.empty()) {
                tokens.push_back(current);
            }
            current.clear();
        } else {
            current.push_back(letter);
        }
    }
    if (!current.empty()) {
        tokens.push_back(current);
    }
    return tokens;
}

// "[a, b]"는 {a, b}가 되고 "[]"는 아무것도 아니다.
inline std::vector<std::string> list_items(const std::string& bracketed) {
    std::vector<std::string> items;
    const std::string inner = bracketed.substr(1, bracketed.size() - 2);
    for (const std::string& part : split_on(inner, ',')) {
        if (!trimmed(part).empty()) {
            items.push_back(trimmed(part));
        }
    }
    return items;
}

inline std::uint32_t group_attributes(const std::string& modifier) {
    if (modifier == "deny") {
        return kGroupDenyOnly;
    }
    if (modifier == "off") {
        return 0;
    }
    return modifier == "enabled+deny" ? (kGroupEnabled & 0x4) | kGroupDenyOnly : kGroupEnabled;
}

// groups=[-512, -513 deny] | groups=fail | groups=none, 그리고 sidUser=-516.
inline bool apply_identity_token(const std::string& key, const std::string& value, IdentitySpec& identity) {
    if (key == "sidUser") {
        identity.user_sid = sid_from_notation(value);
    } else if (key == "groups" && value == "fail") {
        identity.mode = SupplyMode::kFail;
    } else if (key == "groups" && value == "none") {
        identity.mode = SupplyMode::kNone;
    } else if (key == "groups") {
        for (const std::string& item : list_items(value)) {
            const std::size_t space = item.find(' ');
            const std::string modifier = space == std::string::npos ? "" : item.substr(space + 1);
            identity.groups.push_back(
                    GroupSpec{sid_from_notation(item.substr(0, space)), group_attributes(modifier)}
            );
        }
    } else {
        return false;
    }
    return true;
}

inline std::int32_t operation_code(const std::string& name) {
    const char* const names[] = {"add", "delete", "modify", "modifydn", "search", "compare", "extended"};
    for (int index = 0; index < 7; ++index) {
        if (name == names[index]) {
            return index + 1;
        }
    }
    expect_that("unknown operation name " + name, false);
    return 0;
}

inline std::int32_t scope_code(const std::string& name) {
    return name == "base" ? PURPLEX_RULES_SCOPE_BASE
                          : (name == "one" ? PURPLEX_RULES_SCOPE_ONE : PURPLEX_RULES_SCOPE_SUBTREE);
}

inline LdapSpec ldap_request(const std::string& text) {
    LdapSpec spec;
    for (const std::string& token : split_tokens(text)) {
        const std::size_t equals = token.find('=');
        const std::string key = token.substr(0, equals);
        const std::string value = token.substr(equals + 1);
        if (key == "op") {
            spec.operation = operation_code(value);
        } else if (key == "scope") {
            spec.scope = scope_code(value);
        } else if (key == "ip") {
            spec.ip = value;
        } else if (key == "user") {
            spec.user = value;
        } else if (key == "dn") {
            spec.dn = value;
        } else if (key == "filter") {
            spec.filter = value;
        } else if (key == "oid") {
            spec.oid = value;
        } else if (key == "attrs") {
            spec.attributes = list_items(value);
        } else if (!apply_identity_token(key, value, spec.identity)) {
            expect_that("unknown request token " + token, false);
        }
    }
    return spec;
}

// 글 순서 8-4-4-4-12를 GUID 메모리 배치로(앞 세 필드는 리틀 엔디언).
inline std::array<std::uint8_t, 16> guid_layout(const std::string& text) {
    std::string digits;
    for (const char letter : text) {
        if (letter != '-') {
            digits.push_back(letter);
        }
    }
    const std::string raw = bytes_from_hex(digits);
    std::array<std::uint8_t, 16> out{};
    const int order[16] = {3, 2, 1, 0, 5, 4, 7, 6, 8, 9, 10, 11, 12, 13, 14, 15};
    for (std::size_t index = 0; index < 16 && raw.size() == 16; ++index) {
        out[index] = static_cast<std::uint8_t>(raw[static_cast<std::size_t>(order[index])]);
    }
    return out;
}

inline RpcSpec rpc_call(const std::string& text) {
    RpcSpec spec;
    for (const std::string& token : split_tokens(text)) {
        const std::size_t equals = token.find('=');
        const std::string key = token.substr(0, equals);
        const std::string value = token.substr(equals + 1);
        if (key == "uuid") {
            spec.uuid = guid_layout(value);
        } else if (key == "bytes") {
            const std::string raw = bytes_from_hex(value);
            for (std::size_t index = 0; index < 16 && index < raw.size(); ++index) {
                spec.uuid[index] = static_cast<std::uint8_t>(raw[index]);
            }
        } else if (key == "opnum") {
            spec.opnum = static_cast<std::uint32_t>(std::stoull(value));
        } else if (key == "ip") {
            spec.ip = value;
        } else if (key == "proto") {
            spec.protocol = value;
        } else if (!apply_identity_token(key, value, spec.identity)) {
            expect_that("unknown call token " + token, false);
        }
    }
    return spec;
}

} // namespace rules_test
