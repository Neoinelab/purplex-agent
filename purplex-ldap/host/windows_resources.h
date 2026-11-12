// Windows 자원 래퍼는 purplex-hostkit/host/kernel_handles.h 로 옮겼습니다(RPC-003 BR-1).
// LDAP host 코드가 쓰던 이름을 그대로 쓰도록 연결만 합니다.
#pragma once
#include "kernel_handles.h"

namespace purplex_ldap {

using purplex_hostkit::KernelResource;
using purplex_hostkit::LoadedModule;
using purplex_hostkit::LocalMemory;
using purplex_hostkit::MemoryView;

} // namespace purplex_ldap
