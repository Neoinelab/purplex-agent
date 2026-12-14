# AGENTS.md

## 프로젝트 개요

Purplex Agent는 도메인 컨트롤러에서 LDAP·RPC를 보호하는 에이전트입니다. 요구사항은 `docs/purplex-agent-prd.md`(PRD)에 있습니다.
**Visual Studio IDE 없이 VS Code로 개발**합니다. C++ 컴파일러는 Visual Studio 2026 Build Tools의 MSVC(v145), 빌드는 CMake, C#은 .NET 8입니다.

최종 산출물(PRD 4.1절, 실행 파일 6개):

```text
purplex-agent.exe   에이전트 Windows 서비스 (C#)
purplex-ldap.dll    LSASS 안 LDAP 보호 (C++)
purplex-rpc.dll     RPC 프로세스 안 RPC 보호 (C++)
purplex-rules.dll   규칙 JSON 해석·검증·정규화 (C++, 세 곳이 공유)
symsrv.dll          Microsoft 심볼 연동 (재배포)
dbghelp.dll         SDK 심볼 조회 (재배포, LDAP-003 승인)
```

### 저장소 구성 (PRD 4.2절)

```text
purplex-agent/    C# (.NET 8) 에이전트 서비스. src/ 와 tests/ (xUnit)
purplex-rules/    C++ 규칙 코어. core/(순수 로직) tests/
purplex-hostkit/  C++ 공용 코어. core/(공유 메모리 머리말·이벤트 큐·예외 울타리·정책 교체·누적 수 보고, 순수) host/(이벤트 전송·Detours 트랜잭션·객체 열기, Win32) tests/ — LDAP·RPC가 함께 링크
purplex-ldap/     C++ LDAP 보호. core/(순수 판정·해석) host/(hook 껍데기) tests/
purplex-rpc/      C++ RPC 보호. core/ host/ tests/
install/          WiX MSI 패키지, custom action, 빌드 스크립트
contracts/        C#↔C++ 경계 형식 예시(fixture). 양쪽 테스트가 같은 파일을 읽음
docs/             PRD, 하네스 가이드, 설계·운영 문서, docs/specs/(스펙)
tools/            게이트와 검사 스크립트
```

- **네이티브 모듈의 하위 구조**: `core/` 는 Win32·Detours 의존이 없는 순수 로직(테스트 exe가 직접 링크), `host/` 는 LSASS·RPC 안에서 도는 hook 껍데기(자동 테스트 없음, 빌드+리뷰+실제 서버 시험으로 검증).
- **의존 방향**: `purplex-ldap`·`purplex-rpc` → `purplex-rules`, `purplex-hostkit`(링크). `purplex-agent`(C#) → `purplex-rules.dll`(P/Invoke). 네이티브는 에이전트를 참조하지 않습니다.
- **빌드 순서**: `purplex-rules` → `purplex-hostkit` → `purplex-ldap`·`purplex-rpc` → `purplex-agent` → `install`.

## Clean-room 원칙 (이 저장소의 핵심 규칙)

이 제품은 기존 제품을 **거꾸로 분석해 새로 구현**합니다. 기존 소스(ldapfw-agent)와 원본 오픈소스를 **참조는 하되, 변수·함수·클래스 이름과 소스 구조가 닮아서는 안 됩니다**.

- 기존 식별자·용어("firewall"·"fw" 포함)를 새 코드에 쓰지 않습니다. 새 이름은 `purplex-` 접두어와 PRD 14장의 새 이름을 씁니다.
- 기존 파일을 그대로 옮기거나 한 줄씩 바꿔 쓰지 않습니다. 같은 기능이라도 **경계와 책임을 다시 설계**해 구현합니다.
- 네이티브 이름 규칙: 타입 `PascalCase`, 함수·변수·네임스페이스 `snake_case`, 상수 `kName`, 매크로 `PURPLEX_`(`.clang-tidy`가 검사).
- 기계 검사: N2(쌍둥이 파일) 검사가 모듈 간 복사를 잡습니다. 기존 이름·용어를 잡던 게이트 `cleanroom`은 게이트에서 뺐습니다(2026-12-14). 이름·구조의 유사성은 code-reviewer가 봅니다.
- `tools/check-cleanroom.ps1`과 금지어 목록 `tools/cleanroom/`은 남겨 두었고, 필요할 때 손으로 돌릴 수 있습니다.

## 빌드

### 네이티브 (C++, CMake)

VS Code의 CMake Tools, 또는 명령줄에서 CMake preset으로 빌드합니다(vcvars 불필요). 컴파일러는 VS 2026 Build Tools MSVC v145.

```bash
cmake --preset msvc-x64
cmake --build --preset release
ctest --preset release --output-on-failure
```

- test preset `debug`·`release`는 라벨 `perf`(시간 측정 테스트)와 `integration`(외부 시스템 테스트)을 빼고 돕니다. 성능 측정은 Release 빌드 뒤 `ctest --preset perf`로 따로 돌립니다.

### 에이전트 (C#, .NET 8)

```bash
dotnet build purplex-agent/Purplex.Agent.sln
dotnet test purplex-agent/Purplex.Agent.sln
```

기본 `dotnet test`는 unit 등급만 돌립니다. `Purplex.Agent.Integration.Tests`와 `Purplex.Agent.Functional.Tests`는 컴파일만 합니다("테스트 등급" 절).

### 설치 (MSI)

저장소 최상위 `build-msi.cmd` 하나가 네이티브 → 에이전트 → MSI 순으로 한 번에 만듭니다(`install/build.ps1`을 부름, `-DryRun`도 넘어감). 산출물은 `install/bin/Release/PurplexAgent-<버전>.msi`.

제품 버전은 저장소 최상위 `version.props`의 `PurplexVersion` 한 곳에서만 바꿉니다. MSI 제품 버전·파일 이름, `purplex-agent.exe` 버전, 네이티브 DLL 3개의 버전 리소스(파일 속성의 버전 정보)가 이 값을 따릅니다.

```bash
build-msi.cmd
```

MSI는 파일을 복사하고 서비스 `PurplexAgent`를 등록한 뒤, Custom Action으로 `purplex-agent.exe setup`을 한 번 실행하고(설정 덮어쓰기 파일·포털 토큰 파일·빈 규칙 파일·폴더 권한·서비스 환경 값을 준비) 서비스를 시작합니다(INS-002, INS-003). 설치 속성 9개는 `docs/operations.md`의 "설치 때 하는 일"에 있고, 업그레이드·재설치 때 주지 않은 속성은 `setup`이 저장한 이전 입력값을 씁니다. 제거할 때는 `purplex-agent.exe uninstall`이 정리합니다(`docs/operations.md`의 "제거"). MSI를 두 번 눌러 설치할 때 나오는 화면은 `docs/operations.md`의 "설치 화면"에 있습니다(INS-005). 서명 인수(`-SignThumbprint` 또는 `-SignPfx`, 그리고 `-TimestampUrl`)를 주면 빌드가 우리 파일 4개와 MSI에 코드 서명을 합니다(INS-004, 사용법과 출시 점검 목록은 `docs/dev/build.md`). 인수 없이 만든 MSI는 서명이 없으므로 테스트 VM 전용입니다. 진짜 인증서로 서명하는 일과 서명된 MSI의 테스트 VM 확인은 아직 사람이 해야 합니다.

### VS Code

- 권장 확장은 `.vscode/extensions.json`(C# Dev Kit, C/C++, CMake Tools, PowerShell).
- 작업(`.vscode/tasks.json`): `build: all`(기본 빌드), `native: *`, `agent: *`, `gates: *`, `harness: *`.
- 개발 PC에서 에이전트를 **서비스로 띄우지 않습니다**(LSASS·RPC 프로세스에 DLL 주입). 실제 DC 시험은 사람이 합니다. 읽기 전용 하위 명령(`validate` 등)만 디버그 구성에 둡니다.

## Cross-boundary 계약

C#↔C++, 프로세스 사이의 형식은 **한쪽을 바꾸면 반대쪽도 같은 변경에서** 바꿉니다. 한쪽만 바꾸면 빌드·단위 테스트는 통과하고 런타임에만 깨집니다. 절차와 표: `cross-boundary-contracts` Skill, 예시는 `contracts/`(`contracts/README.md`).

| 계약 | 쓰는 쪽 → 읽는 쪽 |
| --- | --- |
| 규칙 JSON 문서 | 포털·운영자 → 에이전트 (`apiVersion: purplex/v1`, `kind: LdapRuleSet`/`RpcRuleSet`; RPC 규칙의 `target`; PRD 부록 A) |
| LDAP 규칙 공유 메모리 | 에이전트 → purplex-ldap.dll (`Global\PurplexLdapRules` + `Global\PurplexLdapRulesChanged`, 내용 `kind: LdapHookConfig`. DLL이 응답하지 않으면 같은 문서를 새 일련번호로 다시 씀, PORTAL-004) |
| RPC 규칙 공유 메모리 | 에이전트 → purplex-rpc.dll (`Global\PurplexRpcRules` + `Global\PurplexRpcRulesChanged`, 정규화된 `rpc-rules.json`) |
| 규칙 해석 DLL | purplex-rules.dll → 에이전트(P/Invoke)·두 후킹 DLL(링크). 같은 JSON에 같은 검증·정규화 결과 |
| LDAP 이벤트 파이프 | purplex-ldap.dll → 에이전트 (`\\.\pipe\PurplexLdapEvents`, NDJSON) |
| RPC 이벤트 파이프 | purplex-rpc.dll → 에이전트 (`\\.\pipe\PurplexRpcEvents`, NDJSON) |
| 규칙 적용 보고 | purplex-ldap/rpc.dll → 에이전트 (`config_updated`/`config_rejected`. `protection_removed`의 사유 글자 `첫 후킹 설정 문서 대기 시간 초과 (10초)`(옛 DLL의 `(25초)`도)·`첫 RPC 규칙 문서 대기 시간 초과 (25초)`는 에이전트가 `time_over`로 읽음, PORTAL-004 BR-51, LDAP 글자는 LDAP-003 BR-36) |
| 주입 가시성 출력 | purplex-agent injection (에이전트 Core가 형식을 씀 → 운영자·모니터링 스크립트, RPC-002 4.2절) |
| Windows 내장 RPC 필터 | 에이전트 → Windows 필터 엔진(WFP, 우리 공급자 GUID로 만든 필터만). 읽는 쪽은 `filters` 명령·제품 제거(RPC-005 4.2·4.5절). 정규화된 `RpcRuleSet`의 `target` `platform`·`both` 규칙은 purplex-rules.dll → 에이전트 Core 계획 만들기(RPC-006) |
| DLL 빼기 신호 | 에이전트 → purplex-ldap.dll (`Global\PurplexLdapUnload`. 서비스는 만들어 꺼 두고, 켜는 쪽은 제품 제거 때의 `purplex-agent uninstall cleanup`뿐, INS-003 BR-22) |
| 포털 WebSocket | 에이전트 ↔ 포털 (봉투 `{messageType, agentId, agentIp, payload}`와 메시지 14종, 예시 `contracts/portal-ws/`, PORTAL-001·002·003 4.2절. 규칙 조회 응답의 `notInjectedReason`과 상태 값 `warn`은 PORTAL-004 4.2절) |
| 포털 REST | 에이전트 → 포털 (`/api/rule/config/export`, `/api/cluster/collectors/running`, 예시 `contracts/portal-rest/`, PORTAL-003 4.3절) |
| 포털 토큰 파일 | `purplex-agent setup`(MSI 속성 `PORTAL_TOKEN`) → 에이전트 (`<ProgramData>\.portal-token`, DPAPI 컴퓨터 범위, PORTAL-001 4.5절, INS-002 BR-22) |
| `setup` 명령줄 | MSI Custom Action(`install/PurplexAgent.wxs`) → `purplex-agent setup` (`<이름>=<값>` 9개, 종료 코드 0~3, INS-002 4.1·4.3절. 3은 필수 1~6단계 실패, INS-003 BR-48) |
| `uninstall` 명령줄 | MSI Custom Action(`install/PurplexAgent.wxs`) → `purplex-agent uninstall prepare`·`cancel`·`cleanup KEEP_DATA=<값>` (종료 코드 0~2, MSI 속성 `KEEP_DATA`, INS-003 4.1·4.3절) |
| 제거 표시 파일 | `purplex-agent uninstall prepare` → 에이전트 서비스의 "제거 중" 입력 (`<ProgramData>\uninstall-pending.flag`, INS-003 BR-5~BR-9) |
| 설치 입력값 레지스트리 | `purplex-agent setup` → `setup`·`uninstall cleanup`·MSI 화면 미리 채우기(값 6개, INS-005 BR-12) (`HKLM\Software\PurpleXAgent\Settings`의 문자열 값 7개, INS-003 BR-38·BR-43. 서비스 키의 `Environment` 값 `PURPLEX_PROFILE`도 `setup`이 씀, BR-45) |
| 설정 덮어쓰기 파일 | `purplex-agent setup` → 에이전트 (설치 폴더의 `appsettings.override.json`, 최상위 키 `Agent`, INS-002 4.2절) |
| Collector gRPC | 에이전트 → Collector (`contracts/collector-grpc/purplex_collector_v1.proto`, 패키지 `purplex.collector.v1`, COLL-001 4.2절) |
| WAL 디스크 형식 | 에이전트 → 같은 에이전트의 다음 실행·다음 버전 (채널별 WAL 폴더의 세그먼트·레코드·WAL 문서·진행 위치 파일, 예시 `contracts/event-wal/`, PIPE-001 4.2~4.4절) |
| 상태 파일 | 에이전트 서비스의 판정 → 같은 `purplex-agent.exe`의 `status` 명령 (`<ProgramData>\agent-status.json`, 필드 34개, `status` 값은 `running`·`warn`·`fail`·`off`, 예시 `contracts/agent-health/`, HEALTH-001 4.2절) |
| `status`·`offsets` 명령 출력과 지표 텍스트 | 에이전트 Core가 글자를 만듦 → 운영자·모니터링 스크립트·Prometheus (루프백 `http://localhost:<MetricsPort>/metrics`, 예시 `contracts/agent-health/`, HEALTH-001 4.3~4.5절) |

- 규칙 공유 메모리는 **SYSTEM만 쓰며 NULL DACL을 쓰지 않습니다**(PRD NFR-04·D-18).
- 공유 메모리 머리말·이중 버퍼 형식은 `purplex-hostkit/core/shared_rule_header.*` 한 곳에서만 정의하고 LDAP·RPC가 같은 파일을 컴파일합니다.

## 설계 원칙

리뷰(code-reviewer)와 기계 검사가 같은 기준을 씁니다. 판단 기준은 `design-principles` Skill.

| 원칙 | 위반 신호 | 검사 |
|---|---|---|
| 높은 응집도 | 한 타입이 변경 이유를 둘 이상 가짐, 같은 계산이 여러 곳에 | R1(300줄), N2(쌍둥이 파일), A12, 리뷰 |
| 낮은 결합도 | 시그니처만으로 의존을 알 수 없음, 협력자 묶음 객체, 가변 static | A8·A11, 아키텍처 테스트, R2(파라미터 5개) |
| 단일 책임(SRP) | 판정·정규화가 I/O와 한 메서드에 섞여 테스트 불가 | A9·A10, check-native-deps, 리뷰 |
| 가독성 | 코드보다 주석이 많음, 제각각인 예외 경계 | R3(주석 70%), N1(fault_barrier 가드), 리뷰 |

- 순수 결정 로직(판정·정규화·매핑·형식 파싱)은 I/O와 분리해 xUnit 또는 네이티브 테스트 exe에서 직접 호출할 수 있어야 합니다.
- 주석은 "왜"만 씁니다. 배경 설명은 `docs/`에 둡니다.
- 언어별 세부: `purplex-agent/AGENTS.md`(C#), `docs/dev/native-rules.md`(C++).

## 구조 제한 (`tools/check-code-metrics.ps1`)

- 소스 파일(`.cs`/`.cpp`/`.h`)은 **300줄 이하**(R1). 넘으면 새 파일/타입으로 분리합니다.
- 주석만 있는 줄은 비어 있지 않은 줄의 **70% 이하**(R3, 30줄 이상 파일).
- 함수·메서드·일반 생성자 파라미터는 **5개 이하**(R2). 6개 이상은 불변 파라미터 객체(record/struct)로 묶습니다.
- OS 시그니처가 강제될 때만(P/Invoke, hook 함수) 선언 위 3줄 안에 `// metrics:allow-params <사유>`.
- 기존 위반은 `tools/metrics-baseline.json`에 동결되며 줄어들기만 합니다. 직접 편집하지 않고 `-Mode Update`로 낮춥니다.

```bash
powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-code-metrics.ps1
```

## 테스트 등급

테스트는 세 등급으로 나뉩니다. 외부 시스템이 필요한 테스트가 빌드에 섞이면 서버가 없는 PC에서 빌드가 깨지기 때문입니다. 기준 문서는 `docs/harness-guide.md` 7.2절과 `docs/specs/HAR-002-test-tiers/spec.md`입니다.

| 등급 | 무엇을 시험하는가 | 언제 도는가 | 위치 |
| --- | --- | --- | --- |
| unit | 단위 하나(주로 메서드 하나). 이어진 다른 클래스는 대역(mock)으로 바꿔 매우 빠르게 돎 | 빌드 단계 | 기존 테스트 프로젝트, 네이티브 `tests/` |
| integration | 외부 시스템 하나와의 연동 | `tools/run-integration-tests.ps1` | `Purplex.Agent.Integration.Tests/`, `purplex-<모듈>/tests/integration/` |
| functional | 실제로 이어진 클래스들이 함께 낸 결과 | `tools/run-functional-tests.ps1` (게이트는 컴파일만, 사용자가 요청할 때만 실행) | `Service.Tests`(프로젝트 전체, `Category=functional`). 그 밖의 조립 시험은 기존 프로젝트, `Functional.Tests`는 구조만 |

- 외부 시스템은 Collector, 포털, Microsoft 심볼 서버, 테스트 DC의 Active Directory, 실제 운영체제 자원(Windows 공유 메모리·Named Pipe, OS 계정 조회, 파일 시스템 감시)입니다. 임시 파일과 `purplex-rules.dll`은 외부 시스템이 아니지만, unit 테스트에서는 대역으로 바꿉니다.
- unit과 functional의 조건, 기존 테스트의 상태는 `docs/harness-guide.md` 7.2절에 있습니다.
- 동작을 바꾸면 unit 테스트를 반드시 씁니다. 새 functional 테스트는 use case 전체를 시험할 필요가 있을 때만 만들고, 기존 functional 테스트는 동작이 바뀌면 함께 고칩니다.
- integration test의 설정은 `tools/integration/integration-tests.local.json`에 둡니다. 예시 파일을 복사해 만들고, 비밀 값은 넣지 않습니다.
- 스크립트가 케이스별 결과를 `artifacts/integration/integration-<시각>.md`에 씁니다. 종료 코드는 0 통과, 1 실패, 2 오류, 3 시험한 것이 없음입니다.

```bash
powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-integration-tests.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-integration-tests.ps1 -Target csharp -Scenario <ID>/S-NN
```

## 스펙과 게이트

**작은 수정**(운영 코드 클래스 5개 이하)은 스펙·시나리오 문서를 고치지 않고 코드 → 테스트 → PRD 순서로 바로 합니다(`docs/harness-guide.md` 4.2절). 그보다 큰 중·대 변경은 **스펙(SDD) → 시나리오(BDD) → 테스트(TDD)** 순서입니다(`docs/harness-guide.md` 4~7장).

- 스펙은 `docs/specs/<ID>-<slug>/spec.md`, 시나리오는 같은 폴더 `scenarios.md`. 상태 `draft` → `approved`(사람) → `implemented` → `superseded`.
- 테스트는 `approved`·`implemented` 스펙의 시나리오만 가리킵니다: C# `[Trait("Scenario", "<ID>/S-NN")]`, C++ 함수 바로 위 `// Scenario: <ID>/S-NN`, PowerShell `# Scenario: <ID>/S-NN`.
- 수준 태그는 `@unit`, `@feature`, `@contract`, `@integration`, `@functional`, `@manual`입니다. 게이트 `spec-trace`가 수준과 테스트 파일 위치가 맞는지도 봅니다.
- 게이트는 unit 등급만 실행합니다(`Service.Tests`는 컴파일만 하고 `tools/run-functional-tests.ps1`로 돌립니다). 등급 프로젝트와 `purplex-<모듈>/tests/integration/`은 게이트 `build`가 컴파일만 확인합니다.
- 게이트 기준은 `tools/run-gates.ps1` 하나입니다: metrics(R1~R3) · native-deps · native-design(N1·N2) · native-encoding(N3) · spec-trace · doc-wording(쉬운 말) · test-integrity · tools(하네스 자체 테스트) · architecture(A1~A12) · tests(xUnit·ctest) · build.
- 영향 영역 매핑은 `tools/gates/AffectedTargets.ps1`로, 아래 Tests 표와 같게 유지합니다.

```bash
powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1                 # 작업 트리 변경
powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -Base develop
powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -All
```

## Tests 표 (영향 영역 → 테스트)

표의 `Service.Tests`는 게이트에서 컴파일만 합니다. 실행은 `tools/run-functional-tests.ps1`입니다.

| 바뀐 영역 | 테스트 |
|---|---|
| `purplex-agent/src/Purplex.Agent.Core` | `purplex-agent/tests/*` 전부 + Architecture |
| `purplex-agent/src/Purplex.Agent.Infrastructure` | `Purplex.Agent.Core.Tests` + Architecture |
| `purplex-agent/src/Purplex.Agent.Communication` | `Purplex.Agent.Communication.Tests` + Architecture |
| `purplex-agent/src/Purplex.Agent.Injection` | `Purplex.Agent.Injection.Tests` + Architecture |
| `purplex-agent/src/Purplex.Agent.Service` | `Purplex.Agent.Service.Tests` + Architecture |
| C# 설계 변경(의존 방향·static·P/Invoke·인터페이스) | `Purplex.Agent.Architecture.Tests` — 부채는 `KnownDebt.cs`, 줄어들기만 |
| `purplex-rules/core` | `purplex-rules-tests` + 이를 링크하는 `purplex-ldap-tests`·`purplex-rpc-tests` + P/Invoke로 부르는 `Purplex.Agent.Core.Tests`·`Service.Tests`(게이트가 `purplex-rules`를 먼저 빌드) + 게이트 `build`가 hook DLL `purplex-ldap`·`purplex-rpc`를 빌드 |
| `purplex-hostkit/core` | `purplex-hostkit-tests` + 테스트 헤더를 함께 쓰는 `purplex-rules-tests` + `purplex-ldap-tests`·`purplex-rpc-tests` + 게이트 `build`가 hook DLL `purplex-ldap`·`purplex-rpc`를 빌드 |
| `purplex-hostkit/host` | 자동 테스트 없음 → 게이트 `build`가 hook DLL `purplex-ldap`·`purplex-rpc`를 빌드 + 리뷰 + `@manual`(RPC-003/S-03) |
| `purplex-ldap/core` | `purplex-ldap-tests` + 게이트 `build`가 hook DLL `purplex-ldap`를 빌드 |
| `purplex-rpc/core` | `purplex-rpc-tests` + 게이트 `build`가 hook DLL `purplex-rpc`를 빌드 |
| `purplex-ldap/host`·`purplex-rpc/host` (hook 껍데기) | 자동 테스트 없음 → 게이트 `build`가 그 hook DLL(`purplex-ldap`·`purplex-rpc`)을 빌드 + 리뷰 + `@manual` |
| 모듈 `CMakeLists.txt`·`*.cmake`, 최상위 `CMakeLists.txt`·`CMakePresets.json` | 그 모듈의 테스트 + 그 모듈을 링크하는 hook DLL 빌드(최상위는 네이티브 테스트 전부와 두 hook DLL) |
| `contracts/<종류>/` | 쓰는 쪽·읽는 쪽 테스트가 같은 fixture를 읽음(`contracts/README.md`) |
| `contracts/portal-ws/`, `contracts/portal-rest/` | 네이티브 테스트 없음, `Purplex.Agent.Core.Tests`·`Service.Tests`·`Communication.Tests`(포털 쪽 코드는 저장소 밖) |
| `contracts/collector-grpc/` | 네이티브 테스트 없음, `Purplex.Agent.Core.Tests`·`Communication.Tests`·`Service.Tests` + 게이트 `build`가 `Purplex.Agent.Integration.Tests`를 컴파일(Collector 쪽 코드는 저장소 밖, COLL-001) |
| `contracts/event-wal/` | 네이티브 테스트 없음, `Purplex.Agent.Core.Tests`·`Service.Tests`(쓰는 쪽·읽는 쪽 모두 에이전트, PIPE-001) |
| `contracts/agent-health/` | 네이티브 테스트 없음, `Purplex.Agent.Core.Tests`·`Service.Tests`(쓰는 쪽·읽는 쪽 모두 에이전트, HEALTH-001) |
| `purplex-agent/tests/Purplex.Agent.Integration.Tests`·`Functional.Tests` | 게이트 `build`가 그 프로젝트만 컴파일(실행은 `tools/run-integration-tests.ps1`) + `tools/tests/Test-TestTiers.ps1` |
| `purplex-agent/tests/Purplex.Agent.TestEnvironment` | `Purplex.Agent.Core.Tests` + 두 등급 프로젝트 컴파일 + `tools/tests/Test-TestTiers.ps1` |
| `purplex-agent/src/`, `purplex-agent/*.props`, `*.sln`, `.editorconfig` | 위 표의 테스트에 더해 두 등급 프로젝트 컴파일 |
| `purplex-<모듈>/tests/integration/` | `purplex-<모듈>-integration-tests` 컴파일(실행은 `tools/run-integration-tests.ps1`) |
| `tools/run-integration-tests.ps1`, `tools/integration/`, `contracts/test-report/` | `tools/tests/Test-RunIntegrationTests.ps1` (`contracts/test-report/`는 `purplex-hostkit-tests`도) |
| `CMakePresets.json`, `.gitignore`, `tools/integration/` | `tools/tests/Test-TestTiers.ps1` |
| `docs/specs/`, 테스트 파일, `docs/e2e-test-scenario.md` | `tools/check-spec-trace.ps1` |
| `docs/**/*.md`, `tools/docs/` | `tools/check-doc-wording.ps1` |
| `tools/*`, `.claude/hooks/guard*` | 그 도구의 `tools/tests/Test-*.ps1` |
| `install/*.ps1`(빌드 스크립트), `install/**/*.wxs`·`*.wxl`·`*.wxi`·`*.wixproj`(패키지), `build-msi.cmd`(실행기), `version.props`(제품 버전), `contracts/rules/appendix-b/`(설치 예시 규칙 원본) | `tools/tests/Test-InstallBuild.ps1`. `version.props`는 게이트 `build`가 hook DLL `purplex-ldap`·`purplex-rpc`도 빌드(네이티브 DLL 버전 리소스의 입력, INS-004) |

네이티브 테스트 실행:

```bash
cmake --build --preset release --target purplex-rules-tests
ctest --preset release -R purplex-rules-tests --output-on-failure
```

## 문서 작성

문서는 **이 저장소를 처음 보는 초보 개발자가 혼자 읽고 이해할 수 있게** 씁니다. 스펙, 시나리오, PRD, 개발·운영 문서, 사용자 보고에 모두 적용합니다. 기준은 `docs/dev/writing-guide.md`, 용어는 `docs/glossary.md`입니다.

- 왜 필요한지부터 말하고, 한 문장에는 한 가지 사실만 쓰고, 주어를 밝힙니다.
- 용어와 줄임말은 처음 나올 때 풀어 줍니다. 쉬운 말이 있으면 쉬운 말을 씁니다.
- `BR-12` 같은 번호는 근거로만 쓰고 내용을 먼저 말로 적습니다. 어려운 규칙에는 예를 붙입니다.
- 쉽게 쓰더라도 값은 바꾸지 않습니다. 숫자, 오류 문구, ID, 절 번호, 코드는 그대로 둡니다.
- 게이트 `doc-wording`이 `docs/`의 어려운 말(`tools/docs/hard-words.txt`)을 잡습니다. 문장이 정말 쉬운지는 code-reviewer가 봅니다.

## 편집 가이드

- 생성 산출물은 소스 관리에서 제외: `build/`, `**/bin`, `**/obj`, `.vs`, `install/publish`.
- vendored 의존성(`**/third_party/**`, `**/packages/**`)은 수정하지 않습니다(.claude/settings.json에서 막힘).
- 네이티브 include 경로는 CMake target의 `target_include_directories`로 두고 `$(SolutionDir)` 같은 절대 참조를 쓰지 않습니다.
- 경계 계약을 바꾸면 양쪽과 기준 문서(`docs/dev/*`, PRD 7·14장)를 같은 변경에서 고칩니다.
- 포털 토큰: 설치 프로그램의 `setup` 명령이 MSI 속성 `PORTAL_TOKEN`을 DPAPI로 숨긴 `C:\ProgramData\PurpleXAgent\.portal-token`에 저장하고 에이전트가 시작 때 한 번 읽습니다. 토큰 값은 로그·예외·이벤트에 넣지 않습니다(PRD NFR-04).
- 언어별 규칙: `purplex-agent/AGENTS.md`(C#), `docs/dev/native-rules.md`(C++).

## 검증

빌드 파일을 바꾸면 아래 중 하나로 확인합니다.

```bash
cmake --preset msvc-x64 && cmake --build --preset release
dotnet build purplex-agent/Purplex.Agent.sln
```

별도 작업 브랜치를 만들지 않고 **`develop` 브랜치에서 바로** 작업하고 커밋합니다(사용자 지시 2026-11-30, `docs/harness-guide.md` 13.5절). 안전 방향(fail-open/closed)을 바꾸는 변경은 사람이 승인합니다.
