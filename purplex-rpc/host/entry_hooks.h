// rpcrt4.dll의 NDR 서버 진입점 6개를 찾고 겁니다(RPC-003 BR-23~BR-26, BR-45, BR-64).
#pragma once

#include <cstddef>

#include "detour_batch.h"
#include "protection_state.h"
#include "runtime_calls.h"

namespace purplex_rpc {

// 후킹 본문이 쓸 상태와 RPC 런타임 함수를 정합니다. 걸기 전에 한 번만 부르고, 걸린 뒤에는 바꾸지 않습니다.
void wire_entry_hooks(ProtectionState& state, const RuntimeCalls& calls);

// 내보내기 표에서 진입점 주소를 찾아 원래 함수 자리에 둡니다. 찾은 수를 돌려주고 건너뛴 이름은 디버그 출력에 남깁니다.
std::size_t find_entry_points(HMODULE rpcrt4);

// 찾은 진입점을 모두 한 트랜잭션에 넣습니다. 찾지 못한 자리는 DetourBatch가 건너뜁니다.
void attach_entry_points(purplex_hostkit::DetourBatch& batch, void* context);

} // namespace purplex_rpc
