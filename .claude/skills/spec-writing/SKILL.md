---
name: spec-writing
description: 동작을 바꾸는 중·대 변경을 시작할 때 코드보다 먼저 스펙(docs/specs/<ID>/spec.md, SDD)과 BDD 시나리오(scenarios.md)를 작성하고 사용자 승인을 받습니다. 오타·한 줄 수정·순수 리팩터링·질문에는 쓰지 않습니다.
---

# 스펙과 시나리오 작성 (purplex-agent)

흐름 전체는 `docs/harness-guide.md` 4~6장입니다. 이 단계는 **코드와 테스트를 쓰지 않습니다.**

## 0. 크기 판정

운영 코드 클래스 5개 이하의 작은 수정에는 이 Skill을 쓰지 않습니다(`docs/harness-guide.md` 4.2절).

| 크기 | 기준 | 이 스킬 |
| --- | --- | --- |
| 소 | 경계 하나, 수십 줄 | 쓰지 않음. 수락 기준 1~3문장을 대화에 적고 `/tdd`로 |
| 중 | 경계 둘 이상, 새 동작 | 스펙 + 시나리오 + 승인 1회 |
| 대 | C#↔C++ 계약, hook 경로, 설치 | 스펙(경계 계약·안전 절 상세) + `@contract`·`@manual` 시나리오 + 승인 지점마다 |

판정 근거를 한 줄로 사용자에게 알립니다.

## 1. 읽기

- 바뀌는 동작의 **기준 문서**(`docs/dev/rule-semantics.md`, `docs/operations.md`, docs/dev/*)와 관련 코드·기존 테스트를 읽습니다. 읽지 않고 계약을 새로 정하지 않습니다.
- 경계 계약 목록은 루트 `AGENTS.md`의 Cross-boundary 항목입니다.
- `docs/dev/writing-guide.md`(쉬운 문서 작성 기준)를 읽습니다. 스펙은 저장소를 처음 보는 초보 개발자도 이해할 수 있게 씁니다.

## 2. spec.md

- `docs/specs/_template/`을 `docs/specs/<ID>-<slug>/`로 복사합니다. ID는 `docs/specs/README.md` 표의 다음 번호(접두어 LDAP/RPC/AGT/INS/HAR).
- 맨 앞에 **쉽게 말하면** 문단을 씁니다. 무엇을 만들고, 왜 필요하고, 무엇이 달라지는지를 세 문장 안팎으로 적습니다.
- 동작은 BR(한 규칙 한 문장), 수락 기준은 AC(확인할 수 있는 문장 → 시나리오 ID).
- BR은 주어를 밝혀 말로 끝까지 씁니다. 명사를 나열하거나 번호만 남기지 않고, 어려운 규칙에는 입력과 결과가 있는 예를 답니다.
- 처음 나오는 용어는 풀어 주고, 공통 용어는 `docs/glossary.md`의 말을 씁니다.
- 구현 방법(클래스 이름)은 쓰지 않습니다. 경계 계약만 쓰는 쪽·읽는 쪽 파일을 적습니다.
- 모호한 것은 추측하지 말고 "확인 필요 질문"에 적습니다.

좋은 AC: `범위 밖 opNum이면 오류 문자열에 "0-65535"가 들어간다` / 나쁜 AC: `opNum 오류를 적절히 처리한다`.

## 3. scenarios.md

- AC마다 시나리오 하나 이상. 정상·거부·경계·장애(fail-open/closed) 경로.
- 태그 줄: `@<ID>/S-NN` + 수준 하나(`@unit`/`@feature`/`@contract`/`@integration`/`@functional`/`@manual`) + 언어(`@csharp`/`@native`).
  - hook 본체·주입·설치·실제 DC가 필요하면 `@manual`(실행은 사람, `docs/e2e-test-scenario.md`에 같은 ID 항목).
  - C#↔C++ 형식이면 `@contract`(양쪽 테스트 필요).
  - 외부 시스템 하나와의 연동이면 `@integration`, 업무 사용 사례 하나를 끝까지 확인하면 `@functional`입니다. 어떤 외부 시스템에 연결하는지 스펙에 적습니다(`docs/harness-guide.md` 7.2절).
- When은 하나, Then은 확인할 수 있는 결과만. 동시성 시나리오는 BR이 동시성을 명시했을 때만.
- 각 절의 Gherkin 블록 앞에 이 절이 확인하는 것을 한두 문장으로 씁니다. Given/When/Then은 함수 이름보다 하는 일을 먼저 말로 적습니다.

## 4. 확인과 승인

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\check-spec-trace.ps1
```

- draft에서는 형식(ID, 수준 태그, 중복)만 검사됩니다.
- 사용자가 승인을 위임했으므로(2026-11-04) 메인 세션이 요약(AC 목록, 시나리오 수와 수준, 승인 지점, 확인 질문)을 검토하고 확인 질문을 권장안으로 결정합니다. 멈추지 않습니다.
- `상태: approved`로 바꾸고 변경 이력에 날짜·"사용자 위임으로 승인"·결정 근거를 적은 뒤 `docs/specs/README.md` 표를 갱신합니다. 그다음 `/tdd`로 넘어갑니다.
- 구현 중 기대값이 틀렸다고 판단되면 스펙을 고치고(변경 이력에 근거) 뒤 단계 결과를 다시 확인합니다.
- 게이트·리뷰를 통과하면 `implemented`로 바꾸고 같은 변경에서 기준 문서를 갱신합니다.
