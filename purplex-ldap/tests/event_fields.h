// LDAP-001용 테스트 지원: contracts/ldap-event/<id>.fields.tsv를 읽어 이벤트 값으로 바꾼다.
// tsv의 줄 하나는 "<키><TAB><값>"입니다. 문자열 값의 표기는 \\ (역슬래시), \n, \t, \u00xx(제어 문자)뿐입니다.
// Attributes는 속성 이름을 | 로 이어 쓰고 빈 값은 빈 목록입니다. 해시는 16자리 소문자 16진수이고 빈 값은 없음입니다.
#pragma once

#include <cstdint>
#include <map>
#include <optional>
#include <string>
#include <vector>

#include "contract_samples.h"
#include "event_line.h"

namespace ldap_test {

using FieldMap = std::map<std::string, std::string>;

inline std::string decode_tsv_text(const std::string& raw) {
    std::string text;
    for (std::size_t index = 0; index < raw.size(); ++index) {
        if (raw[index] != '\\' || index + 1 >= raw.size()) {
            text.push_back(raw[index]);
            continue;
        }
        const char next = raw[++index];
        if (next == 'n') {
            text.push_back('\n');
        } else if (next == 't') {
            text.push_back('\t');
        } else if (next == 'u') {
            text.push_back(static_cast<char>(std::stoi(raw.substr(index + 1, 4), nullptr, 16)));
            index += 4;
        } else {
            text.push_back(next);
        }
    }
    return text;
}

// 파일 끝의 줄바꿈은 리더가 지웁니다. 마지막 줄의 값이 비어 있으면 탭으로 끝납니다.
inline FieldMap read_fields(const std::string& id) {
    FieldMap fields;
    const std::string text = contract_samples::read_text("ldap-event/" + id + ".fields.tsv");
    std::size_t from = 0;
    while (from <= text.size()) {
        const std::size_t end = text.find('\n', from);
        const std::string line = text.substr(from, end == std::string::npos ? std::string::npos : end - from);
        const std::size_t tab = line.find('\t');
        if (tab != std::string::npos) {
            fields[line.substr(0, tab)] = decode_tsv_text(line.substr(tab + 1));
        }
        if (end == std::string::npos) {
            break;
        }
        from = end + 1;
    }
    return fields;
}

inline std::optional<std::uint64_t> hash_from(const std::string& text) {
    if (text.empty()) {
        return std::nullopt;
    }
    return std::stoull(text, nullptr, 16);
}

inline std::vector<std::string> split_attributes(const std::string& text) {
    std::vector<std::string> names;
    std::size_t from = 0;
    while (!text.empty() && from <= text.size()) {
        const std::size_t bar = text.find('|', from);
        names.push_back(text.substr(from, bar == std::string::npos ? std::string::npos : bar - from));
        if (bar == std::string::npos) {
            break;
        }
        from = bar + 1;
    }
    return names;
}

inline purplex_ldap::RequestEvent request_from(const FieldMap& fields) {
    purplex_ldap::RequestEvent event;
    event.operation = fields.at("Operation");
    event.source_ip = fields.at("SourceIp");
    event.source_port = fields.at("SourcePort");
    event.user = fields.at("User");
    event.dn = fields.at("Dn");
    event.filter = fields.at("Filter");
    event.scope = fields.at("Scope");
    event.oid = fields.at("Oid");
    event.attributes = split_attributes(fields.at("Attributes"));
    event.action = fields.at("Action");
    event.new_dn = fields.at("NewDn");
    event.request_value_size = std::stoull(fields.at("RequestValueSize"));
    event.matched_rule_name = fields.at("MatchedRuleName");
    event.overrode = fields.at("Overrode") == "true";
    event.ruleset_hash = hash_from(fields.at("RulesetHash"));
    event.exempted_rule_index = std::stoll(fields.at("ExemptedRuleIndex"));
    event.exempted_rule_name = fields.at("ExemptedRuleName");
    event.input_limit = fields.at("InputLimit");
    event.native_event_id = std::stoull(fields.at("NativeEventId"));
    event.timestamp = std::stoll(fields.at("Timestamp"));
    return event;
}

inline purplex_ldap::ManagementKind management_kind_of(const std::string& operation) {
    if (operation == "protection_added") {
        return purplex_ldap::ManagementKind::protection_added;
    }
    if (operation == "protection_removed") {
        return purplex_ldap::ManagementKind::protection_removed;
    }
    if (operation == "config_updated") {
        return purplex_ldap::ManagementKind::config_updated;
    }
    if (operation == "dll_counters") {
        return purplex_ldap::ManagementKind::dll_counters;
    }
    return purplex_ldap::ManagementKind::config_rejected;
}

inline bool is_management(const FieldMap& fields) {
    const std::string& operation = fields.at("Operation");
    return operation.rfind("protection_", 0) == 0 || operation.rfind("config_", 0) == 0 || operation == "dll_counters";
}

// 이 종류에 없는 키는 값을 읽지 않고 기본값으로 둡니다.
inline purplex_ldap::ManagementEvent management_from(const FieldMap& fields) {
    purplex_ldap::ManagementEvent event;
    event.kind = management_kind_of(fields.at("Operation"));
    const auto number = [&](const char* key) {
        return fields.count(key) != 0 ? std::stoull(fields.at(key)) : 0ULL;
    };
    const auto hash = [&](const char* key) {
        return fields.count(key) != 0 ? std::stoull(fields.at(key), nullptr, 16) : 0ULL;
    };
    event.config_sequence = number("ConfigSequence");
    event.document_hash = hash("DocumentHash");
    event.ruleset_hash = hash("RulesetHash");
    event.rule_count = static_cast<std::uint32_t>(number("RuleCount"));
    event.counters = purplex_hostkit::DllCounters{
            number("ConnectionsDropped"), number("EventsLost"), number("OtherLost"), number("DiagnosticsLost"), number("FaultsCaught")};
    // 기록 없는 연결 요청 수는 LDAP 줄에만 있다(LDAP-007). 키가 없으면 값 없음으로 둔다.
    if (fields.count("UnrecordedConnections") != 0) {
        event.counters.unrecorded_connections = number("UnrecordedConnections");
    }
    event.reason = fields.count("Reason") != 0 ? fields.at("Reason") : std::string();
    event.native_event_id = number("NativeEventId");
    event.timestamp = static_cast<std::int64_t>(number("Timestamp"));
    return event;
}

} // namespace ldap_test
