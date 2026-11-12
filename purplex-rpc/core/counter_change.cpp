#include "counter_change.h"

namespace purplex_rpc {

namespace {

bool same_counters(const purplex_hostkit::DllCounters& left, const purplex_hostkit::DllCounters& right) {
    return left.connections_dropped == right.connections_dropped && left.events_lost == right.events_lost &&
           left.other_lost == right.other_lost && left.diagnostics_lost == right.diagnostics_lost &&
           left.faults_caught == right.faults_caught;
}

} // namespace

bool CounterChangeSchedule::check(std::int64_t now_ms, const purplex_hostkit::DllCounters& current) {
    if (!schedule_.due(now_ms)) {
        return false;
    }
    schedule_.reported(now_ms);
    if (same_counters(sent_, current)) {
        return false;
    }
    sent_ = current;
    return true;
}

} // namespace purplex_rpc
