#include "protection_state.h"

#include <utility>

namespace purplex_rpc {

std::string_view image_file_name(std::string_view image_path) {
    const std::size_t cut = image_path.find_last_of("\\/");
    return cut == std::string_view::npos ? image_path : image_path.substr(cut + 1);
}

ProtectionState::ProtectionState(const ProcessIdentity& identity, const purplex_hostkit::UnixClock& clock) :
    policy(readers),
    events(purplex_hostkit::EventQueueLimits{}),
    diagnostics(kDiagnosticsMaxLines, kDiagnosticsMaxBytes),
    stamper(clock),
    process{identity.process_id, std::string(image_file_name(identity.image_path))} {}

void ProtectionState::push_management(purplex_hostkit::ManagementEvent event) {
    const purplex_hostkit::EventStamp stamp = stamper.next();
    event.native_event_id = stamp.event_id;
    event.timestamp = stamp.timestamp_ms;
    event.process = process;
    push_management_lines({purplex_hostkit::build_management_line(event)});
}

void ProtectionState::push_management_lines(const std::vector<std::string>& lines) {
    for (const std::string& line : lines) {
        // 차선이 차서 버린 줄은 큐가 따로 셉니다. 여기서는 만들지 못한 줄만 셉니다.
        if (line.empty()) {
            counters.other_lost();
            continue;
        }
        if (events.push_management(line) == purplex_hostkit::PushResult::accepted) {
            management_pushed.fetch_add(1, std::memory_order_relaxed);
        }
    }
}

} // namespace purplex_rpc
