#pragma once
#include "windows_resources.h"
#include "function_bindings.h"
#include "connection_directory.h"
#include "policy_document.h"
#include "quiescent_value.h"
#include "requester_names.h"
#include "event_line.h"
#include "event_queue.h"
#include "event_stamp.h"
#include "fault_barrier.h"
#include "diagnostic_journal.h"
#include <atomic>

namespace purplex_ldap {

class WindowsUnixClock : public purplex_hostkit::UnixClock {
  public:
    std::int64_t now_unix_ms() const override;
};

class HostRuntime {
  public:
    HostRuntime();
    void management(ManagementEvent event);
    void audit(RequestEvent& event);
    void diagnostic(const PolicyDocument& policy, RequestEvent& event);
    void count_lost() { extra_lost.fetch_add(1, std::memory_order_relaxed); }
    ActiveReaders readers;
    QuiescentValue<PolicyDocument> policy;
    ConnectionDirectory connections;
    RequesterNames names;
    FunctionBindings functions;
    purplex_hostkit::FaultCounter faults;
    WindowsUnixClock clock;
    purplex_hostkit::EventStamper stamps;
    purplex_hostkit::EventQueue events;
    DiagnosticJournal diagnostics;
    std::atomic<bool> ready{false};
    std::atomic<bool> stopping{false};
    std::atomic<std::uint32_t> queue_limit{65536};
    std::atomic<std::uint64_t> extra_lost{0};
    KernelResource changed;
    KernelResource unload;
    KernelResource sender_wake;
};

// 포인터는 후킹을 달기 전에 한 번 공개하고, 후킹 해제와 호출 종료 뒤에만 지운다.
HostRuntime& runtime();
void set_runtime(HostRuntime* runtime);
void transmit_events(HostRuntime& state);
void resolve_requester_names(HostRuntime& state);
void write_diagnostics(HostRuntime& state);
std::string utf8_text(std::wstring_view text);

} // namespace purplex_ldap
