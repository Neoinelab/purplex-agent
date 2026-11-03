---
name: design-check
description: 변경 사항을 PR/커밋 전에 한 번에 점검합니다 — tools/run-gates.ps1의 결정적 게이트(구조 제한, 아키텍처 테스트, 네이티브 설계·인코딩, 스펙 추적, 테스트 무결성, 영향 테스트)와 code-reviewer 리뷰. 코드를 수정하지 않고 결과만 보고합니다.
---

# 설계 점검 (purplex-agent)

인자(브랜치, 파일 목록)가 있으면 그 범위를, 없으면 작업 트리 전체 변경을 대상으로 합니다.
이 스킬은 **점검만** 합니다. 발견한 문제를 요청 없이 고치지 않습니다.

## 1. 결정적 게이트

게이트 목록의 정본은 `tools/run-gates.ps1` 하나입니다. 개별 검사 스크립트를 따로 고르지 않습니다.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\run-gates.ps1 -Report artifacts\30-review\gate.md
powershell -NoProfile -ExecutionPolicy Bypass -File tools\run-gates.ps1 -Base develop -Report artifacts\30-review\gate.md   # 브랜치 범위
powershell -NoProfile -ExecutionPolicy Bypass -File tools\run-gates.ps1 -Files a.cs,b.cpp                                  # 파일 목록
```

- 종료 코드 0 = 전부 통과, 1 = 실패 또는 차단(미검증). 보고서의 "실패"·"차단" 줄을 담당과 함께 그대로 옮깁니다.
- 변경 범위가 비어 있으면("검사할 변경 없음") 그렇게 보고하고 끝냅니다.
- baseline·`KnownDebt`에서 항목이 해소됐다는 실패면 목록에서 지우라고 안내만 합니다(추가는 권하지 않음).
- hook 본체(`purplex-ldap/host`·`purplex-rpc/host`의 entry·hook 글루)는 `build` 게이트만 있습니다. 자동 테스트가 없다는 사실을 보고에 적습니다.

## 2. 리뷰

게이트가 PASS일 때만 `code-reviewer` 서브에이전트를 호출합니다(Agent 도구, `subagent_type: "code-reviewer"`).
프롬프트에 리뷰 범위와, 관련 스펙(`docs/specs/<ID>/`)이 있으면 그 경로를 넣습니다. 리포트는 `artifacts/final/review-report.md`에 남습니다.
게이트가 FAIL이면 리뷰하지 않고 그 사실을 보고합니다(결정적 실패를 리뷰로 대신하지 않음).

## 3. 종합 보고 (한국어, 짧게)

```text
범위: <영역별 변경 파일 수>
게이트: PASS n/n | FAIL (<게이트 → 담당 / 핵심 한 줄>)
리뷰: 통과 | 수정 필요 (Blocker N / Major N / Minor N) — <가장 중요한 1~3건 한 줄씩> | 게이트 실패로 생략
미검증: <@manual 시나리오, 빌드만 한 hook 프로젝트, 차단된 게이트>
권장 조치: <우선순위 순 최대 3개>
```

- 리뷰어의 Blocker·Major 지적은 근거(파일:줄)와 수정 담당을 함께 전달합니다.
- 리뷰어가 근거 없이 단정한 항목은 직접 코드를 열어 확인한 뒤 보고합니다.
