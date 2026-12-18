# PORTAL-005 DLL과 에이전트의 시간별 이벤트 유실 보고

상태: approved

**쉽게 말하면**: 포털이 에이전트에 도착하기 전의 이벤트 유실도 볼 수 있게 합니다. 에이전트는 DLL과 자신의 유실 수를 합쳐 최근 1시간 값을 보냅니다. 진단용 기록을 잃은 수는 제외합니다.

- 배경: 2026-12-17 사용자 요청과 권장안 승인.
- 관련 기준 문서: PRD FR-PORTAL-05·06, FR-HEALTH-03, PORTAL-001 3.7절.

## 1. 목표 / 범위 밖

heartbeat와 health의 필드 이름과 유실 계산을 바꿉니다. DLL 파이프 형식과 DLL 보고 주기는 유지합니다. 상태 파일의 필드 이름과 형식 버전은 유지하며, 그 파일의 failedCount 값도 같은 최근 1시간 합계를 씁니다.

## 2. 용어

10초 칸은 UTC 시각을 10초씩 나눈 구간입니다. 예를 들어 10:00:00 이상 10:00:10 미만이 한 칸입니다.

## 3. 동작 규칙

- BR-1: 에이전트는 기존 에이전트 이벤트 유실 수와 LDAP·RPC DLL의 EventsLost 및 OtherLost 증가분을 합칩니다.
- BR-2: 에이전트는 DiagnosticsLost, ConnectionsDropped, FaultsCaught, UnrecordedConnections를 합계에 넣지 않습니다.
- BR-3: 에이전트는 DLL별 누적 값을 따로 기억하며 RPC는 프로세스 ID별로 구분합니다. 첫 보고는 0에서 늘어난 것으로 셉니다. 같은 값의 반복 보고는 더하지 않습니다.
- BR-4: DLL의 새 protection_added 보고는 해당 DLL의 기준을 0으로 돌립니다. 같은 시각의 시작 보고를 반복해서 받아도 기준을 다시 지우지 않습니다. 누적 값이 감소하면 감소한 항목은 0에서 다시 센 값으로 처리합니다.
- BR-5: 에이전트는 10초 경계를 처음 지난 집계에서 유실 누적 값의 증가분을 직전 10초 칸에 넣습니다. 같은 칸에서는 다시 읽어 더하지 않습니다. DLL 보고를 늦게 받으면 다음 집계 칸에 넣으며 실제 발생 시각을 추정하지 않습니다.
- BR-6: failedCountHour는 완료된 최근 10초 칸 360개의 합입니다. 예를 들어 10:00:10 집계 값은 11:00:00까지 들어가고 11:00:10부터 빠집니다. 서비스 재시작 시 기억한 기준과 칸은 모두 0으로 시작합니다.
- BR-7: heartbeat와 health는 eventsPerSecond·eventsPerMinute·eventsPerHour 대신 eventsSecond·eventsMinute·eventsHour를 쓰고 failedCount 대신 failedCountHour를 씁니다. 옛 필드는 함께 보내지 않습니다.
- BR-8: 처리 건수의 1초·60초·3,600초 계산과 acceptedPerDay의 이름 및 24시간 계산은 유지합니다.

## 4. 경계 계약

| 계약 | 쓰는 쪽 | 읽는 쪽 | 변경 |
| --- | --- | --- | --- |
| heartbeat·health | Core/Portal/PortalMessages.cs | 포털(저장소 밖) | 네 필드 이름과 유실 범위 변경. contracts/portal-ws 예시를 함께 변경 |
| 상태 파일 | Core/Health/AgentHealthDocument.cs | Core/Health/StatusFileSchema.cs·운영자 | 필드 이름 유지, failedCount 값은 최근 1시간의 합 |
| DLL 이벤트 | LDAP·RPC DLL | Core/Events의 이벤트 처리 | 형식 유지, 기존 누적 필드의 증가분을 합계에 반영 |

## 5. 비기능·안전

허용·차단 판정과 전송 재시도는 바꾸지 않습니다. 유실 칸은 360개만 유지합니다. 보고가 오기 전의 DLL 유실은 알 수 없습니다.

## 6. 수락 기준

- AC-1: DLL 누적 수의 증가분·반복·재시작과 여러 프로세스를 구분합니다 → S-01.
- AC-2: 유실은 10초마다 반영되고 1시간 뒤 빠집니다 → S-02.
- AC-3: heartbeat·health 예시와 출력의 새 필드가 일치합니다 → S-03.

## 7. 영향 경계와 담당

| 경계 | 담당 | 테스트 프로젝트 |
| --- | --- | --- |
| 유실 증가분·시간 계산·메시지 | 에이전트 | Core.Tests |
| 서비스 연결 | 에이전트 | Service.Tests(컴파일), Architecture.Tests |

## 8. 승인 지점

포털 계약 변경입니다. 사용자가 필드 변경과 권장 집계 방향을 승인했습니다. 포털 구현은 이 저장소 밖에서 맞춰야 합니다.

## 9. 확인 필요 질문

없음. 상태 파일 이름은 요청 범위에 맞춰 유지합니다.

## 변경 이력

| 날짜 | 변경 | 사유 |
| --- | --- | --- |
| 2026-12-17 | 사용자 요청과 위임으로 승인 | 진단 유실 제외와 나머지 권장안 진행 승인 |
