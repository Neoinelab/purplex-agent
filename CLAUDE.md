@AGENTS.md

# Claude Code 전용 지침

공통 규칙은 위 `AGENTS.md`에 있습니다. 영역별 규칙은 해당 폴더에서 자동 로드됩니다:
`purplex-agent/`(C#), 네이티브 규칙은 `docs/dev/native-rules.md`.

## Clean-room (가장 먼저)

기존 제품(ldapfw-agent)·원본 오픈소스를 **참조는 하되 베끼지 않습니다**. 변수·함수·클래스 이름과 소스 구조가 닮으면 안 됩니다(AGENTS.md의 Clean-room 원칙).
새 코드를 쓸 때 기존 파일을 열어 구조를 그대로 옮기지 말고, 경계와 책임을 다시 설계합니다. 기존 이름·"firewall"·"fw"를 쓰지 않습니다(게이트 검사는 2026-12-14부터 하지 않습니다).

## 작업 방식 (스펙 → 시나리오 → 테스트, `docs/harness-guide.md` 4장)

이 저장소는 **BDD·TDD를 반드시 따릅니다.** 각 feature는 **테스트케이스를 먼저** 만들고 구현합니다.

- **테스트 작성 규칙**(2026-12-14 사용자 지시, `docs/harness-guide.md` 7.2절): 동작을 바꾸면 **unit 테스트를 반드시** 씁니다. **새 functional 테스트**는 use case(업무 사용 사례) 하나를 처음부터 끝까지 시험할 필요가 있을 때만 만듭니다. **기존 functional 테스트**가 확인하는 동작이 바뀌면 그 테스트도 고칩니다. 실행은 사용자가 요청할 때만 합니다.
- **작은 수정(빠른 수정)을 가장 먼저 판정합니다**(2026-12-14 사용자 지시). PRD의 기능은 구현이 끝났으므로, 고치거나 새로 만드는 운영 코드의 클래스가 **5개 이하**면(테스트 클래스는 세지 않음) 스펙·시나리오 문서를 고치지 않고 승인도 받지 않습니다. 순서는 **코드 수정 → 테스트 수정·추가 → PRD 갱신**입니다. Agent 없이 메인 세션이 직접 합니다. 아래의 스펙·TDD 규칙과 다르면 이 규칙이 우선합니다. 자세한 조건은 `docs/harness-guide.md` 4.2절.
- 동작을 바꾸는 **중·대 변경**(운영 코드 클래스 6개 이상)은 코드 전에 `spec-writing`으로
  `docs/specs/<ID>/spec.md`(SDD)와 `scenarios.md`(BDD)를 쓰고 **승인(`상태: approved`)한 뒤** `/tdd`로 진행합니다.
  사용자가 승인을 위임했으므로(2026-11-04) 메인 세션이 스펙을 검토해 확인 질문을 권장안으로 결정하고, 근거를 스펙 변경 이력에 남긴 뒤 진행합니다. 승인 전에는 테스트도 구현도 시작하지 않습니다.
- 테스트에는 시나리오 ID를 붙입니다(C# `[Trait("Scenario", "<ID>/S-NN")]`, C++ `// Scenario: <ID>/S-NN`). 테스트 기대값 변경은 스펙 변경이므로 스펙·시나리오를 먼저 고치고 변경 이력에 남깁니다.
- 완료 전에 `tools/run-gates.ps1`(또는 `/design-check`) 통과 증거를 보고합니다. functional 테스트(`Service.Tests`, `tools/run-functional-tests.ps1`)는 **사용자가 요청할 때만** 돌립니다. 게이트는 컴파일만 하므로, `Core`·`Service`를 고쳤으면 보고의 "미검증"에 functional 테스트를 돌리지 않았다고 적습니다. 보고는 통과 증거 / 미검증(`@manual`, 빌드만 한 hook) / 사람 확인 권장(위임으로 결정한 항목, 삭제·커밋·설치처럼 사람이 할 일)을 구분합니다.
- 별도 작업 브랜치를 만들지 않고 `develop` 브랜치에서 바로 작업합니다. 시작 전에 현재 브랜치가 `develop`인지 확인합니다. 커밋은 사용자가 요청할 때만 `develop`에 바로 하고, 이번 작업이 아닌 변경은 커밋에 넣지 않습니다. push와 `main` 머지는 요청할 때만 합니다(`docs/harness-guide.md` 13.5절).
- 순수 리팩터링은 기존 테스트가 그대로 통과하는지로 검증합니다. 기대값을 바꿔야 한다면 리팩터링이 아니므로 스펙 변경으로 다룹니다.
- C#·C++ 경계(공유 메모리, 이벤트 NDJSON, 판정 규칙)를 건드리면 양쪽을 한 변경에서 함께 고칩니다(`cross-boundary-contracts` Skill, 예시는 `contracts/`).

## 역할과 라우팅 (`docs/harness-guide.md` 9·11장)

- **중·대 변경**(운영 코드 클래스 6개 이상, "기능 추가/구현/동작 바꿔줘", "이어서", "native만 다시")은 `feature-dev-orchestrator` Skill로 진행합니다. 메인 세션은 조율만 하고 아래 Agent에게 맡깁니다:
  `spec-writer`(스펙·시나리오) → 승인(위임, 이력 기록) → `test-engineer`(red) → `core-engineer`(C# Core) / `native-engineer`(C++) → `adapter-engineer`(C# I/O·조립) → `quality-gate` → `code-reviewer`.
  위임할 때는 목표·입력 파일·출력 파일·수정 가능 경로를 모두 적습니다. 각 Agent는 자기 범위 밖을 고치지 않고 자기 결과를 합격 처리하지 않습니다.
- **리뷰**("리뷰해줘", "PR 검토")는 `code-review-orchestrator`(게이트 먼저 → `code-reviewer`). 코드를 고치지 않습니다.
- **작은 수정·오타·질문·순수 리팩터링**은 Agent 없이 바로 처리합니다(게이트는 그대로 돕니다).

## 하네스 (자동으로 동작하는 것)

- **포맷**: 파일을 수정하면 `.claude/hooks/format-on-edit.ps1`이 실행됩니다.
  - C++: HEAD 대비 바뀐 줄만 `clang-format`.
  - C#: 새 파일, 또는 HEAD 버전이 이미 규칙을 만족하는 파일만 `dotnet format whitespace`.
  - 레거시가 없는 새 저장소이므로 새 파일은 처음부터 `.clang-format`·`.editorconfig`를 지킵니다.
- **가드**: 도구 호출 직전 `.claude/hooks/guard.ps1`이 포털 토큰 파일 읽기, 강제 push, `git reset --hard`, `git clean -f`, 저장소 최상위 재귀 삭제를 막고, MSI·서비스 설치/제어, `purplex-agent.exe`를 서비스 모드로 실행, 파일·폴더 삭제(빌드 산출물·임시 폴더 제외)는 확인을 받습니다. 파일 생성·수정은 묻지 않습니다(`permissions.allow`의 `Edit`·`Write`). 막히면 우회하지 말고 사유를 사용자에게 알립니다.
- **게이트**: 응답을 마칠 때 `.claude/hooks/run-affected-tests.ps1`이 이번 세션에서 수정한 파일 기준으로 `tools/run-gates.ps1`과 같은 게이트를 실행합니다. 테스트를 약화·삭제해서 통과시키지 말고 코드를 고치세요. 3회 연속 실패하면 hook이 더 이상 막지 않으니 실패 내용을 사용자에게 그대로 보고합니다.
- **설계 원칙·구조 제한**: 4원칙과 금지 패턴은 `AGENTS.md`의 Design Principles. 아키텍처 테스트 A1~A12(`KnownDebt.cs`)와 `tools/check-native-design.ps1`(N1 fault_barrier 가드, N2 쌍둥이 파일)이 신규 위반을 막습니다. 파일 수정 시 `.claude/hooks/check-metrics-on-edit.ps1`이 구조 제한 위반을 알려 줍니다(차단하지 않음).
- **clean-room**: 게이트 검사는 하지 않습니다(2026-12-14 사용자 지시). 이름 규칙은 그대로이고 `code-reviewer`가 봅니다.
- **쉬운 문서**: `tools/check-doc-wording.ps1`(게이트 `doc-wording`)이 `docs/`의 어려운 말을 잡습니다. 문장 수준의 판단은 `code-reviewer`가 합니다.
- **설계 점검**: PR/커밋 전에 `/design-check`(`run-gates.ps1` + `code-reviewer`). 게이트만 돌릴 때는 `quality-gate` Agent.
- **Skill**: `feature-dev-orchestrator`, `code-review-orchestrator`, `spec-writing`, `tdd`(BDD 표기는 `references/`), `design-principles`, `native-hook-safety`, `cross-boundary-contracts`, `split-file`, `design-check`.
- **하네스 자체를 바꿨을 때**: `tools/fault-injection.ps1`로 게이트가 일부러 넣은 결함을 잡는지 확인합니다.
- **실행 기록**: `artifacts/`(Git 제외)에 게이트 결과·인수인계를 남깁니다. 스펙은 `docs/specs/`(커밋).
- **편집 금지 경로**: vendored(`**/third_party/**`, `**/packages/**`)와 빌드 산출물(`build/`, `bin/`, `obj/`, `install/publish/`)은 `.claude/settings.json`에서 막혀 있습니다.

## 코드 품질 기준

- C# 분석기 설정은 `purplex-agent/Directory.Build.props`와 `.editorconfig`에 있습니다. 새 저장소라 경고를 오류로 다룹니다(`TreatWarningsAsErrors`). 경고를 끄거나 낮추면 이유를 스펙 변경 이력에 남기고 최종 보고의 "사람 확인 권장"에 적습니다.
- 새 코드는 새 경고를 만들지 않습니다.

## 커뮤니케이션

- 사용자 대상 설명, 코드 주석, 문서는 한국어로 씁니다. 식별자와 커밋 제목의 기술 용어는 영어를 써도 됩니다(단, clean-room 금지어 제외).
- 문서와 사용자 보고는 초보 개발자도 이해할 수 있게 풀어서 씁니다(`AGENTS.md`의 문서 작성, `docs/dev/writing-guide.md`). 내부 약어를 그대로 쓰지 않고, 처음 나오는 용어는 풀어 줍니다.

## 하네스 변경 이력

| 날짜 | 변경 | 사유 |
| --- | --- | --- |
| 2026-11-03 | 기존 `ldapfw-agent` 하네스를 purplex 구조(C# `purplex-agent` + C++ `purplex-rules`/`hostkit`/`ldap`/`rpc`, CMake, VS Code)로 이식. 게이트를 CMake·ctest로 전환, clean-room 게이트(`check-cleanroom.ps1`) 신설, 이름·경로를 새 제품으로 교체 | 새 저장소에서 BDD·TDD·clean-room 하네스 도입(PRD D-10, NFR-09, 사용자 지시) |
| 2026-11-04 | 게이트가 C# 래퍼 테스트 전에 `purplex-rules`를 빌드, `purplex-rules/core`→Core·Service.Tests, `purplex-hostkit`→`purplex-rules-tests`, `install/*.ps1`→`Test-InstallBuild.ps1` 매핑 추가, `.gitignore`에 `appsettings.Local.json` 예외, test-engineer 수정 범위에 `purplex-rules/tests`·`purplex-hostkit/tests`·`Test-InstallBuild.ps1` 추가 | AGT-001 승인(Q12 하네스 후속) |
| 2026-11-04 | 승인 위임: 파일 생성·수정은 묻지 않음(guard의 판정 기준 파일·승인 목록 ask 제거, `permissions.allow`에 `Edit`·`Write`·`MultiEdit`·`NotebookEdit`), 파일 삭제 ask 신설(산출물·임시 폴더 제외), 스펙 승인 등 결정 지점은 "기록하고 진행"(harness-guide 13.4). `check-cleanroom.ps1` 허용 목록이 금지어를 감싼 더 긴 이름도 인정, `LdapHookDllPath`·`RpcHookDllPath` 허용 | 사용자 지시("삭제를 제외한 모든 파일생성 및 수정은 내 승인 없이"), AGT-001 설정 키 |
| 2026-11-04 | guard 삭제 판정 보강(`..` 경로는 산출물 예외 아님·재귀면 deny, 경로·`.exe`가 붙은 삭제 명령, `cmd /c`·`powershell -Command`·`xargs`·`find -delete` 안의 삭제는 ask), `check-cleanroom.ps1`이 `tests/`도 검사, 기존 제품의 조립·테스트 지원 이름 10개를 금지어로 등록, 하네스 문서가 지시하던 기존 이름을 새 이름으로 교체, 결함 주입 test-integrity·contract 사례를 실제 파일로 재지정, 13.4에 테스트 약화 승인 목록 행 | Phase 0 code-reviewer Major 1·2, Minor |
| 2026-11-04 | guard 산출물 예외를 좁힘(임시 폴더는 경로 맨 앞만, `build`는 저장소 최상위만), `[IO.File]::Delete`·`shutil.rmtree`·`os.remove` 삭제 ask, 절대 경로로 쓴 저장소 루트·최상위 폴더 재귀 삭제 deny. 결함 주입 test-integrity 사례는 HEAD 기준선이 있는 `tools/tests/Test-CheckNativeDeps.ps1`로 | code-reviewer 재확인 Minor 2, quality-gate 놓침 1 |
| 2026-11-04 | guard가 Git Bash 표기(`/c/...`)와 `$CLAUDE_PROJECT_DIR/...`를 Windows 절대 경로로 바꿔 판정(루트·최상위 폴더 재귀 삭제 deny, 그 아래 `build`는 산출물로 허용) | code-reviewer 재확인 2회차 Minor |
| 2026-11-04 | 테스트 주석 규칙: 시나리오 표지 주석에 ID와 시나리오 설명(`scenarios.md`의 `Scenario:` 문장)을 함께 적고(C#은 특성 위 `// Scenario: <ID>/S-NN <설명>`), 테스트 코드 주석은 모두 한국어(표지어 제외, 네이티브는 ASCII 문장부호로 끝냄). "네이티브 테스트 주석은 영어·ID만" 규칙 폐지(native-rules, tdd references, test-engineer, harness-guide 7.1) | 사용자 지시("시나리오명도 들어가도록, 테스트 주석은 모두 한국어") |
| 2026-11-04 | `CMakePresets.json` test preset `debug`·`release`가 라벨 `perf`를 빼고, `perf` preset(Release, perf만)을 새로 둠. 게이트(GateRunner)는 원래 `-R ^<대상>$`로 돌아 영향 없음 | RULE-002 S-35 성능 측정을 기본 테스트·게이트에서 분리(RULE-002 승인 이력의 perf 라벨 결정) |
| 2026-11-04 | `check-cleanroom.ps1`이 대상 폴더의 모든 파일 경로와 `CMakeLists.txt`·`.cmake` 내용도 검사, `Test-CheckCleanroom.ps1` 사례 7개, 결함 주입 `cleanroom-path` 사례 추가. `AffectedTargets.ps1`의 clean-room 영향 파일이 `tests/`·코드 확장자로 걸러지던 것을 없앰(대상 폴더의 산출물 밖 모든 파일), `Test-RunGates.ps1` 기대값 "테스트는 clean-room 대상 아님"을 "테스트도 대상"으로 바꾸고 사례 3개 추가. 재리뷰 후 저장소 최상위 `CMakeLists.txt`·`CMakePresets.json`도 대상, `install/publish` 제외, harness-guide 8.5절 갱신 | Phase 1 code-reviewer Major: 금지어가 테스트 파일 이름(`contract_fixture_tests.cpp`)으로 다시 들어왔는데 내용만 보던 게이트가 놓침 |
| 2026-11-05 | `check-cleanroom.ps1`이 `.wxs`·`.wxl`·`.wxi`·`.wixproj`와 저장소 최상위 `build-msi.cmd`의 내용도 검사, `AffectedTargets.ps1`이 같은 파일을 `Test-InstallBuild.ps1`·clean-room에 연결(`install/publish`·`bin`·`obj` 제외), 결함 주입 `cleanroom-wxs`·`cleanroom-cmd` 사례 추가, harness-guide 8.5절 갱신 | INS-001 승인: 저장소에 MSI 패키지 정의와 실행기가 처음 들어와 게이트가 새 파일 종류를 봐야 함 |
| 2026-11-05 | `check-cleanroom.ps1`·`AffectedTargets.ps1`이 저장소 최상위 `version.props`도 대상으로 봄(`Test-InstallBuild.ps1`·clean-room 연결), 결함 주입 `cleanroom-version` 사례 추가, harness-guide 8.5절 갱신 | 사용자 지시: 제품 버전 원본을 `version.props` 한 곳으로 모음(INS-001 BR-33) |
| 2026-11-05 | 쉬운 문서 기준 도입: `docs/dev/writing-guide.md`·`docs/glossary.md` 신설, `AGENTS.md`에 문서 작성 절, 게이트 `doc-wording`(`tools/check-doc-wording.ps1`, `tools/docs/hard-words.txt`, `Test-CheckDocWording.ps1`, 결함 주입 사례) 추가, `spec-writing`·`spec-writer`·`code-reviewer`·스펙 템플릿 갱신, `정본`을 "기준 문서"로 통일. `Test-RunGates.ps1` 기대값 "일반 문서는 검사 없음"을 "일반 문서는 쉬운 말 검사만"으로 바꿈 | 사용자 지시("초보개발자도 이해할 수 있는 수준으로 풀어서 설명, 기억하고 하네스에도 추가") |
| 2026-11-05 | 테스트 등급 도입: 기본 빌드·게이트는 unit만 돌리고, integration은 `tools/run-integration-tests.ps1`(전용 설정 `tools/integration/`, 케이스별 md 결과)로 돌리고, functional은 코드 구조만 둠. `AffectedTargets.ps1`에 `CsBuilds`, 게이트 `build`가 등급 프로젝트를 컴파일, `check-spec-trace.ps1`에 수준 `@feature`·`@integration`과 등급 위치 검사, 기존 `@functional` 태그를 `@feature`로 이름 변경, test preset의 라벨 제외 값과 `integration` preset, `native_test.h`의 케이스 결과 NDJSON, 결함 주입 사례 `tier-placement`·`tier-build` | HAR-002 승인: 외부 시스템이 필요한 테스트가 빌드에 섞이지 않게 함(사용자 지시) |
| 2026-11-05 | `AffectedTargets.ps1`이 `contracts/hook-config/` 변경에 `purplex-rules-tests`도 고름, `IntegrationCore.ps1`의 시나리오 ID 잇기가 중첩 클래스를 들여쓰기로 구분, `legacy-identifiers.txt`에 `EventRateLimiter`·`RuleApplyResult`·`RecentEventsWriter` 추가 | Phase 2a code-reviewer Major(스펙 7절, clean-room), integration 결과에서 시나리오 ID가 빠진 결함(HAR-002 BR-42) |
| 2026-11-11 | 게이트 `build`가 hook DLL(`purplex-ldap`·`purplex-rpc`)을 `host/` 변경뿐 아니라 DLL이 링크하는 `core/`(`purplex-ldap`·`purplex-rpc`·`purplex-hostkit`·`purplex-rules`)와 모듈 `CMakeLists.txt`·`*.cmake`, 최상위 `CMakeLists.txt`·`CMakePresets.json` 변경에도 빌드(`AffectedTargets.ps1`의 `HookDllTargets`). `-Only build`/`-Only tests`가 네이티브 빌드·테스트를 서로 나눠 돌림. `Test-RunGates.ps1` 사례 15개, 결함 주입 `hook-build`(core 헤더에 host에서만 모호한 호출, `-Full`) 추가, AGENTS.md Tests 표와 harness-guide 3.2·13.2·14.1절 갱신 | RPC-001(Phase 3a): core 헤더 변경으로 hook DLL만 C2668로 깨졌는데 게이트가 테스트 대상만 빌드해 PASS를 냄(RPC-001 스펙 10절 하네스 후속) |
| 2026-11-11 | `AffectedTargets.ps1`의 `contracts/rpc-injection/` 매핑에서 `purplex-rpc-tests`를 뺌(C# `Purplex.Agent.Core.Tests`만), `Test-RunGates.ps1` 사례 2개. `AGENTS.md` 계약 표·`contracts/README.md`·`cross-boundary-contracts` Skill의 주입 가시성 행을 "에이전트 Core가 쓰고 운영자가 읽음"으로 고침 | RPC-002 승인(가시성 부분): `injection` 출력은 C#만 쓰는데 표와 매핑이 네이티브가 쓰는 예전 구조로 남아 있었음 |
| 2026-11-11 | `check-spec-trace.ps1`의 시나리오 ID 형식을 `S-\d{2}`에서 `S-\d{2,3}`로, `IntegrationCore.ps1`의 `-Scenario` 형식도 같게 넓힘. `Test-CheckSpecTrace.ps1`에 세 자리 번호 인식·테스트 없음·한 자리와 네 자리 거부 사례 추가 | LDAP-001 시나리오가 S-99까지 차서 새 시나리오 S-100·S-101을 게이트가 인식하지 못함(Phase 2 PRD 점검 후속) |
| 2026-11-12 | `AffectedTargets.ps1`이 `purplex-hostkit/host/` 변경에 네이티브 테스트를 고르지 않고 hook DLL `purplex-ldap`·`purplex-rpc` 빌드와 clean-room만 고름(`host/`는 모듈과 관계없이 자동 테스트 없음). `check-native-deps.ps1` 설명에 `host/`(`purplex-hostkit/host` 포함)는 Win32·Detours 허용이라 적음(동작은 그대로, `purplex-hostkit/core`는 지금처럼 막음). `Test-RunGates.ps1` 사례 5개, `Test-CheckNativeDeps.ps1` 사례 2개. `AGENTS.md` 저장소 구성의 `purplex-hostkit/`에 `host/`, Tests 표에 `purplex-hostkit/host` 행, `docs/dev/native-rules.md`의 공용 코드 위치 문장 갱신. N1(fault_barrier 가드)은 이미 `purplex-rpc/host`를 검사함을 확인 | RPC-003 승인(2026-11-12) 하네스 후속: LDAP·RPC DLL이 함께 쓰는 Windows 쪽 부품을 `purplex-hostkit/host/` 정적 라이브러리로 옮김(RPC-003 BR-1, 스펙 7절) |
| 2026-11-13 | 커밋 뒤 `develop` 머지 규칙: 커밋은 요청할 때만, 커밋한 작업 브랜치는 묻지 않고 `develop`에 `--no-ff`로 머지하고 머지 뒤 게이트 재실행(harness-guide 4장 6단계·13.4절 표·13.5절 신설, `AGENTS.md` 검증 절, `feature-dev-orchestrator` 5절, 이 파일 작업 방식). push·`main` 머지·PR은 그대로 요청 때만. AGENTS.md 검증 절과 PRD 16.1절의 "테스트 DC에서 확인한 뒤 합침"을 지움(테스트 DC 확인은 나중에 따로 함) | 사용자 지시("작업이 끝나고 커밋한 후에는 항상 develop에 머지해줘. 하네스에 넣어줘") |
| 2026-11-19 | `check-spec-trace.ps1`·`IntegrationCore.ps1`의 스펙 ID 형식을 `[A-Z]{2,5}-\d{3}`에서 `[A-Z]{2,6}-\d{3}`으로 넓힘(여섯 글자 `PORTAL`). `Test-CheckSpecTrace.ps1`에 여섯 글자 인식·테스트 없음·일곱 글자 거부 사례 추가 | PORTAL-001 승인(Q2): Phase 5 스펙 접두어 `PORTAL`이 기존 형식에 맞지 않아 게이트가 실패함 |
| 2026-11-23 | `AffectedTargets.ps1`에 `contracts/portal-ws/`·`contracts/portal-rest/` 매핑 추가(네이티브 테스트 없음, C#은 Core·Service·Communication 테스트), `Test-RunGates.ps1` 사례 2개, `AGENTS.md` Tests 표와 계약 표에 포털 행 추가, `contracts/README.md`·`cross-boundary-contracts` Skill 표에 포털 WebSocket·REST·토큰 파일 행 추가 | PORTAL-001·002·003 승인: 포털 예시 파일은 C#만 읽고 쓰므로 기존 규칙(모르는 종류는 네이티브 전부)이 맞지 않음 |
| 2026-11-24 | `tools/cleanroom/legacy-identifiers.txt`에 기존 제품의 포털 통신 타입·멤버 이름 37개 추가(`\b` 경계 포함 정규식). `DispatchAsync`는 일반 메서드 이름이고 Core 시험이 이미 써서 뺌 | PORTAL-001 Q22·PORTAL-003 Q15: 원본 소스를 가져와 쓰는 동안 이름이 남는 실수를 게이트가 잡게 함 |
| 2026-11-30 | 작업 브랜치 규칙 폐지: 별도 브랜치 없이 `develop`에서 바로 작업·커밋(harness-guide 4장 6단계·13.4절 표·13.5절을 "develop에서 바로 작업"으로 바꿈, `AGENTS.md` 검증 절, `feature-dev-orchestrator` 5절, 이 파일 작업 방식). 머지되지 않은 옛 브랜치가 있으면 알리고 `--no-ff`로 합침. push·`main` 머지·PR은 그대로 요청 때만 | 사용자 지시("앞으로는 별도 브랜치 만들지말고 develop 브랜치에서 작업해줘") |
| 2026-11-30 | `AffectedTargets.ps1`에 `contracts/event-wal/` 매핑 추가(네이티브 테스트 없음, C#은 Core·Service 테스트, 등급 프로젝트 컴파일 없음), `Test-RunGates.ps1` 사례(WAL 문서·세그먼트 예시, clean-room 대상). `tools/cleanroom/legacy-identifiers.txt`에 기존 제품의 WAL·AD 정보 보강·Windows 이벤트 로그 이름 27개(`\b` 경계 정규식), 결함 주입 `cleanroom-wal` 사례, `integration-tests.example.json`에 `activeDirectory.host`·`activeDirectory.containerDn`·`activeDirectory.missingDn`·`eventLog.source`, `AGENTS.md` 계약 표·Tests 표에 WAL 행 | PIPE-001 승인: WAL 디스크 형식 예시 폴더 신설(4.9절)과 기존 WAL 이름 금지(Q16) |
| 2026-11-30 | `AffectedTargets.ps1`에 `contracts/collector-grpc/` 매핑 추가(네이티브 테스트 없음, C#은 Core·Communication·Service 테스트, 게이트 `build`가 `Purplex.Agent.Integration.Tests` 컴파일), `Test-RunGates.ps1` 사례(proto·예시·번호 표·`ldap-event` 그대로·포털은 등급 컴파일 없음). `tools/cleanroom/legacy-identifiers.txt`에 기존 gRPC 통신 이름 15개(COLL-001 7.1절, `\b` 경계 정규식), `integration-tests.example.json`에 `collector.mockLoopback`·`collector.tlsCertPath`·`collector.tlsKeyPath`·`collector.tlsCaCertPath`, `AGENTS.md` 계약 표·Tests 표에 Collector 행, harness-guide 13.2절 한 줄 | COLL-001 승인: Collector gRPC 규격 폴더 신설과 기존 gRPC 이름 금지 |
| 2026-12-01 | `AffectedTargets.ps1`에 `contracts/agent-health/` 매핑 추가(네이티브 테스트 없음, C#은 Core·Service 테스트, 등급 프로젝트 컴파일 없음), `Test-RunGates.ps1` 사례(상태 파일·지표 예시, clean-room 대상). `tools/cleanroom/legacy-identifiers.txt`에 기존 제품의 상태 수집·판정·지표 노출 이름 27개(`\b` 경계 정규식), 결함 주입 `cleanroom-health` 사례, `integration-tests.example.json`에 `health.metricsPort`, `AGENTS.md` 계약 표·Tests 표, `contracts/README.md`·`cross-boundary-contracts` Skill 표에 상태 파일·명령 출력·지표 행 | HEALTH-001 승인 |
| 2026-12-07 | `AffectedTargets.ps1`이 `version.props` 변경에 두 hook DLL(`purplex-ldap`·`purplex-rpc`) 빌드를 고름, `Test-RunGates.ps1` 사례, `AGENTS.md` Tests 표와 harness-guide 13.2절 갱신 | INS-004: CMake가 `version.props`를 읽어 네이티브 DLL 버전 리소스를 만들므로, 값이 틀리면 네이티브 구성이 실패함 |
| 2026-12-07 | `tools/cleanroom/legacy-identifiers.txt`에 기존 제품의 설치 화면 이름 21개(대화 상자·화면 묶음·속성·Custom Action·컨트롤, `\b` 경계 정규식) 추가 | INS-005 승인(Q10) |
| 2026-12-14 | 빠른 수정 도입: 운영 코드 클래스 5개 이하면 스펙·시나리오 없이 코드 → 테스트 → PRD 순서(harness-guide 4.2·5.4·11.1·13.4절, `AGENTS.md` 스펙과 게이트, `tdd`·`spec-writing`·`feature-dev-orchestrator` Skill, `spec-writer` Agent). 게이트는 바꾸지 않음 | 사용자 지시("구현하는데 시간이 너무 많이 걸린다. 클래스 4,5개 이하 수정은 스펙·시나리오 변경 없이") |
| 2026-12-14 | 게이트에서 `cleanroom` 검사를 뺌(`GateRunner.ps1`·`AffectedTargets.ps1`·`fault-injection.ps1`·`Test-RunGates.ps1`, 검사 스크립트와 금지어 목록 파일은 남김). R2 파라미터 제한을 3개에서 5개로 올림(`ParamScanner.ps1`, baseline `maxParams` 5, `Test-CheckCodeMetrics.ps1`, 문서) | 사용자 지시 |
| 2026-12-14 | 테스트 정의 바꿈: unit은 단위 하나를 대역과 함께 빠르게, 여러 클래스의 상호작용 결과는 functional(harness-guide 7.2절, `AGENTS.md` 테스트 등급, `tdd` Skill). 새로 쓰거나 고치는 테스트부터 적용, 게이트 실행 범위는 그대로 | 사용자 지시 |
| 2026-12-14 | functional 테스트(`Service.Tests`)를 게이트 실행에서 빼고 컴파일만 함(`GateRunner.ps1`), 실행 스크립트 `tools/run-functional-tests.ps1` 신설, 실행은 사용자가 요청할 때만 | 사용자 지시("따로 돌려 줘") |
| 2026-12-14 | unit 테스트는 반드시 작성, 새 functional 테스트는 use case 전체를 시험할 필요가 있을 때만, 기존 functional 테스트는 동작이 바뀌면 함께 수정(harness-guide 4.2·7.2절, `AGENTS.md`, `tdd` Skill) | 사용자 지시 |
| 2026-12-28 | `integration-tests.example.json`에서 `activeDirectory.host`·`activeDirectory.containerDn`·`activeDirectory.missingDn`을 뺌 | 사용자 지시로 AD 정보 조회를 제품에서 없애 그 시험(PIPE-001/S-52)이 사라짐 |
