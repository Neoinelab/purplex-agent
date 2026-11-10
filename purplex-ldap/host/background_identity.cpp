#include "host_runtime.h"
#include <sddl.h>
#include <array>

namespace purplex_ldap {
namespace {
std::string lookup_sid(const std::string& sid_text) {
    PSID sid = nullptr;
    if (!ConvertStringSidToSidA(sid_text.c_str(), &sid)) { return {}; }
    LocalMemory owner(sid);
    std::array<wchar_t, 1024> name{};
    std::array<wchar_t, 1024> domain{};
    DWORD name_size = static_cast<DWORD>(name.size());
    DWORD domain_size = static_cast<DWORD>(domain.size());
    SID_NAME_USE use{};
    if (!LookupAccountSidW(nullptr, sid, name.data(), &name_size, domain.data(), &domain_size, &use)) { return {}; }
    std::wstring full(domain.data());
    if (!full.empty()) { full += L'\\'; }
    full += name.data();
    return utf8_text(full);
}
} // namespace

void resolve_requester_names(HostRuntime& state) {
    while (!state.stopping.load(std::memory_order_acquire)) {
        try {
            if (const auto* sid = state.names.pending()) { state.names.complete(*sid, state.names.needs_lookup(*sid) ? lookup_sid(*sid) : std::string{}); }
            else { Sleep(100); }
        } catch (...) {
            // 조회 실패는 SID 판정을 유지한다. 다음 예약을 처리할 수 있게 항목을 끝낸다.
            state.count_lost();
            Sleep(100);
        }
    }
}
} // namespace purplex_ldap
