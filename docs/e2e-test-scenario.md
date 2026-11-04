# 실제 서버 수용 시험 시나리오 (@manual)

`@manual` 시나리오(실제 DC·설치·hook 본체)는 여기에 같은 ID로 둡니다. `tools/check-spec-trace.ps1`이 스펙의 `@manual` 시나리오가 이 문서에 있는지 확인합니다. 영역은 PRD 9.2절(9개 영역 요약)을 따릅니다.

## 형식

| 시나리오 ID | 영역 | 절차 | 기대 결과 |
| --- | --- | --- | --- |
| (예) LDAP-002/S-05 | 시작·LSASS 주입 | 테스트 DC에서 서비스 시작 후 5회 재부팅 | LSASS 크래시 0, 함수 주소 매번 재확인 |

스펙에서 `@manual` 시나리오를 만들면 같은 ID 행을 아래 표에 추가합니다.

## 등록된 항목

| 시나리오 ID | 영역 | 절차 | 기대 결과 |
| --- | --- | --- | --- |
| AGT-001/S-12 | 설치 폴더·DLL 심기 방지 (개발 PC 또는 테스트 VM) | 1) `install\publish\`를 임시 폴더로 복사하고 `purplex-rules.dll`만 지운다. 2) PATH에 있는 다른 폴더와 현재 폴더에 `purplex-rules.dll` 사본을 둔다. 3) 임시 폴더의 `purplex-agent.exe validate contracts\rules\ldap-empty.json`을 현재 폴더(사본이 있는 곳)에서 실행한다. | 종료 코드 3. 표준 오류가 `purplex-rules.dll을 불러올 수 없습니다: <임시 폴더>\purplex-rules.dll (`로 시작한다. PATH·현재 폴더의 사본은 쓰이지 않는다. |
| AGT-001/S-30 | 서비스 등록·시작·중지 (테스트 VM, 개발 PC에서 하지 않음) | 1) `install\build.ps1` 결과를 `C:\Program Files\PurpleXAgent`에 복사하고 같은 폴더에 `Agent:AgentId`가 `vm-check-01`인 `appsettings.override.json`을 둔다. 2) `sc create PurplexAgent binPath= "C:\Program Files\PurpleXAgent\purplex-agent.exe" start= delayed-auto obj= LocalSystem DisplayName= "Purplex Agent"`로 등록한다. 3) `sc start PurplexAgent` 뒤 30초 기다리고 `netstat -ano`로 포트를 본 다음 `sc stop PurplexAgent`를 실행한다. 4) 확인 뒤 `sc delete PurplexAgent`로 등록을 지운다. | `C:\ProgramData\PurpleXAgent\logs\agent-YYYYMMDD.log`에 `에이전트를 시작합니다 (에이전트 ID vm-check-01, 프로필 Local, 보호 모드 Both)` 줄과 `에이전트를 멈춥니다` 줄이 있다. 실행 중 `netstat -ano`에 `purplex-agent.exe` 프로세스 ID의 LISTENING 포트가 없다. `sc query PurplexAgent`의 STATE가 STOPPED, WIN32_EXIT_CODE가 0이다. |
| AGT-001/S-36 | 전체 빌드 스크립트 (개발 PC 또는 quality-gate, 시스템 전역 변경 없음) | 1) `build\`와 `install\publish\`가 없는 작업 트리를 준비한다. 2) `powershell -NoProfile -ExecutionPolicy Bypass -File install\build.ps1`을 실행한다. 3) `dumpbin /dependents`와 `dumpbin /exports`로 `install\publish\`의 네이티브 DLL 3개를 본다. 4) `install\publish\purplex-agent.exe validate contracts\rules\ldap-empty.json`을 실행한다. | 종료 코드 0이고 마지막 줄이 `빌드 완료: install/publish (건너뛴 단계 3개)`다. `install\publish\`에 `purplex-agent.exe`, `appsettings.json`, `appsettings.Local.json`, `appsettings.Dev.json`, `appsettings.Production.json`, `purplex-rules.dll`, `purplex-ldap.dll`, `purplex-rpc.dll`이 있고 `*-tests.exe`와 VC++ 런타임 DLL은 없다. 네이티브 DLL 3개의 가져오기에 VC++ 런타임 DLL이 없다. `purplex-ldap.dll`·`purplex-rpc.dll`의 내보내기는 0개이고 `purplex-rules.dll`은 `purplex_rules_`로 시작하는 함수 29개를 내보낸다(Phase 0의 6개 + RULE-001 12개 + RULE-002 11개). validate의 종료 코드는 0이다. |
| HAR-001/S-35 | 하네스 결함 주입 — 아키텍처 규칙 (개발 PC 또는 quality-gate, 시스템 전역 변경 없음) | 1) HAR-001 구현과 결함 주입 후속(Expect를 `[A4 ` 같은 규칙 머리로 교체, A2·A5·A6·A10 사례 추가)이 반영된 작업 트리를 준비한다. 2) `powershell -NoProfile -ExecutionPolicy Bypass -File tools\fault-injection.ps1 -Full`을 실행한다. 3) 끝난 뒤 `git status`로 작업 트리를 본다. | 아키텍처 사례 A2·A4·A5·A6·A8·A9·A10이 모두 `[ OK ] 잡음`이고 종료 코드는 0이다. 실행 전과 비교해 작업 트리에 결함 파일이 남아 있지 않다. |
