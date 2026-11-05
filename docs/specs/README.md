# 스펙 (SDD)

동작을 바꾸는 중·대 변경의 계약입니다. 흐름과 규칙은 `docs/harness-guide.md` 4~7장, 작성 절차는 `spec-writing` Skill.

- 폴더: `docs/specs/<ID>-<slug>/` 안에 `spec.md`(무엇과 왜)와 `scenarios.md`(Given/When/Then).
- ID 접두어: `RULE`(규칙 코어 purplex-rules), `LDAP`(purplex-ldap), `RPC`(purplex-rpc), `AGT`(C# 에이전트 공통), `INS`(설치·MSI), `HAR`(하네스). 번호 세 자리, 재사용하지 않습니다.
- 상태: `draft` → `approved`(사람 승인) → `implemented`(게이트·리뷰 통과) → `superseded`(대체 스펙 링크).
- 테스트는 `approved`·`implemented` 스펙의 시나리오만 가리킵니다: C# `[Trait("Scenario", "LDAP-014/S-01")]`, C++ `// Scenario: LDAP-014/S-01`, PowerShell `# Scenario: HAR-001/S-01`. `@manual` 시나리오는 `docs/e2e-test-scenario.md`에 같은 ID로 둡니다.
- 연결이 끊기면 `tools/check-spec-trace.ps1`(게이트 `spec-trace`)이 실패합니다.
- 새 스펙은 `_template/`을 복사해 시작합니다(`_`로 시작하는 폴더는 검사 대상이 아님).

| ID | 제목 | 상태 | 관련 정본 문서 |
| --- | --- | --- | --- |
| [AGT-001](AGT-001-phase0-skeleton/spec.md) | Phase 0 기반과 뼈대 (모듈 골격, purplex-rules C ABI·P/Invoke, 설정·로그·실행 형태, 빌드 스크립트) | implemented | PRD 4.1·4.2, 5.3.8, 5.8~5.10, 16.2·16.4; `docs/dev/build.md`, `docs/operations.md`, (신설) `docs/dev/rules-abi.md` |
| [HAR-001](HAR-001-architecture-tests/spec.md) | C# 아키텍처 테스트 A1~A12 정의 (검사 대상 찾기, 규칙별 판정·키·예외, KnownDebt 형식과 부채 0 고정) | implemented | `docs/harness-guide.md` 8.3·13.4·14.1, `purplex-agent/AGENTS.md`, `tools/fault-injection.ps1` |
| [INS-001](INS-001-msi-build/spec.md) | MSI 빌드 (`build-msi.cmd` 실행기, `install/build.ps1` 7단계, 파일 복사 전용 WiX 패키지, clean-room·영향 영역 게이트 연결) | implemented | PRD 5.10(FR-INSTALL-01·02·06·09·10), 14장; `docs/dev/build.md`, AGT-001 3.6·4.6, `docs/harness-guide.md` 8.5 |
| [RULE-001](RULE-001-rule-document/spec.md) | 규칙 문서 해석·검증·정규화 (엄격 JSON 읽기, 5단계 검증·오류 문구, `"*"`·빈 문자열 규칙, 정규화 바이트·FNV-1a 해시, SID 표 반영, DLL 재읽기, C ABI 확장, `contracts/rules/` fixture) | implemented | PRD 5.3.2~5.3.5·5.3.8, A.2~A.9, 부록 B, D-11·D-13·D-14·D-22~D-25; `docs/dev/rule-format.md`, `docs/dev/rules-abi.md`, `contracts/rules/README.md` |
| [RULE-002](RULE-002-rule-evaluation/spec.md) | 규칙 판정 엔진 (정책 컴파일, LDAP·RPC 판정 ABI, 허용 우선·면제·Overrode·audit, IP 숫자 비교, 검색 조건식 포함 비교, 힙 할당 없는 판정, 성능) | implemented | PRD 5.3.3·5.3.4·5.3.6·5.3.7, A.4·A.5, FR-RULE-23~26·33~35, FR-COLLECT-08, D-1·D-24·D-26; `docs/dev/rule-semantics.md`, `docs/dev/rules-abi.md` |
