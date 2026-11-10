#include "function_bindings.h"
#include <psapi.h>
#include <array>

namespace purplex_ldap {
bool supported_hook_build() {
#if defined(_DEBUG)
    return false;
#else
    return true;
#endif
}
namespace {
bool executable_address(HMODULE module, std::uint32_t offset, DWORD size) {
    if (offset == 0 || offset >= size) { return false; }
    MEMORY_BASIC_INFORMATION info{};
    const auto* address = reinterpret_cast<const std::byte*>(module) + offset;
    return VirtualQuery(address, &info, sizeof info) == sizeof info && info.AllocationBase == module &&
        info.State == MEM_COMMIT && (info.Protect & 0xf0) != 0 && (info.Protect & PAGE_GUARD) == 0;
}
template <class Entry> Entry entry_at(HMODULE module, std::uint32_t offset) {
    return reinterpret_cast<Entry>(reinterpret_cast<std::uintptr_t>(module) + offset);
}
} // namespace

bool bind_functions(FunctionBindings& bindings, const PurplexRulesHookOffsets& offsets) {
    const auto module = GetModuleHandleW(L"ntdsai.dll");
    MODULEINFO info{};
    if (module == nullptr || !GetModuleInformation(GetCurrentProcess(), module, &info, sizeof info)) { return false; }
    const std::array values = {offsets.add_request, offsets.del_request, offsets.modify_request, offsets.modify_dn_request,
        offsets.compare_request, offsets.search_request, offsets.extended_request, offsets.init, offsets.cleanup,
        offsets.set_security_context_atts, offsets.get_user_name_a, offsets.get_user_sid_from_current_token,
        offsets.impersonate_any_client, offsets.un_impersonate_any_client};
    for (const auto offset : values) { if (!executable_address(module, offset, info.SizeOfImage)) { return false; } }
    bindings.add = entry_at<StandardEntry>(module, offsets.add_request);
    bindings.erase = entry_at<SuffixEntry>(module, offsets.del_request);
    bindings.modify = entry_at<StandardEntry>(module, offsets.modify_request);
    bindings.rename = entry_at<SuffixEntry>(module, offsets.modify_dn_request);
    bindings.compare = entry_at<StandardEntry>(module, offsets.compare_request);
    if (offsets.search_request_version == 1) { bindings.search_one = entry_at<SearchOneEntry>(module, offsets.search_request); }
    else if (offsets.search_request_version == 2) { bindings.search_two = entry_at<SearchTwoEntry>(module, offsets.search_request); }
    else { return false; }
    if (offsets.extended_request_version == 4) { bindings.extended_four = entry_at<ExtendedFourEntry>(module, offsets.extended_request); }
    else if (offsets.extended_request_version == 5) { bindings.extended_five = entry_at<ExtendedFiveEntry>(module, offsets.extended_request); }
    else { return false; }
    bindings.connect = entry_at<ConnectionEntry>(module, offsets.init);
    bindings.disconnect = entry_at<DisconnectEntry>(module, offsets.cleanup);
    bindings.bind = entry_at<BindEntry>(module, offsets.set_security_context_atts);
    bindings.bound_name = entry_at<BoundNameEntry>(module, offsets.get_user_name_a);
    bindings.current_sid = entry_at<CurrentSidEntry>(module, offsets.get_user_sid_from_current_token);
    bindings.impersonate = entry_at<ImpersonationEntry>(module, offsets.impersonate_any_client);
    bindings.revert = entry_at<ImpersonationEntry>(module, offsets.un_impersonate_any_client);
    return true;
}
} // namespace purplex_ldap
