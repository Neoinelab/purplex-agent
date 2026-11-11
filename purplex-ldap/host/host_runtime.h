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
#include "counter_report.h"
#include <atomic>

namespace purplex_ldap {

class WindowsUnixClock : public purplex_hostkit::UnixClock {
  public:
    std::int64_t now_unix_ms() const override;
};

// 이름 캐시 만료용 단조 시계다. 벽시계 조정이 만료를 앞당기거나 미루지 않게 한다(LDAP-004 BR-18).
class WindowsTickClock : public purplex_hostkit::UnixClock {
  public:
    std::int64_t now_unix_ms() const override { return static_cast<std::int64_t>(GetTickCount64()); }
};

class HostRuntime {
  public:
    HostRuntime();
    void management(ManagementEvent event);
    // 모든 보호 해제 알림은 바로 앞에 누적 수 보고를 둔다(LDAP-004 BR-27).
    void announce_removal(std::string_view reason);
    void report_counters();
    purplex_hostkit::DllCounters counters() const;
    void audit(RequestEvent& event);
    void diagnostic(const PolicyDocument& policy, RequestEvent& event);
    void count_lost() { extra_lost.fetch_add(1, std::memory_order_relaxed); }
    ActiveReaders readers;
    QuiescentValue<PolicyDocument> policy;
    ConnectionDirectory connections;
    WindowsTickClock ticks;
    RequesterNames names;
    FunctionBindings functions;
    purplex_hostkit::FaultCounter faults;
    WindowsUnixClock clock;
    purplex_hostkit::EventStamper stamps;
    purplex_hostkit::EventQueue events;
    DiagnosticJournal diagnostics;
    std::atomic<bool> ready{false};
    std::atomic<bool> stopping{false};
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
