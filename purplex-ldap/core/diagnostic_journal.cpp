#include "diagnostic_journal.h"
#include "json_line.h"
#include <cstring>

namespace purplex_ldap {
namespace {
constexpr std::size_t kDiagnosticLineBytes = 65536;

std::string diagnostic_line(const RequestEvent& event) {
    const auto expected = 512 + event.operation.size() + event.source_ip.size() + event.user.size() +
        event.dn.size() + event.filter.size() + event.action.size() + event.oid.size();
    // JSON 제어 문자 하나가 여섯 바이트로 늘어나는 경우도 상한 안에 둔다.
    if (expected > kDiagnosticLineBytes / 6) { return {}; }
    purplex_hostkit::JsonLine line(expected);
    line.text("메시지", "LDAP 요청 판정");
    line.text("작업", event.operation);
    line.text("주소", event.source_ip);
    line.text("사용자", event.user);
    line.text("DN", event.dn);
    line.text("검색 조건", event.filter);
    line.text("OID", event.oid);
    line.text("결과", event.action);
    line.signed_number("시각", event.timestamp);
    return line.finish();
}
} // namespace

void DiagnosticJournal::record(DiagnosticSettings settings, const RequestEvent& event) noexcept {
    if (!settings.enabled) { return; }
    try {
        if (settings.path.empty() || settings.path.size() > 32768) { lost_.fetch_add(1); return; }
        auto line = diagnostic_line(event);
        if (line.empty() || line.size() > kDiagnosticLineBytes) { lost_.fetch_add(1); return; }
        const auto path_bytes = static_cast<std::uint32_t>(settings.path.size());
        std::string packed(sizeof path_bytes, '\0');
        std::memcpy(packed.data(), &path_bytes, sizeof path_bytes);
        packed.append(settings.path); packed.append(line);
        if (pending_.push(packed) == purplex_hostkit::PushResult::dropped) { lost_.fetch_add(1); }
    } catch (...) { lost_.fetch_add(1); }
}

bool DiagnosticJournal::drain_one(DiagnosticOutput& output) {
    const auto* packed = pending_.front();
    if (packed == nullptr) { return false; }
    bool written = false;
    try {
        std::uint32_t path_bytes = 0;
        if (packed->size() >= sizeof path_bytes) {
            std::memcpy(&path_bytes, packed->data(), sizeof path_bytes);
            if (path_bytes <= packed->size() - sizeof path_bytes) {
                const std::string_view body(packed->data() + sizeof path_bytes, packed->size() - sizeof path_bytes);
                written = output.append(body.substr(0, path_bytes), body.substr(path_bytes));
            }
        }
    } catch (...) { written = false; }
    if (!written) { lost_.fetch_add(1); }
    pending_.pop_front();
    return true;
}

} // namespace purplex_ldap
