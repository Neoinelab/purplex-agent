#pragma once
#include "host_runtime.h"
#include "shared_rule_header.h"

namespace purplex_ldap {

enum class ReceiveStatus { waiting, accepted, failed };
class RuleReceiver {
  public:
    explicit RuleReceiver(HostRuntime& state) : state_(state) {}
    ReceiveStatus poll(bool first);
    void announce_initial();
    void report_receive_failure();
    DWORD wait_ms() const { return interval_ms_; }
    std::int64_t report_interval_ms() const { return report_interval_ms_; }
  private:
    bool open();
    ReceiveStatus reject(const purplex_hostkit::SharedReadResult& read, std::string reason, bool first);
    HostRuntime& state_;
    KernelResource mapping_;
    MemoryView view_;
    std::uint64_t sequence_ = 0;
    DWORD interval_ms_ = 1000;
    std::int64_t report_interval_ms_ = purplex_hostkit::kDefaultCounterReportIntervalMs;
    ManagementEvent initial_;
    std::uint64_t attempted_sequence_ = 0;
    std::uint64_t attempted_hash_ = 0;
    bool attempted_applied_ = false;
};
} // namespace purplex_ldap
