// LDAP 이벤트 줄과 관리 이벤트 줄의 형식입니다(LDAP-001 3.6, 3.7, 4.4절).
// 읽는 쪽은 에이전트의 LdapEventLineReader이고, 양쪽이 contracts/ldap-event/의 같은 예시를 읽습니다.
#pragma once

#include <cstdint>
#include <optional>
#include <string>
#include <vector>

#include "management_line.h"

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
    std::string input_limit; // 상한 초과로 막은 요청만 값이 있습니다(LDAP-004 4.1절).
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

// 형식은 LDAP·RPC가 같아야 해서 hostkit 정의를 그대로 씁니다.
using ManagementKind = purplex_hostkit::ManagementKind;
using ManagementEvent = purplex_hostkit::ManagementEvent;

// 줄 만들기도 hostkit 함수 하나를 그대로 씁니다. 래퍼를 따로 두면 ADL 때문에 호출이 모호해집니다.
// 줄이 상한을 넘으면 빈 문자열을 돌려주고, 호출자가 유실로 셉니다(BR-29).
using purplex_hostkit::build_management_line;

} // namespace purplex_ldap
