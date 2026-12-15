# DIAG-001 에이전트 debug 모드로 DLL 진단 기록 켜기

상태: implemented

**쉽게 말하면**: 규칙 파일의 `settings.debug`와 규칙별 `verbose`를 없앱니다. 대신 에이전트의 로그 수준이 `Debug`이면 LDAP·RPC DLL이 진단 기록을 남깁니다. 진단을 켜려고 규칙 파일을 고치지 않아도 됩니다.

- 배경: 사용자 지시(2026-12-15). "debug나 verbose 옵션보다는 agent가 debug 모드로 동작하면 debug 로그가 기록되도록 한다."
- 관련 기준 문서: PRD 5.3절, FR-LOG-03, `docs/dev/rule-format.md`

## 1. 목표 / 범위 밖

목표는 진단 기록을 켜는 곳을 에이전트 로그 수준 하나로 모으는 것입니다. 진단 기록의 내용과 저장 위치는 바꾸지 않습니다. RPC `except`는 범위 밖입니다.

## 2. 용어

- **debug 모드**: 에이전트의 지금 로그 수준이 `Debug`인 상태입니다. 설정 `LogLevel`이나 포털의 `log_level_change`로 바뀝니다.
- **진단 표시**: 규칙 공유 메모리 머리말에 에이전트가 적는 4바이트 값입니다. 1이면 켬, 그 밖은 끔입니다.

## 3. 동작 규칙

- BR-1: 규칙 검증은 `settings.debug`와 RPC 규칙의 `verbose`를 지금처럼 받지만(불리언만) 아무 데도 쓰지 않습니다. 기존 규칙 파일이 거부되지 않게 하기 위해서입니다.
- BR-2: 정규화 문서에는 `debug`와 `verbose`를 적지 않습니다. LDAP 정규화 문서의 `settings`는 입력 상한이 기본값과 다를 때만 적습니다.
- BR-3: 에이전트는 공유 메모리에 문서를 쓸 때마다 진단 표시를 지금 로그 수준에 맞춰 적습니다.
- BR-4: 실행 중에 로그 수준이 바뀌면 에이전트는 문서를 다시 쓰지 않고 진단 표시만 고친 뒤 변경 알림을 보냅니다. 아직 열지 않은 공유 메모리는 열지 않습니다.
- BR-5: DLL은 규칙을 확인할 때마다 진단 표시를 읽습니다. 문서가 바뀌지 않았어도 읽습니다.
- BR-6: 진단 표시가 켜져 있으면 LDAP DLL은 지금의 `settings.debug: true`와 같게 `ldap-hook.log`에 남깁니다.
- BR-7: 진단 표시가 켜져 있으면 RPC DLL은 규칙에 맞은 호출마다 지금의 `verbose: true`와 같은 진단 줄을 만듭니다. 안 맞은 호출은 만들지 않습니다.
- BR-8: 진단 표시는 허용·차단 판정을 바꾸지 않습니다.

## 4. 경계 계약

| 계약 | 쓰는 쪽 | 읽는 쪽 | 변경 |
| --- | --- | --- | --- |
| 규칙 공유 메모리 머리말 +28 | `SharedRuleDocumentWriter` | `purplex-hostkit/core/shared_rule_header` | 새 4바이트 값(little-endian). 형식 버전 1 유지. 옛 DLL은 읽지 않습니다 |
| 규칙 JSON 정규화 문서 | 에이전트(purplex-rules.dll) | 두 DLL | `debug`·`verbose` 키가 없어집니다. 해시가 달라집니다 |
| purplex-rules.dll 내보내기 | purplex-rules.dll | 두 DLL | `purplex_rules_policy_debug`, `purplex_rules_policy_rule_verbose` 삭제. ABI 버전 1 유지(세 DLL은 한 MSI로 함께 바뀜) |

## 5. 비기능·안전

진단 표시를 읽지 못하거나 값이 이상하면 끔입니다. 요청 경로에서는 메모리의 원자 값 하나만 읽습니다. 진단 줄의 큐 상한과 버림 정책은 그대로입니다. LDAP 진단에는 검색 내용이 들어갈 수 있으므로 debug 모드는 문제를 볼 때만 켭니다. 포털은 지금처럼 로그 드라이브가 가득 차면 `DEBUG` 변경을 거부합니다.

## 6. 수락 기준

- AC-1: 옛 키가 든 문서가 통과하고 정규화 결과에는 그 키가 없습니다 → S-01
- AC-2: 진단 표시가 로그 수준을 따릅니다 → S-02, S-03
- AC-3: DLL이 진단 표시에 따라 진단 줄을 만듭니다 → S-04, S-05

## 7. 영향 경계와 담당

| 경계 | 담당 | 테스트 프로젝트 |
| --- | --- | --- |
| 규칙 코어, hostkit, RPC core, LDAP host | 메인 세션 | `purplex-rules-tests`, `purplex-hostkit-tests`, `purplex-rpc-tests` |
| 에이전트 Core·Communication·Service | 메인 세션 | `Purplex.Agent.Core.Tests` |

## 8. 승인 지점

스펙 승인만(위임, 2026-11-04).

## 9. 확인 필요 질문

없음. 기존 파일의 옛 키는 "받고 무시"로 정했습니다(2026-12-15, 사용자에게 알리고 시작 승인을 받음).

## 변경 이력

| 날짜 | 변경 | 사유 |
| --- | --- | --- |
| 2026-12-15 | 작성과 승인. LDAP-001·RULE-001·002의 `debug`·`verbose` 관련 기대값을 이 스펙에 맞춰 바꿈 | 사용자 지시 |
