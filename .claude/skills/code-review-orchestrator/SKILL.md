---
name: code-review-orchestrator
description: 리뷰 요청("리뷰해줘", "PR 리뷰", "develop 대비 검토")에서 결정적 게이트를 먼저 돌리고 code-reviewer로 관점별 리뷰·재확인을 거쳐 심각도순 리포트를 만듭니다. 코드를 수정하지 않습니다. 구현·수정 요청이나 게이트만 돌리는 요청에는 쓰지 않습니다.
---

# 코드 리뷰 진행표 (purplex-agent)

패턴: 결정적 판정 먼저 → 판단형 리뷰 → 재확인 → 통합. 리뷰는 코드를 고치지 않습니다. 설계: `docs/harness-guide.md` 11.4절.

## R00. 범위

- 사용자가 준 범위(브랜치, 커밋 범위, PR, 파일). 없으면 기준 브랜치 `develop` 대비: `git diff develop...HEAD` + 작업 트리 변경.
- 변경 파일을 경계별(C# Core / 어댑터 / 네이티브 / 테스트 / 문서·하네스)로 나누고, 관련 스펙(`docs/specs/<ID>/`)을 찾습니다.
- 범위가 비면 그렇게 보고하고 끝냅니다.

## R01. 게이트 (quality-gate)

```text
목표: 범위의 결정적 게이트 판정
입력: 범위(-Base develop 또는 -Files ...)
출력: artifacts/30-review/gate.md
경계: 읽기와 게이트 실행만
```

- FAIL이면 리뷰하지 않고 실패 항목·담당을 보고하고 끝냅니다(결정적 실패를 리뷰로 대신하지 않음).

## R02. 관점별 후보 (code-reviewer)

- 변경 파일이 30개 이하면 `code-reviewer` 하나가 여섯 관점을 차례로 봅니다.
- 30개를 넘거나 C#·네이티브가 함께 크게 바뀌었으면 **경계별로 나눠 병렬** 호출합니다(예: ① agent/ ② purplex-ldap·purplex-rpc·native ③ 경계 계약·스펙 일치). 각 호출은 자기 범위만 보고 리포트를 `artifacts/30-review/review-<영역>.md`에 씁니다.
- 프롬프트에 범위, 스펙 경로, gate.md 경로를 넣습니다.

## R03. 재확인

- 병렬로 나눴다면 `code-reviewer`를 한 번 더 호출해 영역별 리포트를 합치고, 각 지적을 코드·테스트로 다시 확인해 확정 / 가능성 / 기각으로 나눕니다.
- 재현 시나리오(입력·상태 → 잘못된 결과)가 없는 지적은 "가능성"으로 내립니다.

## R04. 보고

`artifacts/final/review-report.md`(code-reviewer 형식)를 읽어 사용자에게 짧게 전합니다.

```text
범위: <영역별 파일 수>, 스펙: <ID 또는 없음>
게이트: PASS n/n
판정: 통과 | 수정 필요 (Blocker n / Major n / Minor n)
주요 지적: <심각도 순 최대 5건 — path:line, 한 줄, 수정 담당>
미검증: <@manual, 빌드만 한 hook 프로젝트>
```

- 수정은 사용자가 요청하면 `feature-dev-orchestrator`의 해당 담당 Agent(또는 `/tdd`)로 진행합니다.
- 리뷰 결과를 PR 코멘트로 게시하는 것은 사용자가 요청할 때만 합니다.
