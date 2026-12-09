#include "management_line.h"

#include <cstddef>
#include <string_view>

#include "json_line.h"

namespace purplex_hostkit {

namespace {

// 키 이름과 구두점, 숫자 값의 크기입니다. 줄 버퍼가 커지지 않을 만큼만 넉넉히 잡습니다.
constexpr std::size_t kManagementLineFrame = 256;

std::string_view operation_of(ManagementKind kind) {
    switch (kind) {
    case ManagementKind::protection_added:
        return "protection_added";
    case ManagementKind::protection_removed:
        return "protection_removed";
    case ManagementKind::config_updated:
        return "config_updated";
    case ManagementKind::dll_counters:
        return "dll_counters";
    default:
        return "config_rejected";
    }
}

void write_counters(JsonLine& line, const DllCounters& counters) {
    line.unsigned_number("ConnectionsDropped", counters.connections_dropped);
    line.unsigned_number("EventsLost", counters.events_lost);
    line.unsigned_number("OtherLost", counters.other_lost);
    line.unsigned_number("DiagnosticsLost", counters.diagnostics_lost);
    line.unsigned_number("FaultsCaught", counters.faults_caught);
    if (counters.unrecorded_connections.has_value()) {
        line.unsigned_number("UnrecordedConnections", *counters.unrecorded_connections);
    }
}

void write_hash(JsonLine& line, std::string_view key, const std::optional<std::uint64_t>& value) {
    if (value.has_value()) {
        line.hash(key, *value);
    } else {
        line.no_hash(key);
    }
}

void write_body(JsonLine& line, const ManagementEvent& event) {
    if (event.kind == ManagementKind::dll_counters) {
        write_counters(line, event.counters);
        return;
    }
    if (event.kind == ManagementKind::protection_removed) {
        line.text("Reason", event.reason);
        return;
    }
    line.unsigned_number("ConfigSequence", event.config_sequence);
    write_hash(line, "DocumentHash", event.document_hash);
    if (event.kind == ManagementKind::config_rejected) {
        line.text("Reason", event.reason);
        return;
    }
    write_hash(line, "RulesetHash", event.ruleset_hash);
    line.unsigned_number("RuleCount", event.rule_count);
}

} // namespace

std::string build_management_line(const ManagementEvent& event) {
    const std::size_t process_bytes = event.process ? event.process->process_name.size() : 0;
    JsonLine line(kManagementLineFrame + event.reason.size() + process_bytes);
    line.text("Operation", operation_of(event.kind));
    line.text("User", "SYSTEM");
    line.text("Action", "Allowed");
    if (event.process) {
        line.unsigned_number("ProcessID", event.process->process_id);
        line.text("ProcessName", event.process->process_name);
    }
    write_body(line, event);
    line.unsigned_number("NativeEventId", event.native_event_id);
    line.signed_number("Timestamp", event.timestamp);
    return line.finish();
}

} // namespace purplex_hostkit
