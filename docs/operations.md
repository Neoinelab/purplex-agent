# 운영 가이드

이 문서는 Purplex Agent를 운영하는 사람을 위한 기준 문서입니다. 설치, 설정, 규칙 편집, 인증서, 큐/디스크, 장애 대응을 다룹니다. 설정 키 표와 기본값을 바꾸면 이 문서와 기본값 테스트를 함께 고칩니다(PRD FR-CONFIG-04).

지금은 두 절이 있습니다. 에이전트(`purplex-agent.exe`, 서버에서 Windows 서비스로 도는 프로그램)가 어떤 값으로 도는지 알고 싶으면 "설정"을 봅니다. 명령의 결과를 해석하려면 "명령 출력과 종료 코드"를 봅니다. 모르는 말은 [용어집](glossary.md)에 있습니다.

> 초안 단계입니다. 자세한 내용은 개발 단계 Phase 7·8에서 채웁니다.

## 설정 (Phase 0, `Agent` 구역)

이 절은 첫 개발 단계인 Phase 0에서 만든 설정을 설명합니다. 설정 키는 모두 설정의 `Agent` 구역에 둡니다.

에이전트는 설정을 다섯 출처에서 순서대로 겹쳐 읽습니다. 같은 키가 여러 출처에 있으면 뒤 출처의 값이 앞 출처의 값을 덮습니다. 예를 들어 프로필 파일이 `MetricsPort`를 9101로 정해도, 환경 변수 `PURPLEX_Agent__MetricsPort=0`이 있으면 0을 씁니다.

파일은 모두 실행 파일 폴더(`<ProgramFiles>`)에서 읽습니다. 파일이 없으면 그 출처를 건너뜁니다. 이 다섯 밖의 출처(`appsettings.<환경>.json`, 접두어 없는 환경 변수 등)는 읽지 않습니다.

| 순서 | 출처 | 예 |
| --- | --- | --- |
| 1 | `appsettings.json` | `Agent` 구역만 두고 값은 비어 있음 |
| 2 | `appsettings.<프로필>.json` | `MetricsPort`만 담음(Local·Dev 9101, Production 0) |
| 3 | `appsettings.override.json` | 지금은 운영자가 직접 만들고 MSI는 이 파일을 건드리지 않음. Phase 8부터 설치 프로그램이 만듦(FR-INSTALL-04) |
| 4 | 환경 변수 (접두어 `PURPLEX_`) | `PURPLEX_Agent__MetricsPort=0` (`__`가 `:`를 뜻함) |
| 5 | 명령줄 | `--Agent:LogLevel=Debug` |

프로필은 실행 환경을 나타내는 이름입니다. 환경 변수 `PURPLEX_PROFILE`로 고르며, 값은 `Local`(기본), `Dev`, `Production` 중 하나입니다. 대소문자는 구분하지 않습니다. 모르는 값은 설정 오류입니다.

아래 표는 설정 키를 보여 줍니다. "허용" 열은 넣을 수 있는 값이고, "쓰는 곳" 열은 그 값을 지금 어디에 쓰는지 알려 줍니다. "읽고 검증만"은 값을 읽어 올바른지 확인만 한다는 뜻입니다.

| 키 | 기본값 | 허용 | 쓰는 곳 |
| --- | --- | --- | --- |
| `AgentId` | `auto` (컴퓨터 이름) | `auto` 또는 비어 있지 않은 이름 | 시작 로그 |
| `ProtectionMode` | `Both` | `Ldap, Rpc, Both` (대소문자 무관) | 시작 로그 |
| `LdapRulesPath` | `<ProgramData>\rules\ldap-rules.json` | 절대 경로 | 읽고 검증만 |
| `RpcRulesPath` | `<ProgramData>\rules\rpc-rules.json` | 절대 경로 | 읽고 검증만 |
| `RpcPlatformFiltersPath` | `<ProgramData>\rules\rpc-platform-filters.json` | 절대 경로 | 읽고 검증만 |
| `LdapHookDllPath` | `<ProgramFiles>\purplex-ldap.dll` | 절대 경로 | 읽고 검증만 |
| `RpcHookDllPath` | `<ProgramFiles>\purplex-rpc.dll` | 절대 경로 | 읽고 검증만 |
| `LogLevel` | `Information` | `Debug, Information, Warning, Error` (대소문자 무관) | 로그 수준 |
| `LogPath` | `<ProgramData>\logs\agent-.log` | 절대 경로 | 로그 파일 |
| `MetricsPort` | `9101` (Production 프로필 `0`) | `0~65535` | 읽고 검증만(포트는 열지 않음) |

표를 읽을 때 알아 둘 내용은 다음과 같습니다.

- `<ProgramData>`는 `%ProgramData%\PurpleXAgent`이고, `<ProgramFiles>`는 `purplex-agent.exe`가 있는 폴더입니다.
- 기본값의 기준은 코드(`Purplex.Agent.Core`)입니다. 배포하는 `appsettings*.json`에는 URL(`://`)과 인증서·키 파일 이름을 넣지 않습니다.
- 값이 잘못되면 에이전트는 `설정 오류: Agent:<키> 값 '<값>'이(가) 올바르지 않습니다 (허용: <허용>)`을 남기고 시작하지 않습니다. 종료 코드는 1입니다. 이 메시지는 `LogPath`가 유효하면 그 로그 파일에 `ERR`로 쓰고, 유효하지 않으면 표준 오류에만 씁니다.
- `Agent` 구역에 모르는 키가 있으면 에이전트는 `알 수 없는 설정 키를 무시합니다: Agent:<키>` 경고만 남깁니다. 그 키의 값은 어디에도 적지 않습니다.
- 로그 파일 이름은 `agent-YYYYMMDD.log`(하루 단위)입니다. 한 줄의 형식은 `2026-11-03 09:00:00.123 +09:00 [INF] 메시지`이고, 수준은 `DBG`/`INF`/`WRN`/`ERR`로 적습니다.
- 로그 파일을 열 수 없어도 에이전트는 계속 돕니다. 이때 표준 오류에 `로그 파일을 열 수 없습니다: <LogPath> (<이유>)`를 한 번 씁니다.

## 명령 출력과 종료 코드

`purplex-agent.exe`는 서비스로 돌 수도 있고, 명령 하나만 실행하고 끝날 수도 있습니다. 인수가 없거나 `--<키>=<값>`뿐이면 서비스(호스트)로 실행하고, 그 밖에는 명령으로 실행합니다. 명령으로 실행할 때는 설정 파일을 읽지 않고 로그 파일을 만들지 않습니다. 그래서 관리자가 아니어도 실행할 수 있습니다.

아래 표는 상황마다 나오는 출력과 종료 코드를 보여 줍니다. 종료 코드는 크게 네 가지입니다. 0은 성공, 1은 규칙 거부나 설정 오류, 2는 명령을 잘못 썼거나 파일을 읽지 못한 경우, 3은 `purplex-rules.dll` 문제입니다.

| 상황 | 출력 | 종료 코드 |
| --- | --- | --- |
| `validate <파일>` 통과 | 표준 출력 `통과: <파일>` 다음에 경고마다 `  경고: <경고>` | 0 |
| `validate <파일>` 거부 | 표준 출력 `거부: <파일>` 다음에 오류마다 `  - <오류>` | 1 |
| 파일 인수 없음, 여분 인수, 형식이 틀린 옵션 | 표준 오류 `사용법: purplex-agent validate <파일>`과 도움말 | 2 |
| 파일을 읽을 수 없음 | 표준 오류 `파일을 읽을 수 없습니다: <파일> (<이유>)` | 2 |
| 알 수 없는 명령 | 표준 오류 `알 수 없는 명령입니다: <첫 인수>`와 도움말 | 2 |
| `-h`, `--help` | 표준 출력 `사용법:`으로 시작하는 도움말 | 0 |
| `purplex-rules.dll` 없음·못 불러옴 | 표준 오류 `purplex-rules.dll을 불러올 수 없습니다: <경로> (<이유>)` | 3 |
| ABI(컴파일된 프로그램끼리 함수를 부르는 약속) 버전 불일치 | 표준 오류 `purplex-rules.dll ABI 버전이 맞지 않습니다 (기대 1, 실제 <N>)` | 3 |
| DLL 호출 상태가 0이 아님 | 표준 오류 `규칙 해석 DLL 호출에 실패했습니다 (상태 <code>)` | 3 |
| 호스트 정상 종료(서비스 중지·Ctrl+C) | 로그 `에이전트를 멈춥니다` | 0 |
| 호스트 설정 오류 | 로그 또는 표준 오류 | 1 |

`purplex-rules.dll`은 `purplex-agent.exe`가 있는 폴더에서만 찾습니다. PATH, 현재 폴더, System32에서는 찾지 않습니다. `validate`는 `purplex-rules.dll`로 문서를 검증만 합니다. 정규화하지 않고 파일도 바꾸지 않습니다(RULE-001 BR-71).
