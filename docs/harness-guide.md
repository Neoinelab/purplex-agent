# 개발 하네스 가이드 (purplex-agent)

이 문서는 이 저장소의 개발 하네스(품질 보증 장치)를 설명합니다. 규칙의 정본은 `AGENTS.md`·`CLAUDE.md`·`docs/dev/native-rules.md`이고, 이 문서는 **왜 그렇게 하는지와 전체 흐름**을 담습니다.

## 1. 한눈에 보기

하네스는 "AI나 사람이 코드를 바꿀 때, 품질·안전·clean-room 규칙을 기계가 먼저 확인하도록" 만든 장치입니다. 세 축입니다.

1. **순서**: 스펙(SDD) → 시나리오(BDD) → 테스트(TDD) → 구현 → 게이트 → 리뷰.
2. **기계 검사**: 구조 제한·아키텍처·네이티브 설계·clean-room·스펙 추적·테스트 무결성을 `tools/run-gates.ps1`이 결정적으로 판정.
3. **역할 분리**: 만드는 자(engineer)와 판정하는 자(gate·reviewer)를 나눕니다.

## 2. 철학과 7요소

### 2.1 하네스가 지키는 일곱 가지

1. 동작을 바꾸기 전에 **무엇을·어느 경계에서·어떤 계약으로** 할지 고정한다(SDD).
2. 수락 기준을 **관찰 가능한 시나리오**로 적는다(BDD).
3. 구현보다 **테스트를 먼저** 쓴다(TDD, Red→Green→Refactor).
4. 판정은 **결정적 검사**가 먼저 한다(게이트). 사람·AI 판단은 그다음.
5. **clean-room**: 기존 제품과 이름·구조가 닮지 않게 한다.
6. **LSASS·RPC 안전**: 크래시·교착·차단 우회를 막는 규칙을 기계로 강제한다.
7. 만드는 자 ≠ 판정하는 자. 자기 결과를 스스로 합격 처리하지 않는다.

### 2.3 SDD · BDD · TDD의 관계

- **SDD**(Spec-Driven): `docs/specs/<ID>/spec.md`에 동작 규칙(BR)·경계 계약·수락 기준(AC)·승인 지점을 적는다.
- **BDD**(Behavior-Driven): 같은 폴더 `scenarios.md`에 AC마다 Given/When/Then 시나리오를 적는다. 검증 수준 태그(`@unit`/`@functional`/`@contract`/`@manual`)로 테스트 종류를 정한다.
- **TDD**(Test-Driven): 시나리오를 실패하는 테스트로 먼저 고정하고(Red), 최소 구현으로 통과시키고(Green), 4원칙으로 정리한다(Refactor).

## 3. 적합성과 검증 강도

### 3.2 영역별 검증 강도

| 영역 | 자동 테스트 | 검증 강도 |
| --- | --- | --- |
| `purplex-rules/core`, `purplex-*/core`(순수 판정·해석) | 있음(ctest) | 높음 — 단위·기능·계약 테스트 |
| `purplex-agent` Core·어댑터 | 있음(xUnit) | 높음 |
| `purplex-*/host`(hook 껍데기) | 없음 | 빌드 + 코드 리뷰 + `@manual` 실제 서버 시험 |
| 설치(MSI) | 일부 | custom action 단위 + `@manual` |

"검증 강도"는 그 영역을 얼마나 믿을 수 있는지입니다. hook 본체는 자동 테스트가 없으므로 보고에 반드시 "자동 테스트 없음"을 적습니다.

## 4. 개발 흐름

1. 요청의 크기를 판정한다(소/중/대, 5.4·11.1절).
2. 중·대면 `spec-writing`으로 스펙·시나리오 → **사용자 승인**.
3. `/tdd`로 Red → Green → Refactor.
4. `tools/run-gates.ps1`(또는 `/design-check`)로 게이트 → code-reviewer.
5. 통과 증거/미검증/사람 승인 필요를 구분해 보고. 커밋·push·설치·주입은 사용자 요청 시에만.

### 4.1 되돌아가는 규칙

- 구현 중 테스트 기대값이 틀렸다고 판단되면 **멈추고** 사용자에게 확인한다(= 스펙 변경). 테스트를 약하게 고쳐 통과시키지 않는다.
- 게이트·리뷰 실패는 담당에게 되돌린다. 최대 3회, 같은 실패가 반복되면 멈추고 "미검증 / 사람 확인 필요"로 보고한다.

## 5. SDD: 스펙 설계

### 5.1 위치·ID·수명

- `docs/specs/<ID>-<slug>/` 안에 `spec.md`·`scenarios.md`. 템플릿은 `docs/specs/_template/`.
- ID 접두어: `RULE`·`LDAP`·`RPC`·`AGT`·`INS`·`HAR`. 번호 세 자리, 재사용 금지.
- 상태: `draft` → `approved`(사람) → `implemented`(게이트·리뷰 통과) → `superseded`.

### 5.3 좋은 스펙과 나쁜 스펙

- 좋은: 모든 AC가 관찰 가능(판정·오류 문자열·필드 값·명령 출력), 숫자가 구체적, 실패 모드와 승인 지점이 적혀 있고, 경계 계약은 쓰는 쪽·읽는 쪽을 모두 적는다.
- 나쁜: "적절히"·"필요하면", 구현 지시(클래스 이름), 시나리오 없는 AC, 정본 문서를 읽지 않은 계약.

### 5.4 크기별 생략

| 크기 | 기준 | 스펙 | 시나리오 | 승인 |
| --- | --- | --- | --- | --- |
| 소 | 경계 하나, 수십 줄 | 생략(AC 1~3문장) | 생략 | 없음 |
| 중 | 경계 둘 이상, 새 동작 | 필수 | 필수 | 스펙 승인 1회 |
| 대 | C#↔C++ 계약, hook 경로, 설치 | 필수 + 경계·안전 절 상세 | 필수 + `@contract`·`@manual` | 승인 지점마다 |

## 6. BDD: 시나리오 문서

### 6.1 형식 규칙

- 시나리오마다 첫 줄 태그 = ID 하나 + 검증 수준 하나 + 언어(`@csharp`/`@native`).
- When은 하나, Then은 관찰 가능한 결과만. 정상·거부·경계·장애 경로를 갖춘다.
- 동시성 시나리오는 BR이 동시성을 명시했을 때만.

### 6.2 검증 수준 태그

| 태그 | 테스트 | 위치 |
| --- | --- | --- |
| `@unit` | 단위 | C# 단위 / 네이티브 `core` 단위 |
| `@functional` | 기능(전 구간) | C# `Features/`, 네이티브 `<feature>_scenarios.cpp` |
| `@contract` | C#↔C++ 형식 | 양쪽 테스트가 `contracts/`의 같은 fixture |
| `@manual` | 실제 DC·설치·hook 본체 | `docs/e2e-test-scenario.md`에 같은 ID(실행은 사람) |

## 7. TDD: 테스트 우선 구현

### 7.1 테스트 종류·표기

- C# `[Trait("Scenario", "<ID>/S-NN")]`, C++ 함수 바로 위 `// Scenario: <ID>/S-NN`, PowerShell `# Scenario: <ID>/S-NN`.
- 시나리오 표지 주석에는 ID 뒤에 `scenarios.md`의 시나리오 설명(`Scenario:` 문장)을 함께 적습니다(C#은 특성 위 `// Scenario: <ID>/S-NN <설명>`). 테스트 코드의 주석은 모두 한국어입니다(표지어 `Scenario:`·`Given`·`When`·`Then`·`And` 제외). 세부는 `.claude/skills/tdd/references/`.
- 네이티브 표기: `PURPLEX_TEST(이름)` / `check_that(조건)` / `PURPLEX_SKIP(이름)`.

### 7.3 Red·Green·Refactor

- Red: 테스트를 실행해 실패를 확인한다. 올바른 red는 단언 실패 또는 "새 멤버 없음" 컴파일 오류뿐.
- Green: 통과시키는 최소 구현. 테스트 파일을 고치지 않는다.
- Refactor: 4원칙으로 정리. 테스트 기대값은 바뀌지 않는다.

### 7.4 금지

`Skip` 추가, 단언 삭제·완화, 테스트 삭제, 기대값을 구현에 맞추기, baseline·`KnownDebt` 늘리기 — `tools/check-test-integrity.ps1`이 테스트·케이스·단언 수 감소와 Skip 증가를 막습니다.

## 8. 설계 규칙과 기계 검사

### 8.1 4원칙 → 검사

`AGENTS.md`의 Design Principles 표를 따릅니다. 판단 기준은 `design-principles` Skill.

### 8.2 구조 제한 (R1~R3, `tools/check-code-metrics.ps1`)

- R1 파일 300줄, R2 파라미터 3개, R3 주석 비율 70%. 기존 위반은 `tools/metrics-baseline.json`에 동결(줄어들기만).

### 8.3 아키텍처 테스트 (A1~A12, `Purplex.Agent.Architecture.Tests`)

판정 방법·예외·부채 형식의 상세는 [HAR-001](specs/HAR-001-architecture-tests/spec.md) 3장. 실패 메시지는 `[<ID> <규칙 이름>]`으로 시작합니다(`tools/fault-injection.ps1`이 이 머리로 판정). 부채는 `KnownDebt.cs`(줄어들기만, 시작 0).

| ID | 규칙 | 한 줄 |
| --- | --- | --- |
| A1 | 의존 방향 | Core는 다른 에이전트 어셈블리를 참조하지 않고, 어댑터는 Core만, Service는 Core·어댑터만 참조 |
| A2 | Core I/O 금지 | Core는 파일·네트워크·프로세스·P/Invoke를 직접 쓰지 않고 포트만 둠 |
| A3 | 서비스 로케이터 금지 | `IServiceProvider`는 `Service.Bootstrap`에서만 |
| A4 | 가변 static 금지 | 정적 필드·속성은 `readonly`/상수/getter만 |
| A5 | P/Invoke 위치 | P/Invoke 선언은 `*NativeMethods` 타입에만 |
| A6 | record 불변 | record 속성은 `init`만, 가변 인스턴스 필드 없음 |
| A7 | 인터페이스 크기 | 인터페이스 선언 멤버는 7개 이하 |
| A8 | 가변 콜백 금지 | 대리자 형식의 `{ get; set; }` 대신 `event`·생성자 주입 |
| A9 | 인터페이스 default 구현 금지 | 인터페이스에 본문 있는 메서드·필드 없음 |
| A10 | 빈 본문 구현 금지 | 사용자 인터페이스를 빈 본문으로 구현하지 않음 |
| A11 | 협력자 묶음 주입 금지 | 협력자 속성 4개 이상인 클래스를 생성자로 주입하지 않음 |
| A12 | LDAP/RPC 쌍둥이 금지 | LDAP·RPC 이름만 다르고 멤버가 0.6 이상 같은 타입 금지 |

### 8.4 네이티브 C++ 규칙

- N1(`check-native-design.ps1`): `intercept_*` 정의는 `fault_barrier`로 감싼다.
- N2: `purplex-ldap`/`purplex-rpc` 쌍둥이 파일 금지.
- N3(`check-native-encoding.ps1`): 한국어로 끝나는 `//` 줄의 CP949 줄 삼킴 방지.
- 순수 단위 의존(`check-native-deps.ps1`): `core/`는 Win32·hook 프레임워크 비의존.
- 상세: `docs/dev/native-rules.md`.

### 8.5 clean-room 검사

- `tools/check-cleanroom.ps1`(게이트 `cleanroom`): 기존 제품 이름·"firewall"·"fw"를 잡는다. 금지어 `tools/cleanroom/legacy-identifiers.txt`, 예외 `allowed-identifiers.txt`.
  - 경로: `purplex-*`·`install`·`contracts` 아래 모든 파일(테스트 포함)과 저장소 최상위 `CMakeLists.txt`·`CMakePresets.json`·`build-msi.cmd`·`version.props`의 경로. 파일 이름으로 기존 이름이 들어오는 것을 막는다.
  - 내용: 코드(`.cs`/`.cpp`/`.h`/`.proto` 등), WiX 패키지 정의(`.wxs`·`.wxl`·`.wxi`·`.wixproj`), `CMakeLists.txt`·`.cmake`·`CMakePresets.json`, 최상위 `build-msi.cmd`·`version.props`.
  - 제외: 빌드 산출물(`bin`/`obj`/`build`/`TestResults`), vendored(`third_party`/`packages`), `install/publish`.

## 9. 역할(Agent)과 파일 소유권

### 9.1 분리 원칙

만드는 자(core/adapter/native-engineer)와 판정하는 자(quality-gate, code-reviewer)를 나눕니다. 스펙은 spec-writer, 테스트는 test-engineer가 먼저 씁니다.

### 9.2 Agent 구성

`spec-writer`, `test-engineer`, `core-engineer`, `adapter-engineer`, `native-engineer`, `quality-gate`, `code-reviewer`. 정의는 `.claude/agents/`.

### 9.3 파일 소유권 (`tools/gates/GateOwners.ps1`)

| 경로 | 담당 |
| --- | --- |
| `docs/specs/` | spec-writer |
| `purplex-*/tests/`, `contracts/` | test-engineer |
| `purplex-agent/src/Purplex.Agent.Core/` | core-engineer |
| `purplex-agent/src/` 나머지, `install/*.cs` | adapter-engineer |
| `purplex-rules/`·`purplex-hostkit/`·`purplex-ldap/`·`purplex-rpc/` | native-engineer |
| Architecture.Tests, `tools/`, `.claude/`, `AGENTS/CLAUDE.md` | 메인 세션(사람 승인) |

## 10. 컨텍스트와 Skill

Skill 9개: `feature-dev-orchestrator`, `code-review-orchestrator`, `spec-writing`, `tdd`, `design-principles`, `native-hook-safety`, `cross-boundary-contracts`, `split-file`, `design-check`. 필요할 때만 읽어 컨텍스트를 아낍니다(점진적 공개).

## 11. Orchestrator와 실행 모드

### 11.1 변경 크기에 따른 모드

- 소: `/tdd` 단일 흐름.
- 중: `feature-dev-orchestrator`.
- 대: `feature-dev-orchestrator` + 승인 지점마다 멈춤.

### 11.2 진행표

`spec-writer` → ⏸사용자 승인 → `test-engineer`(red) → `core-engineer`/`native-engineer` → `adapter-engineer` → `quality-gate` → `code-reviewer` → 마무리. 경계가 없는 단계는 건너뜁니다.

## 12. 산출물 계약

`artifacts/`(Git 제외)에 단계별 산출물(`20-agent-outputs/`, `30-review/gate.md`, `final/`)과 인수인계를 남깁니다. 스펙만 `docs/specs/`에 커밋합니다.

## 13. 게이트·hooks·승인

### 13.1 결정적 검증과 판단형 검증

- 결정적: 게이트(`tools/run-gates.ps1`) — 종료 코드로 판정. 거수기가 될 수 없음.
- 판단형: code-reviewer — 결정적 게이트가 PASS일 때만, 근거(파일:줄)와 재현 시나리오를 붙여 지적.

### 13.2 통합 게이트 스크립트

게이트 목록의 정본은 `tools/run-gates.ps1` 하나입니다. Stop hook과 `quality-gate` Agent가 같은 모듈(`tools/gates/`)을 씁니다.

### 13.3 hooks와 권한

`.claude/settings.json`:
- PreToolUse `guard.ps1`: 되돌릴 수 없는 명령 deny, 시스템 전역 변경·파일 삭제 ask(빌드 산출물·임시 폴더 삭제는 제외). 파일 생성·수정은 묻지 않음.
- `permissions.allow`의 `Edit`·`Write`·`MultiEdit`·`NotebookEdit`: 파일 생성·수정은 권한 확인 없이 진행. `permissions.deny`(vendored·빌드 산출물·baseline)는 그대로 우선.
- PostToolUse `format-on-edit.ps1`(바뀐 줄 포맷) + `check-metrics-on-edit.ps1`(구조 제한 경고).
- Stop `run-affected-tests.ps1`: 세션 수정 파일 기준 게이트. 실패면 block(최대 3회).

### 13.4 사람 승인 관문

사용자는 **삭제를 뺀 모든 파일 생성·수정을 승인 없이 진행하도록 위임**했습니다(2026-11-04). 그래서 관문은 두 가지입니다.

**멈추고 묻는 관문** — 명시적 승인 전에는 하지 않습니다.

| 관문 | 이유 |
| --- | --- |
| 파일·폴더 삭제(`rm`, `Remove-Item`, `git rm` 등. 빌드 산출물·임시 폴더 제외) | 되돌리기 어렵고 사용자가 위임에서 뺐음. guard가 ask |
| 개발 PC에서 설치·서비스 등록·주입, 실제 DC 시험 | 시스템 전역 영향. 실행은 사람. guard가 ask |
| git commit / push / PR / 머지 | 사용자 요청 때만. 강제 push 금지(guard가 deny) |

**기록하고 진행하는 결정 지점** — 메인 세션이 판단해 진행하고, 결정과 근거를 스펙 변경 이력(하네스는 `CLAUDE.md` 변경 이력)에 남기며, 최종 보고의 "사람 확인 권장"에 적습니다.

| 결정 지점 | 기록할 것 |
| --- | --- |
| 스펙 승인(중·대) | `상태: approved`와 "사용자 위임으로 승인" 이력. 확인 질문은 권장안으로 결정하고 근거를 적음 |
| 테스트 기대값 변경 | = 스펙 변경. 스펙·시나리오를 먼저 고치고 이력에 남김. 리팩터링이라 부르지 않음 |
| 경계 계약 변경(공유 메모리·NDJSON·규칙 의미론) | 양쪽을 한 변경에서 고침. 누락은 런타임에만 드러남 |
| fail-open/closed·hook 경로 동작 변경 | DC 가용성·보안 우회 직결. 최종 보고에서 반드시 따로 표시 |
| 분석기 완화, 하네스 규칙 완화, clean-room 목록 변경 | 판정 기준 변경. baseline·KnownDebt 증가는 여전히 게이트가 막음 |
| 테스트 약화 승인 목록(`artifacts/test-integrity-approved.txt`) 쓰기 | 어떤 테스트를 왜 약화했는지와 근거 스펙 변경. 동작이 바뀌지 않았는데 쓰는 것은 금지(코드를 고침) |
| 새 NuGet·vendored 의존성 | 공급망·라이선스·MSI 크기 |
| 포털 토큰 상수 변경 | 설치·업그레이드 경로 |

## 14. 결함 주입·평가

### 14.1 결함 주입 회귀 테스트 (거수기 검증 방지)

`tools/fault-injection.ps1`이 임시 worktree에 결함을 하나씩 넣어 해당 게이트가 실제로 잡는지 확인합니다. 하네스 규칙을 바꾸면 돌립니다(`-Full`은 빌드가 필요한 사례까지).

```bash
powershell -NoProfile -ExecutionPolicy Bypass -File tools/fault-injection.ps1
```

### 14.3 개선 루프

반복된 실패·지적은 `artifacts/improvement-log.md`에 적고, 3회 이상이면 Skill·hook·테스트로 승격을 제안합니다.
