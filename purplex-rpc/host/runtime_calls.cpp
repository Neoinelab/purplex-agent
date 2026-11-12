#include "runtime_calls.h"

namespace purplex_rpc {

namespace {

template <class Function> bool find_export(HMODULE module, const char* name, Function& slot) {
    slot = reinterpret_cast<Function>(GetProcAddress(module, name));
    return slot != nullptr;
}

} // namespace

bool resolve_runtime_calls(HMODULE rpcrt4, RuntimeCalls& calls) {
    if (rpcrt4 == nullptr) {
        return false;
    }
    find_export(rpcrt4, "I_RpcServerInqRemoteConnAddress", calls.remote_address);
    find_export(rpcrt4, "I_RpcServerInqLocalConnAddress", calls.local_address);
    return find_export(rpcrt4, "RpcBindingServerFromClient", calls.server_from_client) &&
           find_export(rpcrt4, "RpcBindingToStringBindingW", calls.to_string_binding) &&
           find_export(rpcrt4, "RpcStringFreeW", calls.free_string) &&
           find_export(rpcrt4, "RpcBindingFree", calls.free_binding) &&
           find_export(rpcrt4, "RpcBindingInqAuthClientW", calls.inquire_auth) &&
           find_export(rpcrt4, "RpcImpersonateClient", calls.impersonate) &&
           find_export(rpcrt4, "RpcRevertToSelf", calls.revert) &&
           find_export(rpcrt4, "RpcRaiseException", calls.raise);
}

} // namespace purplex_rpc
