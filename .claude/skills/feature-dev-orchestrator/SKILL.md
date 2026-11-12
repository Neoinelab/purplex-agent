---
name: feature-dev-orchestrator
description: 여러 경계(C# Core·어댑터·네이티브)에 걸친 기능 추가나 동작 변경을 스펙 → 시나리오 → 테스트(red) → 구현 → 게이트 → 리뷰 순서로 역할 Agent에게 맡겨 진행합니다. "기능 추가/구현/동작 바꿔줘", "이어서 진행해줘", "테스트만 다시", "native만 다시" 같은 부분 재실행에도 씁니다. 오타·한 줄 수정·질문·순수 리팩터링·리뷰만 요청한 경우에는 쓰지 않습니다.
---

# 기능 개발 진행표 (purplex-agent)

메인 세션은 **조율만** 합니다. 맡길 수 있는 일을 직접 하지 않고, 각 Agent의 결과를 스스로 합격 처리하지 않습니다.
설계: `docs/harness-guide.md` 4장·11장. 산출물은 `artifacts/`(Git 제외), 스펙은 `docs/specs/`(커밋).

## 0. 실행 구분과 크기 판정

1. `artifacts/README.md`와 `artifacts/00-input.md`가 있으면 읽고 구분합니다: **새 실행**(이전 결과를 `artifacts/archive/<날짜>/`로 옮김) / **이어서** / **부분 재실행**(지정한 단계부터). 불분명하면 묻습니다.
2. 크기: 소(경계 하나, 수십 줄) → 이 Skill 대신 `/tdd`로 단일 흐름. 중(경계 둘 이상) → 아래 순서. 대(C#↔C++ 계약, hook 경로, 설치) → 아래 순서 + 결정 지점마다 이력 기록. 사용자 위임(2026-11-04)으로 스펙 승인은 메인 세션이 권장안으로 결정하고 멈추지 않습니다. 멈추는 관문은 삭제·설치·커밋뿐입니다(`docs/harness-guide.md` 13.4절).
3. `artifacts/00-input.md`: 요청, 크기와 근거, 제약, 승인 지점, 확인 질문, 관련 스펙 ID.

## 1. 진행표

| Task | 담당(subagent_type) | 입력 | 출력 | 완료 기준 |
| --- | --- | --- | --- | --- |
| T01-spec | `spec-writer` | 00-input | `docs/specs/<ID>/spec.md`, `scenarios.md` | AC↔시나리오 연결, 승인 지점, 확인 질문 |
| 승인 | 메인 세션(사용자 위임) | 스펙 | `상태: approved` + 변경 이력 | 중·대 필수. 확인 질문을 권장안으로 결정하고 근거를 이력에 남긴 뒤 진행 |
| T02-tests | `test-engineer` | 스펙(approved) | 테스트 + `20-agent-outputs/tests.md` | 올바른 이유의 red, 시나리오 ID, spec-trace 통과 |
| T03a-core | `core-engineer` | 스펙, tests.md | `core.md` | Core 테스트 green |
| T03b-native | `native-engineer` | 스펙, tests.md | `native.md` | 네이티브 테스트 green (T03a와 병렬 가능) |
| T04-adapter | `adapter-engineer` | 스펙, tests.md, core.md | `adapter.md` | 어댑터·feature 테스트 green |
| T05-gate | `quality-gate` | 작업 트리 | `30-review/gate.md` | PASS |
| T06-review | `code-reviewer` | gate PASS, 스펙 | `final/review-report.md` | 확정 Blocker·Major 0 |
| T07-final | 메인 세션 | 전 산출물 | `final/summary.md` | 증거 / 미검증 / 승인 필요 구분 |

경계가 없는 Task는 건너뜁니다(예: 네이티브 변경 없음 → T03b 생략). 병렬은 서로 다른 파일만 고칠 때만 합니다.

## 2. 위임 규칙

모든 Agent 호출 프롬프트에 네 가지를 적습니다. 한 줄 위임은 경계 침범과 중복을 만듭니다.

```text
목표: <이 Task가 끝나면 무엇이 참인가>
입력: <읽을 파일 경로: 스펙, artifacts/...>
출력: <쓸 파일 경로와 형식>
경계: <수정 가능한 경로. 그 밖은 읽기만>
```

- Agent는 압축 요약(결정, 결과, 산출물 경로)만 돌려줍니다. 메인 세션은 요약이 아니라 **산출물 파일**로 다음 단계를 진행합니다.
- 저장 실패를 본문 요약으로 대신했으면 다시 시킵니다.

## 3. 실패와 되돌림

- **게이트·리뷰 실패**: 지적된 담당 Agent에게 실패 항목(파일:줄, 보고서 경로)을 넘겨 고치게 하고 T05부터 다시. **최대 3회**, 같은 실패가 반복되면 멈추고 사용자에게 "미검증 / 사람 확인 필요"로 보고합니다. 규칙 완화·테스트 약화로 통과시키지 않습니다.
- **스펙 결함**(구현 중 기대값이 틀렸다는 판단): 구현을 멈추고 근거와 함께 사용자에게 묻습니다 → spec-writer가 갱신 → 뒤 단계 산출물을 `stale`로 표시하고 T02부터.
- **경계 계약 변경 발견**: 반대편 담당을 같은 실행에 넣습니다. 한쪽만 바꾸고 끝내지 않습니다.

## 4. 산출물 지도 `artifacts/README.md`

매 Task가 끝날 때 갱신합니다.

```text
# 실행: <제목>  (시작 <날짜>, 스펙 <ID>)
| 파일 | 만든 역할 | 상태(current/stale/needs-review) |
승인 상태: 사용 가능 | 사람 확인 권장 | 미검증 영역 있음
다음에 읽을 파일: ...
```

긴 실행은 단계 사이에 `artifacts/handoff.md`(결정, 입력 경로, 남은 일, 승인 상태)를 남겨 새 세션에서 이어 갈 수 있게 합니다.

## 5. 마무리 (T07)

- `final/summary.md`: 변경 요약, 통과 증거(게이트 보고서, red→green 기록), 미검증(`@manual` 시나리오, 빌드만 한 hook), 사람 확인 권장(위임으로 결정한 항목·계약 변경·fail-open/closed, 사람이 할 일: 삭제·커밋·설치 확인).
- 스펙을 `implemented`로 바꾸고 기준 문서 갱신 여부를 확인합니다.
- 반복된 실패·지적은 `artifacts/improvement-log.md`에 적습니다(3회 이상이면 Skill·hook·테스트로 승격 제안).
- 커밋·push는 사용자가 요청할 때만 합니다.
- 커밋했으면 묻지 않고 그 작업 브랜치를 `develop`에 `git merge --no-ff`로 머지하고, 머지 뒤 `tools/run-gates.ps1 -Base <머지 전 develop>`을 돌려 보고합니다. 충돌이면 `git merge --abort` 후 멈춥니다(`docs/harness-guide.md` 13.5절).
