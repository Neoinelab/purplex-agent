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
