// 커널 객체와 파이프 서버의 보안 정보를 읽어 core의 신뢰 판단에 넘깁니다(RPC-003 BR-1·BR-3).
// 믿을지 정하는 규칙은 purplex-hostkit/core/trust_judgement.* 에만 있습니다.
#pragma once

#include "kernel_handles.h"
#include "trust_judgement.h"

namespace purplex_hostkit {

// 읽지 못하면 소유자가 other인 사실을 돌려주므로 어느 프로필로도 믿지 않습니다.
ObjectFacts read_object_facts(HANDLE handle);
bool trusted_kernel_object(HANDLE handle, const ObjectProfile& profile);

PipeServerFacts read_pipe_server_facts(HANDLE pipe);
bool trusted_pipe_server(HANDLE pipe, const PipeServerProfile& profile);

} // namespace purplex_hostkit
