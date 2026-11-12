// 판정 뒤 이벤트 줄과 verbose 진단 줄을 만들어 큐에 넣습니다(RPC-003 BR-49, BR-54~BR-56).
// 차단 예외와 원래 함수보다 먼저 넣습니다. 차단 예외는 돌아오지 않기 때문입니다(BR-42 6번).
#include <algorithm>
#include <array>
#include <iterator>
#include <string>

#include "binding_string.h"
#include "call_event_line.h"
#include "call_flow.h"
#include "call_input.h"
#include "caller_token.h"

namespace purplex_rpc {

namespace {

constexpr std::size_t kServerBindingUnitLimit = 4096;
constexpr std::size_t kDiagnosticLineLimit = 65536;

std::string text_of(const PurplexRulesText& text) {
    return text.data == nullptr ? std::string() : std::string(text.data, text.length);
}

// 이벤트와 진단이 함께 쓰는, 판정 뒤에만 읽는 값입니다(BR-28).
struct LateFacts {
    std::string endpoint;
    std::string dest_address;
    std::string dst_port;
    std::string client_name;
    std::int32_t authn_level = -1;
    std::int32_t authn_svc = -1;
};

LateFacts read_late_facts(CallEnvironment& env) {
    const EventExtras extras = env.event_extras();
    LateFacts facts;
    const std::string server = terminated_text(extras.server_binding, kServerBindingUnitLimit).value_or("");
    facts.endpoint.assign(split_binding(server).endpoint);
    if (extras.local_peer) {
        if (const auto local = format_peer(*extras.local_peer)) {
            facts.dest_address = local->address;
            facts.dst_port = local->port;
        }
    }
    facts.client_name = select_client_name(extras.auth).value_or("");
    facts.authn_level = extras.authn_level;
    facts.authn_svc = extras.auth.lookup_ok ? static_cast<std::int32_t>(extras.auth.service) : -1;
    return facts;
}

void append_field(std::string& line, std::string_view key, std::string_view value) {
    line += ' ';
    line += key;
    line += '=';
    line += value;
}

} // namespace

void CallFlow::record(const CallRecord& record, CallerToken& token) {
    const bool verbose =
            record.policy != nullptr && record.policy->rule_verbose(record.decision.matched_rule);
    const bool audit = record.decision.audit != 0;
    if (!audit && !verbose) {
        return;
    }
    const LateFacts late = read_late_facts(env_);
    const PurplexRulesRpcCall& call = record.input.call();
    std::array<std::uint8_t, 16> uuid{};
    std::copy(std::begin(call.interface_uuid), std::end(call.interface_uuid), uuid.begin());
    const std::string action = record.decision.action == PURPLEX_RULES_ACTION_BLOCK ? "Blocked" : "Allowed";
    const std::string rule_name =
            record.policy == nullptr ? std::string()
                                     : std::string(record.policy->rule_name(record.decision.matched_rule));
    if (audit) {
        CallEvent event;
        event.function_name.assign(record.function_name);
        event.process_id = state_.process.process_id;
        event.process_name = state_.process.process_name;
        event.protocol = text_of(call.protocol);
        event.endpoint = late.endpoint;
        event.source_address = text_of(call.client_address);
        event.uuid_string = format_uuid(uuid);
        event.op_num = call.opnum;
        event.client_name = late.client_name;
        event.authn_level = late.authn_level;
        event.authn_svc = late.authn_svc;
        event.src_port.assign(record.input.source_port());
        event.dest_address = late.dest_address;
        event.dst_port = late.dst_port;
        // SID는 기록할 때만 읽습니다. 판정 때 이미 읽었으면 다시 가장하지 않습니다(BR-35).
        event.client_sid = token.user_sid_text().value_or("");
        event.action = action;
        event.matched_rule_name = rule_name;
        if (record.policy != nullptr) {
            event.ruleset_hash = record.policy->hash();
        }
        const purplex_hostkit::EventStamp stamp = state_.stamper.next();
        event.native_event_id = stamp.event_id;
        event.timestamp = stamp.timestamp_ms;
        const std::string line = build_call_line(event);
        if (line.empty()) {
            state_.counters.other_lost();
        } else {
            state_.events.push(line);
        }
    }
    if (verbose) {
        // 토큰과 그룹, 호출 인자는 넣지 않습니다(BR-56). 진단 줄 모양은 경계 계약이 아닙니다.
        std::string line = "[purplex-rpc " + std::to_string(state_.process.process_id) + "] " + action;
        append_field(line, "function", record.function_name);
        append_field(line, "uuid", format_uuid(uuid));
        append_field(line, "opnum", std::to_string(call.opnum));
        append_field(line, "endpoint", late.endpoint);
        append_field(line, "source", text_of(call.client_address));
        append_field(line, "client", late.client_name);
        append_field(line, "authn_level", std::to_string(late.authn_level));
        append_field(line, "authn_svc", std::to_string(late.authn_svc));
        append_field(line, "rule", rule_name);
        if (line.size() > kDiagnosticLineLimit) {
            line.resize(kDiagnosticLineLimit);
        }
        if (state_.diagnostics.push(line) == purplex_hostkit::PushResult::dropped) {
            state_.counters.diagnostics_lost();
        }
    }
}

} // namespace purplex_rpc
