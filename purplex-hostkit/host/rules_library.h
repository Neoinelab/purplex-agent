// purplex-rules.dll을 자기 DLL 폴더의 전체 경로로 불러오고 지연 로드 함수를 미리 연결합니다(RPC-003 BR-1·BR-66, LDAP-003 BR-2).
#pragma once

#include "kernel_handles.h"

namespace purplex_hostkit {

// 지연 로드 도우미는 이 이름을 import 표의 이름과 대소문자까지 똑같이 비교한다.
inline constexpr char kRulesDllName[] = "purplex-rules.dll";

// 이름만으로 찾으면 경로 하이재킹이 되므로 자기 DLL 폴더의 전체 경로만 쓴다. 실패하면 빈 값이다.
LoadedModule load_rules_library(HMODULE self);

// 요청 스레드가 첫 규칙 함수 호출에서 지연 로드 도우미를 돌리지 않게 작업 스레드에서 미리 연결한다.
// 함수가 없으면 도우미는 SEH 예외를 올리고 fault_barrier는 이를 잡지 않으므로 여기서 false로 바꾼다.
bool bind_rules_functions();

} // namespace purplex_hostkit
