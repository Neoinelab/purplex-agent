# 실제 서버 수용 시험 시나리오 (@manual)

이 문서는 자동 테스트로 확인할 수 없어서 사람이 직접 하는 시험을 모아 둡니다. 이런 시나리오에는 스펙에서 `@manual` 태그가 붙습니다. 실제 DC(회사 계정 정보를 가진 Windows 서버), 설치, hook 본체(다른 프로세스 안에서 요청을 가로채는 코드)를 확인하는 시험이 여기에 들어갑니다.

`@manual` 시나리오는 이 문서에 스펙과 같은 ID로 둡니다. `tools/check-spec-trace.ps1`이 스펙의 `@manual` 시나리오가 이 문서에 있는지 확인합니다. 영역은 PRD 9.2절(9개 영역 요약)을 따릅니다.

## 형식

표의 한 행이 시험 하나입니다. "절차"대로 실행한 뒤 "기대 결과"가 모두 나오면 통과입니다. 아래는 행의 예입니다.

| 시나리오 ID | 영역 | 절차 | 기대 결과 |
| --- | --- | --- | --- |
| (예) LDAP-002/S-05 | 시작·LSASS 주입 | 테스트 DC에서 서비스 시작 후 5회 재부팅 | LSASS 크래시 0, 함수 주소 매번 재확인 |

스펙에서 `@manual` 시나리오를 만들면 같은 ID의 행을 아래 표에 추가합니다.

## 등록된 항목

### Phase 2c LDAP DLL


아래 시험은 설치 전 스냅샷이 있는 테스트 DC에서 Release DLL로 사람이 실행합니다. 개발 PC에서는 DLL을 로드하거나 주입하지 않습니다. Debug DLL은 후킹 없이 사유를 보고하는지도 따로 확인합니다.

| 시나리오 ID | 영역 | 절차 | 기대 결과 |
| --- | --- | --- | --- |
| LDAP-003/S-17 | 상세 진단 | Release DLL에서 debug와 경로를 바꾸며 요청을 실행합니다. 쓰기 불가·일반 사용자 공개 파일·리파스 경로도 시험합니다 | 켠 정책의 진단만 원래 경로에 UTF-8로 추가됩니다. 새 파일은 SYSTEM·Administrators 전용이며 공개·리파스 파일에는 쓰지 않습니다. 기록 실패는 판정을 바꾸지 않습니다 |
| LDAP-003/S-01 | 첫 설정과 시작 순서 | 첫 문서가 있는 경우와 없는 경우에 서비스를 시작하고 이벤트를 확인합니다 | 정상 첫 이벤트는 protection_added, 다음 보고는 같은 문서의 config_updated입니다. 문서가 없으면 10초 뒤 후킹 없이 사유 `첫 후킹 설정 문서 대기 시간 초과 (10초)`의 protection_removed가 옵니다 |
| LDAP-003/S-03 | 검색 차단 | LDAP 검색을 막는 규칙으로 실제 검색을 실행합니다 | 결과는 0건이며 이벤트에는 원래 조건이 남습니다 |
| LDAP-003/S-04 | 나머지 요청 차단 | 추가·삭제·수정·이름 변경·비교·확장 요청을 각각 막습니다 | 오류 50이며 AD 데이터가 바뀌지 않습니다 |
| LDAP-003/S-07 | 재연결과 제거 | 서비스만 재시작한 뒤 제거 신호를 보냅니다. 오래 걸리는 요청 중에도 반복합니다 | 재시작은 재주입 없이 연결되고, 식별 수준 연결로도 이벤트가 도착합니다. 제거 신호로 후킹을 해제하고 protection_removed를 보냅니다. 진행 중인 호출보다 DLL을 먼저 내리지 않습니다 |
| LDAP-003/S-08 | 두 서버 버전의 안정성 | WS2022·WS2016 각각에서 허용·차단·감사와 즉시 규칙 변경을 확인하며 5회 재부팅합니다 | config_updated 해시가 에이전트와 같고 LSASS 크래시는 0회입니다. 캐시가 비어 있을 때 SID 판정도 확인합니다 |
| LDAP-003/S-23 | 빈 규칙으로 시작 | 규칙 파일이 없는 경우와 `rules`가 빈 배열인 경우 각각 서비스를 시작하고 10.0.0.5에서 LDAP 검색과 추가를 보냅니다 | protection_added의 RuleCount는 0이고 다음 보고는 config_updated입니다. 검색 결과와 추가는 정상이며 요청마다 Action `Allowed`, MatchedRuleName 빈 값인 이벤트가 옵니다. `(10초)` 사유의 protection_removed는 없습니다 |

"영역" 칸의 괄호는 시험할 곳을 알려 줍니다. 표에 자주 나오는 말은 다음과 같습니다.

- **테스트 VM**: 시험 전용 가상 머신입니다. "개발 PC에서 하지 않음"이라고 적힌 시험은 테스트 VM에서만 합니다.
- **quality-gate**: 자동 검사(게이트)를 돌리는 Agent입니다.
- **시스템 전역 변경 없음**: 컴퓨터 전체에 영향을 주는 변경을 하지 않는 시험입니다.
- **MSI**: Windows 표준 설치 패키지입니다.
- **DLL 심기**: 같은 이름의 가짜 DLL을 다른 폴더에 두어 프로그램이 대신 불러오게 하는 공격입니다.
- **결함 주입**: 일부러 결함을 넣어 보고 게이트가 잡는지 확인하는 시험입니다.
- **clean-room**: 기존 제품의 이름과 구조를 베끼지 않는다는 규칙입니다.
- **spec 4.4절**: INS-001 스펙(`docs/specs/INS-001-msi-build/spec.md`)의 4.4절입니다.

| 시나리오 ID | 영역 | 절차 | 기대 결과 |
| --- | --- | --- | --- |
| AGT-001/S-12 | 설치 폴더·DLL 심기 방지 (개발 PC 또는 테스트 VM) | 1) `install\publish\`를 임시 폴더로 복사하고 `purplex-rules.dll`만 지웁니다. 2) PATH에 있는 다른 폴더와 현재 폴더에 `purplex-rules.dll` 사본을 둡니다. 3) 임시 폴더의 `purplex-agent.exe validate contracts\rules\ldap-empty.json`을 현재 폴더(사본이 있는 곳)에서 실행합니다. | 종료 코드는 3입니다. 표준 오류가 `purplex-rules.dll을 불러올 수 없습니다: <임시 폴더>\purplex-rules.dll (`로 시작합니다. PATH와 현재 폴더의 사본은 쓰이지 않습니다. |
| AGT-001/S-30 | 서비스 등록·시작·중지 (테스트 VM, 개발 PC에서 하지 않음) | 1) `install\build.ps1` 결과를 `C:\Program Files\PurpleXAgent`에 복사하고, 같은 폴더에 `Agent:AgentId`가 `vm-check-01`인 `appsettings.override.json`을 둡니다. 2) `sc create PurplexAgent binPath= "C:\Program Files\PurpleXAgent\purplex-agent.exe" start= delayed-auto obj= LocalSystem DisplayName= "Purplex Agent"`로 등록합니다. 3) `sc start PurplexAgent` 뒤 30초 기다리고, `netstat -ano`로 포트를 본 다음 `sc stop PurplexAgent`를 실행합니다. 4) 확인한 뒤 `sc delete PurplexAgent`로 등록을 지웁니다. | `C:\ProgramData\PurpleXAgent\logs\agent-YYYYMMDD.log`에 `에이전트를 시작합니다 (에이전트 ID vm-check-01, 프로필 Local, 보호 모드 Both)` 줄과 `에이전트를 멈춥니다` 줄이 있습니다. 실행 중 `netstat -ano`에 `purplex-agent.exe` 프로세스 ID의 LISTENING 포트가 없습니다. `sc query PurplexAgent`의 STATE가 STOPPED, WIN32_EXIT_CODE가 0입니다. |
| AGT-001/S-36 | 전체 빌드 스크립트 (개발 PC 또는 quality-gate, 시스템 전역 변경 없음) | 1) `build\`와 `install\publish\`가 없는 작업 트리를 준비합니다. 2) `powershell -NoProfile -ExecutionPolicy Bypass -File install\build.ps1`을 실행합니다. 3) `dumpbin /dependents`와 `dumpbin /exports`로 `install\publish\`의 네이티브 DLL 3개를 봅니다. 4) `install\publish\purplex-agent.exe validate contracts\rules\ldap-empty.json`을 실행합니다. | 종료 코드가 0이고 마지막 줄이 `빌드 완료: install/bin/Release/PurplexAgent-<버전>.msi (건너뛴 단계 2개)`입니다. `install\publish\`에 `purplex-agent.exe`, `appsettings.json`, `appsettings.Local.json`, `appsettings.Dev.json`, `appsettings.Production.json`, `purplex-rules.dll`, `purplex-ldap.dll`, `purplex-rpc.dll`이 있고 `*-tests.exe`와 VC++ 런타임 DLL은 없습니다. 네이티브 DLL 3개의 가져오기에 VC++ 런타임 DLL이 없습니다. `purplex-ldap.dll`과 `purplex-rpc.dll`의 내보내기는 0개이고, `purplex-rules.dll`은 `purplex_rules_`로 시작하는 함수 36개를 내보냅니다(Phase 0의 6개 + RULE-001 12개 + RULE-002 10개 + LDAP-001 8개). validate의 종료 코드는 0입니다. |
| HAR-001/S-35 | 하네스 결함 주입 — 아키텍처 규칙 (개발 PC 또는 quality-gate, 시스템 전역 변경 없음) | 1) HAR-001 구현과 결함 주입 후속(Expect를 `[A4 ` 같은 규칙 머리로 교체, A2·A5·A6·A10 사례 추가)이 반영된 작업 트리를 준비합니다. 2) `powershell -NoProfile -ExecutionPolicy Bypass -File tools\fault-injection.ps1 -Full`을 실행합니다. 3) 끝난 뒤 `git status`로 작업 트리를 봅니다. | 아키텍처 사례 A2·A4·A5·A6·A8·A9·A10이 모두 `[ OK ] 잡음`이고 종료 코드는 0입니다. 실행 전과 비교해 작업 트리에 결함 파일이 남아 있지 않습니다. |
| INS-001/S-28 | 결함 주입 — 패키지 정의·실행기 clean-room (개발 PC 또는 quality-gate, 시스템 전역 변경 없음) | 1) `powershell -NoProfile -ExecutionPolicy Bypass -File tools\fault-injection.ps1 -Case cleanroom,cleanroom-path,cleanroom-wxs,cleanroom-cmd,cleanroom-version`를 실행합니다. 2) 끝난 뒤 `git status`로 작업 트리를 봅니다. | 다섯 사례가 모두 잡히고 종료 코드는 0입니다. 실행 전과 비교해 작업 트리에 결함 파일이 남아 있지 않습니다. |
| INS-001/S-29 | 실행기로 MSI 생성 (개발 PC 또는 quality-gate, 시스템 전역 변경 없음) | 1) `build\`, `install\publish\`, `install\bin\`, `install\obj\`가 없는 작업 트리를 준비합니다. 2) 저장소 밖의 폴더에서 전체 경로로 `build-msi.cmd`를 실행합니다. 3) `git status`를 봅니다. | 종료 코드가 0이고 마지막 줄이 `빌드 완료: install/bin/Release/PurplexAgent-<버전>.msi (건너뛴 단계 2개)`입니다. `install\bin\Release\PurplexAgent-<버전>.msi`가 있고 그 폴더에 `*.cab`이 없습니다. `git status`에 `install\bin\`, `install\obj\`, `install\publish\` 아래 파일이 나오지 않습니다. |
| INS-001/S-30 | MSI 표 읽기 전용 확인 (개발 PC 또는 quality-gate, 설치 없음) | MSI 파일 안에는 데이터베이스 표가 들어 있습니다. S-29로 만든 MSI를 Windows Installer COM `OpenDatabase(<경로>, 0)`으로 열어 File·Component·Directory·Property·Upgrade·InstallExecuteSequence·Media 표, 요약 정보 7번, ServiceInstall·ServiceControl·CustomAction 표를 읽습니다. 표가 있는지는 `_Tables`로 먼저 봅니다. | (INS-002 승인으로 기대값 변경) File은 30행이고 긴 이름이 spec 4.4절의 11개와 INS-002 BR-46의 예시 규칙 19개와 같습니다. Component는 30행이고 30행 모두 64비트 비트(256)가 켜져 있습니다. 부모가 ProgramFiles64Folder인 INSTALLFOLDER의 긴 이름이 PurpleXAgent입니다. ProductName=Purplex Agent, Manufacturer=Purplex, ProductVersion=<버전>, ALLUSERS=1, UpgradeCode={176BF79E-2964-4F88-B701-31F5E140411D}이고 Upgrade 표에 같은 코드의 행이 있습니다. Property 표의 나머지 값은 INS-002/S-38이 정합니다. RemoveExistingProducts의 Sequence가 InstallInitialize보다 작습니다. Media는 1행이고 Cabinet이 `#`으로 시작합니다. Template이 `x64;1033`입니다. ServiceInstall·ServiceControl·CustomAction 표는 각각 1행입니다(INS-002/S-38). |
| INS-001/S-31 | 다시 빌드할 때 obj의 MSI를 쓰지 않음 (개발 PC 또는 quality-gate, 시스템 전역 변경 없음) | 1) S-29 뒤 `install\publish\appsettings.json`의 내용을 바꾸고, 마지막 쓰기 시각을 `install\obj\Release\PurplexAgent-<버전>.msi`보다 이전으로 되돌립니다. 2) 시각 T를 기록합니다. 3) `dotnet build install\PurplexAgent.wixproj -c Release --no-incremental`을 실행합니다. | 종료 코드가 0이고 `install\bin\Release\PurplexAgent-<버전>.msi`의 마지막 쓰기 시각이 T보다 뒤입니다. |
| INS-001/S-32 | 설치 파일이 빠지면 빌드 실패 (개발 PC 또는 quality-gate, 시스템 전역 변경 없음) | 1) S-29 뒤 `install\publish\purplex-rpc.dll`을 다른 이름으로 바꿉니다. 2) `dotnet build install\PurplexAgent.wixproj -c Release --no-incremental`을 실행합니다. 3) 파일 이름을 되돌립니다. | 종료 코드가 0이 아니고, 출력에 `purplex-rpc.dll`을 찾을 수 없다는 WiX 오류가 있습니다. |
| INS-001/S-33 | MSI 설치 (INS-002/S-39로 대체, 테스트 VM, 개발 PC에서 하지 않음) | (INS-002 승인으로 서비스·Custom Action·예시 규칙이 들어와 이 시험은 INS-002/S-39로 대체됩니다. ID는 테스트가 가리켜 남겨 둡니다) Purplex Agent가 없는 VM에서 관리자 권한으로 `msiexec /i PurplexAgent-<버전>.msi /qn /l*v install.log`를 실행합니다. | 종료 코드는 0 또는 3010입니다. `C:\Program Files\PurpleXAgent`에 spec 4.4절 파일 11개와 `appsettings.override.json`이 있습니다. VM이 재부팅되지 않습니다. 설치된 프로그램 목록에 `Purplex Agent` <버전> 항목이 하나 있고 게시자는 Purplex입니다. 서비스·`C:\ProgramData` 파일에 대한 기대값은 INS-002/S-39를 따릅니다. |
| INS-001/S-34 | MSI 교체·거부 (테스트 VM, 개발 PC에서 하지 않음) | 버전을 바꾼 MSI를 임시로 만들어(커밋하지 않음) 차례로 `msiexec /i ... /qn`으로 설치합니다: 2.0.0 위에 2.0.1, 2.0.0 위에 재빌드 2.0.0, 2.0.1 위에 2.0.0. | 앞의 두 경우는 종료 코드가 0 또는 3010이고, 설치 항목이 하나이며, 버전과 파일이 새 MSI의 것입니다. 낮은 버전은 종료 코드가 1603이고 2.0.1이 그대로 남습니다. |
| INS-001/S-35 | MSI 제거 (테스트 VM, 개발 PC에서 하지 않음) | Purplex Agent가 설치된 VM에서 `msiexec /x PurplexAgent-<버전>.msi /qn`을 실행합니다. | 종료 코드는 0 또는 3010입니다. `C:\Program Files\PurpleXAgent` 폴더가 없고, 설치된 프로그램 목록에 `Purplex Agent` 항목이 없습니다. VM이 재부팅되지 않습니다. |
| INS-001/S-42 | 버전 한 곳 변경 (개발 PC 또는 quality-gate, 시스템 전역 변경 없음) | 1) 임시 worktree(저장소를 다른 폴더에 하나 더 꺼낸 작업 트리)에 작업 트리 변경을 옮기고, 그 트리의 `version.props` 값만 `3.4.5`로 바꿉니다. 2) 그 트리의 `build-msi.cmd`를 실행합니다. 3) MSI의 Property 표와 `install\publish\purplex-agent.exe`의 파일 버전을 봅니다. | 마지막 줄이 `빌드 완료: install/bin/Release/PurplexAgent-3.4.5.msi (건너뛴 단계 2개)`입니다. ProductVersion이 3.4.5이고 exe 파일 버전이 3.4.5.0입니다. |
| HAR-002/S-05 | 기본 실행에서 integration 제외 (개발 PC 또는 quality-gate, 시스템 전역 변경 없음) | 1) `purplex-agent\tests\Purplex.Agent.Integration.Tests`에 언제나 실패하는 `[Fact]` 하나를 임시로 넣습니다. 2) `dotnet test purplex-agent\Purplex.Agent.sln`, `ctest --preset release`, `powershell -NoProfile -ExecutionPolicy Bypass -File tools\run-gates.ps1 -All -Only tests`를 차례로 실행합니다. 3) 임시 테스트를 되돌리고 `git status`를 봅니다. | 세 명령의 종료 코드가 모두 0입니다. `dotnet test` 출력에 임시 테스트 이름이 나오지 않습니다. 되돌린 뒤 작업 트리에 남은 파일이 없습니다. |
| HAR-002/S-09 | 결함 주입 — 등급 위치와 컴파일 오류 (개발 PC 또는 quality-gate, 시스템 전역 변경 없음) | 1) `powershell -NoProfile -ExecutionPolicy Bypass -File tools\fault-injection.ps1 -Full -Case tier-placement,tier-build`를 실행합니다. tier-placement는 `Purplex.Agent.Core.Tests`에 `@integration` 시나리오를 가리키는 테스트를 넣고, tier-build는 `Purplex.Agent.Integration.Tests`에 컴파일되지 않는 파일을 넣는 사례입니다. 2) 끝난 뒤 `git status`를 봅니다. | 두 사례 모두 `[ OK ] 잡음`이고 종료 코드는 0입니다. 작업 트리에 결함 파일이 남아 있지 않습니다. |
| HAR-002/S-40 | 빈 등급 프로젝트로 빌드·게이트 (개발 PC 또는 quality-gate, 시스템 전역 변경 없음) | 1) 두 등급 프로젝트에 테스트가 없는 상태에서 `dotnet build purplex-agent\Purplex.Agent.sln`을 실행합니다. 2) `powershell -NoProfile -ExecutionPolicy Bypass -File tools\run-gates.ps1 -All`을 실행합니다. 3) `powershell -NoProfile -ExecutionPolicy Bypass -File tools\run-integration-tests.ps1 -Target csharp -Config tools\integration\integration-tests.example.json`을 실행합니다. | 1)과 2)의 종료 코드는 0입니다. 게이트 결과에 architecture 통과와 두 등급 프로젝트의 build 통과가 있습니다. 3)의 종료 코드는 3입니다. |
| HAR-002/S-44 | 기존 시나리오 태그 일괄 변경 확인 (개발 PC 또는 quality-gate, 시스템 전역 변경 없음) | 1) 태그 변경이 끝난 작업 트리에서 `powershell -NoProfile -ExecutionPolicy Bypass -File tools\check-spec-trace.ps1`을 실행합니다. 2) `docs\specs`의 태그 줄 중 `@functional`이 달린 줄을 찾아 가리키는 테스트 위치를 봅니다. 3) 태그를 바꾼 스펙마다 변경 이력을 봅니다. | 종료 코드는 0입니다. `@functional`이 달린 줄은 `Purplex.Agent.Functional.Tests`를 가리키는 시나리오뿐입니다. 태그를 바꾼 스펙마다 변경 이력에 `태그 이름만 바꿈` 줄이 있습니다. |
| LDAP-002/S-72 | 함수 위치 WS2022 (테스트 DC, 개발 PC에서 하지 않음) | 1) 설치 전에 스냅샷을 만듭니다. 2) WS2022 테스트 DC에 에이전트를 설치합니다. 3) 서비스를 시작하고 그날의 에이전트 로그(`LogPath`, 기본 `<ProgramData>\logs\agent-<날짜>.log`)를 엽니다. | 로그에 `함수 위치를 구했습니다 (export <n>개, 심볼 <m>개, searchRequestVersion <v>, extendedRequestVersion <v>)` 한 줄이 있습니다. `<n>`과 `<m>`의 합은 14입니다(16개 키를 모두 찾았다는 뜻, LDAP-002 BR-11·BR-12). `searchRequestVersion`과 `extendedRequestVersion`이 그 빌드와 맞습니다. `함수 위치를 찾지 못했습니다`는 없습니다. (Phase 7a부터는 `offsets` 명령으로도 같은 결과를 볼 수 있습니다. HEALTH-001/S-60) |
| LDAP-002/S-73 | 함수 위치 WS2016 (테스트 DC, 개발 PC에서 하지 않음) | 1) 설치 전에 스냅샷을 만듭니다. 2) WS2016 테스트 DC에 에이전트를 설치합니다. 3) 서비스를 시작하고 그날의 에이전트 로그(`LogPath`)를 엽니다. | 로그에 `함수 위치를 구했습니다 (export <n>개, 심볼 <m>개, ...)` 한 줄이 있고 `<n>`과 `<m>`의 합은 14입니다. `함수 위치를 찾지 못했습니다`는 없습니다. |
| LDAP-002/S-74 | 새 주입 (테스트 DC, 개발 PC에서 하지 않음) | 1) 스냅샷을 만듭니다. 2) `lsass.exe`에 `purplex-ldap.dll`이 없는 것을 확인합니다. 3) 서비스를 시작합니다. 4) 10분을 기다립니다. | 30초 안에 `protection_added`가 오고 상태가 running입니다. `ldap-start-marker.json`이 10분 뒤 사라집니다. |
| LDAP-002/S-75 | 재연결 (테스트 DC, 개발 PC에서 하지 않음) | 1) 보호가 도는 상태에서 에이전트 서비스만 다시 시작합니다. 2) 에이전트 로그를 봅니다. | 주입 로그가 없고 재연결 로그가 있습니다. 상태가 running입니다. |
| LDAP-002/S-76 | 함수 위치 실패 (테스트 DC, 개발 PC에서 하지 않음) | 1) 심볼 서버 접속을 막고 심볼 캐시를 비웁니다. 2) 서비스를 시작합니다. | 주입하지 않고 상태 사유에 `함수 위치를 구하지 못했습니다`가 있습니다. 서비스는 계속 돕니다. |
| LDAP-002/S-77 | RunAsPPL (테스트 DC, 개발 PC에서 하지 않음) | 1) RunAsPPL을 켠 테스트 DC를 준비합니다. 2) 서비스를 네 번 시작합니다. 3) 매번 로그와 상태 사유를 봅니다. 4) `<ProgramData>\ldap-start-marker.json`이 있는지 봅니다. | 매번 주입을 시도하지 않고 사유에 `LSASS가 보호 프로세스라 주입을 건너뛰었습니다 (RunAsPPL 확인 필요)`가 있고 같은 뜻의 WRN 로그가 있습니다. 크래시 방지 표시 파일이 생기지 않고, 크래시 반복 사유로 건너뛰지 않습니다. |
| LDAP-002/S-85 | 업데이트 뒤 재부팅 전 (테스트 DC, 개발 PC에서 하지 않음) | 1) 스냅샷을 만듭니다. 2) `ntdsai.dll`을 바꾸는 Windows 누적 업데이트를 설치하고 재부팅하지 않습니다. 3) LSASS에 `purplex-ldap.dll`이 없는 상태에서 서비스를 시작하고 로그와 상태 사유를 봅니다. 4) 서버를 재부팅하고 다시 봅니다. | 3)에서는 주입하지 않고 사유가 `주입 실패 (단계 ntdsai 빌드 비교, 오류 0, 서버 재부팅 필요)`이며 `LSASS에 올라간 ntdsai.dll과 디스크의 ntdsai.dll이 다른 빌드입니다`로 시작하는 WRN 로그가 있습니다. LSASS는 죽지 않습니다. 4)에서는 `protection_added`가 오고 상태가 running입니다. |
| LDAP-004/S-07 | 입력 상한 초과 차단 | 1) 테스트 DC에 빈 LDAP 규칙으로 보호를 켭니다. 2) 깊이 33으로 중첩한 조건(`(!(!(!…(objectClass=*)…)))`)으로 검색합니다. 3) 1,048,577바이트 값을 가진 확장 작업을 보냅니다. 4) 에이전트 로그와 DLL 이벤트를 봅니다 | 2)는 결과 0건이고 `InputLimit`이 `filter_depth`인 Blocked 이벤트가 하나 있습니다. AD가 깊이 33 조건을 먼저 거부하면 그 오류와 함께 "AD가 거부함"으로 기록합니다. 3)은 막히지 않고 이벤트(있다면)의 `RequestValueSize`는 1048576입니다. LSASS는 죽지 않습니다 |
| LDAP-004/S-19 | 부하 중 제거 반복 | 1) 테스트 DC에서 LDAP 검색 부하(긴 검색 포함)를 계속 겁니다. 2) LDAP-003/S-07과 같은 방법으로 제거 신호를 켭니다. 3) DLL이 빠진 것을 확인하고 서비스를 다시 시작해 다시 주입합니다. 4) 1)~3)을 10번 반복합니다 | LSASS 크래시 0회. 매번 `dll_counters` 바로 뒤에 `protection_removed`(사유 `제거 신호 또는 DLL 작업 종료`)가 옵니다. 매번 LSASS 모듈 목록에서 `purplex-ldap.dll`이 사라집니다 |
| LDAP-004/S-27 | 누적 수 보고와 경고 | 1) 설정 `NativeEventQueueMaxLines`를 1로 두고 audit 규칙을 켭니다. 2) 에이전트 서비스를 멈춘 채 감사 대상 요청을 5번 보냅니다. 3) 서비스를 다시 시작하고 2분 기다립니다 | 에이전트 로그에 `LDAP DLL의 유실·오류 수가 늘었습니다 (`로 시작하는 WRN 줄이 있고 `이벤트` 값이 1 이상입니다. 그 뒤 새 유실이 없으면 같은 줄이 다시 나오지 않습니다 |
| LDAP-005/S-16 | LDAP dll_counters 간격이 설정을 따름 | 1) 설정 `DllCounterReportIntervalSec`을 두지 않은 채 서비스를 시작하고 `protection_added` 뒤 3분 동안 LDAP 파이프의 관리 이벤트를 모읍니다. 2) 설정을 10으로 두고 서비스를 다시 시작해 같은 방법으로 모읍니다 | 1)은 첫 `dll_counters`가 `protection_added`보다 약 30초 뒤이고 이어지는 줄 사이도 약 30초입니다. 2)는 약 10초입니다. LDAP 요청의 허용·차단 결과는 바뀌지 않습니다 |
| LDAP-005/S-17 | RPC dll_counters가 설정 주기 안에 도착함 | 1) 설정 `DllCounterReportIntervalSec`을 10, `RpcNativeEventQueueMaxLines`를 1로 두고 서비스를 다시 시작합니다. 2) 다른 컴퓨터에서 spoolsv.exe 인터페이스로 RPC 호출을 짧은 시간에 많이 보낸 뒤 멈추고 2분 기다립니다 | 호출을 보내기 시작한 뒤 약 10초 안에 spoolsv.exe의 `dll_counters`가 `EventsLost` 1 이상으로 도착합니다. 호출을 멈추고 20초가 지난 뒤에는 새 `dll_counters`가 오지 않습니다. RPC 호출의 허용·차단 결과는 바뀌지 않습니다 |

### Phase 3c RPC DLL

아래 시험은 설치 전 스냅샷이 있는 테스트 DC(WS2022·WS2016)에서 Release DLL로 사람이 실행합니다. 개발 PC에서는 DLL을 로드하거나 주입하지 않습니다. 근거 스펙은 RPC-003입니다. RPC-004 뒤부터 실행할 수 있습니다. 에이전트를 `Rpc` 또는 `Both` 모드의 서비스로 먼저 시작하고, 그 뒤 25초 안에 규칙 통로가 있는 상태에서 DLL을 넣습니다. 주입(RPC-002 3.7절) 전에는 DLL을 넣는 방법을 시험하는 사람이 정합니다.

| 시나리오 ID | 영역 | 절차 | 기대 결과 |
| --- | --- | --- | --- |
| RPC-003/S-03 | 시작·LSASS 주입 안정성 | 공용 host 부품으로 다시 빌드한 Release LDAP DLL을 설치하고 LDAP-003의 S-01·S-03·S-08 절차와 LDAP-004의 S-19·S-27 절차를 다시 실행합니다 | 다섯 시험 결과가 각 스펙의 기대 결과와 같고 LSASS 크래시는 0회입니다 |
| RPC-003/S-07 | 시작·주입 안정성 | RPC 규칙 통로(공유 메모리와 변경 알림)가 없는 상태와 Debug DLL 상태에서 각각 시험용 서비스 프로세스에 주입합니다 | 규칙 통로가 없으면 25초 뒤 사유 `첫 RPC 규칙 문서 대기 시간 초과 (25초)`의 protection_removed, Debug DLL이면 Release DLL을 쓰라는 사유의 protection_removed가 옵니다. 프로세스는 계속 돌고 DLL은 빠집니다 |
| RPC-003/S-08 | 이벤트 파이프라인 | 규칙 문서가 있는 상태에서 spoolsv.exe에 주입합니다 | 첫 이벤트는 현재 문서의 일련번호, 해시, 규칙 수를 담은 protection_added이고, 바로 다음 이벤트는 같은 값의 config_updated입니다. 둘 다 spoolsv.exe의 ProcessID·ProcessName을 담습니다. 두 이벤트 앞에는 그 프로세스의 일반 이벤트가 없습니다 |
| RPC-003/S-15 | 실제 트래픽 판정 | WS2022·WS2016 각각에서 에이전트 로그 수준을 `Debug`로 두고 NdrServerCall2를 쓰는 인터페이스를 원격으로 부릅니다 | 건너뛴 진입점 출력이 없고 protection_added가 오며 그 호출도 이벤트 하나로 기록됩니다 |
| RPC-003/S-26 | 실제 트래픽 판정 | 원격 레지스트리 인터페이스에 audit block 규칙과 protocol ncalrpc block 규칙을 두고, DC 안에서 로컬로, 다른 컴퓨터에서 원격으로 부릅니다 | 로컬 호출은 성공하고 이벤트가 없습니다. 원격 호출은 접근 거부를 받고 Blocked 이벤트가 하나 남습니다 |
| RPC-003/S-32 | 실제 트래픽 판정 | PRD B.2.2 규칙을 적용하고 DC가 아닌 컴퓨터에서 DCSync 도구로 계정 복제를 요청합니다 | 도구는 접근 거부(5)로 실패하고, 이벤트는 DRSUAPI UUID·OpNum 3·Blocked·규칙 이름을 담습니다. 다른 DC와의 복제는 계속 됩니다 |
| RPC-003/S-33 | 실제 트래픽 판정 | PRD B.2.1 규칙을 적용하고 다른 DC가 복제를 요청합니다 | 복제는 성공하고 이벤트는 Allowed, Overrode로 기록됩니다 |
| RPC-003/S-34 | 실제 트래픽 판정 | 동기·비동기·NDR64·DCOM 진입점을 지나는 인터페이스마다 block 규칙을 두고 원격으로 부릅니다 | 모두 접근 거부로 끝나고 서버 프로세스는 계속 돌며 다음 호출도 같은 결과입니다 |
| RPC-003/S-37 | 이벤트 파이프라인·장애 내성 | 에이전트 서비스를 멈춘 사이 NETWORK SERVICE 계정의 시험 프로그램이 같은 이름의 파이프를 만들고, 프로그램을 끈 뒤 서비스를 다시 시작합니다 | 멈춘 동안에도 차단은 유지되고, 시험 프로그램은 이벤트를 받지 못하며, 재시작 뒤 재주입 없이 연결되어 쌓인 이벤트가 도착합니다 |
| RPC-003/S-38 | 이벤트 파이프라인 | LOCAL SERVICE·NETWORK SERVICE로 도는 RPC 서버 프로세스에 audit 규칙을 두고 원격으로 부릅니다 | 각 프로세스의 protection_added와 일반 이벤트가 에이전트에 도착합니다 |
| RPC-003/S-40 | 실제 트래픽 판정 | PRD B.2.7 규칙을 두고 에이전트 로그 수준을 `Debug`와 `Information`으로 차례로 바꾸며 Netlogon 인증을 실행하고 디버그 출력을 봅니다 | 켠 동안에만 `[purplex-rpc <PID>] `로 시작하는 줄이 보이고 토큰·호출 인자 바이트는 없습니다. 판정과 이벤트는 같습니다 |
| RPC-003/S-41 | 시작·LSASS 주입 안정성 | WS2022·WS2016에서 LDAP DLL 먼저, RPC DLL 먼저 두 순서로 주입하고 허용·차단을 실행하며 다섯 번 재부팅합니다 | 두 DLL 모두 protection_added·config_updated를 보내고 판정이 규칙과 같으며 LSASS 크래시는 0회입니다 |
| RPC-003/S-42 | 시작·주입 안정성 | 32비트 RPC 프로세스와 PPL 프로세스가 도는 상태에서 에이전트를 시작하고 한 조사 주기 뒤 injection 명령을 실행합니다 | x64 RPC 프로세스는 injected, 32비트는 wow64, PPL은 protected로 세고, injected 프로세스마다 config_updated가 도착합니다 |
| RPC-003/S-43 | 운영 기능 | RPC DLL이 든 Print Spooler 서비스를 멈췄다가 다시 시작합니다 | 서비스가 시간 안에 멈추고 Windows 오류 보고가 없으며, 다시 시작한 프로세스는 RPC-002 규칙대로 주입됩니다 |
| RPC-003/S-48 | 장애 내성 | PRD B.2.2 규칙으로 RPC 보호가 도는 상태에서 에이전트 서비스를 멈추고 10분 기다린 뒤, DC가 아닌 컴퓨터에서 DCSync 도구로 계정 복제를 요청합니다 | lsass.exe와 spoolsv.exe의 모듈 목록에 purplex-rpc.dll이 그대로 있고, DCSync는 접근 거부(5)로 실패합니다. 두 프로세스는 계속 돌고 Windows 오류 보고가 없습니다 |
| RPC-003/S-56 | 누적 수 보고와 경고 | 1) 설정 `RpcNativeEventQueueMaxLines`를 1로 두고 spoolsv.exe의 인터페이스에 audit 규칙을 켭니다. 2) 에이전트 서비스를 멈춘 채 다른 컴퓨터에서 그 인터페이스를 5번 부릅니다. 3) 서비스를 다시 시작하고 2분 기다립니다 | 에이전트 로그에 `RPC DLL의 유실·오류 수가 늘었습니다 (프로세스 spoolsv.exe(`로 시작하는 WRN 줄이 있고 `이벤트` 값이 1 이상입니다. 그 뒤 새 유실이 없으면 같은 프로세스의 경고가 다시 나오지 않습니다 |
| RPC-003/S-62 | 이벤트 파이프라인 | 1) RPC 보호가 도는 테스트 DC에서 spoolsv.exe에 아무도 RPC 호출을 하지 않게 둡니다. 2) Process Explorer로 spoolsv.exe의 Threads 탭을 1초 갱신으로 엽니다. 3) 그 사이 새 RPC 규칙 문서를 배포합니다 | 시작 주소가 `purplex-rpc.dll`인 스레드 두 개(전송 스레드와 진단 스레드, 화면에서는 구별되지 않음)의 Context Switch Delta가 각각 1초에 약 5번이고, 1초에 50번을 넘는 스레드는 없습니다(바꾸기 전에는 전송 스레드가 약 64번). 새 문서의 `config_updated`는 배포한 뒤 몇 초 안에 에이전트에 도착합니다 |

### Phase 3b RPC 주입 가시성

아래 시험은 테스트 DC(WS2022)에서 사람이 실행합니다. 근거 스펙은 RPC-002입니다. S-47은 `injection` 명령만 쓰므로 언제든 할 수 있습니다. S-48~S-50은 조사 작업이 서비스 시작 경로에 이어진 뒤(RPC-002 3.7절, Q8)에만 할 수 있습니다. 그 전에는 상태 사유가 생기지 않습니다. "시험용 RPC 서비스"는 에이전트 서비스가 아니라, 시험을 위해 따로 만든 RPC 서버 서비스입니다.

| 시나리오 ID | 영역 | 절차 | 기대 결과 |
| --- | --- | --- | --- |
| RPC-002/S-47 | 운영 기능 | 1) 에이전트가 RPC 보호 중인 테스트 DC에서 관리자 콘솔을 엽니다. 2) `purplex-agent.exe injection`을 실행합니다. 3) Process Explorer로 `purplex-rpc.dll`이 든 프로세스 수를 셉니다. 4) 보안 제품(EDR)의 LSASS 읽기 경고를 확인합니다. | 첫 줄이 `injection: `으로 시작하고 missing이 0이며 종료 코드는 0입니다. 3)의 수가 injected 수와 같습니다. EDR 경고가 있었는지 결과에 적습니다. |
| RPC-002/S-48 | 운영 기능 | 1) `RpcInjectionProbeIntervalSec`을 60으로 둡니다. 2) 주입을 막아 둔 시험용 RPC 서비스를 시작하고 3분을 기다립니다. 3) 그 서비스를 멈추고 다시 3분을 기다립니다. | 2) 뒤 상태 사유에 `RPC protection not injected: <그 서비스 이름>(<PID>)`이 있습니다. 3) 뒤 두 조사 안에 그 사유가 사라집니다. |
| RPC-002/S-49 | 운영 기능 | 1) RunAsPPL이 켜진 테스트 DC를 준비합니다. 2) `purplex-agent.exe injection`을 실행합니다. 3) 상태 사유를 봅니다. | `protected: <PID> lsass.exe` 줄이 있습니다. 상태 사유에 lsass.exe가 없습니다. |
| RPC-002/S-50 | 운영 기능 | 1) `ProtectionMode`를 `Ldap`으로 둡니다. 2) 주입을 막아 둔 시험용 RPC 서비스를 시작하고 3분을 기다립니다. 3) 상태 사유를 봅니다. | `RPC protection not injected: `나 `RPC injection status unknown: `으로 시작하는 사유가 없습니다. |

### Phase 3 RPC 시작 경로

아래 시험은 설치 전 스냅샷이 있는 테스트 DC(WS2022·WS2016)에서 Release 빌드로 사람이 실행합니다. 개발 PC에서는 하지 않습니다. 근거 스펙은 RPC-004입니다. DLL을 넣는 방법은 RPC-002 3.7절 전까지 시험하는 사람이 정합니다.

| 시나리오 ID | 영역 | 절차 | 기대 결과 |
| --- | --- | --- | --- |
| RPC-004/S-29 | 시작·RPC 통로 | 1) `ProtectionMode`를 `Both`로 두고 서비스를 시작합니다. 2) 30초 뒤 Sysinternals WinObj로 `\BaseNamedObjects`를, PowerShell `Get-ChildItem \\.\pipe\`로 파이프 목록을 봅니다. 3) 에이전트 로그를 봅니다 | `PurplexRpcRules`(Section)와 `PurplexRpcRulesChanged`(Event)가 있고 소유자는 SYSTEM입니다. 파이프 목록에 `PurplexRpcEvents`가 있습니다. 로그에 `RPC 보호를 시작하지 않습니다`로 끝나는 줄과 `RPC 보호 시작 중 오류가 났습니다`로 시작하는 줄이 없습니다 |
| RPC-004/S-30 | 시작·RPC 통로 | 1) S-29 상태에서 시험용 RPC 서비스 프로세스(예: spoolsv.exe) 하나에 `purplex-rpc.dll`을 넣습니다. 2) 1분 기다리고 에이전트 로그를 봅니다 | 로그에 `RPC 규칙 문서를 적용했습니다 (일련번호 <n>, 프로세스 spoolsv.exe(<PID>))`가 있습니다. 그 프로세스의 모듈 목록에 `purplex-rpc.dll`이 남아 있고, 사유 `첫 RPC 규칙 문서 대기 시간 초과 (25초)`의 protection_removed가 없습니다 |
| RPC-004/S-31 | 규칙 배포 | 1) S-30 상태에서 `rpc-rules.json`을 PRD B.2.2 규칙으로 바꿉니다. 2) RPC-003/S-32 절차로 DC가 아닌 컴퓨터에서 DCSync 도구를 실행합니다 | 몇 초 안에 일련번호가 하나 큰 적용 로그가 남습니다. DCSync는 접근 거부(5)로 실패합니다 |
| RPC-004/S-32 | 모드 | 1) `ProtectionMode`를 `Rpc`로 두고 서비스를 다시 시작합니다. 2) 로그, LSASS 모듈 목록, 객체 목록을 봅니다 | 로그에 `보호 모드가 Rpc여서 LDAP 보호를 시작하지 않습니다`가 있습니다. 새로 시작한 서버라면 `lsass.exe`에 `purplex-ldap.dll`이 없고 `ldap-start-marker.json`이 생기지 않습니다. RPC 객체 세 개는 S-29처럼 있습니다 |
| RPC-004/S-33 | 모드 | 1) `ProtectionMode`를 `Ldap`으로 두고 재부팅 뒤 서비스를 시작합니다. 2) 객체 목록과 로그를 봅니다. 3) 시험용 RPC 서비스에 `purplex-rpc.dll`을 넣고 1분 기다립니다 | `PurplexRpcRules`, `PurplexRpcRulesChanged`, `PurplexRpcEvents`가 없습니다. 메시지가 `RPC`로 시작하는 로그 줄이 없습니다. 3)의 DLL은 25초 뒤 그 프로세스의 모듈 목록에서 사라지고 프로세스는 계속 돕니다 |
| RPC-004/S-34 | 장애 내성 | 1) S-31 상태에서 `sc stop PurplexAgent`를 실행하고 걸린 시간을 잽니다. 2) 10분 뒤 DCSync를 다시 실행합니다 | 20초 안에 STOPPED가 되고 로그에 `에이전트를 멈춥니다`가 있습니다. spoolsv.exe와 lsass.exe의 모듈 목록에 `purplex-rpc.dll`이 남아 있고 DCSync는 접근 거부(5)로 실패합니다 |

### Phase 4 Windows 내장 RPC 필터

아래 시험은 설치 전 스냅샷이 있는 테스트 DC(WS2022·WS2016)에서 사람이 실행합니다. 근거 스펙은 RPC-005입니다. 개발 PC에서는 영구 필터를 만들지 않으므로 하지 않습니다. 원격 호출은 같은 도메인의 시험 PC 두 대(10.0.70.5와 그 밖의 주소)에서 합니다. "b3 파일"은 `contracts/rules/appendix-b/b3.json`(PRD 부록 B.3)이고, "우리 필터 확인"은 관리자 명령 프롬프트에서 `purplex-agent.exe filters`를 실행하는 것입니다. 시험할 때마다 Windows 버전과 opnum 판별 결과를 적습니다. 판별 결과는 opnum 조건이 있는 규칙을 둔 뒤 에이전트 로그에 `Windows가 opnum 조건을 받지 않아 규칙을 만들지 않았습니다: <이름>` 경고가 있는지로 봅니다. 이 경고가 있으면 그 Windows는 opnum 조건을 받지 않는 것입니다.

| 시나리오 ID | 영역 | 절차 | 기대 결과 |
| --- | --- | --- | --- |
| RPC-005/S-47 | Windows 내장 필터 차단 | 1) 에이전트를 `Both` 모드로 돌리고 `rpc-rules.json`을 b3 파일로 둡니다. 2) 시험 PC에서 EFSRPC(`df1941c5-fe89-4e79-bf10-463657acf44d`)를 named pipe와 TCP로 부릅니다. 3) DC 안에서 같은 인터페이스를 로컬 RPC로 부릅니다. 4) 우리 필터를 확인합니다 | 원격 호출 둘은 접근 거부, 로컬 호출은 막히지 않습니다. `filters` 출력이 RPC-005 4.5절 예와 같습니다 |
| RPC-005/S-48 | 허용 우선 | S-47 상태에서 10.0.70.5와 다른 주소의 시험 PC가 원격 레지스트리를 TCP로 부릅니다 | 10.0.70.5의 호출은 성공하고, 다른 주소의 호출은 접근 거부입니다 |
| RPC-005/S-49 | ip 조건과 named pipe | 규칙이 `block uuid=338cd001-2244-31f1-aaaa-900038001003 ip=<시험 PC 주소>` 하나인 파일을 적용하고, 그 시험 PC에서 원격 레지스트리를 TCP와 named pipe로 부릅니다 | TCP 호출은 접근 거부, named pipe 호출은 성공합니다 |
| RPC-005/S-50 | 재부팅 뒤 유지 | S-47처럼 적용하고 에이전트 서비스 시작 유형을 "사용 안 함"으로 바꾼 뒤 재부팅합니다. 우리 필터를 확인하고 EFSRPC를 원격으로 부릅니다 | `filters` 출력이 재부팅 전과 같고, EFSRPC 원격 호출은 접근 거부입니다 |
| RPC-005/S-51 | 서비스 중지 뒤 유지 | S-47처럼 적용한 뒤 에이전트 서비스를 멈추고 우리 필터를 확인한 뒤 EFSRPC를 원격으로 부릅니다 | `filters` 출력이 멈추기 전과 같고, EFSRPC 원격 호출은 접근 거부입니다 |
| RPC-005/S-52 | 다른 제품 필터 보존 | 1) `netsh rpc filter`로 다른 필터 하나(예: 원격 서비스 제어 인터페이스 차단)를 만듭니다. 2) 파일을 b3 파일로, 다시 `rules: []`인 파일로 바꿉니다. 3) `netsh rpc filter show filter`로 봅니다 | 그 필터의 키와 조건이 처음과 같습니다 |
| RPC-005/S-53 | 모두 지우기 | S-47처럼 적용하고 S-52의 다른 필터를 둔 채 서비스를 멈춥니다. `purplex-agent.exe filters remove`를 실행한 뒤 우리 필터를 확인하고 EFSRPC를 원격으로 부릅니다 | 출력 `filters-removed: decision=3 audit=3 sublayer=yes provider=yes`, 종료 코드 0. 다시 본 `filters`는 `filters: provider=no sublayer=no decision=0 audit=0`. 다른 필터는 그대로이고 EFSRPC 원격 호출은 성공합니다 |
| RPC-005/S-54 | 감사 기록 5712 | 1) `auditpol /set /subcategory:"RPC Events" /success:enable /failure:enable`로 감사를 켭니다. 2) S-47처럼 적용합니다. 3) 10.0.70.5와 다른 주소에서 원격 레지스트리를 TCP로, EFSRPC를 named pipe로 부릅니다. 4) 보안 로그를 봅니다 | 세 호출 각각의 5712가 남습니다. 10.0.70.5의 원격 레지스트리 호출만 성공하고 나머지는 접근 거부입니다(기록 필터가 판정을 바꾸지 않음). 5712가 성공·실패 감사 중 어디로 남았는지 적습니다 |
| RPC-005/S-55 | opnum 분기(WS2016·WS2022 각각) | 규칙이 block "DCSync 차단"(`uuid=e3514235-4b06-11d1-ab04-00c04fc2dcd2 opnum=3`)과 block "EFS 차단"(`uuid=df1941c5-fe89-4e79-bf10-463657acf44d protocol=remote`)인 파일을 두고 서비스를 시작한 뒤 우리 필터와 로그를 봅니다 | 판별이 "받음"이면 `opnum=3` 줄이 있고 시험 PC의 DCSync 호출이 접근 거부입니다. "받지 않음"이면 그 줄이 없고 로그에 `Windows가 opnum 조건을 받지 않아 규칙을 만들지 않았습니다: DCSync 차단`이 있으며 EFS 차단 필터는 있습니다. 어느 경우에도 opnum을 뗀 DRS 단독 조건 필터는 없습니다 |
| RPC-005/S-56 | sid 조건 | 규칙이 `block uuid=338cd001-2244-31f1-aaaa-900038001003 sid=<시험 그룹 SID>` 하나인 파일을 적용하고, 시험 그룹 사용자와 그 밖의 사용자가 같은 시험 PC에서 원격 레지스트리를 TCP로 부릅니다 | 시험 그룹 사용자의 호출은 접근 거부, 다른 사용자의 호출은 성공합니다 |
| RPC-005/S-57 | CIDR 조건 | 규칙이 `block uuid=338cd001-2244-31f1-aaaa-900038001003 ip=<시험 PC를 포함하는 /24> protocol=ncacn_ip_tcp` 하나인 파일을 적용하고, 범위 안과 밖의 시험 PC에서 원격 레지스트리를 TCP로 부릅니다 | 범위 안의 호출은 접근 거부, 범위 밖의 호출은 성공합니다 |

### RPC-002 3.7절 주입과 공용 크래시 방지

RPC-002/S-79는 설치 전 스냅샷이 있는 WS2022·WS2016 테스트 DC에서 사람이 실행합니다. 개발 PC에서는 서비스나 주입을 실행하지 않습니다.

| ID | 영역 | 절차 | 기대 결과 |
| --- | --- | --- | --- |
| RPC-002/S-79 | RPC 주입·LSASS 공용 크래시 방지 | Rpc·Both 모드와 PPL 켬·끔을 조합해 서비스를 시작합니다. SYSTEM·LOCAL SERVICE·NETWORK SERVICE RPC 서비스를 시작하고, 일반 사용자 프로그램과 RPC 모듈을 늦게 불러오는 시험 서비스를 실행합니다. 통로 실패·복구, 서비스 재시작·종료, LSASS 공용 표시의 한도와 안정 시간도 확인합니다 | 서비스 대상에만 주입하고 일반 사용자는 제외합니다. 늦게 RPC를 시작한 미시도 서비스도 조사로 찾습니다. 이미 시도한 대상에는 재시도하지 않습니다. 적용 보고가 도착하고 Both 모드에서 LSASS 주입이 겹치지 않으며 활성 위험 구간에서 표시 값이 두 번 증가하지 않습니다. 이전 표시 정리 뒤 늦은 첫 참여가 생기면 새 표시로 보호합니다. 보호된 LSASS는 건너뛰고 다른 서비스는 계속 보호합니다. 새 주입·재연결 결과에 따라 공용 표시를 정리하며 LSASS 크래시는 0회입니다. 중지 뒤 새 주입이 없고 자원을 안전하게 정리합니다 |

### PORTAL-001 포털 연결

아래 시험은 설치 전 스냅샷이 있는 테스트 DC와 실제 포털에서 사람이 실행합니다. 근거 스펙은 PORTAL-001입니다. 개발 PC에서는 서비스를 띄우지 않으므로 하지 않습니다. S-72의 상태는 MSI로 설치하고 설치 때 넣은 토큰과 사내 CA(`TlsCaCertPath`)로 서비스를 시작한 에이전트이고, 이어지는 항목은 이 상태에서 시작합니다.

| 시나리오 ID | 영역 | 절차 | 기대 결과 |
| --- | --- | --- | --- |
| PORTAL-001/S-72 | 포털 연결과 상태 | 1) `ServerPortalUrl`이 https로 시작하는 실제 포털을 가리키게 하고 서비스를 시작합니다. 2) 포털 화면에서 이 에이전트의 `health`를 요청합니다. 3) 작업 관리자의 CPU·디스크·메모리 값과 `health` 결과를 견줍니다. 4) 에이전트 로그 파일에서 토큰 값을 검색합니다 | 포털 화면에 에이전트가 `running`과 서비스 시작 시각으로 보입니다. 사용률이 작업 관리자 값과 크게 다르지 않습니다. 로그 파일에 토큰 값이 없습니다 |
| PORTAL-001/S-73 | 멈출 때 종료 상태 | S-72의 상태에서 서비스 관리자로 서비스를 멈춥니다 | 포털 화면의 상태가 `off`(`graceful shutdown`)로 바뀝니다. 서비스 멈춤이 정상 종료로 끝납니다 |
| PORTAL-001/S-74 | 포털이 꺼졌다 돌아옴 | S-72의 상태에서 포털 서버를 5분 멈췄다 다시 켭니다. 그동안 에이전트 로그와 LDAP·RPC 차단을 봅니다 | 로그의 `포털에 연결하지 못했습니다` 줄의 대기 값이 늘다가 90초 미만에서 멈춥니다. 포털이 돌아온 뒤 90초 안에 `포털에 연결했고 register를 보냈습니다`가 남고 상태 사유 `Collector disconnected: WebSocket`이 풀립니다. 그동안 LDAP·RPC 차단이 계속 동작합니다 |
| PORTAL-001/S-75 | 인증서 이름 검사 | S-72의 상태(`PortalInsecureSkipVerify`는 `false`)에서 `ServerPortalUrl`을 포털 인증서에 없는 IP 주소로 바꾸고 서비스를 다시 시작합니다 | 사내 CA가 서명한 인증서이므로 이름이 달라도 연결됩니다 |

### PORTAL-002 포털 규칙 배포·조회·시작 때 미리 받기

아래 시험은 설치 전 스냅샷이 있는 테스트 DC와 실제 포털에서 사람이 실행합니다. 근거 스펙은 PORTAL-002입니다. 개발 PC에서는 서비스를 띄우지 않으므로 하지 않습니다. 시작 상태는 PORTAL-001/S-72와 같습니다(에이전트가 설치되어 실제 포털에 연결된 상태, `ProtectionMode`는 `Both`).

| 시나리오 ID | 영역 | 절차 | 기대 결과 |
| --- | --- | --- | --- |
| PORTAL-002/S-61 | LDAP 규칙 배포와 조회 | 1) 포털에서 `ms-Mcs-AdmPwd` 속성 검색을 막는 LDAP 규칙을 배포합니다. 2) 다른 PC에서 `ms-Mcs-AdmPwd` 속성을 검색합니다. 3) 포털에서 이 에이전트의 LDAP 규칙을 조회합니다 | 포털이 성공 응답 `Configuration updated successfully`를 보여 줍니다. 다른 PC의 검색이 막힙니다. 조회 결과의 `ruleUpdated`가 `true`, `message`가 빈 글자이고 `document`가 배포한 글자와 같습니다 |
| PORTAL-002/S-62 | RPC 배포가 내장 필터를 다시 적용 | 1) `purplex-agent.exe filters remove`로 우리 필터를 지우고, `rpc-rules.json`에 `target`이 `platform`인 규칙이 있는지 확인합니다. 배포할 문서에도 그 규칙을 넣습니다. 2) 포털에서 RPC 규칙을 배포합니다. 3) `purplex-agent.exe filters`를 실행합니다. 4) 포털에서 RPC 규칙을 조회합니다 | 포털이 성공 응답 `RPC rules updated successfully`를 보여 줍니다. `filters` 출력에 배포한 문서의 `platform`·`both` 규칙이 다시 보입니다. 조회 결과의 `ruleUpdated`는 RPC 프로세스가 적용을 보고한 뒤 `true`가 됩니다 |
| PORTAL-002/S-63 | 서비스가 꺼진 동안 바뀐 규칙 | 1) PurplexAgent 서비스를 멈춥니다. 2) 포털에서 LDAP·RPC 규칙을 바꿉니다. 3) 서비스를 시작합니다. 4) 에이전트 로그와 두 규칙 파일을 봅니다 | 로그에 LDAP·RPC 모두 `포털에서 규칙을 미리 받습니다`와 `포털에서 미리 받은 규칙을 적용했습니다`가 남습니다. 두 규칙 파일이 포털의 새 문서와 같습니다. 그 뒤에 포털 연결 로그가 남습니다 |

### PORTAL-003 포털 로그 제어와 Collector 목록

아래 시험은 설치 전 스냅샷이 있는 테스트 DC와 실제 포털에서 사람이 실행합니다. 근거 스펙은 PORTAL-003입니다. 개발 PC에서는 서비스를 띄우지 않으므로 하지 않습니다. 시작 상태는 PORTAL-001/S-72와 같습니다. 포털에 에이전트가 `running`으로 보이는 상태에서 시작합니다.

| 시나리오 ID | 영역 | 절차 | 기대 결과 |
| --- | --- | --- | --- |
| PORTAL-003/S-59 | 로그 수준 바꾸기 | 1) 설정 `LogLevel`이 `Information`인 에이전트가 포털에 `running`으로 보이는지 확인합니다. 2) 포털 화면에서 이 에이전트의 로그 수준을 `DEBUG`로 바꿉니다. 3) DC의 `C:\ProgramData\PurpleXAgent\logs\agent-<오늘>.log` 끝을 봅니다. 4) PurplexAgent 서비스를 다시 시작하고 같은 파일 끝을 봅니다 | 포털 화면이 성공과 이전 수준 `INFO`, 현재 수준 `DEBUG`를 보여 줍니다. 로그 파일에 `[DBG]` 줄이 생깁니다. 서비스를 다시 시작한 뒤에는 `[DBG]` 줄이 더 생기지 않습니다 |
| PORTAL-003/S-60 | 최근 로그와 새 줄 | 1) 포털 로그 보기 화면을 엽니다. 2) DC에서 규칙 파일을 고쳐 로그 줄을 만듭니다. 3) 화면을 닫습니다. 4) DC 로그 파일 끝을 봅니다 | 화면을 연 직후 최근 줄이 보이고, 규칙 파일을 고친 뒤 몇 초 안에 새 줄이 보입니다. 화면을 닫은 뒤 DC 로그에 `실시간 로그 전송을 멈췄습니다: log_runtime_stop`이 남습니다 |
| PORTAL-003/S-61 | 로그 파일 목록과 내려받기 | 1) DC의 로그 폴더에 2MB가 넘는 지난 날짜 로그 파일이 있는지 확인합니다. 2) 포털에서 로그 파일 목록을 열고 그 파일을 내려받습니다. 3) 내려받은 파일의 SHA-256을 구하고, DC에서 `Get-FileHash`로 같은 파일의 값을 구해 견줍니다 | 목록에 그 파일의 이름, 크기, 날짜가 DC와 같게 보입니다. 두 SHA-256 값이 같습니다 |
| PORTAL-003/S-62 | 서비스를 다시 시작할 때 실시간 로그 | 1) 포털 로그 보기 화면을 열어 새 줄을 받고 있는지 확인합니다. 2) DC에서 PurplexAgent 서비스를 다시 시작합니다. 3) 화면을 다시 엽니다 | 다시 시작한 뒤에는 화면에 새 줄이 오지 않습니다. 화면을 다시 열면 최근 줄과 새 줄을 다시 받습니다 |

### COLL-001 Collector 전송

아래 시험은 설치 전 스냅샷이 있는 테스트 DC와 실제 Collector 클러스터에서 사람이 실행합니다. 근거 스펙은 COLL-001(BR-82)입니다. 개발 PC에서는 서비스를 띄우지 않으므로 하지 않습니다. 시작 상태는 PORTAL-001/S-72와 같고, 포털이 실행 중인 Collector 노드 목록을 알려 주는 상태에서 시작합니다. S-71은 Collector가 새 규격 파일 `contracts/collector-grpc/purplex_collector_v1.proto`를 반영한 뒤에만 할 수 있습니다.

| 시나리오 ID | 영역 | 절차 | 기대 결과 |
| --- | --- | --- | --- |
| COLL-001/S-69 | Collector mTLS | 1) `GrpcTls`를 `true`로, 인증서 경로를 `<ProgramData>\certs\client.crt`·`client.key`·`collector-ca.crt`로 두고, Collector 인증서가 `collector-ca.crt`의 CA로 서명됐는지 확인합니다. 2) 서비스를 시작하고 LDAP 검색을 일으킵니다. 3) `client.crt`의 이름을 바꾸고 Collector 노드를 다시 시작해 연결을 끊은 뒤, 다시 검색을 일으키면서 패킷을 캡처합니다. 4) 이름을 되돌리고 다시 검색을 일으킵니다 | 처음 검색 이벤트가 Collector에 도착합니다. 이름을 바꾼 뒤에는 에이전트 로그에 `mTLS 클라이언트 인증서를 읽지 못했습니다` 원인(C3)이 남고(Collector가 클라이언트 인증서를 요구하면 전송 실패 줄 L403도 남음), 패킷 캡처에 암호화 없는 gRPC 연결이 없습니다. 이름을 되돌리면 서비스를 다시 시작하지 않아도 전송이 돌아옵니다 |
| COLL-001/S-70 | 다른 노드로 넘기기와 상태 | 1) 실행 중인 Collector 노드 셋을 확인합니다. 2) 노드 하나의 프로세스를 죽입니다. 3) 다른 노드 하나는 방화벽으로 응답을 막습니다. 4) 마지막 노드까지 멈춥니다. 5) 모든 노드를 다시 살립니다. 단계마다 LDAP 검색을 일으키고 포털 상태를 봅니다 | 노드 하나·둘이 멈춘 동안 이벤트는 남은 노드에 도착하고 포털 상태는 `running`입니다. 모두 멈추면 포털 상태가 `fail`이고 사유는 `Collector disconnected after 3 consecutive attempts: LDAP gRPC - …`입니다. 노드가 돌아오면 사람이 손대지 않아도 `running`으로 돌아옵니다 |
| COLL-001/S-71 | Collector 호환 | 새 서비스 경로와 규격 파일을 반영한 Collector에서 LDAP 차단 검색, LDAP 허용 검색, RPC 차단 호출, 규칙 배포를 일으킵니다. 재부팅 전 LSASS에 예전 LDAP DLL이 남은 상태에서도 한 번 합니다 | Collector가 요청 이벤트를 모두 저장하고, 규칙 배포 같은 관리 이벤트는 도착하지 않습니다. event_type `RPC_CALL`, 인증 이름 글자(`PKT_PRIVACY` 등), `Scope` 글자를 받아들입니다. LDAP 이벤트에 `matched_rule_name`이 있고 맞은 규칙 JSON은 어디에도 없습니다. 예전 LDAP DLL이 보낸 이벤트도 Collector에 도착합니다 |
| COLL-001/S-72 | 보낸 이벤트 기록 | 1) `SentEventLogEnabled`를 `true`로 두고 서비스를 시작합니다. 2) LDAP 검색과 RPC 호출을 일으킵니다. 3) `C:\ProgramData\PurpleXAgent\sent-logs\`의 파일을 Collector 쪽 저장 내역과 견줍니다 | `ldap-sent-<오늘>.log`와 `rpc-sent-<오늘>.log`가 있고, 줄의 `message_id`가 Collector 저장 내역에 있습니다. 줄에는 사용자·DN·검색 조건 같은 이벤트 내용이 없습니다 |

### PIPE-001 이벤트 보관과 다시 보내기

아래 시험은 설치 전 스냅샷이 있는 테스트 DC와 실제 Collector 클러스터에서 사람이 실행합니다. 근거 스펙은 PIPE-001(BR-76)입니다. 개발 PC에서는 서비스를 띄우지 않고 Windows 이벤트 로그 원본도 등록하지 않으므로 하지 않습니다. 원본 등록에는 관리자 권한과 레지스트리 변경이 필요하기 때문입니다. 시작 상태는 COLL-001 시험과 같고, Collector가 message_id로 중복을 가려내는지 Collector 담당에게 먼저 확인합니다(PIPE-001 Q7).

| 시나리오 ID | 영역 | 절차 | 기대 결과 |
| --- | --- | --- | --- |
| PIPE-001/S-67 | Collector 장애 중 무손실 | 1) 실행 중인 Collector 노드 둘을 확인합니다. 2) 초당 LDAP 검색 50개를 만드는 스크립트를 돌립니다. 3) Collector 노드를 모두 10분 동안 멈춥니다. 4) 노드를 다시 살리고 스크립트를 멈춥니다. 5) 스크립트가 만든 검색 수와 Collector가 저장한 이벤트 수를 message_id 기준 중복을 빼고 견줍니다 | 멈춘 동안 `C:\ProgramData\PurpleXAgent\ldap-queue\`에 `segment-*.wal` 파일이 생깁니다. 못 보낸 수가 10,000을 넘으면 포털 상태가 `fail`이고 사유는 `agent-fail: unconsumed WAL records … exceed 10000`입니다. 노드가 돌아오면 사람이 손대지 않아도 사유가 꺼지고 `ldap-queue`의 파일이 사라집니다. 두 수가 같고 포털 `failedCountHour`는 늘지 않았습니다 |
| PIPE-001/S-68 | 재시작 뒤 이어 보내기 | 1) Collector 노드를 모두 멈춰 `ldap-queue`에 이벤트가 쌓이게 합니다. 2) 서비스를 다시 시작합니다. 3) Collector를 살립니다 | 에이전트 로그에 L511(멈추며 메모리 큐의 이벤트를 WAL에 옮김)과 L505(이전 실행이 남긴 WAL을 엶)가 남고, 다시 시작 전후의 이벤트가 모두 Collector에 도착합니다 |
| PIPE-001/S-69 | 디스크 상한 | 1) 1GB 가상 디스크를 붙이고 `QueueDirectory`를 그 위의 폴더로 바꿉니다. 2) 그 디스크를 89%까지 채웁니다. 3) `WriteToEventLog`를 `true`로 두고 서비스를 다시 시작합니다. 4) Collector를 모두 멈추고 LDAP 검색을 계속 일으킵니다. 5) 채운 파일을 지웁니다 | 가상 디스크 사용률은 90%를 넘지 않습니다. 주 로그에 `[FTL]` L502가 한 번, Windows Application 로그에 원본 `PurplexAgent`의 ID 1003 항목이 하나 남습니다. 채운 파일을 지우면 L503이 남고 다시 WAL에 씁니다 |
| PIPE-001/S-70 | Windows 이벤트 로그 원본과 항목 | 1) 원본 `PurplexAgent`가 등록되어 있지 않은지 레지스트리 `HKLM\SYSTEM\CurrentControlSet\Services\EventLog\Application\PurplexAgent`로 확인합니다. 2) `WriteToEventLog`를 `true`로 두고 LDAP 차단 규칙 하나를 둡니다. 3) 서비스를 시작하고 차단되는 검색과 허용되는 검색을 일으킵니다. 4) Collector를 멈춰 L403 경고를 일으킵니다. 5) 이벤트 뷰어에서 Application 로그를 봅니다 | 레지스트리에 원본 `PurplexAgent`가 생깁니다. Application 로그에 ID 2001 Warning(차단 검색, 본문은 `recent-events.jsonl` 한 줄과 같은 JSON)과 ID 1001 Warning(L403)이 있습니다. 허용 검색과 정보 로그는 Application 로그에 없습니다 |

### HEALTH-001 상태 판정, 상태 파일, 지표, `status`·`offsets` 명령

아래 시험은 설치 전 스냅샷이 있는 테스트 DC에서 사람이 실행합니다. 근거 스펙은 HEALTH-001(BR-55)입니다. 개발 PC에서는 서비스를 띄우지 않고 SMB 서비스(`LanmanServer`)도 멈추지 않습니다. `status`는 서비스가 30초마다 쓰는 상태 파일 `C:\ProgramData\PurpleXAgent\agent-status.json`을 읽어 보여 줍니다.

| 시나리오 ID | 영역 | 절차 | 기대 결과 |
| --- | --- | --- | --- |
| HEALTH-001/S-58 | 정상 상태 | 1) 테스트 DC에 에이전트를 설치하고 서비스를 시작합니다. 2) 1분 기다립니다. 3) 관리자 명령 창에서 `purplex-agent.exe status`를 실행합니다 | 첫 줄은 `status: running`이고 종료 코드는 0입니다. `dllInjected: true`이고 `timestamp` 줄의 지난 초가 30초 안입니다. 포털 화면의 상태도 running입니다 |
| HEALTH-001/S-59 | 445 사유 켜짐과 꺼짐 | 1) 서비스가 running인지 확인합니다. 2) 보안 이벤트 로그에서 127.0.0.1에서 온 로그온 항목이 5분 동안 늘지 않았는지 확인합니다. 3) `LanmanServer` 서비스를 멈추고 40초 뒤 `status`를 실행합니다. 4) `LanmanServer`를 다시 시작하고 40초 뒤 `status`를 다시 실행합니다 | 첫 `status`에 `reason: AD server down: port 445 unreachable`이 있고 포털 heartbeat `message`에도 같은 글자가 있습니다. 둘째 `status`는 `status: running`입니다. 30초마다 하는 445 연결이 보안 로그에 로그온 항목을 남기지 않습니다 |
| HEALTH-001/S-60 | `offsets` WS2022 | 1) WS2022 테스트 DC에서 서비스를 시작합니다. 2) 에이전트 로그에서 `함수 위치를 구했습니다 (export <n>개, 심볼 <m>개, searchRequestVersion <v>, extendedRequestVersion <v>)` 줄을 찾습니다. 3) 관리자 명령 창에서 `purplex-agent.exe offsets`를 실행합니다 | 머리줄 `offsets: file=... export=<n> symbol=<m>`의 두 수와 `searchRequestVersion`·`extendedRequestVersion` 줄이 로그와 같습니다. 종료 코드는 0입니다 |
| HEALTH-001/S-61 | `offsets` WS2016 | 1) WS2016 테스트 DC에서 서비스를 시작합니다. 2) 에이전트 로그에서 함수 위치를 구했다는 줄을 찾습니다. 3) 관리자 명령 창에서 `purplex-agent.exe offsets`를 실행합니다 | 머리줄의 export·symbol 수와 두 버전 줄이 로그와 같습니다. 종료 코드는 0입니다 |
| HEALTH-001/S-62 | 멈춤과 오래됨 | 1) 서비스가 running인지 확인합니다. 2) 서비스를 멈추고 `status`를 실행합니다. 3) 서비스를 다시 시작하고 1분 기다립니다. 4) 작업 관리자로 `purplex-agent.exe`를 강제로 끝냅니다. 5) 2분 뒤 `status`를 실행합니다 | 첫 `status`는 `status: off`이고 종료 코드는 1입니다. 둘째 `status`의 둘째 줄은 `warning: 상태 파일이`로 시작하고 종료 코드는 1입니다 |
| HEALTH-001/S-63 | 지표 주소 | 1) 프로필 `Dev`로 서비스를 시작합니다. DC의 Windows 방화벽이 TCP 9101 들어오기를 막지 않는지 확인합니다(막혀 있으면 시험 동안만 허용합니다). 2) DC에서 `curl http://localhost:9101/metrics`를 실행합니다. 3) 다른 컴퓨터에서 `curl http://<DC IP>:9101/metrics`를 실행합니다. 4) 다른 컴퓨터에서 `curl -H "Host: localhost:9101" http://<DC IP>:9101/metrics`를 실행합니다. `Host` 머리글을 `localhost`로 속인 요청입니다. 5) 프로필을 `Production`으로 바꿔 서비스를 다시 시작하고 DC에서 2)를 다시 실행합니다. 6) 1)에서 바꾼 방화벽 설정을 되돌립니다 | 2)는 200이고 지표 4개(`purplex_ldap_queue_pending`, `purplex_ldap_queue_size_mb`, `purplex_ldap_queue_write_errors_total`, `purplex_rpc_queue_pending`)가 있습니다. 3)과 4)는 지표 응답을 받지 못합니다. 연결 거부, 응답 없이 끊김, 지표 본문이 없는 오류 응답(예: Windows HTTP 드라이버의 `400 Bad Request`)은 통과입니다. 200과 지표 본문을 받으면 실패입니다. 5)는 연결되지 않고 에이전트 로그에 `지표 HTTP 주소를 열지 않습니다 (MetricsPort 0)`이 있습니다 |

### LOG-001 로그 보관·압축·정리

아래 시험은 설치 전 스냅샷이 있는 테스트 DC에서 사람이 실행합니다. 근거 스펙은 LOG-001(BR-44)입니다. 개발 PC에서는 서비스를 띄우지 않고 실제 로그 폴더를 대상으로 정리를 돌리지 않습니다. 로그 폴더는 `C:\ProgramData\PurpleXAgent\logs`, 보낸 이벤트 기록 폴더는 `C:\ProgramData\PurpleXAgent\sent-logs`입니다. 지운 로그는 되돌릴 수 없으므로 복사본으로만 시험합니다.

| 시나리오 ID | 영역 | 절차 | 기대 결과 |
| --- | --- | --- | --- |
| LOG-001/S-44 | 서비스가 오래된 로그를 압축하고 지움 | 1) 로그 폴더에 나이 8인 `agent-<8일 전>.log`와 나이 31인 `agent-<31일 전>.log` 복사본을, `sent-logs`에 나이 31인 `ldap-sent-<31일 전>.log` 복사본을 둡니다. 2) 서비스를 다시 시작하고 2분 기다립니다. 3) 정리하는 동안 작업 관리자의 CPU를 봅니다 | `agent-<8일 전>.log.gz`가 생기고 풀면 원래 복사본과 같습니다. 나이 31인 두 파일은 없고 오늘 로그는 그대로입니다. 에이전트 로그에 `로그 정리를 마쳤습니다 (압축 1개, 삭제 2개`로 시작하는 줄이 있고 CPU가 눈에 띄게 오르지 않습니다 |
| LOG-001/S-45 | 디스크가 거의 찼을 때 적극 정리 | 1) 로그 드라이브 사용률을 확인하고, `LogDiskThresholdPercent`를 그 사용률 이하의 값으로 `appsettings.override.json`에 넣습니다. 2) 로그 폴더에 나이 2~5인 날짜 로그 복사본 4개를 둡니다. 3) 서비스를 다시 시작하고 2분 기다립니다. 4) 시험이 끝나면 `LogDiskThresholdPercent`를 원래 값으로 되돌립니다 | 에이전트 로그에 L604(`로그 드라이브 사용률이 기준 이상이라`로 시작)가 있고 나이 2~5 파일이 압축된 뒤 오래된 것부터 지워집니다. 후보를 다 써도 기준 이상이면 L605가 한 줄 있고 오늘 로그는 그대로입니다 |
| LOG-001/S-46 | 포털에서 압축 로그 보기 | 1) S-44 뒤 로그 폴더에 `agent-<8일 전>.log.gz`가 있는지 확인합니다. 2) 포털에서 이 에이전트의 로그 파일 목록을 열고 그 `.gz`를 내려받습니다 | 목록에 `agent-<8일 전>.log.gz`가 원래 로그의 날짜로 보이고, 내려받은 파일을 풀면 원래 복사본과 같습니다 |

### INS-002 설치 때 하는 일

S-37·S-38은 개발 PC에서 설치 없이, S-39~S-46은 설치 전 스냅샷이 있는 테스트 VM(도메인 컨트롤러)에서 사람이 실행합니다. 개발 PC에서는 MSI를 설치하지 않고 서비스를 등록하지 않으며 실제 `C:\ProgramData`·`C:\Symbols`를 건드리지 않습니다. 근거 스펙은 INS-002입니다. 아래 `<버전>`은 `version.props`의 제품 버전입니다.

| 시나리오 ID | 영역 | 절차 | 기대 결과 |
| --- | --- | --- | --- |
| INS-002/S-37 | 실행기로 MSI 만들기 (개발 PC 또는 quality-gate, 설치 없음) | 1) 구현이 반영된 작업 트리에서, 저장소 밖의 폴더로 이동합니다. 2) 저장소의 `build-msi.cmd`를 전체 경로로 실행합니다 | 종료 코드는 0이고 마지막 줄은 `빌드 완료: install/bin/Release/PurplexAgent-<버전>.msi (건너뛴 단계 2개)`입니다. WiX 출력에 오류(error)가 없습니다. ICE61 말고 새로 생긴 경고가 있으면 그 목록을 결과에 적습니다 |
| INS-002/S-38 | MSI 표 읽기 전용 확인 (개발 PC 또는 quality-gate, 설치 없음) | S-37로 만든 MSI를 Windows Installer COM `OpenDatabase(<경로>, 0)`으로 읽기 전용으로 열어 File, ServiceInstall, MsiServiceConfig, MsiServiceConfigFailureActions, ServiceControl, CustomAction, InstallExecuteSequence, Property, Registry, RemoveFile 표를 읽습니다 | File은 30행이고 긴 이름에 `b1-1.json`~`b1-9.json`, `b2-1.json`~`b2-9.json`, `b3.json`이 있습니다. ServiceInstall은 1행이고 Name=PurplexAgent, DisplayName=Purplex Agent, StartType=2, ServiceType=16, StartName=LocalSystem입니다. MsiServiceConfig에 PurplexAgent의 지연 자동 시작 행이 있고, MsiServiceConfigFailureActions는 ResetPeriod=86400, 재시작 동작 셋, 지연 5000 셋입니다. ServiceControl은 2행이고 AgentServiceStart는 Event=1·Wait=0, AgentServiceStop은 Event=162·Wait=1입니다(INS-003 4.3절). CustomAction의 RunAgentSetup은 Type=11282, Source=AgentExe이고 Target이 `setup `으로 시작합니다. InstallExecuteSequence에서 RunAgentSetup의 순서 번호가 InstallServices보다 크고 StartServices보다 작습니다. Property에는 AGENT_PROFILE 행이 없고 RUN_OFFSET_EXTRACTION=0, MSIRESTARTMANAGERCONTROL=Disable, REBOOT=ReallySuppress이며 SecureCustomProperties에 속성 9개가 모두, MsiHiddenProperties에 PORTAL_TOKEN이 있습니다. Registry에 키 `SYSTEM\CurrentControlSet\Services\PurplexAgent`의 행이 없습니다. RemoveFile은 `appsettings.override.json`이고 InstallMode=2입니다 |
| INS-002/S-39 | 화면 없는 설치 (테스트 VM, 설치 전 스냅샷) | 1) Purplex Agent가 없고 Users에게 쓰기 권한을 준 채 미리 만든 `C:\Symbols`가 있는 VM을 준비합니다. 2) 관리자 권한으로 `msiexec /i PurplexAgent-<버전>.msi /qn SERVER_PORTAL_URL=https://<포털> PROTECTION_MODE=Both PORTAL_TOKEN=<시험 토큰> /l*v install.log`를 실행합니다 | 종료 코드는 0 또는 3010이고 VM이 재부팅되지 않습니다. `sc qc PurplexAgent`는 AUTO_START (DELAYED), SERVICE_START_NAME LocalSystem이고 BINARY_PATH_NAME은 인수 없는 `purplex-agent.exe`입니다. `sc qfailure PurplexAgent`는 RESET_PERIOD 86400이고 `RESTART -- Delay = 5000 milliseconds.`가 세 번입니다. `sc query PurplexAgent`는 RUNNING입니다. `C:\Program Files\PurpleXAgent\appsettings.override.json`의 ServerPortalUrl과 ProtectionMode가 준 값입니다. `C:\ProgramData\PurpleXAgent`는 상속이 끊겨 있고 SYSTEM·Administrators만 있으며 `.portal-token`은 숨김이고 같은 두 계정만 있습니다. `rules\ldap-rules.json`·`rpc-rules.json`이 빈 문서이고 `rules\samples\`에 파일 19개가 있으며 `certs\`는 비어 있습니다. `C:\Symbols`는 상속이 끊겨 있고 SYSTEM·Administrators만 있습니다. `install.log`, `install-setup.log`, 에이전트 로그 어디에도 시험 토큰이 없습니다. `purplex-agent status`의 종료 코드가 0 또는 1입니다 |
| INS-002/S-40 | 틀린 속성으로 설치 (테스트 VM, 설치 전 스냅샷) | Purplex Agent가 없는 VM에서 `msiexec /i PurplexAgent-<버전>.msi /qn PROTECTION_MODE=ldpa /l*v bad.log`를 실행합니다 | 종료 코드는 1603입니다. `C:\Program Files\PurpleXAgent`가 없고 `sc query PurplexAgent`는 서비스가 없다고 답합니다. `C:\ProgramData\PurpleXAgent\install-setup.log`에 `설정 오류: PROTECTION_MODE 값 'ldpa'이(가) 올바르지 않습니다 (허용: Ldap, Rpc, Both)`와 `종료 코드 1`이 있습니다. `bad.log`에 RunAgentSetup의 명령줄 글자(`setup `으로 시작하는 글자)가 없습니다 |
| INS-002/S-41 | 서비스 프로필 (테스트 VM) | Purplex Agent가 없는 VM에서 `msiexec /i PurplexAgent-<버전>.msi /qn AGENT_PROFILE=<프로필>`로 설치하고 서비스가 RUNNING이 될 때까지 기다립니다. 프로필 `Dev`와 `Production`을 각각 시험합니다(시험 사이에 제거) | 서비스 레지스트리 키의 `Environment` 값은 `PURPLEX_PROFILE=<프로필>`입니다. 시스템 환경 변수 `PURPLEX_PROFILE`이 없습니다. `http://localhost:9101/metrics` 요청은 `Dev`에서 응답 200을 받고 `Production`에서 연결이 거부됩니다 |
| INS-002/S-42 | LSASS에 LDAP DLL이 있는 채로 업그레이드 (테스트 VM, LDAP 보호가 돌고 있는 상태) | 1) S-39로 설치되어 `lsass.exe`에 `purplex-ldap.dll`이 있고 운영자 규칙을 넣은 VM을 준비합니다. 2) `version.props`만 올려 새 MSI를 작업 트리에서 임시로 만듭니다(커밋하지 않음). 3) `msiexec /i <새 MSI> /qn /l*v upgrade.log`를 실행합니다 | 종료 코드는 3010이고 VM이 재부팅되지 않습니다. 설치 전후로 `purplex-rpc.dll`이 든 RPC 서비스 프로세스의 프로세스 ID가 같습니다. 설치된 프로그램 목록에 Purplex Agent 항목이 하나이고 버전이 새 버전입니다. `rules\ldap-rules.json`의 바이트가 업그레이드 전과 같습니다. 재부팅 뒤 `lsass.exe`가 불러온 `purplex-ldap.dll`의 해시가 새 MSI의 파일 해시와 같습니다 |
| INS-002/S-43 | 토큰 없이 다시 설치 (테스트 VM) | 1) S-39로 설치된 VM에서 `.portal-token`의 해시를 기록합니다. 2) `msiexec /fa PurplexAgent-<버전>.msi /qn`으로 `PORTAL_TOKEN` 없이 다시 설치합니다 | `.portal-token`의 해시가 같습니다. `install-setup.log`에 `경고: 포털 토큰 (속성이 비어 있어 기존 파일을 그대로 둡니다)`가 있습니다. 다른 속성도 다시 주지 않았지만 `setup`이 저장한 이전 입력값을 써서 `appsettings.override.json`의 ServerPortalUrl과 ProtectionMode가 S-39에서 준 값 그대로입니다(INS-003 BR-39) |
| INS-002/S-44 | 폐쇄망에서 함수 주소 계산 (테스트 VM, 인터넷 차단, `C:\Symbols` 비어 있음) | 인터넷이 차단되고 `C:\Symbols`가 비어 있는 VM에서 `msiexec /i PurplexAgent-<버전>.msi /qn RUN_OFFSET_EXTRACTION=1`을 실행합니다 | 종료 코드는 0 또는 3010입니다. 설치는 시작부터 끝까지 5분 안에 끝납니다. `install-setup.log`에 `경고: 함수 주소 계산 (`으로 시작하는 줄이 있고 마지막 줄은 `종료 코드 0`입니다 |
| INS-002/S-45 | 서비스 프로세스 재시작 (테스트 VM) | S-39로 설치되어 서비스가 RUNNING인 VM에서 관리자 권한으로 `taskkill /f /im purplex-agent.exe`를 실행합니다 | 15초 안에 `sc query PurplexAgent`가 다시 RUNNING입니다. 새 프로세스 ID는 죽기 전과 다릅니다 |
| INS-002/S-46 | 제거 (테스트 VM) | S-39로 설치된 VM에서 `msiexec /x PurplexAgent-<버전>.msi /qn /l*v uninstall.log`를 실행합니다 | 종료 코드는 0 또는 3010입니다. `sc query PurplexAgent`는 서비스가 없다고 답합니다. 재부팅 뒤 `C:\Program Files\PurpleXAgent`가 없습니다. `C:\ProgramData\PurpleXAgent\rules\samples\`가 없습니다. `C:\ProgramData\PurpleXAgent\rules\ldap-rules.json`과 `.portal-token`이 없습니다(`KEEP_DATA` 없이 제거하면 데이터를 지우고 토큰은 늘 지움, INS-003 BR-32·BR-33) |
| INS-002/S-52 | MSI로 토큰만 바꾸기 (테스트 VM, 제품 설치 상태) | 설치에 쓴 MSI로 `msiexec /i <MSI> /qn TOKEN_ONLY=1 PORTAL_TOKEN=T /l*v token.log`를 실행합니다 | 종료 코드 0이고 `.portal-token`이 바뀌며 서비스가 다시 시작됩니다. `appsettings.override.json`은 그대로이고 `token.log`와 `token-change.log`에 T가 없습니다 |

### INS-003 제거·업그레이드·이전 입력값

S-41·S-42는 개발 PC에서 설치 없이, S-43~S-51은 설치 전 스냅샷이 있는 테스트 VM(도메인 컨트롤러)에서 사람이 실행합니다. 개발 PC에서는 MSI를 설치하거나 제거하지 않고 `uninstall`을 SYSTEM 계정으로 실행하지 않습니다. 근거 스펙은 INS-003입니다. 아래 `<버전>`은 `version.props`의 제품 버전입니다. 포털이 받은 메시지는 시험용 포털의 수신 기록으로 확인합니다.

| 시나리오 ID | 영역 | 절차 | 기대 결과 |
| --- | --- | --- | --- |
| INS-003/S-41 | 실행기로 MSI 만들기 (개발 PC 또는 quality-gate, 설치 없음) | 1) 구현이 반영된 작업 트리에서, 저장소 밖의 폴더로 이동합니다. 2) 저장소의 `build-msi.cmd`를 전체 경로로 실행합니다 | 종료 코드는 0이고 WiX 출력에 오류(error)가 없습니다. INS-002/S-37에 적은 경고 말고 새로 생긴 경고가 있으면 그 목록을 결과에 적습니다 |
| INS-003/S-42 | MSI 표 읽기 전용 확인 (개발 PC 또는 quality-gate, 읽기 전용 COM, 설치 없음) | S-41로 만든 `install\bin\Release\PurplexAgent-<버전>.msi`를 Windows Installer COM `OpenDatabase(<경로>, 0)`으로 읽기 전용으로 열어 CustomAction, InstallExecuteSequence(순서 번호와 Condition), ServiceControl, Registry, Property 표를 읽습니다 | CustomAction의 MarkAgentRemoval·RunAgentCleanup은 Type=3154, UnmarkAgentRemoval은 Type=3410, RunAgentSetup은 Type=11282이고 넷 모두 Source=AgentExe입니다. 순서 번호는 UnmarkAgentRemoval < MarkAgentRemoval < StopServices < RunAgentCleanup < RemoveFiles이고 InstallServices < RunAgentSetup < StartServices입니다. 제거 Custom Action 셋의 Condition은 `REMOVE~="ALL" AND NOT UPGRADINGPRODUCTCODE`입니다. ServiceControl은 2행이고 AgentServiceStart는 Event=1·Wait=0, AgentServiceStop은 Event=162·Wait=1입니다. Registry에 키 `SYSTEM\CurrentControlSet\Services\PurplexAgent`의 행이 없습니다. Property에 AGENT_PROFILE 행이 없고 RUN_OFFSET_EXTRACTION=0이며, SecureCustomProperties에 설치 속성 9개와 KEEP_DATA가 모두 있습니다 |
| INS-003/S-43 | 기본 제거 (테스트 VM, Both 모드, LDAP 보호가 돌고 우리 필터가 있는 상태) | 1) PROTECTION_MODE=Both, SERVER_PORTAL_URL=<시험 포털>, PORTAL_TOKEN=<시험 토큰>으로 설치해 `lsass.exe`에 `purplex-ldap.dll`이 있고 부록 B.3 필터가 걸린 VM을 준비하고 `certs\client.crt`를 넣습니다. 2) 관리자 권한으로 `msiexec /x PurplexAgent-<버전>.msi /qn /l*v uninstall.log`를 실행합니다 | 종료 코드는 0 또는 3010이고 VM이 재부팅되지 않습니다. 시험용 포털은 이 에이전트의 unregister를 받고 종료 heartbeat는 받지 않습니다. 제거가 끝난 직후 `lsass.exe`의 모듈 목록에 `purplex-ldap.dll`이 없습니다. Windows 필터 도구(`netsh wfp show filters` 등)에서 우리 공급자의 필터·하위 계층·공급자가 보이지 않습니다. `C:\ProgramData\PurpleXAgent`에는 `certs\client.crt`와 `uninstall.log`만 있고 `uninstall.log`의 마지막 줄은 `종료 코드 0`입니다. `HKLM\Software\PurpleXAgent` 키와 Application 로그의 원본 `PurplexAgent` 등록이 없습니다. `sc query PurplexAgent`는 서비스가 없다고 답합니다. MSI 기록 `uninstall.log`와 `C:\ProgramData\PurpleXAgent\uninstall.log` 어디에도 시험 토큰이 없습니다 |
| INS-003/S-44 | KEEP_DATA=1 제거와 다시 설치 (테스트 VM) | 1) S-43과 같이 설치하고 운영자 규칙을 넣습니다. 2) `msiexec /x PurplexAgent-<버전>.msi /qn KEEP_DATA=1`을 실행합니다. 3) `msiexec /i PurplexAgent-<버전>.msi /qn`을 속성 없이 실행합니다 | 제거 뒤 `rules\ldap-rules.json`, `logs\`, `certs\`, `HKLM\Software\PurpleXAgent\Settings`가 남아 있고 `.portal-token`은 없습니다. 다시 설치한 뒤 `appsettings.override.json`의 ServerPortalUrl과 ProtectionMode가 처음 설치 값입니다. `install-setup.log`에 `완료: 이전 입력값 (가져온 값 2개: SERVER_PORTAL_URL, PROTECTION_MODE)`와 `경고: 포털 토큰 (속성이 비어 있어 기존 파일을 그대로 둡니다)`가 있습니다 |
| INS-003/S-45 | 속성 없는 업그레이드 (테스트 VM, LDAP 보호가 돌고 우리 필터가 있는 상태) | 1) S-43과 같이 AGENT_PROFILE=Dev로 설치합니다. 2) `version.props`만 올려 새 MSI를 작업 트리에서 임시로 만듭니다(커밋하지 않음). 3) 우리 필터 수, `rules\ldap-rules.json`의 바이트, `.portal-token`의 해시를 기록합니다. 4) `msiexec /i <새 MSI> /qn /l*v upgrade.log`를 속성 없이 실행합니다 | 종료 코드는 0 또는 3010이고 VM이 재부팅되지 않으며 `upgrade.log`에 오류 1072·1923이 없습니다. `lsass.exe`에 업그레이드 전의 `purplex-ldap.dll`이 그대로 있습니다. 시험용 포털은 종료 heartbeat와 새 register를 받고 unregister는 받지 않습니다. 우리 필터 수, 규칙 파일의 바이트, 토큰 파일의 해시가 업그레이드 전과 같습니다. `appsettings.override.json`의 ServerPortalUrl·ProtectionMode와 서비스 키의 `Environment` 값 `PURPLEX_PROFILE=Dev`가 처음 설치 값입니다. `C:\ProgramData\PurpleXAgent\uninstall.log`가 없습니다 |
| INS-003/S-46 | 복구 (테스트 VM) | 1) S-43과 같이 설치된 VM에서 `.portal-token`의 해시와 `appsettings.override.json`의 키·값을 기록합니다. 2) `msiexec /fa PurplexAgent-<버전>.msi /qn`을 실행합니다 | `.portal-token`의 해시와 `appsettings.override.json`의 키·값이 복구 전과 같습니다. 서비스가 RUNNING이고 `lsass.exe`에 `purplex-ldap.dll`이 있습니다 |
| INS-003/S-47 | 서비스를 먼저 멈춘 제거 (테스트 VM) | 1) S-43과 같이 설치된 VM에서 `sc stop PurplexAgent`로 서비스를 멈춥니다. 2) `msiexec /x PurplexAgent-<버전>.msi /qn`을 실행합니다 | 시험용 포털은 제거 때 아무 메시지도 받지 않습니다. `C:\ProgramData\PurpleXAgent\uninstall.log`에 `완료: 서비스 멈춤 확인`, `완료: 제거 표시 파일`, `완료: LDAP DLL 빼기`가 있습니다. `lsass.exe`에 `purplex-ldap.dll`이 없습니다 |
| INS-003/S-48 | Rpc 모드 제거 (테스트 VM, Rpc 모드) | PROTECTION_MODE=Rpc로 설치해 RPC 서비스 프로세스에 `purplex-rpc.dll`이 있고 부록 B.3 필터가 걸린 VM에서 `msiexec /x PurplexAgent-<버전>.msi /qn`을 실행합니다 | 종료 코드는 3010입니다. 우리 공급자의 필터가 없습니다. 재부팅 전 `C:\Program Files\PurpleXAgent\purplex-rpc.dll`이 남아 있고, 재부팅 뒤 `C:\Program Files\PurpleXAgent`가 없습니다 |
| INS-003/S-49 | 정리 한 단계가 실패하는 제거 (테스트 VM) | 1) S-43과 같이 설치된 VM에서 다른 관리자 창이 `C:\ProgramData\PurpleXAgent\logs` 안의 파일 하나를 공유 없이 열어 둡니다. 2) `msiexec /x PurplexAgent-<버전>.msi /qn`을 실행합니다 | 종료 코드는 0 또는 3010이고 프로그램 목록에 Purplex Agent가 없습니다. `C:\ProgramData\PurpleXAgent\uninstall.log`에 `지우지 못함: logs\`로 시작하는 줄과 `경고: 데이터 정리 (지우지 못한 항목 1개)`가 있고 마지막 줄은 `종료 코드 1`입니다 |
| INS-003/S-50 | 30초 안에 멈추지 않는 서비스 (테스트 VM, Sysinternals PsSuspend) | 1) S-43과 같이 설치된 VM에서 `pssuspend`로 `purplex-agent.exe` 프로세스를 일시 정지합니다. 2) `msiexec /x PurplexAgent-<버전>.msi /qn /l*v slow.log`를 실행합니다 | 종료 코드와 `slow.log`의 StopServices 부분(오류 1921 여부)을 결과에 적습니다. 제거가 실패로 끝나면 구현자는 멈추고 INS-003 spec.md 3.13절을 고칩니다 |
| INS-003/S-51 | MSI 두 번 눌러 설치 (INS-005/S-13으로 대체, 테스트 VM, 바탕 화면) | (INS-005 승인으로 설치 화면이 생겨 이 시험은 INS-005/S-13으로 대체됩니다. 시나리오 ID는 지우지 않습니다. 아래는 바뀌기 전의 내용이므로 실행하지 않습니다) S-44의 KEEP_DATA=1 제거 뒤로 `HKLM\Software\PurpleXAgent\Settings`가 남은 VM에서, 탐색기에서 `PurplexAgent-<버전>.msi`를 두 번 눌러 설치합니다 | 진행 표시 말고 입력을 받는 화면이 나오지 않습니다. 설치가 끝난 뒤 `appsettings.override.json`의 ServerPortalUrl이 처음 설치 값이고 서비스가 RUNNING입니다 |

### INS-004 코드 서명·버전 리소스·출시 점검

S-27~S-29는 개발 PC에서 설치와 인증서 없이 실행합니다. S-30·S-32는 서명 PC(출시 담당이 서명 인증서를 준비해 둔 빌드용 PC)에서, S-33~S-36은 설치 전 스냅샷이 있는 테스트 VM(도메인 컨트롤러)에서 사람이 실행합니다. 개발 PC에서는 인증서를 만들거나 인증서 저장소에 넣지 않습니다. 근거 스펙은 INS-004입니다. 아래 `V`와 `<버전>`은 `version.props`의 제품 버전입니다.

| 시나리오 ID | 영역 | 절차 | 기대 결과 |
| --- | --- | --- | --- |
| INS-004/S-27 | 서명 인수 없이 만든 파일의 버전 (개발 PC 또는 quality-gate, 설치 없음) | 1) 구현이 반영된 작업 트리에서, 저장소 밖의 폴더로 이동합니다. 2) 저장소의 `build-msi.cmd`를 전체 경로로 실행합니다. 3) `install\publish`의 파일에서 `(Get-Item <파일>).VersionInfo`와 `Get-AuthenticodeSignature`를 읽습니다 | 종료 코드는 0이고 마지막 줄은 `빌드 완료: install/bin/Release/PurplexAgent-V.msi (건너뛴 단계 2개)`, 그 앞 줄은 `서명하지 않은 MSI입니다. 테스트 VM에서만 쓰세요`입니다. `purplex-rules.dll`·`purplex-ldap.dll`·`purplex-rpc.dll`은 FileVersion이 V.0, ProductVersion이 V, CompanyName이 Purplex, ProductName이 Purplex Agent, OriginalFilename이 파일 이름입니다. FileDescription은 차례로 `Purplex rule engine`, `Purplex LDAP protection`, `Purplex RPC protection`입니다. `purplex-agent.exe`의 버전 숫자 네 자리는 V의 세 자리와 0입니다. `purplex-ldap.dll`의 서명 상태는 NotSigned이고 `symsrv.dll`·`dbghelp.dll`의 서명자 주체에 `Microsoft Corporation`이 있습니다 |
| INS-004/S-28 | `version.props`만 바꾸고 다시 빌드 (개발 PC, 값은 임시로 바꾸고 커밋하지 않음) | 1) S-27 뒤의 `build/msvc-x64`를 그대로 둡니다. 2) `version.props`의 값을 V보다 높은 V2로 바꿉니다. 3) `cmake --build --preset release --target purplex-ldap`만 실행합니다 | `build\msvc-x64\bin\Release\purplex-ldap.dll`과 `purplex-rules.dll`의 FileVersion이 V2.0입니다. 시험 뒤 `version.props`를 원래 값으로 되돌리고 `git status`에 `version.props`가 없습니다 |
| INS-004/S-29 | 틀린 버전 값 (개발 PC, 값은 임시로 바꾸고 되돌림) | `version.props`의 PurplexVersion을 `2.0`, `256.0.0`, `v2.0.0`으로 하나씩 바꾸고 그때마다 `cmake --preset msvc-x64`를 실행합니다 | 세 번 모두 종료 코드가 0이 아니고 출력에 `version.props의 PurplexVersion을 읽을 수 없습니다: `가 있습니다. 시험 뒤 `version.props`를 원래 값으로 되돌립니다 |
| INS-004/S-30 | 실제 서명 빌드 (서명 PC, 사람이 준비한 인증서와 타임스탬프 주소) | 1) 콘솔 출력을 `build-console.txt`로 저장하도록 준비합니다. 2) 현재 사용자 저장소의 코드 서명 인증서(지문 X)로 `build-msi.cmd -SignThumbprint X -TimestampUrl <타임스탬프 주소>`를 실행합니다. 3) 비밀번호가 걸린 PFX 파일 K와 환경 변수 `PURPLEX_SIGN_PFX_PASSWORD`를 준비해 `build-msi.cmd -SignPfx K -TimestampUrl <타임스탬프 주소>`를 실행하고 같은 것을 확인합니다 | 두 방식 모두 종료 코드는 0이고 마지막 줄은 `빌드 완료: install/bin/Release/PurplexAgent-<버전>.msi (건너뛴 단계 0개)`입니다. `install\publish`의 `purplex-agent.exe`·`purplex-ldap.dll`·`purplex-rpc.dll`·`purplex-rules.dll`과 MSI의 5개 파일에서 `signtool verify /pa /v`가 0으로 끝나고 타임스탬프가 있다고 나옵니다. 같은 5개 파일의 `Get-AuthenticodeSignature`는 Status Valid이고 TimeStamperCertificate가 비어 있지 않습니다. `symsrv.dll`·`dbghelp.dll`의 SHA256 해시가 Windows Kits `Debuggers\x64` 원본과 같습니다. `build-console.txt`와 `install\publish`, `install\bin`, `build`, `artifacts` 아래 모든 파일에서 비밀번호 글자를 찾으면 0건입니다 |
| INS-004/S-32 | 응답 없는 타임스탬프 주소 (서명 PC) | 1) S-30의 지문 인증서를 준비하고 `install\bin\Release`에 MSI가 없는 상태로 둡니다. 2) `build-msi.cmd -SignThumbprint X -TimestampUrl http://127.0.0.1:9/`을 실행합니다 | 종료 코드는 1입니다. `코드 서명 실패: purplex-agent.exe (종료 코드 `로 시작하는 줄과 `단계 실패: 코드 서명 (종료 코드 1)`이 있습니다. `install\bin\Release`에 `PurplexAgent-<버전>.msi`가 없습니다 |
| INS-004/S-33 | 서명된 MSI 설치 (테스트 VM, 설치 전 스냅샷) | S-30으로 만든 MSI를 INS-002/S-39와 같은 설치 속성으로 관리자 권한에서 `msiexec /i PurplexAgent-<버전>.msi /qn /l*v install.log <속성>`으로 설치합니다 | 종료 코드는 0 또는 3010이고 VM이 재부팅되지 않습니다. `C:\Program Files\PurpleXAgent`의 우리 파일 4개는 서명 상태가 Valid이고 서명자가 S-30의 인증서입니다. 같은 폴더의 `symsrv.dll`·`dbghelp.dll` 서명자는 Microsoft Corporation입니다. 서비스 `PurplexAgent`가 RUNNING이고 `lsass.exe`의 모듈 목록에 `C:\Program Files\PurpleXAgent\purplex-ldap.dll`이 있습니다 |
| INS-004/S-34 | WDAC 서명자 규칙 (WDAC를 켠 테스트 VM, 정책은 사람이 준비) | 1) S-30 인증서를 서명자 규칙으로 허용하는 WDAC 정책을 강제 모드로 적용하고 재부팅합니다. 2) S-33과 같이 PROTECTION_MODE=Both로 설치합니다 | 서비스가 RUNNING이 된 뒤 `lsass.exe`에 `purplex-ldap.dll`이, RPC 대상 프로세스 하나 이상에 `purplex-rpc.dll`이 있습니다. `Microsoft-Windows-CodeIntegrity/Operational` 로그에 설치 뒤 `C:\Program Files\PurpleXAgent` 아래 파일에 대한 이벤트 3033·3077이 없습니다. `purplex-agent.exe status`의 종료 코드가 0입니다 |
| INS-004/S-35 | 재부팅 5회 (Windows Server 2016·2019·2022 도메인 컨트롤러, 설치 전 스냅샷) | OS마다 S-33과 같이 서명된 MSI를 PROTECTION_MODE=Both로 설치하고 시작 시각 T0를 기록합니다. 관리자가 `shutdown /r /t 0`으로 재부팅하고, 로그인해 서비스가 RUNNING이 된 뒤 다음 재부팅을 하기를 5번 되풀이합니다 | 매 부팅 뒤 `lsass.exe`에 `purplex-ldap.dll`이 있고 `purplex-agent.exe status`의 종료 코드가 0입니다. T0 뒤 Application 로그의 이벤트 1000(응용 프로그램 오류) 가운데 `lsass.exe`의 것이 없습니다. T0 뒤 System 로그의 이벤트 1074(요청한 재부팅)가 정확히 5개이고 이벤트 41·6008(예상하지 못한 종료)이 없습니다 |
| INS-004/S-36 | 서명된 MSI 업그레이드 (테스트 VM) | 1) S-33과 같이 버전 V를 설치합니다. 2) `version.props`만 V2로 올려 S-30처럼 서명한 MSI를 작업 트리에서 임시로 만듭니다(커밋하지 않음). 3) `msiexec /i PurplexAgent-V2.msi /qn`을 속성 없이 실행하고, 종료 코드가 3010이면 재부팅합니다 | 프로그램 목록의 Purplex Agent 버전이 V2이고 항목이 하나입니다. `C:\Program Files\PurpleXAgent`의 우리 파일 4개는 FileVersion이 V2.0이고 서명 상태가 Valid입니다. `lsass.exe`가 불러온 `purplex-ldap.dll` 파일의 FileVersion이 V2.0입니다 |

### INS-005 설치 화면

S-10~S-12는 개발 PC에서 설치 없이, S-13~S-20과 S-22는 설치 전 스냅샷이 있는 테스트 VM(도메인 컨트롤러, 시험용 포털)에서 사람이 눈으로 보며 실행합니다. 개발 PC에서는 MSI를 설치하거나 제거하지 않습니다. 근거 스펙은 INS-005입니다. 아래 `<MSI>`는 `install\bin\Release\PurplexAgent-<버전>.msi`이고 `T`는 시험 토큰 `tok-INS005-xyz`입니다. 화면 설치도 `msiexec /i <MSI> /l*v <기록 파일>`로 시작해 자세한 기록을 남깁니다. "BR-13의 9개"는 화면이 뜨기 전에 지난번 값과 기본값을 넣는 동작 `PxFill*`·`PxDefault*`·`PxShow*`입니다.

| 시나리오 ID | 영역 | 절차 | 기대 결과 |
| --- | --- | --- | --- |
| INS-005/S-10 | 실행기로 MSI 만들기 (개발 PC 또는 quality-gate, 설치 없음) | 1) 구현이 반영된 작업 트리와 NuGet에 닿는 빌드 PC를 준비합니다. 2) 저장소 밖의 폴더에서 전체 경로로 `build-msi.cmd`를 실행합니다 | 종료 코드는 0이고 WiX 출력에 오류(error)가 없습니다. INS-002/S-37에 적은 경고 말고 새로 생긴 경고가 있으면 그 목록을 결과에 적습니다 |
| INS-005/S-11 | MSI 표 읽기 전용 확인 (개발 PC, 읽기 전용 COM, 설치 없음) | S-10의 MSI를 읽기 전용(`OpenDatabase(<경로>, 0)`)으로 열어 `Dialog`, `Control`, `ControlEvent`, `AppSearch`, `RegLocator`, `CompLocator`, `CustomAction`, `InstallUISequence`, `InstallExecuteSequence`, `Property`, `MsiLockPermissionsEx` 표를 읽습니다 | 대화 상자 `PurplexConnectionDlg`·`PurplexTransportDlg`·`PurplexExistingDlg`·`PurplexInputNoticeDlg`가 있습니다. `PROTECTION_MODE`·`KEEP_DATA`·`PORTAL_TOKEN`에 이어진 컨트롤이 없으며, 우리 대화 상자의 `Text`에 0x7F보다 큰 글자가 없습니다. `PurplexTransportDlg`의 `Next`에 `[USE_TLS]`·`[GRPC_TLS]`·`[RUN_OFFSET_EXTRACTION]` 행이 값 1과 0으로 2개씩 있습니다. `RegLocator` 6행은 Root=2, Type=18이고 `CompLocator` 표는 없거나 행이 없습니다. BR-13의 9개와 `PxFixFolder`는 Type=51, `PxStartOldRemoval`은 Type=226이고 INS-003의 Custom Action 4행은 그대로입니다. BR-13의 9개는 `InstallUISequence`에서 `AppSearch` 뒤, `CostFinalize` 앞에 정해진 순서로 있고 `PxFixFolder`도 `CostFinalize` 앞에 있습니다. `InstallExecuteSequence`에는 BR-13의 9개와 `PxStartOldRemoval`이 없고, `PxFixFolder`가 `CostFinalize` 앞에 있으며, INS-003/S-42의 순서 조건이 그대로입니다. `AGENT_PROFILE` 행이 없고 `RUN_OFFSET_EXTRACTION`=0이며 `MsiHiddenProperties`에 `PORTAL_TOKEN`이 있습니다. `MsiLockPermissionsEx` 표는 없거나 행이 없습니다 |
| INS-005/S-12 | 설치 없이 연 세션의 미리 채우기 우선순위 (개발 PC, 설치 없음) | S-10의 MSI를 `Installer.UILevel=2`로 `OpenPackage`해 아래 속성을 넣고, BR-13의 1~9번 Custom Action을 차례로 `DoAction`합니다(`AppSearch`는 돌리지 않음). 입력 9가지: (1) 아무것도 없음 (2) `PX_LAST_PROFILE`=Dev, `PX_LAST_PORTAL_URL`=https://p1.example (3) `PX_LAST_PROFILE`=Dev, `AGENT_PROFILE`=Local (4) `PX_LAST_PORTAL_TLS`=0 (5) `PX_LAST_PORTAL_TLS`=0, `USE_TLS`=TRUE (6) `PX_LAST_GRPC_TLS`=1 (7) `PX_LAST_GRPC_TLS`=1, `GRPC_TLS`=0 (8) `RUN_OFFSET_EXTRACTION`=1 (9) `PX_LAST_CERT_DIR`=D:\certs, `TLS_CERT_DIR`=E:\pki | 차례로 (1) `AGENT_PROFILE`=Production, `AGENT_ID`=auto, `PxScreenPortalTls`=1이고 `PxScreenGrpcTls`·`PxScreenOffsets`·`SERVER_PORTAL_URL`·`TLS_CERT_DIR`은 비어 있습니다 (2) `AGENT_PROFILE`=Dev, `SERVER_PORTAL_URL`=https://p1.example (3) `AGENT_PROFILE`=Local (4) `PxScreenPortalTls`가 비어 있음 (5) `PxScreenPortalTls`=1 (6) `PxScreenGrpcTls`=1 (7) `PxScreenGrpcTls`가 비어 있음 (8) `PxScreenOffsets`=1 (9) `TLS_CERT_DIR`=E:\pki |
| INS-005/S-13 | 처음 화면 설치 (테스트 VM, 제품 없음, `HKLM\Software\PurpleXAgent` 없음. INS-003/S-51을 대체) | `msiexec /i <MSI> /l*v first.log`로 시작해 포털 주소에 <시험 포털>을 넣고 나머지는 그대로 둔 채 설치합니다 | 화면은 환영, 서버 연결, TLS·고급, 설치 확인, 진행, 완료 순서이고 설치 폴더 선택 화면과 라이선스 화면이 없습니다. 서버 연결 화면의 기본값은 프로필 Production, 에이전트 ID auto이고 토큰 칸이 없습니다. TLS·고급 화면은 포털 TLS 켜짐, gRPC TLS 꺼짐, 함수 위치 확인 꺼짐이고 문구가 INS-005 spec.md BR-19 표와 같습니다. 종료 코드는 0 또는 3010이고 VM이 재부팅되지 않으며 재부팅을 묻는 창이 없습니다. 서비스가 RUNNING이고 `lsass.exe`가 `C:\Program Files\PurpleXAgent\purplex-ldap.dll`을 불러왔습니다. `HKLM\Software\PurpleXAgent\Settings`에 AGENT_PROFILE=Production, AGENT_ID=auto, USE_TLS=1, GRPC_TLS=0이 있습니다. `first.log`와 `C:\ProgramData\PurpleXAgent\install-setup.log` 어디에도 토큰 글자가 없습니다 |
| INS-005/S-14 | 업그레이드 화면의 지난번 값과 끈 체크 (테스트 VM, S-13 상태) | 1) 레지스트리를 SERVER_PORTAL_URL=<시험 포털>, AGENT_PROFILE=Dev, USE_TLS=1로 맞추고 `.portal-token`의 해시를 기록합니다. 2) `version.props`만 올린 새 MSI를 작업 트리에서 임시로 만듭니다(커밋하지 않음). 3) 새 MSI를 두 번 눌러 기존 설치 화면에서 Reinstall을 고르고, 포털 TLS 체크만 끄고 설치합니다 | 기존 설치 화면에 Reinstall·Uninstall 단추와 재부팅 안내문이 있습니다. 설치 폴더 선택 화면 없이 서버 연결 화면은 <시험 포털>·Dev·auto, TLS·고급 화면은 포털 TLS 켜짐으로 나옵니다. 업그레이드 뒤 `purplex-agent.exe`는 `C:\Program Files\PurpleXAgent`에 있습니다. 종료 코드는 0 또는 3010이고 재부팅을 묻는 창이 없습니다. `appsettings.override.json`의 PortalTls가 false이고 레지스트리 USE_TLS가 0입니다. `install-setup.log`에 `완료: 포털 토큰 (내장 값)`이 있습니다 |
| INS-005/S-15 | 화면 설치에서 명령줄 우선 (테스트 VM, S-14 상태, 레지스트리 AGENT_PROFILE=Dev) | `msiexec /i <같은 판 다른 빌드 MSI> AGENT_PROFILE=Local GRPC_TLS=1`로 화면을 열어 Reinstall까지 가서 서버 연결·TLS·고급 화면을 보고 그대로 설치합니다 | 프로필 목록 상자는 Local, gRPC TLS 체크는 켜짐입니다. 설치 뒤 서비스 키의 `Environment` 값은 `PURPLEX_PROFILE=Local`입니다 |
| INS-005/S-16 | 같은 MSI의 Reinstall (테스트 VM) | 1) 지금 설치된 것과 같은 MSI 파일을 준비하고 `install-setup.log`의 수정 시각을 기록합니다. 2) MSI를 두 번 눌러 유지관리 환영 화면, 기존 설치 화면, Reinstall, 서버 연결, TLS·고급 순서로 가서 에이전트 ID를 `dc-ui-01`로 바꾸고 Next를 누릅니다 | 설치 폴더 화면과 설치 확인 화면 없이 진행 화면으로 갑니다. 끝난 뒤 `install-setup.log`의 수정 시각이 바뀌었고 `appsettings.override.json`의 AgentId가 `dc-ui-01`이며 서비스가 RUNNING입니다 |
| INS-005/S-17 | 같은 MSI의 Uninstall (테스트 VM, LDAP 보호가 돌고 우리 필터가 있는 상태) | 같은 MSI 파일로 설치되어 `lsass.exe`에 `purplex-ldap.dll`이 있는 VM에서, MSI를 두 번 눌러 기존 설치 화면에서 Uninstall을 누릅니다 | 종료 코드는 0 또는 3010이고 재부팅을 묻는 창이 없습니다. 시험용 포털이 unregister를 받습니다. `C:\ProgramData\PurpleXAgent\uninstall.log`에 `완료: LDAP DLL 빼기`와 `완료: Windows 필터 지우기`로 시작하는 줄이 있습니다. `.portal-token`과 `HKLM\Software\PurpleXAgent`가 없습니다 |
| INS-005/S-18 | 다른 판의 Uninstall (테스트 VM, 낮은 판이 설치되어 `lsass.exe`에 `purplex-ldap.dll`이 있는 상태) | 새 판 MSI를 두 번 눌러 기존 설치 화면에서 Uninstall을 누르고, 새로 뜬 제거 창에서 제거를 확인합니다 | Uninstall 설명 글자는 `Opens the removal of the installed version in a new window and closes this setup.`입니다. 새 판 설치는 아무것도 설치하지 않고 끝납니다. 옛 판 제거가 끝난 뒤 `uninstall.log`에 `완료: LDAP DLL 빼기`가 있고 프로그램 목록에 Purplex Agent가 없습니다 |
| INS-005/S-19 | 명령줄을 깨뜨리는 입력 알림 (테스트 VM, 제품 없음) | 처음 설치에서 한 번에 한 칸씩 넣고 Next를 누릅니다. 서버 연결 화면의 포털 주소 `portal.example`, 포털 주소 `https://a"b`, 에이전트 ID `dc01\`, TLS·고급 화면의 인증서 폴더 `D:\certs\` | 네 번 모두 입력 알림 창이 뜨고 OK를 누르면 같은 화면에 머뭅니다. 문구는 차례로 `The management portal URL must start with http:// or https://.`, `The management portal URL must not contain a double quotation mark (") or end with a backslash (\).`, `The agent ID must not contain a double quotation mark (") or end with a backslash (\).`, `The TLS certificate folder must not contain a double quotation mark (") or end with a backslash (\).`입니다 |
| INS-005/S-20 | 무인 설치는 그대로 (테스트 VM, 제품 없음) | `msiexec /i <MSI> /qn SERVER_PORTAL_URL=<시험 포털> PROTECTION_MODE=Ldap AGENT_PROFILE=Dev PORTAL_TOKEN=T /l*v qn.log`를 실행합니다 | 종료 코드는 0 또는 3010이고 어떤 창도 뜨지 않습니다. `appsettings.override.json`의 키는 ServerPortalUrl, ProtectionMode와 인증서 경로 셋뿐이고 PortalTls·GrpcTls·AgentId 키가 없습니다. 레지스트리에는 SERVER_PORTAL_URL, PROTECTION_MODE, AGENT_PROFILE만 있고 USE_TLS·GRPC_TLS·AGENT_ID 값이 없습니다. `purplex-agent.exe`는 `C:\Program Files\PurpleXAgent`에 있습니다. `qn.log`에 T가 없습니다 |
| INS-005/S-22 | 명령줄에 `INSTALLFOLDER=D:\Apps`를 줘도 기본 폴더에 설치 (테스트 VM, 제품 없음. `D:\Apps`에 다른 파일이 있음) | 1) `D:\Apps`의 파일 목록과 `icacls D:\Apps` 결과를 적어 둡니다. 2) `msiexec /i <MSI> /qn INSTALLFOLDER=D:\Apps`를 실행합니다 | `purplex-agent.exe`는 `C:\Program Files\PurpleXAgent`에 있습니다. `D:\Apps`의 파일 목록과 `icacls` 결과는 설치 전과 같고 `D:\Apps\PurpleXAgent`는 없습니다 |

### PORTAL-004 주입·적용 상태 보고

아래 시험은 설치 전 스냅샷이 있는 테스트 DC(도메인 컨트롤러)와 시험용 포털에서 사람이 합니다. 개발 PC에서는 서비스를 띄우거나 주입하지 않습니다. 로그 번호(L1, R2, W1)와 응답 문구 번호(M15)는 PORTAL-004 스펙 4.4·4.5절의 번호입니다.

| 시나리오 ID | 영역 | 절차 | 기대 결과 |
| --- | --- | --- | --- |
| PORTAL-004/S-42 | LDAP DLL 응답 없음 (테스트 DC, LSASS에 DLL이 있고 디버거를 붙일 수 있는 상태) | 1) 디버거로 LSASS 안의 규칙 수신 스레드를 멈춥니다. 2) 포털에서 LDAP 규칙을 배포합니다. 3) heartbeat, `purplex-agent status`, 조회(`ldap_config_pull`)를 확인합니다. 4) 서비스를 다시 시작하고 다시 조회합니다. 5) 스레드를 풀고 다음 규칙을 배포합니다. 6) 첫 후킹 설정 문서를 10초 넘게 받지 못하는 상태도 만들어 `protection_removed`의 사유를 확인합니다 | 배포 응답은 바로 성공이고, 응답이 올 때까지 조회의 `message`는 `waiting: …`입니다. 로그에 L1이 세 번 있고, 40초 무렵 에이전트가 공유 메모리를 이전 문서로 다시 씁니다(규칙 파일은 새 문서 그대로). 상태는 `warn`이고 heartbeat `message`에 `규칙 갱신 실패: `가 붙으며 `status` 종료 코드는 1입니다. 조회의 `message`는 `error: …`입니다. 조회에 `no_response` 항목이 있고 다시 시작해도 남습니다. 스레드를 풀면 DLL이 되돌린 문서를 적용하고, 다음 배포가 확인되면 항목이 사라집니다. 해제 사유는 `첫 후킹 설정 문서 대기 시간 초과 (10초)`와 글자가 같습니다 |
| PORTAL-004/S-43 | RPC 다시 시도 (테스트 DC, 백신이나 코드 무결성 정책으로 `spoolsv.exe`의 `purplex-rpc.dll` 로드를 막은 상태) | 1) 서비스를 시작합니다. 2) 정기 조사를 세 주기 넘게 기다립니다. 3) 에이전트 로그와 `rpc_config_pull` 응답을 확인합니다 | `spoolsv.exe` 주입 시도가 3번이고 R2 경고가 한 번 있습니다. 조회의 `spoolsv.exe` 항목은 `reason` `fail`, `attempts` 3이고 `ruleUpdated`는 `false`입니다. `lsass.exe`에는 다시 시도가 없습니다 |
| PORTAL-004/S-44 | 보호 프로세스 경고 (테스트 DC, 다른 RPC 대상은 모두 주입되어 현재 문서를 적용한 상태) | 정기 조사가 여러 번 돈 뒤 `rpc_config_pull`을 보내고 에이전트 로그를 확인합니다 | `csrss.exe` 같은 보호 프로세스의 W1 경고가 프로세스마다 한 번씩만 있습니다. `ruleUpdated`는 `true`이고 `notInjectedReason`은 `[]`입니다 |
| AGT-002/S-20 | 그룹 다시 만들기 (테스트 DC, 그룹 조건 block 규칙이 적용된 상태) | 1) 규칙의 그룹을 지우고 같은 이름으로 다시 만든 뒤 시험 사용자를 넣습니다. 2) `SidRefreshIntervalSec`(기본 600초)와 AD 복제 시간을 기다립니다. 3) 시험 사용자가 새로 로그온해 규칙 대상 요청을 보냅니다 | 서비스를 다시 시작하지 않아도 요청이 차단되고, 에이전트 로그에 옛 SID와 새 SID가 적힌 줄이 있습니다 |
| AGT-002/S-22 | AD 준비 전 조회 (테스트 DC, 그룹 조건 규칙이 있는 상태) | 1) 서버를 재부팅합니다(필요하면 AD 서비스 시작을 늦춥니다). 2) 에이전트 로그의 조회 실패 줄에서 원인 글자를 확인합니다. 3) AD가 준비된 뒤 상태와 판정을 확인합니다 | 원인이 `일시 실패`이고(`이름 없음`이면 스펙 AGT-002의 5절을 다시 봅니다), AD가 준비된 뒤 SID가 반영되며 상태 경고가 풀립니다 |

### LDAP-007 요청자 식별 보강

아래 시험은 테스트 DC에서 사람이 합니다. 개발 PC에서는 주입하지 않습니다.

| 시나리오 ID | 영역 | 절차 | 기대 결과 |
| --- | --- | --- | --- |
| LDAP-007/S-10 | 요청자 SID로 맞음 (테스트 DC, `purplex-ldap.dll`이 LSASS에 있음, `users`에 alice의 SID 글자만 적은 검색 차단 규칙 적용) | 1) DLL을 방금 주입해 이름 캐시를 비웁니다. 2) alice가 LDAP 검색을 한 번 보냅니다(bind 이름이 이름 항목과 다른 모양이면 더 좋습니다) | 검색 결과가 0건이고 이벤트의 `action`이 `Blocked`입니다. 이름 항목이 규칙에 없으므로 차단은 요청자 SID 비교로만 설명됩니다 |
| LDAP-007/S-11 | 그룹을 못 읽어도 요청자 SID로 맞음 (테스트 DC, 그룹 읽기가 실패하도록 만든 시험 빌드. 이 빌드는 저장소에 없으므로 시험할 사람이 `purplex-ldap/host/request_identity.cpp`의 그룹 읽기를 일부러 실패시켜 따로 만듭니다. `users`에 SID 항목이 있는 차단 규칙) | 시험 계정이 규칙에 맞는 검색을 보냅니다 | 요청이 차단되고 결과가 0건입니다 |
| LDAP-007/S-15 | 캐시가 비었을 때 첫 요청 차단 (테스트 DC, `users`가 `["CORP\\alice"]`인 검색 차단 규칙 적용, DLL을 방금 주입) | alice가 처음으로 LDAP 검색을 보냅니다 | 검색 결과가 0건이고 이벤트의 `action`이 `Blocked`입니다 |

### LDAP-008 LDAP 입력 상한 설정

아래 시험은 테스트 DC 또는 테스트 VM에서 사람이 합니다. 개발 PC에서는 주입하지 않습니다. `inputLimits`는 LDAP 규칙 문서의 `settings.inputLimits`입니다.

| 시나리오 ID | 영역 | 절차 | 기대 결과 |
| --- | --- | --- | --- |
| LDAP-008/S-18 | 낮춘 깊이 상한이 배포 뒤 바로 적용된다 (LDAP 보호가 돌고 있는 테스트 DC) | 1) `maxFilterDepth` 8이 든 규칙 문서를 배포하고 `config_updated`의 해시가 그 문서의 정규화 해시와 같은지 봅니다. 2) 깊이 8인 조건과 깊이 9인 조건으로 검색을 한 번씩 보냅니다. 3) 깊이 상한을 생략한 문서를 다시 배포하고 깊이 9 검색을 보냅니다. 4) AD의 `MaxReceiveBuffer` 기본값을 확인하고 깊이 32, 속성 1,024개 근처의 정상 요청도 한 번씩 보냅니다 | 2)에서 깊이 8 검색은 평소대로 결과를 받고 깊이 9 검색은 결과가 0건입니다. `InputLimit`이 `filter_depth`이고 새 해시가 적힌 `Blocked` 이벤트가 하나 있습니다. 3)에서 깊이 9 검색이 평소대로 결과를 받습니다. 4)의 정상 요청은 막히지 않습니다 |
| LDAP-008/S-19 | 범위 밖 상한 문서는 배포에서 거부되고 이전 보호가 남는다 (S-18의 `maxFilterDepth` 8 문서가 적용된 테스트 DC) | `maxFilterDepth` 33이 든 문서를 포털로 배포합니다 | 포털은 검증 실패 응답을 받고 오류에 `settings.inputLimits.maxFilterDepth: 8~32 범위를 벗어났습니다 (33)`가 있습니다. `ldap-rules.json`과 DLL의 해시는 바뀌지 않고 깊이 9 검색은 여전히 결과가 0건입니다 |
| LDAP-008/S-20 | 업그레이드 뒤 재부팅 전의 옛 DLL은 상한 문서를 거부하고 이전 규칙으로 보호한다 (이 스펙 이전 버전으로 LDAP 보호 중인 테스트 VM) | 1) 재부팅 없이 새 버전으로 업그레이드합니다. 2) `maxFilterDepth` 8이 든 문서를 배포합니다. 3) 이전 규칙에 걸리는 요청을 보냅니다. 4) 상한을 적지 않은 문서(또는 기본값만 적은 문서)를 배포합니다. 5) 재부팅한 뒤 2)의 문서를 다시 배포합니다 | 2)는 `config_rejected`(사유 `settings.inputLimits: 알 수 없는 키입니다`)가 오고 상태는 `warn`입니다. 3)은 이전 규칙대로 막힙니다. 4)와 5)는 `config_updated`가 옵니다 |
| LDAP-008/S-21 | 새 설치는 기본값이 적힌 규칙 파일로 보호를 시작한다 (규칙 폴더가 없는 테스트 VM) | MSI로 새로 설치합니다 | `C:\ProgramData\PurpleXAgent\rules\ldap-rules.json`의 바이트가 `contracts/rules/ldap-install-default.json`과 같습니다. LDAP DLL의 첫 `config_updated` 해시는 `contracts/rules/ldap-empty.hash`와 같습니다. `rules\samples\b1-1.json`에 `inputLimits` 기본값 여섯 개가 있습니다 |

### RPC-006 RPC 규칙 파일 하나와 규칙별 target

아래 시험은 설치 전 스냅샷이 있는 테스트 DC에서 사람이 합니다. 개발 PC에서는 영구 필터를 만들지 않고 주입하지도 않습니다. `target`은 RPC 규칙 하나가 어느 층에 쓰이는지 적는 키입니다(`dll`은 주입한 DLL만, `platform`은 Windows 내장 RPC 필터만, `both`는 둘 다). "섞은 파일"은 `contracts/rules/extra/rpc-target-mixed.json`, "b3 파일"은 `contracts/rules/appendix-b/b3.json`이고, "우리 필터 확인"은 관리자 명령 프롬프트에서 `purplex-agent.exe filters`를 실행하는 것입니다. 시험할 때마다 Windows 버전과 opnum 판별 결과를 적습니다.

| 시나리오 ID | 영역 | 절차 | 기대 결과 |
| --- | --- | --- | --- |
| RPC-006/S-21 | 섞은 파일에서 DCSync는 DLL이, EFSRPC 원격 호출은 Windows가 막는다 | 1) RPC DLL이 주입된 테스트 DC에서 `rpc-rules.json`을 섞은 파일로 둡니다. 2) DC가 아닌 PC에서 DCSync(인터페이스 `e3514235-4b06-11d1-ab04-00c04fc2dcd2`, opnum 3)를 시도합니다. 3) 같은 PC에서 EFSRPC를 원격으로 부릅니다. 4) 우리 필터를 확인합니다 | DCSync는 막히고 RPC 이벤트의 규칙 이름은 `DCSync 차단`입니다. EFSRPC 원격 호출은 막힙니다. `filters`에는 판정 필터 3개만 있고 `DCSync 차단`은 없습니다 |
| RPC-006/S-22 | 업그레이드 뒤 옛 파일은 읽지 않는다 | 1) 이전 버전에서 옛 b3 형식의 `rpc-platform-filters.json`으로 필터 3개를 만들고, `rpc-rules.json`에는 `target`이 `platform`이나 `both`인 규칙이 없게 둡니다. 2) 새 MSI로 업그레이드하고 서비스가 시작하기를 기다립니다. 3) 우리 필터, 옛 파일, 에이전트 로그를 확인합니다 | `filters`의 머리줄은 `decision=0 audit=0`입니다. 옛 파일은 바이트가 그대로 남아 있습니다. 에이전트 로그에 원인이 `규칙 없음`인 `Windows 내장 RPC 필터를 모두 지웠습니다` 줄이 있습니다. 재부팅 전에 `target`이 든 문서를 저장하면 RPC 프로세스의 옛 DLL은 거부하고 상태가 `warn`이며, 재부팅하면 적용됩니다 |
| RPC-006/S-23 | Windows 대상 규칙이 없는 포털 배포는 Windows 필터를 지운다 | 1) b3 파일을 적용해 판정 필터 3개와 기록 필터 3개가 있게 합니다. 2) 관리자가 포털에서 `target`이 `platform`이나 `both`인 규칙이 없는 RPC 규칙을 배포합니다. 3) 우리 필터를 확인합니다 | 포털은 성공 응답 `RPC rules updated successfully`를 보여 줍니다. `filters`의 머리줄은 `decision=0 audit=0`입니다 |

## LDAP-009 사용자 SID 전용 판정

- LDAP-009/S-07: 테스트 DC에서 사용자 차단과 `except.users` 규칙을 적용합니다. 이름 캐시가 빈 상태에서 해당 계정과 다른 계정으로 요청합니다. 로그인 방식과 표시 이름에 관계없이 토큰의 사용자 SID가 같은 경우만 차단하거나 면제되는지 확인합니다.

## RPC-007 RPC 규칙의 sid 여러 개

아래 시험은 설치 전 스냅샷이 있는 테스트 DC에서 사람이 합니다. 개발 PC에서는 영구 필터를 만들지 않고 주입하지도 않습니다. 원격 레지스트리 인터페이스(아래 "REG")는 `338cd001-2244-31f1-aaaa-900038001003`입니다. "우리 필터 확인"은 관리자 명령 프롬프트에서 `purplex-agent.exe filters`를 실행하는 것입니다. 시험할 때마다 Windows 버전을 적습니다.

| 시나리오 ID | 영역 | 절차 | 기대 결과 |
| --- | --- | --- | --- |
| RPC-007/S-17 | 목록에 있는 계정과 그룹만 막힌다 (RPC DLL이 주입된 테스트 DC) | `target`을 `dll`, `platform`, `both`로 바꾸며 세 번 합니다. 1) `block` `uuid=REG` `protocol=ncacn_ip_tcp`, `sid`가 `[<시험 계정 A의 SID>, <시험 그룹 G의 SID>]`인 규칙 하나를 적용합니다. 2) 계정 A, 그룹 G의 구성원 B, 둘 다 아닌 관리자 C가 같은 시험 PC에서 원격 레지스트리를 TCP로 부릅니다. 3) 우리 필터를 확인합니다 | A와 B의 호출은 접근 거부이고 C의 호출은 성공합니다. 판정 필터 수는 `dll`이면 0, `platform`과 `both`면 1입니다. 1이면 그 줄에 `sid=<A의 SID>,<G의 SID>`가 있습니다 |
| RPC-007/S-18 | 옛 DLL은 sid 배열을 거부하고 재부팅하면 새 규칙이 적용된다 (이 기능이 없는 버전에서 업그레이드했고 아직 재부팅하지 않아 옛 `purplex-rpc.dll`이 남은 테스트 DC) | 1) 서로 다른 SID 둘을 적은 `dll` `block` 규칙 문서를 적용합니다. 2) 에이전트 상태와 이전 규칙에 걸리는 호출을 확인합니다. 3) 서버를 재부팅하고 새 규칙의 두 계정으로 호출합니다 | 2)에서 에이전트 상태는 `warn`이고 옛 DLL은 이전 규칙으로 계속 막습니다. 3)에서 상태는 `running`이고 두 계정이 모두 막힙니다 |
| RPC-007/S-19 | Windows는 SID 800개인 필터를 받는다 (테스트 DC) | 1) 하위 권한이 15개인 SID 799개 뒤에 시험 계정 A의 SID를 적은 `platform` `block` `uuid=REG` 규칙 문서를 적용합니다. 2) 에이전트 로그를 봅니다. 3) 계정 A로 원격 레지스트리를 부릅니다 | 로그에 `Windows 내장 RPC 필터를 적용했습니다 (규칙 1개, 판정 필터 1개`로 시작하는 줄이 있습니다. 계정 A의 호출은 접근 거부입니다 |

## RPC-008 RPC 규칙의 opnum 여러 개

아래 시험은 설치 전 스냅샷이 있는 테스트 DC에서 사람이 합니다. 개발 PC에서는 영구 필터를 만들지 않고 주입하지도 않습니다. 서비스 제어 인터페이스(아래 "SCM")는 `367abb81-9844-35f1-ad32-98f038001003`이고, opnum 12는 서비스 만들기, 2는 서비스 지우기입니다. "우리 필터 확인"은 관리자 명령 프롬프트에서 `purplex-agent.exe filters`를 실행하는 것입니다. 시험할 때마다 Windows 버전과 opnum 판별 결과를 적습니다. S-14의 규칙은 DC 안에서 하는 서비스 만들기와 지우기도 막을 수 있으므로, 시험이 끝나면 빈 규칙 문서로 바꿉니다.

| 시나리오 ID | 영역 | 절차 | 기대 결과 |
| --- | --- | --- | --- |
| RPC-008/S-14 | 목록에 있는 함수만 막힌다 (RPC DLL이 주입됐고 Windows가 opnum 조건을 받는 테스트 DC, 시험용 서비스 `purplextest1`을 미리 만들어 둠) | `target`을 `dll`, `platform`, `both`로 바꾸며 세 번 합니다. 1) `block` `uuid=SCM` `opnum=[12, 2]`인 규칙 하나를 적용합니다. 2) 관리자가 시험 PC에서 `sc.exe`로 DC에 서비스 `purplextest2` 만들기, `purplextest1` 지우기, 서비스 목록 보기를 차례로 합니다. 3) 우리 필터를 확인합니다 | 만들기와 지우기는 접근 거부이고 목록 보기는 성공합니다. `filters`의 머리줄은 `dll`이면 `decision=0 audit=0`, `platform`과 `both`면 `decision=2 audit=2`로 끝납니다. 필터가 있으면 `opnum=12` 줄과 `opnum=2` 줄의 가중치가 모두 1입니다 |
| RPC-008/S-15 | 옛 DLL은 opnum 배열을 거부하고 재부팅하면 새 규칙이 적용된다 (이 기능이 없는 버전에서 업그레이드했고 아직 재부팅하지 않아 옛 `purplex-rpc.dll`이 남은 테스트 DC) | 1) `block` `uuid=SCM` `opnum=[12, 2]`인 `dll` 규칙 문서를 적용합니다. 2) 에이전트 상태와 이전 규칙에 걸리는 호출을 확인합니다. 3) 서버를 재부팅하고 원격 서비스 만들기와 지우기를 합니다 | 2)에서 에이전트 상태는 `warn`이고 옛 DLL은 이전 규칙으로 계속 막습니다. 3)에서 상태는 `running`이고 원격 서비스 만들기와 지우기가 막힙니다 |
| RPC-008/S-16 | Windows는 한 규칙에서 나온 필터 512개를 받는다 (Windows가 opnum 조건을 받는 테스트 DC) | 1) `opnum`에 1000부터 1254까지 255개와 12를 적은 `platform` `block` `uuid=SCM` `protocol=remote` 규칙 문서를 적용합니다. 2) 에이전트 로그를 봅니다. 3) 시험 PC에서 원격 서비스 만들기와 서비스 목록 보기를 합니다 | 로그에 `Windows 내장 RPC 필터를 적용했습니다 (규칙 1개, 판정 필터 256개, 기록 필터 256개`로 시작하는 줄이 있습니다. 원격 서비스 만들기는 접근 거부이고 목록 보기는 성공합니다 |
