// 후킹 본문이 부르는 rpcrt4.dll 함수의 주소 표입니다. 가져오기 표에 넣지 않고 이름으로 찾습니다(RPC-003 BR-24, BR-29).
// 그래서 어느 함수가 없는 Windows에서도 DLL 로드 자체는 실패하지 않고, rpcrt4.dll을 직접 불러오지도 않습니다.
#pragma once

#include "kernel_handles.h"
// kernel_handles.h가 winsock2.h와 windows.h의 순서를 정하므로 그 뒤에 둡니다.
#include <rpc.h>

namespace purplex_rpc {

using ConnAddressQuery = RPC_STATUS(RPC_ENTRY*)(RPC_BINDING_HANDLE, void*, unsigned long*, unsigned long*);

struct RuntimeCalls {
    decltype(&RpcBindingServerFromClient) server_from_client = nullptr;
    decltype(&RpcBindingToStringBindingW) to_string_binding = nullptr;
    decltype(&RpcStringFreeW) free_string = nullptr;
    decltype(&RpcBindingFree) free_binding = nullptr;
    decltype(&RpcBindingInqAuthClientW) inquire_auth = nullptr;
    decltype(&RpcImpersonateClient) impersonate = nullptr;
    decltype(&RpcRevertToSelf) revert = nullptr;
    decltype(&RpcRaiseException) raise = nullptr;
    // 선택 함수입니다. 없으면 그 주소를 못 얻은 것으로 다룹니다(BR-29).
    ConnAddressQuery remote_address = nullptr;
    ConnAddressQuery local_address = nullptr;
};

// 꼭 필요한 함수가 하나라도 없으면 false입니다. 그때는 후킹하지 않습니다.
bool resolve_runtime_calls(HMODULE rpcrt4, RuntimeCalls& calls);

} // namespace purplex_rpc
