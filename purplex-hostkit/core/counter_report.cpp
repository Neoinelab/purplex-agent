#include "counter_report.h"

namespace purplex_hostkit {

namespace {

std::string stamped_line(ManagementEvent& event, EventStamper& stamper) {
    const EventStamp stamp = stamper.next();
    event.native_event_id = stamp.event_id;
    event.timestamp = stamp.timestamp_ms;
    return build_management_line(event);
}

} // namespace

std::vector<std::string> build_removal_lines(const RemovalReport& report, EventStamper& stamper) {
    ManagementEvent counted;
    counted.kind = ManagementKind::dll_counters;
    counted.counters = report.counters;
    counted.process = report.process;
    ManagementEvent removal;
    removal.kind = ManagementKind::protection_removed;
    removal.reason = report.reason;
    removal.process = report.process;
    std::vector<std::string> lines;
    lines.reserve(2);
    lines.push_back(stamped_line(counted, stamper));
    lines.push_back(stamped_line(removal, stamper));
    return lines;
}

std::vector<std::string>
build_removal_lines(const DllCounters& counters, std::string_view reason, EventStamper& stamper) {
    return build_removal_lines(RemovalReport{counters, std::string(reason), std::nullopt}, stamper);
}

} // namespace purplex_hostkit
