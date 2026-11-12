// RPC-001용 테스트 지원: contracts/rpc-event/<id>.fields.tsv를 읽어 이벤트 값으로 바꿉니다.
// 줄 하나는 "<키><TAB><값>"입니다. 문자열 값에서 풀어 읽는 표기는 역슬래시 두 개, n, t, u00xx 뿐입니다.
// 해시는 16자리 소문자 16진수이고 RulesetHash의 빈 값은 해시 없음입니다.
#pragma once

#include <cstdint>
#include <map>
#include <optional>
#include <sstream>
#include <string>

#include "call_event_line.h"
#include "contract_samples.h"
#include "management_line.h"

namespace rpc_test {

using FieldMap = std::map<std::string, std::string>;

inline std::string unescape_tsv(const std::string& raw) {
    std::string text;
    for (std::size_t at = 0; at < raw.size(); ++at) {
        if (raw[at] != static_cast<char>(92) || at + 1 >= raw.size()) {
            text.push_back(raw[at]);
            continue;
        }
        const char next = raw[++at];
        if (next == 'n') {
            text.push_back('\n');
        } else if (next == 't') {
            text.push_back('\t');
        } else if (next == 'u') {
            text.push_back(static_cast<char>(std::stoi(raw.substr(at + 1, 4), nullptr, 16)));
            at += 4;
        } else {
            text.push_back(next);
        }
    }
    return text;
}

// 파일 끝의 줄바꿈은 리더가 지웁니다. 값이 빈 줄은 키 뒤에 탭만 있습니다.
inline FieldMap read_fields(const std::string& id) {
    FieldMap fields;
    std::istringstream rows(contract_samples::read_text("rpc-event/" + id + ".fields.tsv"));
    std::string row;
    while (std::getline(rows, row)) {
        const std::size_t tab = row.find('\t');
        if (tab != std::string::npos) {
            fields[row.substr(0, tab)] = unescape_tsv(row.substr(tab + 1));
        }
    }
    return fields;
}

inline bool is_call(const FieldMap& fields) {
    return fields.at("Operation") == "call";
}

inline purplex_rpc::CallEvent call_from(const FieldMap& fields) {
    purplex_rpc::CallEvent event;
    event.function_name = fields.at("FunctionName");
    event.process_id = static_cast<std::uint32_t>(std::stoull(fields.at("ProcessID")));
    event.process_name = fields.at("ProcessName");
    event.protocol = fields.at("Protocol");
    event.endpoint = fields.at("Endpoint");
    event.source_address = fields.at("SourceAddress");
    event.uuid_string = fields.at("UuidString");
    event.op_num = static_cast<std::uint32_t>(std::stoull(fields.at("OpNum")));
    event.client_name = fields.at("ClientName");
    event.authn_level = static_cast<std::int32_t>(std::stoll(fields.at("AuthnLevel")));
    event.authn_svc = static_cast<std::int32_t>(std::stoll(fields.at("AuthnSvc")));
    event.src_port = fields.at("SrcPort");
    event.dest_address = fields.at("DestAddress");
    event.dst_port = fields.at("DstPort");
    event.client_sid = fields.at("ClientSID");
    event.action = fields.at("Action");
    event.matched_rule_name = fields.at("MatchedRuleName");
    if (!fields.at("RulesetHash").empty()) {
        event.ruleset_hash = std::stoull(fields.at("RulesetHash"), nullptr, 16);
    }
    event.native_event_id = std::stoull(fields.at("NativeEventId"));
    event.timestamp = std::stoll(fields.at("Timestamp"));
    return event;
}

inline purplex_hostkit::ManagementKind kind_of(const std::string& operation) {
    using purplex_hostkit::ManagementKind;
    if (operation == "protection_added") {
        return ManagementKind::protection_added;
    }
    if (operation == "protection_removed") {
        return ManagementKind::protection_removed;
    }
    if (operation == "config_updated") {
        return ManagementKind::config_updated;
    }
    if (operation == "dll_counters") {
        return ManagementKind::dll_counters;
    }
    return ManagementKind::config_rejected;
}

// 이 종류에 없는 키는 값을 읽지 않고 기본값으로 둡니다.
inline purplex_hostkit::ManagementEvent management_from(const FieldMap& fields) {
    purplex_hostkit::ManagementEvent event;
    event.kind = kind_of(fields.at("Operation"));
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
    event.reason = fields.count("Reason") != 0 ? fields.at("Reason") : std::string();
    event.native_event_id = number("NativeEventId");
    event.timestamp = static_cast<std::int64_t>(number("Timestamp"));
    event.counters = purplex_hostkit::DllCounters{
            number("ConnectionsDropped"), number("EventsLost"), number("OtherLost"),
            number("DiagnosticsLost"), number("FaultsCaught")
    };
    event.process = purplex_hostkit::ProcessStamp{
            static_cast<std::uint32_t>(number("ProcessID")), fields.at("ProcessName")
    };
    return event;
}

} // namespace rpc_test
