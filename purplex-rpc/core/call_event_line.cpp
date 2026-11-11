#include "call_event_line.h"

#include <cstddef>

#include "json_line.h"

namespace purplex_rpc {

namespace {

// 키 이름과 구두점, 숫자 값의 크기입니다. 줄 버퍼가 커지지 않을 만큼만 넉넉히 잡습니다.
constexpr std::size_t kCallLineFrame = 512;

std::size_t expected_bytes(const CallEvent& event) {
    std::size_t total = kCallLineFrame;
    for (const std::string* text :
         {&event.function_name,
          &event.process_name,
          &event.protocol,
          &event.endpoint,
          &event.source_address,
          &event.uuid_string,
          &event.client_name,
          &event.src_port,
          &event.dest_address,
          &event.dst_port,
          &event.client_sid,
          &event.action,
          &event.matched_rule_name}) {
        total += text->size();
    }
    return total;
}

} // namespace

std::string build_call_line(const CallEvent& event) {
    purplex_hostkit::JsonLine line(expected_bytes(event));
    line.text("Operation", "call");
    line.text("FunctionName", event.function_name);
    line.unsigned_number("ProcessID", event.process_id);
    line.text("ProcessName", event.process_name);
    line.text("Protocol", event.protocol);
    line.text("Endpoint", event.endpoint);
    line.text("SourceAddress", event.source_address);
    line.text("UuidString", event.uuid_string);
    line.unsigned_number("OpNum", event.op_num);
    line.text("ClientName", event.client_name);
    line.signed_number("AuthnLevel", event.authn_level);
    line.signed_number("AuthnSvc", event.authn_svc);
    line.text("SrcPort", event.src_port);
    line.text("DestAddress", event.dest_address);
    line.text("DstPort", event.dst_port);
    line.text("ClientSID", event.client_sid);
    line.text("Action", event.action);
    line.text("MatchedRuleName", event.matched_rule_name);
    if (event.ruleset_hash.has_value()) {
        line.hash("RulesetHash", *event.ruleset_hash);
    } else {
        line.no_hash("RulesetHash");
    }
    line.unsigned_number("NativeEventId", event.native_event_id);
    line.signed_number("Timestamp", event.timestamp);
    return line.finish();
}

} // namespace purplex_rpc
