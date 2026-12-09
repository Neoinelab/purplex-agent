# agent-health 예시 (HEALTH-001)

에이전트가 스스로 상태를 점검한 결과를 운영자와 모니터링 도구에 보여 주는 글자의 예시입니다. 기준은 `docs/specs/HEALTH-001-health-status/spec.md` 4.2~4.5절과 4.8절입니다.

## 쓰는 쪽과 읽는 쪽

- 쓰는 쪽: 에이전트 서비스(판정마다 상태 파일을 쓰고, 지표 요청에 답함).
- 읽는 쪽: 같은 `purplex-agent.exe`의 `status` 명령, 운영자, Prometheus.
- 시험: `Purplex.Agent.Core.Tests`의 `Health/` 시험과 `Purplex.Agent.Service.Tests`의 `Commands/` 시험이 이 폴더의 파일을 읽습니다. 네이티브 시험은 없습니다.

쓰는 쪽과 읽는 쪽이 모두 에이전트여도 계약으로 다룹니다. 운영자의 스크립트와 모니터링 도구가 이 글자를 그대로 읽기 때문입니다.

## 비교 방법

저장소는 `contracts/**`를 LF로 체크아웃합니다.

- JSON 파일과 `metrics.txt`는 바이트로 비교합니다. JSON 파일은 줄바꿈 없는 한 줄이고, `metrics.txt`는 마지막 줄도 `\n`으로 끝납니다.
- `status-output-fail.txt`와 `offsets-output.txt`는 줄 단위로 비교합니다. 줄 끝 글자는 비교하지 않습니다.

## 파일

값은 제품 코드를 쓰지 않고 스펙의 예만으로 만들었습니다.

| 파일 | 근거 | 내용 |
| --- | --- | --- |
| `agent-status-fail.json` | 4.2절 예 | 사유 두 개가 있는 상태 파일 한 줄 |
| `agent-status-running.json` | 4.2절 형식 | 위 파일에서 사유를 빼고(`status` `running`, `message` 빈 글자, `reasons` `[]`) `portalConnected`만 `true`로 바꾼 한 줄 |
| `agent-status-warn.json` | PORTAL-004 4.2절 | `agent-status-running.json`과 같은 값에 `status` `warn`, 경고 사유 `LDAP rule config not updated: no_response` 하나를 둔 한 줄 |
| `status-output-fail.txt` | 4.3절 예 | `agent-status-fail.json`을 2026-12-01T09:00:42Z에 읽은 `status` 표준 출력 |
| `offsets-output.txt` | 4.4절 예 | `export=12 symbol=2`인 `offsets` 성공 출력. 숫자는 형식 설명용 예입니다 |
| `metrics.txt` | 4.5절 예 | 4.2절 예와 같은 판정에서 나온 지표 본문 |
