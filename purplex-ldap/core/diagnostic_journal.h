#pragma once
#include "event_line.h"
#include "event_queue.h"
#include <atomic>
#include <string_view>

namespace purplex_ldap {

struct DiagnosticSettings { bool enabled; std::string_view path; };

class DiagnosticOutput {
  public:
    virtual ~DiagnosticOutput() = default;
    virtual bool append(std::string_view path, std::string_view line) = 0;
};

class DiagnosticJournal {
  public:
    void record(DiagnosticSettings settings, const RequestEvent& event) noexcept;
    bool drain_one(DiagnosticOutput& output);
    std::size_t line_count() const { return pending_.line_count(); }
    std::uint64_t lost_count() const { return lost_.load(std::memory_order_relaxed); }
  private:
    purplex_hostkit::LineLane pending_{1024, 1048576};
    std::atomic<std::uint64_t> lost_{0};
};

} // namespace purplex_ldap
