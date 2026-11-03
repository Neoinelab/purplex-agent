@AGENTS.md

# Claude Code 전용 지침

공통 규칙은 위 `AGENTS.md`에 있습니다. 영역별 규칙은 해당 폴더에서 자동 로드됩니다:
`purplex-agent/`(C#), 네이티브 규칙은 `docs/dev/native-rules.md`.

## Clean-room (가장 먼저)

기존 제품(ldapfw-agent)·원본 오픈소스를 **참조는 하되 베끼지 않습니다**. 변수·함수·클래스 이름과 소스 구조가 닮으면 안 됩니다(AGENTS.md의 Clean-room 원칙).
새 코드를 쓸 때 기존 파일을 열어 구조를 그대로 옮기지 말고, 경계와 책임을 다시 설계합니다. 기존 이름·"firewall"·"fw"를 쓰지 않습니다(게이트 `cleanroom`이 잡습니다).

## 작업 방식 (스펙 → 시나리오 → 테스트, `docs/harness-guide.md` 4장)

이 저장소는 **BDD·TDD를 반드시 따릅니다.** 각 feature는 **테스트케이스를 먼저** 만들고 구현합니다.

- 동작을 바꾸는 **중·대 변경**(경계 둘 이상, C#↔C++ 계약, hook 경로, 설치)은 코드 전에 `spec-writing`으로
  `docs/specs/<ID>/spec.md`(SDD)와 `scenarios.md`(BDD)를 쓰고 **사용자 승인을 받은 뒤** `/tdd`로 진행합니다.
  승인 전에는 테스트도 구현도 시작하지 않습니다.
- **소 변경**(경계 하나, 수십 줄)은 수락 기준 1~3문장 → `/tdd`(실패하는 테스트 → 최소 구현 → 리팩터링). 오타·질문·한 줄 수정은 바로 처리합니다.
- 테스트에는 시나리오 ID를 붙입니다(C# `[Trait("Scenario", "<ID>/S-NN")]`, C++ `// Scenario: <ID>/S-NN`). 테스트 기대값 변경은 스펙 변경이므로 사용자에게 먼저 확인합니다.
- 완료 전에 `tools/run-gates.ps1`(또는 `/design-check`) 통과 증거를 보고합니다. 보고는 통과 증거 / 미검증(`@manual`, 빌드만 한 hook) / 사람 승인 필요를 구분합니다.
- 순수 리팩터링은 기존 테스트가 그대로 통과하는지로 검증합니다. 기대값을 바꿔야 한다면 리팩터링이 아니므로 사용자에게 먼저 확인합니다.
- C#·C++ 경계(공유 메모리, 이벤트 NDJSON, 규칙 의미론)를 건드리면 양쪽을 한 변경에서 함께 고칩니다(`cross-boundary-contracts` Skill, 예시는 `contracts/`).

## 역할과 라우팅 (`docs/harness-guide.md` 9·11장)

- **중·대 변경**("기능 추가/구현/동작 바꿔줘", "이어서", "native만 다시")은 `feature-dev-orchestrator` Skill로 진행합니다. 메인 세션은 조율만 하고 아래 Agent에게 맡깁니다:
  `spec-writer`(스펙·시나리오) → 사용자 승인 → `test-engineer`(red) → `core-engineer`(C# Core) / `native-engineer`(C++) → `adapter-engineer`(C# I/O·조립) → `quality-gate` → `code-reviewer`.
  위임할 때는 목표·입력 파일·출력 파일·수정 가능 경로를 모두 적습니다. 각 Agent는 자기 범위 밖을 고치지 않고 자기 결과를 합격 처리하지 않습니다.
- **리뷰**("리뷰해줘", "PR 검토")는 `code-review-orchestrator`(게이트 먼저 → `code-reviewer`). 코드를 고치지 않습니다.
- **소 변경·오타·질문·순수 리팩터링**은 Agent 없이 바로 처리합니다(게이트는 그대로 돕니다).

## 하네스 (자동으로 동작하는 것)

- **포맷**: 파일을 수정하면 `.claude/hooks/format-on-edit.ps1`이 실행됩니다.
  - C++: HEAD 대비 바뀐 줄만 `clang-format`.
  - C#: 새 파일, 또는 HEAD 버전이 이미 규칙을 만족하는 파일만 `dotnet format whitespace`.
  - 레거시가 없는 새 저장소이므로 새 파일은 처음부터 `.clang-format`·`.editorconfig`를 지킵니다.
- **가드**: 도구 호출 직전 `.claude/hooks/guard.ps1`이 포털 토큰 파일 읽기, 강제 push, `git reset --hard`, `git clean -f`, 저장소 최상위 재귀 삭제를 막고, MSI·서비스 설치/제어, `purplex-agent.exe`를 서비스 모드로 실행, 분석기·`KnownDebt`·패키지 버전·clean-room 목록 편집, 테스트 약화 승인 목록 쓰기는 확인을 받습니다. 막히면 우회하지 말고 사유를 사용자에게 알립니다.
- **게이트**: 응답을 마칠 때 `.claude/hooks/run-affected-tests.ps1`이 이번 세션에서 수정한 파일 기준으로 `tools/run-gates.ps1`과 같은 게이트를 실행합니다. 테스트를 약화·삭제해서 통과시키지 말고 코드를 고치세요. 3회 연속 실패하면 hook이 더 이상 막지 않으니 실패 내용을 사용자에게 그대로 보고합니다.
- **설계 원칙·구조 제한**: 4원칙과 금지 패턴은 `AGENTS.md`의 Design Principles. 아키텍처 테스트 A1~A12(`KnownDebt.cs`)와 `tools/check-native-design.ps1`(N1 fault_barrier 가드, N2 쌍둥이 파일)이 신규 위반을 막습니다. 파일 수정 시 `.claude/hooks/check-metrics-on-edit.ps1`이 구조 제한 위반을 알려 줍니다(차단하지 않음).
- **clean-room**: `tools/check-cleanroom.ps1`(게이트 `cleanroom`)이 기존 제품 이름·"firewall"·"fw"를 잡습니다.
- **설계 점검**: PR/커밋 전에 `/design-check`(`run-gates.ps1` + `code-reviewer`). 게이트만 돌릴 때는 `quality-gate` Agent.
- **Skill**: `feature-dev-orchestrator`, `code-review-orchestrator`, `spec-writing`, `tdd`(BDD 표기는 `references/`), `design-principles`, `native-hook-safety`, `cross-boundary-contracts`, `split-file`, `design-check`.
- **하네스 자체를 바꿨을 때**: `tools/fault-injection.ps1`로 게이트가 일부러 넣은 결함을 잡는지 확인합니다.
- **실행 기록**: `artifacts/`(Git 제외)에 게이트 결과·인수인계를 남깁니다. 스펙은 `docs/specs/`(커밋).
- **편집 금지 경로**: vendored(`**/third_party/**`, `**/packages/**`)와 빌드 산출물(`build/`, `bin/`, `obj/`, `install/publish/`)은 `.claude/settings.json`에서 막혀 있습니다.

## 코드 품질 기준

- C# 분석기 설정은 `purplex-agent/Directory.Build.props`와 `.editorconfig`에 있습니다. 새 저장소라 경고를 오류로 다룹니다(`TreatWarningsAsErrors`). 경고를 끄거나 낮추기 전에 사용자에게 확인합니다.
- 새 코드는 새 경고를 만들지 않습니다.

## 커뮤니케이션

- 사용자 대상 설명, 코드 주석, 문서는 한국어로 씁니다. 식별자와 커밋 제목의 기술 용어는 영어를 써도 됩니다(단, clean-room 금지어 제외).

## 하네스 변경 이력

| 날짜 | 변경 | 사유 |
| --- | --- | --- |
| 2026-11-03 | 기존 `ldapfw-agent` 하네스를 purplex 구조(C# `purplex-agent` + C++ `purplex-rules`/`hostkit`/`ldap`/`rpc`, CMake, VS Code)로 이식. 게이트를 CMake·ctest로 전환, clean-room 게이트(`check-cleanroom.ps1`) 신설, 이름·경로를 새 제품으로 교체 | 새 저장소에서 BDD·TDD·clean-room 하네스 도입(PRD D-10, NFR-09, 사용자 지시) |
