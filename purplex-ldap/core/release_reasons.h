// DLL이 빠질 때 보내는 사유 글자. 에이전트가 이 글자로 다시 주입할지 정하므로
// 바꾸려면 contracts/ldap-event/release-reasons.fields.tsv와 에이전트의 LdapReleaseReasons를 함께 고친다.
#pragma once

namespace purplex_ldap {

inline constexpr const char* kAttachFailedReason = "후킹을 시작하지 못했습니다";
inline constexpr const char* kWorkerFaultReason = "DLL 작업 오류";
inline constexpr const char* kFinishedReason = "제거 신호 또는 DLL 작업 종료";
inline constexpr const char* kHooksLeftReason = "후킹을 10초 안에 풀지 못해 DLL을 남겨 둡니다";

} // namespace purplex_ldap
