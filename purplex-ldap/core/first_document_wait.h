// 첫 후킹 설정 문서 대기 값(LDAP-003 BR-3, BR-36). host가 이 값으로 기다리고 시험과 예시 파일이 같은 값을 본다.
#pragma once

#include <cstdint>

namespace purplex_ldap {

inline constexpr std::int64_t kFirstDocumentWaitMs = 10000;
inline constexpr std::int64_t kFirstDocumentPollMs = 50;
// 에이전트가 이 글자를 time_over로 읽으므로 바꾸려면 PORTAL-004 BR-51과 예시 파일을 함께 고친다.
inline constexpr const char* kFirstDocumentTimeoutReason = "첫 후킹 설정 문서 대기 시간 초과 (10초)";

} // namespace purplex_ldap
