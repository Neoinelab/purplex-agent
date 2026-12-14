# 개발 하네스 가이드 (purplex-agent)

하네스는 코드를 바꿀 때 지켜야 할 규칙을 사람 대신 기계가 먼저 확인해 주는 장치입니다. 품질을 보증하려고 둡니다. 이 문서는 **왜 그렇게 하는지와 전체 흐름**을 설명합니다. 세부 규칙의 기준 문서는 `AGENTS.md`·`CLAUDE.md`·`docs/dev/native-rules.md`입니다.

처음 읽는다면 1장과 4장부터 보면 됩니다. 모르는 말은 [용어집](glossary.md)에 있습니다.

## 1. 한눈에 보기

이 제품은 서버의 핵심 프로세스 안에서 동작합니다. 그래서 작은 실수도 서버 장애로 이어질 수 있습니다. 하네스는 "AI나 사람이 코드를 바꿀 때, 품질·안전·clean-room 규칙을 기계가 먼저 확인하도록" 만든 장치입니다. clean-room은 기존 제품을 베끼지 않고 새로 설계하는 규칙입니다. 하네스는 세 가지로 이루어집니다.

1. **순서**: 스펙(SDD) → 시나리오(BDD) → 테스트(TDD) → 구현 → 게이트 → 리뷰 순으로 일합니다. 코드부터 쓰지 않습니다.
2. **기계 검사**: `tools/run-gates.ps1`이 구조 제한·아키텍처·네이티브 설계·스펙 추적·문서의 쉬운 말·테스트 무결성(테스트를 몰래 약하게 만들지 않았는지)을 검사합니다. 기계 검사는 입력이 같으면 결과도 늘 같습니다.
3. **역할 분리**: 만드는 사람(engineer)과 합격을 판정하는 사람(gate·reviewer)을 나눕니다.

## 2. 철학과 7요소

### 2.1 하네스가 지키는 일곱 가지

1. 동작을 바꾸기 전에 **무엇을·어느 경계에서·어떤 계약으로** 할지 먼저 정합니다(SDD). 경계는 C#과 C++처럼 코드가 나뉘는 지점이고, 계약은 양쪽이 지키는 형식 약속입니다.
2. 수락 기준을 **확인할 수 있는 시나리오**로 적습니다(BDD). 수락 기준은 일이 끝났다고 말할 수 있는 조건입니다.
3. 구현보다 **테스트를 먼저** 씁니다(TDD, Red→Green→Refactor).
4. 합격 판정은 **기계 검사**가 먼저 합니다(게이트). 사람과 AI의 판단은 그다음입니다.
5. **clean-room**: 기존 제품과 이름·구조가 닮지 않게 합니다.
6. **LSASS·RPC 안전**: 크래시·교착(서로 기다리다 멈춤)·차단 우회를 막는 규칙을 기계로 강제합니다.
7. 만드는 자 ≠ 판정하는 자. 자기 결과를 스스로 합격 처리하지 않습니다.

### 2.3 SDD · BDD · TDD의 관계

세 방식은 같은 내용을 점점 구체적으로 적어 가는 단계입니다.

- **SDD**(Spec-Driven): `docs/specs/<ID>/spec.md`에 동작 규칙(BR), 경계 계약, 수락 기준(AC), 승인 지점을 적습니다.
- **BDD**(Behavior-Driven): 같은 폴더의 `scenarios.md`에 AC마다 Given/When/Then 시나리오를 적습니다. Given은 준비, When은 행동, Then은 결과입니다. 검증 수준 태그(`@unit`/`@feature`/`@contract`/`@integration`/`@functional`/`@manual`)가 테스트 종류를 정합니다.
- **TDD**(Test-Driven): 시나리오를 실패하는 테스트로 먼저 만듭니다(Red). 그다음 최소한의 코드로 통과시키고(Green), 4원칙에 맞게 코드를 정리합니다(Refactor).

## 3. 적합성과 검증 강도

### 3.2 영역별 검증 강도

코드마다 자동으로 테스트할 수 있는 정도가 다릅니다. 순수 로직은 테스트하기 쉽지만, 실제 프로세스 안에서 도는 hook 코드는 자동 테스트가 없습니다.

| 영역 | 자동 테스트 | 검증 강도 |
| --- | --- | --- |
| `purplex-rules/core`, `purplex-*/core`(순수 판정·해석) | 있음(ctest) | 높음 — 단위·feature·계약 테스트 |
| `purplex-agent` Core·어댑터 | 있음(xUnit) | 높음 |
| `purplex-*/host`(hook 껍데기) | 없음 | 게이트 `build`의 DLL 빌드 + 코드 리뷰 + `@manual` 실제 서버 시험 |
| 설치(MSI) | 일부 | custom action 단위 + `@manual` |
| 외부 시스템과 맞닿는 코드 | 있음(별도 스크립트) | 사람이 `tools/run-integration-tests.ps1`로 돌린 integration test. 빌드 단계는 컴파일만 확인 |

"검증 강도"는 그 영역을 얼마나 믿을 수 있는지를 뜻합니다. hook 본체는 자동 테스트가 없으므로 보고할 때 반드시 "자동 테스트 없음"을 적습니다.

## 4. 개발 흐름

일은 아래 순서로 진행합니다.

1. 먼저 빠른 수정(4.2절)인지 봅니다. 아니면 크기를 중/대로 나눕니다(5.4·11.1절).
2. 중·대 변경이면 `spec-writing`으로 스펙과 시나리오를 쓰고 **사용자 승인**을 받습니다.
3. `/tdd`로 Red → Green → Refactor를 진행합니다.
4. `tools/run-gates.ps1`(또는 `/design-check`)로 게이트를 돌리고, code-reviewer가 리뷰합니다.
5. 통과 증거, 미검증 항목, 사람 승인이 필요한 항목을 나누어 보고합니다. 커밋·push·설치·주입은 사용자가 요청할 때만 합니다.
6. 작업과 커밋은 별도 브랜치 없이 `develop` 브랜치에서 바로 합니다(13.5절).

### 4.1 되돌아가는 규칙

- 구현하다가 테스트 기대값이 틀렸다고 판단되면 **멈추고** 사용자에게 확인합니다. 기대값을 바꾸는 것은 곧 스펙을 바꾸는 일이기 때문입니다. 테스트를 약하게 고쳐서 통과시키지 않습니다. 빠른 수정(4.2절)에서 사용자가 시킨 동작 변경은 여기에 해당하지 않습니다.
- 게이트나 리뷰에서 실패하면 담당에게 되돌립니다. 최대 3회까지 시도합니다. 같은 실패가 반복되면 멈추고 "미검증 / 사람 확인 필요"로 보고합니다.

### 4.2 빠른 수정 (2026-12-14 사용자 지시)

PRD의 기능은 구현이 끝났고 앞으로의 일은 대부분 세부 수정입니다. 작은 수정에 스펙 절차를 다 거치면 시간이 너무 많이 걸려 이 절차를 둡니다.

**대상**: 고치거나 새로 만드는 운영 코드의 클래스(C# 타입, C++ 클래스·구조체. 클래스가 없는 C++ 코드는 파일 하나를 하나로 셈)가 5개 이하인 수정입니다. 테스트 코드는 세지 않습니다. 작업 중에 6개를 넘게 되면 멈추고 사용자에게 알립니다.

**순서**

1. 코드를 고칩니다.
2. unit 테스트를 고치거나 추가합니다(반드시). 기존 functional 테스트가 확인하는 동작이 바뀌었으면 그것도 고칩니다(7.2절).
3. `docs/purplex-agent-prd.md`를 갱신합니다. 동작이 PRD 글과 그대로 맞으면 고치지 않습니다.
4. `tools/run-gates.ps1`을 돌립니다.

`docs/specs/`의 스펙·시나리오는 고치지 않고, 승인도 받지 않고, 역할 Agent도 부르지 않습니다. 그래서 옛 스펙의 글이 코드와 달라질 수 있습니다. **서로 다르면 PRD와 코드가 기준**입니다. 사용자가 쓰는 설명서(`docs/operations.md`)의 값이 틀려지는 수정이면 그 줄도 함께 고칩니다.

**그대로 지키는 것**

- fail-open/closed 방향을 바꾸는 수정은 사람이 승인합니다.
- C#↔C++ 경계 형식을 바꾸면 양쪽과 `contracts/` 예시를 함께 고칩니다.
- 새 테스트에 붙일 기존 시나리오가 없으면 시나리오 표시를 붙이지 않습니다.
- 동작을 없애서 테스트를 지웠더니 게이트 `spec-trace`가 "테스트 없는 시나리오"로 실패하면, 그 시나리오 하나만 지우고 보고에 적습니다. 스펙의 다른 글은 고치지 않습니다.
- 테스트 수나 단언 수가 줄어 게이트 `test-integrity`가 실패하면 `artifacts/test-integrity-approved.txt`에 사용자 지시와 이유를 적고 보고에 알립니다.

## 5. SDD: 스펙 설계

### 5.1 위치·ID·수명

- 스펙은 `docs/specs/<ID>-<slug>/` 폴더 안의 `spec.md`와 `scenarios.md`입니다. 템플릿은 `docs/specs/_template/`에 있습니다.
- ID 접두어는 `RULE`·`LDAP`·`RPC`·`AGT`·`INS`·`HAR`입니다. 번호는 세 자리이고 재사용하지 않습니다.
- 상태는 `draft` → `approved`(사람) → `implemented`(게이트·리뷰 통과) → `superseded` 순서로 바뀝니다.

### 5.3 좋은 스펙과 나쁜 스펙

- 좋은 스펙: 모든 AC를 확인할 수 있습니다(판정, 오류 문자열, 필드 값, 명령 출력). 숫자가 구체적입니다. 실패했을 때의 동작과 승인 지점이 적혀 있습니다. 경계 계약은 쓰는 쪽과 읽는 쪽을 모두 적습니다. 처음 보는 사람도 읽을 수 있습니다(`docs/dev/writing-guide.md`).
- 나쁜 스펙: "적절히"·"필요하면" 같은 말이 있습니다. 구현 방법(클래스 이름)을 지시합니다. 시나리오가 없는 AC가 있습니다. 기준 문서를 읽지 않고 계약을 정했습니다.

### 5.4 크기별 생략

변경이 작으면 절차를 줄입니다. 먼저 클래스 수로 빠른 수정인지 보고, 아니면 경계를 몇 개나 건드리는지로 중/대를 나눕니다.

| 크기 | 기준 | 스펙 | 시나리오 | 승인 |
| --- | --- | --- | --- | --- |
| 빠른 수정 | 운영 코드 클래스 5개 이하(4.2절) | 고치지 않음 | 고치지 않음 | 없음(안전 방향 변경은 예외) |
| 중 | 클래스 6개 이상, 경계 둘 이상 | 필수 | 필수 | 스펙 승인 1회 |
| 대 | 클래스 6개 이상이면서 C#↔C++ 계약, hook 경로, 설치 | 필수 + 경계·안전 절 상세 | 필수 + `@contract`·`@manual` | 승인 지점마다 |

## 6. BDD: 시나리오 문서

### 6.1 형식 규칙

- 시나리오마다 첫 줄에 태그를 답니다. 태그는 ID 하나, 검증 수준 하나, 언어(`@csharp`/`@native`)입니다.
- When은 하나만 쓰고, Then에는 확인할 수 있는 결과만 씁니다. 정상·거부·경계·장애 경로를 모두 갖춥니다.
- 동시성 시나리오는 BR이 동시성을 분명히 요구할 때만 씁니다.

### 6.2 검증 수준 태그

태그는 어떤 종류의 테스트로 확인할지를 정합니다. 시나리오마다 태그 하나를 답니다. 태그를 보면 등급(7.2절)도 알 수 있습니다.

| 태그 | 등급 | 테스트 | 위치 |
| --- | --- | --- | --- |
| `@unit` | unit | 단위 | C# 단위 / 네이티브 `core` 단위 |
| `@feature` | unit | 실제 Core와 어댑터를 조립한 전 구간. 외부 경계만 Fake로 바꿈 | C# `Features/`, 네이티브 `<feature>_scenarios.cpp` |
| `@contract` | unit | C#↔C++ 형식 | 양쪽 테스트가 `contracts/`의 같은 fixture(예시 파일)를 읽음 |
| `@integration` | integration | 외부 시스템 하나와의 연동 | `Purplex.Agent.Integration.Tests/`, `purplex-<모듈>/tests/integration/` |
| `@functional` | functional | 업무 사용 사례 하나를 끝까지 | `Purplex.Agent.Functional.Tests/` |
| `@manual` | 등급 밖 | 실제 DC·설치·hook 본체 | `docs/e2e-test-scenario.md`에 같은 ID(실행은 사람) |

## 7. TDD: 테스트 우선 구현

### 7.1 테스트 종류·표기

테스트에는 어떤 시나리오를 확인하는지 표시를 답니다. 게이트가 이 표시로 스펙과 테스트를 이어 봅니다.

- C#은 `[Trait("Scenario", "<ID>/S-NN")]`, C++는 함수 바로 위에 `// Scenario: <ID>/S-NN`, PowerShell은 `# Scenario: <ID>/S-NN`으로 씁니다. `NN`은 두 자리 번호이고, S-99를 넘으면 세 자리(S-100)로 이어 갑니다.
- 시나리오 표시 주석에는 ID 뒤에 `scenarios.md`의 시나리오 설명(`Scenario:` 문장)을 함께 적습니다. C#은 특성 위에 `// Scenario: <ID>/S-NN <설명>`으로 적습니다.
- 테스트 코드의 주석은 모두 한국어입니다. 표시에 쓰는 낱말 `Scenario:`·`Given`·`When`·`Then`·`And`만 영어로 둡니다. 세부 규칙은 `.claude/skills/tdd/references/`에 있습니다.
- 네이티브 테스트는 `PURPLEX_TEST(이름)` / `check_that(조건)` / `PURPLEX_SKIP(이름)`으로 씁니다.

### 7.2 테스트 등급

테스트는 unit, integration, functional 세 등급으로 나눕니다. 외부 서버가 있어야 도는 테스트가 빌드에 섞이면 서버가 없는 PC에서 빌드가 깨지기 때문입니다. 기준은 `docs/specs/HAR-002-test-tiers/spec.md`입니다.

| 등급 | 무엇을 시험하는가 | 외부 시스템 | 언제 도는가 |
| --- | --- | --- | --- |
| unit | 단위 하나(주로 메서드 하나). 이어진 다른 클래스는 대역(mock)으로 바꿈 | 쓰지 않음 | 빌드 단계 |
| integration | 순수하게 외부 시스템 하나와의 연동 | 실제로 씀 | `tools/run-integration-tests.ps1` |
| functional | 실제로 이어진 클래스들이 함께 낸 결과. 업무 사용 사례를 끝까지 보는 것도 포함 | 필요하면 씀 | 아래 "지금 상태" 참고 |

외부 시스템은 이 저장소가 만들지 않았고 테스트 프로세스 밖에서 따로 도는 시스템입니다. Collector, 포털, Microsoft 심볼 서버, 테스트 DC의 Active Directory가 그 예입니다. 실제 운영체제 자원(Windows 공유 메모리·Named Pipe, OS 계정 조회, 파일 시스템 감시)도 포함합니다.

**unit 테스트의 조건** (2026-12-14 사용자 지시)

- 시험 대상은 단위 하나입니다. 실패하면 어느 메서드가 틀렸는지 바로 알 수 있어야 합니다.
- 매우 빨라야 합니다. 한 건이 0.1초를 넘지 않는 것을 목표로 합니다. 실제 대기(`Thread.Sleep`, 다른 스레드를 기다리는 반복)를 쓰지 않습니다.
- 시험 대상이 아닌데 다른 곳과 이어지는 클래스(파일, 네트워크, 시계, 네이티브 DLL, 다른 서비스 클래스)는 대역으로 바꿉니다. 대역은 손으로 쓴 가짜 클래스(`Fakes/`)를 씁니다. 값만 담는 객체와 계산만 하는 작은 도우미는 그대로 씁니다.
- 파일이나 DLL을 다루는 것이 그 클래스의 일이면, 그 시험은 unit이 아니라 functional입니다.

**functional 테스트**는 여러 클래스를 실제로 이어 놓고 상호작용의 결과를 확인합니다. 서비스를 조립해 도는 시험(`*Rig`, `AgentHarness`)이 여기에 해당합니다. 테스트 프로세스 밖의 시스템은 가짜로 바꿔도 됩니다.

**테스트를 언제 쓰는가** (2026-12-14 사용자 지시)

| 테스트 | 언제 쓰거나 고치는가 |
| --- | --- |
| unit | 운영 코드의 동작을 바꾸면 **반드시** 씁니다. 작은 수정(4.2절)도 같습니다 |
| 새 functional | use case(업무 사용 사례) 하나를 처음부터 끝까지 시험할 필요가 있을 때만 만듭니다 |
| 기존 functional | 확인하는 동작이 바뀌면 함께 고칩니다 |

자동으로 시험할 수 없는 코드(`host/`의 hook 껍데기, 설치 동작)는 지금처럼 빌드, 리뷰, `@manual`로 확인합니다. 고친 functional 테스트는 게이트가 컴파일만 하므로, 실행하지 않았으면 보고에 "미검증"으로 적습니다.

**지금 상태** (2026-12-14): `Purplex.Agent.Service.Tests`는 프로젝트 전체를 functional로 분류했습니다(`TestCategory.cs`의 `Category=functional` 표시). 게이트는 이 프로젝트를 컴파일만 하고, 실행은 `tools/run-functional-tests.ps1`입니다. 이 스크립트는 사용자가 요청할 때만 돌립니다. 새 functional 테스트는 `Service.Tests`에 둡니다. `Purplex.Agent.Functional.Tests`는 아직 구조만 있습니다. `Core`·`Communication`·`Injection`의 기존 테스트는 분류하지 않았고 게이트에서 그대로 돕니다. 수준 태그 `@feature`는 그대로 씁니다.

두 예로 integration과 functional의 차이를 구분합니다.

- "Collector에 이벤트 한 건을 보내고 응답을 확인한다"는 integration입니다.
- "규칙을 배포하면 차단 이벤트가 Collector에 도착한다"는 functional입니다.

빌드 단계는 integration 프로젝트와 `Functional.Tests` 프로젝트를 돌리지 않습니다. 빌드 단계는 `tools/run-gates.ps1`과 Stop hook, 기본 `dotnet test`, `ctest --preset debug`·`release`, VS Code 작업 `agent: test`·`native: test (Release, ctest)`, `build-msi.cmd`입니다. 나머지 두 등급은 아래 방법으로 빠집니다.

- C#은 프로젝트로 나눕니다. 두 등급 프로젝트는 MSBuild 속성 `PurplexRunTierTests`가 `true`가 아니면 `IsTestProject`를 `false`로 둡니다. 솔루션에는 들어 있으므로 `dotnet build`가 컴파일은 합니다.
- 네이티브는 ctest 라벨 `integration`으로 나눕니다. 실행 파일 이름은 `purplex-<모듈>-integration-tests`입니다.
- 게이트 `tests`는 두 등급을 실행하지 않습니다. 게이트 `build`가 컴파일만 확인합니다.
- 게이트 `spec-trace`는 수준 태그와 테스트 파일 위치가 맞는지 봅니다. `@integration`인데 등급 폴더 밖에 있거나, `@unit`인데 등급 폴더 안에 있으면 실패합니다.

integration test는 스크립트 하나로 돌립니다. 설정 파일을 쓰는 순서는 아래와 같습니다.

1. `tools/integration/integration-tests.example.json`을 `integration-tests.local.json`으로 복사하고 값을 채웁니다. 이 로컬 파일은 Git에서 빠집니다.
2. 비밀 값은 파일에 넣지 않습니다. 필요하면 환경 변수 `PURPLEX_IT_SECRET_<이름>`으로 줍니다.
3. `tools/run-integration-tests.ps1`을 돌립니다. 스크립트가 설정 값을 환경 변수 `PURPLEX_IT_*`로 넘깁니다.

스크립트 없이 테스트를 직접 돌리면 값을 요구하는 테스트는 실패합니다. 이것은 의도한 동작입니다.

"시험할 환경이 없음"과 "시험했는데 틀림"은 다릅니다. 값이 없으면 그 케이스만 건너뛰고, 값이 있는데 연결이 안 되면 실패입니다. 결과 표의 판정과 종료 코드는 아래와 같습니다.

| 종료 코드 | 판정 | 뜻 |
| --- | --- | --- |
| 0 | `PASS` | 성공이 1건 이상이고 실패가 0건입니다 |
| 1 | `FAIL` | 실패가 있습니다. `-FailOnSkip`이면 건너뜀도 실패입니다 |
| 2 | `ERROR` | 설정 오류나 빌드 실패로 시험을 끝까지 하지 못했습니다 |
| 3 | `NO-RUN` | 성공이 0건입니다. 아무것도 시험하지 않고 통과로 보고하는 일을 막습니다 |

### 7.3 Red·Green·Refactor

- Red: 테스트를 실행해 실패하는지 확인합니다. 올바른 실패는 단언 실패(기대값이 다름)이거나 "새 멤버 없음" 컴파일 오류뿐입니다.
- Green: 테스트를 통과시키는 최소한의 코드를 씁니다. 이 단계에서는 테스트 파일을 고치지 않습니다.
- Refactor: 4원칙에 맞게 코드를 정리합니다. 테스트 기대값은 바뀌지 않습니다.

### 7.4 금지

테스트를 통과시키려고 다음 일을 하면 안 됩니다: `Skip` 추가, 단언 삭제·완화, 테스트 삭제, 기대값을 구현에 맞추기, baseline·`KnownDebt` 늘리기. `tools/check-test-integrity.ps1`이 테스트·케이스·단언 수가 줄거나 Skip이 늘면 막습니다.

## 8. 설계 규칙과 기계 검사

### 8.1 4원칙 → 검사

`AGENTS.md`의 Design Principles 표를 따릅니다. 판단이 필요할 때의 기준은 `design-principles` Skill에 있습니다.

### 8.2 구조 제한 (R1~R3, `tools/check-code-metrics.ps1`)

- 코드가 커지면 이해하기 어려우므로 크기에 한도를 둡니다. R1은 파일 300줄, R2는 파라미터 5개, R3는 주석 비율 70%입니다.
- 기존 위반은 `tools/metrics-baseline.json`에 적어 더 늘지 못하게 막습니다. 이 목록은 줄어들기만 합니다.

### 8.3 아키텍처 테스트 (A1~A12, `Purplex.Agent.Architecture.Tests`)

C# 코드의 구조 규칙을 테스트로 검사합니다. 판정 방법, 예외, 부채 형식의 상세는 [HAR-001](specs/HAR-001-architecture-tests/spec.md) 3장에 있습니다. 실패 메시지는 `[<ID> <규칙 이름>]`으로 시작합니다. `tools/fault-injection.ps1`이 이 머리말로 어느 규칙이 잡았는지 판정합니다. 부채(지금은 인정해 둔 위반)는 `KnownDebt.cs`에 적으며, 줄어들기만 하고 시작 값은 0입니다.

| ID | 규칙 | 한 줄 |
| --- | --- | --- |
| A1 | 의존 방향 | Core는 다른 에이전트 어셈블리를 참조하지 않고, 어댑터는 Core만, Service는 Core·어댑터만 참조 |
| A2 | Core I/O 금지 | Core는 파일·네트워크·프로세스·P/Invoke를 직접 쓰지 않고 포트만 둠 |
| A3 | 서비스 로케이터 금지 | `IServiceProvider`는 `Service.Bootstrap`에서만 |
| A4 | 가변 static 금지 | 정적 필드·속성은 `readonly`/상수/getter만 |
| A5 | P/Invoke 위치 | P/Invoke 선언은 `*NativeMethods` 타입에만 |
| A6 | `record 불변` | record는 만든 뒤 바꿀 수 없음: 속성은 `init`만, 가변 인스턴스 필드 없음 |
| A7 | 인터페이스 크기 | 인터페이스 선언 멤버는 7개 이하 |
| A8 | 가변 콜백 금지 | 대리자 형식의 `{ get; set; }` 대신 `event`·생성자 주입 |
| A9 | 인터페이스 default 구현 금지 | 인터페이스에 본문 있는 메서드·필드 없음 |
| A10 | 빈 본문 구현 금지 | 사용자 인터페이스를 빈 본문으로 구현하지 않음 |
| A11 | 협력자 묶음 주입 금지 | 협력자 속성 4개 이상인 클래스를 생성자로 주입하지 않음 |
| A12 | LDAP/RPC 쌍둥이 금지 | LDAP·RPC 이름만 다르고 멤버가 0.6 이상 같은 타입 금지 |

### 8.4 네이티브 C++ 규칙

- N1(`check-native-design.ps1`): `intercept_*` 정의는 `fault_barrier`로 감쌉니다. 예외가 hook 밖으로 나가 프로세스가 죽는 것을 막기 위해서입니다.
- N2: `purplex-ldap`/`purplex-rpc`에 내용이 거의 같은 쌍둥이 파일을 두지 않습니다. 공통 코드는 한곳에 둡니다.
- N3(`check-native-encoding.ps1`): 한국어로 끝나는 `//` 주석 줄이 CP949 인코딩으로 읽히면서 다음 코드 줄을 삼키는 사고를 막습니다.
- 순수 단위 의존(`check-native-deps.ps1`): `core/`는 Win32와 hook 프레임워크에 의존하지 않습니다. 그래야 테스트 프로그램이 직접 불러 쓸 수 있습니다.
- 상세는 `docs/dev/native-rules.md`에 있습니다.

### 8.5 clean-room 검사

- 게이트에서는 뺐습니다(2026-12-14 사용자 지시). 아래 설명은 `tools/check-cleanroom.ps1`을 손으로 돌릴 때의 것입니다. 기존 제품 이름과 "firewall"·"fw"를 잡습니다. 금지어는 `tools/cleanroom/legacy-identifiers.txt`, 예외는 `allowed-identifiers.txt`입니다.
  - 경로: `purplex-*`·`install`·`contracts` 아래 모든 파일(테스트 포함)과 저장소 최상위 `CMakeLists.txt`·`CMakePresets.json`·`build-msi.cmd`·`version.props`의 경로를 봅니다. 파일 이름으로 기존 이름이 들어오는 것을 막습니다.
  - 내용: 코드(`.cs`/`.cpp`/`.h`/`.proto` 등), WiX 패키지 정의(`.wxs`·`.wxl`·`.wxi`·`.wixproj`), `CMakeLists.txt`·`.cmake`·`CMakePresets.json`, 최상위 `build-msi.cmd`·`version.props`를 봅니다.
  - 제외: 빌드 산출물(`bin`/`obj`/`build`/`TestResults`), vendored(외부에서 복사한 코드, `third_party`/`packages`), `install/publish`.

### 8.6 쉬운 문서 검사

문서는 초보 개발자도 혼자 읽고 이해할 수 있어야 합니다. 작성 기준은 `docs/dev/writing-guide.md`, 용어는 `docs/glossary.md`입니다.

- `tools/check-doc-wording.ps1`(게이트 `doc-wording`)이 `docs/` 아래 Markdown 문서에서 어려운 말을 찾습니다. 목록은 `tools/docs/hard-words.txt`입니다.
- 코드 블록, 인라인 코드, 큰따옴표 안의 글자, `변경 이력` 절은 검사하지 않습니다.
- 기계는 낱말만 봅니다. 문장이 정말 쉬운지는 code-reviewer가 작성 기준의 점검표로 봅니다.

## 9. 역할(Agent)과 파일 소유권

### 9.1 분리 원칙

만드는 쪽(core/adapter/native-engineer)과 판정하는 쪽(quality-gate, code-reviewer)을 나눕니다. 자기가 만든 것을 스스로 합격시키면 실수를 놓치기 쉽기 때문입니다. 스펙은 spec-writer가, 테스트는 test-engineer가 구현보다 먼저 씁니다.

### 9.2 Agent 구성

`spec-writer`, `test-engineer`, `core-engineer`, `adapter-engineer`, `native-engineer`, `quality-gate`, `code-reviewer`가 있습니다. 정의는 `.claude/agents/`에 있습니다.

### 9.3 파일 소유권 (`tools/gates/GateOwners.ps1`)

게이트가 실패하면 아래 표에서 그 파일의 담당을 찾아 수정을 맡깁니다.

| 경로 | 담당 |
| --- | --- |
| `docs/specs/` | spec-writer |
| `purplex-*/tests/`, `contracts/` | test-engineer |
| `purplex-agent/src/Purplex.Agent.Core/` | core-engineer |
| `purplex-agent/src/` 나머지, `install/*.cs` | adapter-engineer |
| `purplex-rules/`·`purplex-hostkit/`·`purplex-ldap/`·`purplex-rpc/` | native-engineer |
| Architecture.Tests, `tools/`, `.claude/`, `AGENTS/CLAUDE.md` | 메인 세션(사람 승인) |

## 10. 컨텍스트와 Skill

Skill은 특정 작업의 절차를 적어 둔 안내서입니다. 모두 9개입니다: `feature-dev-orchestrator`, `code-review-orchestrator`, `spec-writing`, `tdd`, `design-principles`, `native-hook-safety`, `cross-boundary-contracts`, `split-file`, `design-check`. AI가 읽을 내용을 아끼려고 필요할 때만 불러 읽습니다.

## 11. Orchestrator와 실행 모드

### 11.1 변경 크기에 따른 모드

- 빠른 수정: 메인 세션이 직접 고칩니다(4.2절).
- 중: `feature-dev-orchestrator`로 진행합니다.
- 대: `feature-dev-orchestrator`로 진행하고 승인 지점마다 멈춥니다.

### 11.2 진행표

`spec-writer` → ⏸사용자 승인 → `test-engineer`(red) → `core-engineer`/`native-engineer` → `adapter-engineer` → `quality-gate` → `code-reviewer` → 마무리 순서입니다. 건드리지 않는 경계의 단계는 건너뜁니다.

## 12. 산출물 계약

`artifacts/`(Git 제외)에는 단계별 작업 결과(`20-agent-outputs/`, `30-review/gate.md`, `final/`)와 인수인계를 남깁니다. 스펙만 `docs/specs/`에 두고 커밋합니다. integration test 결과는 `artifacts/integration/integration-<시각>.md`이고, 같은 이름의 폴더에 원본 결과(TRX, 네이티브 결과 줄, 실행 출력)가 있습니다.

## 13. 게이트·hooks·승인

### 13.1 기계 검증과 판단형 검증

- 기계 검증: 게이트(`tools/run-gates.ps1`)가 종료 코드로 합격을 판정합니다. 입력이 같으면 결과가 늘 같고, 봐주는 일이 없습니다.
- 판단형 검증: code-reviewer가 합니다. 기계 게이트가 PASS일 때만 리뷰합니다. 지적에는 근거(파일:줄)와 재현 시나리오를 붙입니다.

### 13.2 통합 게이트 스크립트

게이트 목록의 기준은 `tools/run-gates.ps1` 하나입니다. Stop hook과 `quality-gate` Agent가 같은 모듈(`tools/gates/`)을 쓰므로 어디서 돌려도 결과가 같습니다.

게이트 `build`는 테스트 없이 컴파일만 확인하는 대상을 빌드합니다. 그중 하나가 hook DLL(`purplex-ldap.dll`·`purplex-rpc.dll`, CMake 대상 이름 `purplex-ldap`·`purplex-rpc`)입니다.

- 왜 필요한가: 네이티브 테스트 exe는 `core/`만 컴파일하고 `host/`는 컴파일하지 않습니다. 그래서 `core/` 헤더를 바꿔 `host/`의 코드가 깨져도 테스트는 통과합니다. 실제로 RPC-001 작업에서 `core/` 헤더를 바꾼 뒤 `host/`의 함수 호출이 모호해져(오류 C2668) DLL만 빌드에 실패했고, 게이트는 PASS를 냈습니다.
- 언제 빌드하는가: `host/`가 바뀌면 그 모듈의 DLL을 빌드합니다. DLL이 링크하는 `core/`가 바뀌어도 빌드합니다. `purplex-ldap/core`는 `purplex-ldap`, `purplex-rpc/core`는 `purplex-rpc`, 두 DLL이 함께 쓰는 `purplex-hostkit/core`·`purplex-hostkit/host`·`purplex-rules/core`는 두 DLL을 모두 빌드합니다. `purplex-hostkit/host`는 hook DLL만 링크하므로 네이티브 테스트는 고르지 않습니다. 모듈의 `CMakeLists.txt`·`*.cmake`와 최상위 `CMakeLists.txt`·`CMakePresets.json`도 같습니다. `tests/`만 바뀌면 DLL은 빌드하지 않습니다.
- 저장소 최상위 `version.props`(제품 버전)가 바뀌어도 두 DLL을 빌드합니다. CMake가 이 파일을 읽어 네이티브 DLL의 버전 리소스(파일 속성의 버전 정보)를 만들기 때문입니다. 값이 틀리면 CMake 구성부터 실패합니다. `tools/tests/Test-InstallBuild.ps1`과 clean-room 검사도 함께 돕니다(INS-004).
- `-All`은 두 DLL을 늘 빌드합니다.
- 계약 예시 폴더 `contracts/collector-grpc/`가 바뀌면 `Purplex.Agent.Integration.Tests`도 컴파일합니다. 루프백 모의 Collector 시험(integration 등급)이 이 폴더의 규격 파일(proto)로 만든 코드를 쓰기 때문입니다(COLL-001 BR-80). 실행은 하지 않습니다.
- `-Only build`는 빌드 대상만, `-Only tests`는 테스트만 돌립니다. 결함 주입이 게이트 하나만 따로 확인할 때 씁니다.

### 13.3 hooks와 권한

hook은 AI가 도구를 쓸 때 자동으로 실행되는 스크립트입니다. `.claude/settings.json`에 아래와 같이 설정되어 있습니다.

- PreToolUse `guard.ps1`: 도구를 쓰기 직전에 실행됩니다. 되돌릴 수 없는 명령은 막고(deny), 시스템 전체를 바꾸는 명령과 파일 삭제는 확인을 받습니다(ask). 빌드 산출물·임시 폴더 삭제는 묻지 않습니다. 파일 생성·수정도 묻지 않습니다.
- `permissions.allow`의 `Edit`·`Write`·`MultiEdit`·`NotebookEdit`: 파일 생성·수정을 권한 확인 없이 진행합니다. 다만 `permissions.deny`(vendored·빌드 산출물·baseline)가 우선합니다.
- PostToolUse: 파일을 고친 직후 `format-on-edit.ps1`이 바뀐 줄을 포맷하고, `check-metrics-on-edit.ps1`이 구조 제한 위반을 경고합니다.
- Stop `run-affected-tests.ps1`: 응답을 마칠 때 이번 세션에서 고친 파일을 기준으로 게이트를 돌립니다. 실패하면 응답을 막습니다(block, 최대 3회).

### 13.4 사람 승인 관문

사용자는 **삭제를 뺀 모든 파일 생성·수정을 승인 없이 진행하도록 위임**했습니다(2026-11-04). 그래서 관문은 두 가지입니다.

**멈추고 묻는 관문** — 사용자가 분명히 승인하기 전에는 하지 않습니다.

| 관문 | 이유 |
| --- | --- |
| 파일·폴더 삭제(`rm`, `Remove-Item`, `git rm` 등. 빌드 산출물·임시 폴더 제외) | 되돌리기 어렵고 사용자가 위임에서 뺐습니다. guard가 ask합니다 |
| 개발 PC에서 설치·서비스 등록·주입, 실제 DC 시험 | 시스템 전체에 영향을 줍니다. 실행은 사람이 합니다. guard가 ask합니다 |
| git commit / push / PR / `main` 머지 | 사용자가 요청할 때만 합니다. 강제 push는 금지입니다(guard가 deny). 작업과 커밋은 `develop` 브랜치에서 바로 합니다(13.5절) |

**기록하고 진행하는 결정 지점** — 메인 세션이 판단해 진행합니다. 결정과 근거를 스펙 변경 이력(하네스는 `CLAUDE.md` 변경 이력)에 남기고, 최종 보고의 "사람 확인 권장"에 적습니다.

| 결정 지점 | 기록할 것 |
| --- | --- |
| 스펙 승인(중·대) | `상태: approved`와 "사용자 위임으로 승인" 이력. 확인 질문은 권장안으로 결정하고 근거를 적습니다 |
| 테스트 기대값 변경 | 빠른 수정(4.2절)이면 PRD만 갱신합니다. 그 밖에는 곧 스펙 변경입니다. 스펙·시나리오를 먼저 고치고 이력에 남깁니다. 리팩터링이라고 부르지 않습니다 |
| 경계 계약 변경(공유 메모리·NDJSON·판정 규칙) | 양쪽을 한 변경에서 고칩니다. 한쪽을 빠뜨리면 실행할 때만 드러납니다 |
| fail-open/closed·hook 경로 동작 변경 | DC가 멈추지 않고 동작하는지와 보안 우회에 바로 이어집니다. 최종 보고에서 반드시 따로 표시합니다 |
| 분석기 완화, 하네스 규칙 완화, clean-room 목록 변경 | 합격 기준을 바꾸는 일입니다. baseline·KnownDebt 증가는 여전히 게이트가 막습니다 |
| 테스트 약화 승인 목록(`artifacts/test-integrity-approved.txt`) 쓰기 | 어떤 테스트를 왜 약화했는지와 근거 스펙 변경을 적습니다. 동작이 바뀌지 않았는데 쓰는 것은 금지입니다(코드를 고칩니다) |
| 새 NuGet·vendored 의존성 | 공급망·라이선스·MSI 크기에 영향을 줍니다 |
| 포털 토큰 상수 변경 | 설치·업그레이드 경로에 영향을 줍니다 |

### 13.5 develop에서 바로 작업

사용자가 지시했습니다(2026-11-30): 별도 작업 브랜치를 만들지 않고 `develop` 브랜치에서 바로 작업합니다. 그래서 "커밋 뒤 작업 브랜치를 develop에 머지"하는 단계(2026-11-13 규칙)는 없어졌습니다. 커밋 자체는 지금처럼 사용자가 요청할 때만 합니다.

1. 작업을 시작하기 전에 `git branch --show-current`가 `develop`인지 확인합니다. 다른 브랜치에 있으면 작업 트리가 깨끗할 때 `git switch develop`으로 옮깁니다. 새 브랜치(`feature/…`, `fix/…`, `docs/…`)는 만들지 않습니다.
2. 게이트가 통과한 뒤, 사용자가 요청하면 `develop`에 바로 커밋합니다.
3. 작업 트리에 이번 커밋에 넣지 않을 변경(예: 다른 세션의 파일)이 있으면 그 파일은 커밋에 넣지 않습니다(`git add`로 이번 작업 파일만 고릅니다). 그 변경을 `git checkout`·`git restore`로 버리지 않습니다.
4. 예전에 만든 작업 브랜치가 아직 `develop`에 들어가지 않았으면(`git branch --no-merged develop`), 사용자에게 알리고 `git merge --no-ff`로 합칩니다. 충돌이 나면 `git merge --abort`로 취소하고 멈춘 뒤 알립니다. 충돌을 짐작으로 풀지 않습니다.
5. push는 하지 않습니다. 지금은 원격 저장소가 없고, 생겨도 push는 사용자가 요청할 때만 합니다.
6. `main`으로 합치는 일과 PR은 이 규칙에 들지 않습니다. 사용자가 요청할 때만 합니다.

## 14. 결함 주입·평가

### 14.1 결함 주입 회귀 테스트 (형식적인 검사 방지)

게이트가 있어도 실제로 문제를 잡지 못하면 소용이 없습니다. 그래서 `tools/fault-injection.ps1`이 임시 worktree(저장소의 임시 복사본)에 결함을 하나씩 넣고, 해당 게이트가 실제로 잡는지 확인합니다. 하네스 규칙을 바꾸면 이 도구를 돌립니다. `-Full`을 붙이면 빌드가 필요한 사례까지 돌립니다. 등급 규칙은 사례 `tier-placement`(시나리오 수준과 테스트 위치가 어긋남)와 `tier-build`(등급 프로젝트의 컴파일 오류, `-Full`)가 확인합니다. hook DLL 빌드는 사례 `hook-build`(`-Full`)가 확인합니다. 이 사례는 `purplex-ldap/core/event_line.h`에 `host/`에서만 컴파일되는 모호한 호출을 넣고, 테스트는 통과하는데 게이트 `build`가 `purplex-ldap` 빌드 실패(C2668)로 잡는지 봅니다.

```bash
powershell -NoProfile -ExecutionPolicy Bypass -File tools/fault-injection.ps1
```

### 14.3 개선 루프

같은 실패나 지적이 반복되면 `artifacts/improvement-log.md`에 적습니다. 3회 이상 반복되면 Skill·hook·테스트로 만들자고 제안합니다.
