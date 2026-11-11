#include "host_runtime.h"
#include <stdexcept>
#include <utility>

namespace purplex_ldap {
namespace { std::atomic<HostRuntime*> kRuntime{nullptr}; }

HostRuntime& runtime() { return *kRuntime.load(std::memory_order_acquire); }
void set_runtime(HostRuntime* state) { kRuntime.store(state, std::memory_order_release); }

std::int64_t WindowsUnixClock::now_unix_ms() const {
    FILETIME time{};
    GetSystemTimeAsFileTime(&time);
    ULARGE_INTEGER value{};
    value.LowPart = time.dwLowDateTime; value.HighPart = time.dwHighDateTime;
    return static_cast<std::int64_t>(value.QuadPart / 10000 - 11644473600000ULL);
}
HostRuntime::HostRuntime() : policy(readers), names(readers, ticks), stamps(clock), events(purplex_hostkit::EventQueueLimits{}) {
    sender_wake.reset(CreateEventW(nullptr, FALSE, FALSE, nullptr));
    if (!sender_wake) { throw std::runtime_error("이벤트 전송 깨우기를 준비하지 못했습니다"); }
}

void HostRuntime::management(ManagementEvent event) {
    const auto stamp = stamps.next();
    event.native_event_id = stamp.event_id;
    event.timestamp = stamp.timestamp_ms;
    const auto line = build_management_line(event);
    if (line.empty()) { count_lost(); }
    else { events.push_management(line); SetEvent(sender_wake.get()); }
}
void HostRuntime::announce_removal(std::string_view reason) {
    for (const auto& line : build_removal_lines(counters(), reason, stamps)) {
        if (line.empty()) { count_lost(); }
        else { events.push_management(line); }
    }
    SetEvent(sender_wake.get());
}
void HostRuntime::report_counters() {
    ManagementEvent event;
    event.kind = ManagementKind::dll_counters;
    event.counters = counters();
    management(std::move(event));
}
// 관리 줄 유실은 일반 이벤트 유실과 섞지 않고 그 밖의 유실로 센다(LDAP-004 BR-26).
purplex_hostkit::DllCounters HostRuntime::counters() const {
    return {connections.dropped_count(), events.general_lost_count(),
        extra_lost.load(std::memory_order_relaxed) + events.management_lost_count(), diagnostics.lost_count(), faults.caught()};
}
void HostRuntime::audit(RequestEvent& event) {
    if (!ready.load(std::memory_order_acquire)) { return; }
    const auto stamp = stamps.next();
    event.native_event_id = stamp.event_id;
    event.timestamp = stamp.timestamp_ms;
    // 줄 수 설정값을 넘은 줄은 큐가 버리고 일반 유실(EventsLost)로 센다(LDAP-004 BR-26).
    const auto line = build_request_line(event);
    if (line.status == LineStatus::built) { events.push(line.line); }
    else { count_lost(); }
}

void HostRuntime::diagnostic(const PolicyDocument& document, RequestEvent& event) {
    if (!document.debug) { return; }
    const auto* path = purplex_rules_hook_config_log_path(document.config.get());
    event.timestamp = clock.now_unix_ms();
    diagnostics.record({document.debug, path == nullptr ? std::string_view{} : std::string_view(path)}, event);
}

std::string utf8_text(std::wstring_view text) {
    if (text.empty()) { return {}; }
    if (text.size() > 524288) { throw std::runtime_error("요청 문자열 상한 초과"); }
    const auto length = WideCharToMultiByte(CP_UTF8, WC_ERR_INVALID_CHARS, text.data(), static_cast<int>(text.size()), nullptr, 0, nullptr, nullptr);
    if (length == 0) { throw std::runtime_error("사용자 이름 인코딩 오류"); }
    std::string result(static_cast<std::size_t>(length), '\0');
    if (WideCharToMultiByte(CP_UTF8, WC_ERR_INVALID_CHARS, text.data(), static_cast<int>(text.size()), result.data(), length, nullptr, nullptr) == 0) {
        throw std::runtime_error("사용자 이름 인코딩 오류");
    }
    return result;
}
} // namespace purplex_ldap
