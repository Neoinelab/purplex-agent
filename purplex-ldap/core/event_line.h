// LDAP 이벤트 줄과 관리 이벤트 줄의 형식입니다(LDAP-001 3.6, 3.7, 4.4절).
// 읽는 쪽은 에이전트의 LdapEventLineReader이고, 양쪽이 contracts/ldap-event/의 같은 예시를 읽습니다.
#pragma once

#include <cstdint>
#include <optional>
#include <string>
#include <vector>

namespace purplex_ldap {

struct RequestEvent {
    std::string operation;
    std::string source_ip;
    std::string source_port;
    std::string user;
    std::string dn;
    std::string filter;
    std::string scope;
    std::string oid;
    std::vector<std::string> attributes;
    std::string action;
    std::string new_dn;
    std::uint64_t request_value_size = 0;
    std::string matched_rule_name;
    bool overrode = false;
    std::optional<std::uint64_t> ruleset_hash;
    std::string matched_rule_json;
    std::int64_t exempted_rule_index = -1;
    std::string exempted_rule_name;
    std::uint64_t native_event_id = 0;
    std::int64_t timestamp = 0;
};

enum class LineStatus {
    built,
    dropped
};

struct LineResult {
    LineStatus status = LineStatus::dropped;
    std::string line; // dropped면 빈 문자열입니다. 호출자가 유실 수를 셉니다.
};

// 끝에 줄바꿈이 붙은 한 줄을 만듭니다. 속성이 1,025개 이상이거나 줄이 상한을 넘으면 버림입니다.
LineResult build_request_line(const RequestEvent& event);

enum class ManagementKind {
    protection_added,
    protection_removed,
    config_updated,
    config_rejected
};

struct ManagementEvent {
    ManagementKind kind = ManagementKind::protection_added;
    std::uint64_t config_sequence = 0;
    std::uint64_t document_hash = 0;
    std::uint64_t ruleset_hash = 0;
    std::uint32_t rule_count = 0;
    std::string reason;
    std::uint64_t native_event_id = 0;
    std::int64_t timestamp = 0;
};

// 종류별로 정해진 키만 씁니다. User와 Action은 고정 값입니다(BR-30).
// 줄이 상한을 넘으면 빈 문자열을 돌려주고, 호출자가 유실로 셉니다(BR-29).
std::string build_management_line(const ManagementEvent& event);

} // namespace purplex_ldap
