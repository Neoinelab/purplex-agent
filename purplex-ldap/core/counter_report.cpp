#include "counter_report.h"

namespace purplex_ldap {

namespace {

std::string stamped_line(purplex_hostkit::ManagementEvent& event, purplex_hostkit::EventStamper& stamper) {
    const purplex_hostkit::EventStamp stamp = stamper.next();
    event.native_event_id = stamp.event_id;
    event.timestamp = stamp.timestamp_ms;
    return purplex_hostkit::build_management_line(event);
}

} // namespace

std::vector<std::string> build_removal_lines(
        const purplex_hostkit::DllCounters& counters,
        std::string_view reason,
        purplex_hostkit::EventStamper& stamper
) {
    purplex_hostkit::ManagementEvent report;
    report.kind = purplex_hostkit::ManagementKind::dll_counters;
    report.counters = counters;
    purplex_hostkit::ManagementEvent removal;
    removal.kind = purplex_hostkit::ManagementKind::protection_removed;
    removal.reason = std::string(reason);
    std::vector<std::string> lines;
    lines.reserve(2);
    lines.push_back(stamped_line(report, stamper));
    lines.push_back(stamped_line(removal, stamper));
    return lines;
}

} // namespace purplex_ldap
