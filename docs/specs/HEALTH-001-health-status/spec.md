# HEALTH-001 상태 판정, 상태 파일, Prometheus 지표, `status`·`offsets` 명령 (Phase 7a)

상태: implemented

**쉽게 말하면**: 지금 에이전트는 문제가 생기면 "상태 사유"를 메모리에 적어 두지만, 운영자가 그것을 볼 수 있는 곳은 로그와 포털 heartbeat뿐입니다. 이 스펙은 에이전트가 30초마다 스스로 상태를 점검해 빠진 사유(LSASS 없음, 445 포트, 큐 실패, 버퍼 가득 참)를 채우고, 그 결과를 상태 파일과 Prometheus(널리 쓰이는 모니터링 도구) 지표로 내놓게 합니다. 운영자는 `purplex-agent.exe status`로 서비스의 마지막 상태를, `purplex-agent.exe offsets`로 이 서버의 함수 위치 계산 결과를 바로 볼 수 있게 됩니다.

- 배경: 사용자 요청(2026-12-01) "prd의 phase 7 구현을 시작해줘". 기획 입력은 `artifacts/00-input.md`입니다. PRD 16.4절 "단계 크기 조절"에 따라 Phase 7을 둘로 나눴습니다. 이 스펙(7a, HEALTH-001)은 상태 판정·지표·운영 명령을, 다음 스펙(7b, LOG-001)은 로그 보관·압축과 `sent-logs` 정리를 맡습니다.
- 선행 스펙: PORTAL-001(heartbeat·health의 `status`·`message` BR-47, 숫자 세기 BR-50~BR-54, 사용률 BR-48), LDAP-002(상태 사유가 바뀔 때 로그 BR-99, 함수 위치 계산 BR-5~BR-20), RPC-001(RPC 수신 버퍼 가득 참 BR-41), RPC-002(주입 조사 사유, 조사 결과), RPC-004(RPC 사유 자리), RPC-005(내장 필터 사유), COLL-001(Collector 사유 BR-54·BR-55·BR-57), PIPE-001(WAL 사유 BR-35~BR-38, 쓰기 오류 수 BR-13, 대기 수 BR-39), LDAP-001(LDAP 수신 버퍼 가득 참 BR-80), AGT-001(명령은 설정 파일을 읽지 않음 BR-20, 종료 코드), HAR-002(테스트 등급).
- 관련 기준 문서: PRD 5.7절 FR-HEALTH-01~06, 5.6절 FR-PIPE-04, 5.10절 FR-INSTALL-13, 5.9절 설정 표(`HealthCheckIntervalSec`, `MetricsPort`), 5.5절 FR-PORTAL-05·06·14, D-41, 16.2절 Phase 7 행, 부록 A.10(`offsets` 키 16개); `docs/operations.md`의 "상태 사유", "명령 출력과 종료 코드", "heartbeat와 health의 숫자" 절.

## 1. 목표 / 범위 밖

### 목표

1. 상태 사유의 자리와 순서를 PRD FR-HEALTH-02와 하나하나 맞추고, 빠진 사유 6개(LSASS 없음, 445 포트, LDAP·RPC 큐 실패, LDAP·RPC 버퍼 가득 참)를 채웁니다.
2. `HealthCheckIntervalSec`(30초)마다 상태를 판정하고, 판정 결과를 상태 정보(HealthInfo)로 만듭니다(FR-HEALTH-01·03·04).
3. 문제가 풀리면 사람이 손대지 않아도 사유가 꺼지고 상태가 `running`으로 돌아오게 합니다(FR-HEALTH-06).
4. 판정 결과를 상태 파일에 쓰고, 운영 명령 `status`가 그 파일을 읽어 보여 주게 합니다(FR-INSTALL-13, D-41).
5. 운영 명령 `offsets`가 이 서버의 `ntdsai.dll`에서 함수 위치를 계산해 보여 주게 합니다(FR-INSTALL-13, D-41).
6. `MetricsPort`가 0이 아니면 Prometheus가 읽을 HTTP 주소를 열고 지표 4개를 내놓습니다. 이 기능은 보호와 이벤트 처리에 영향을 주지 않습니다(FR-HEALTH-05).
7. 이미 있는 명령 `validate`·`injection`·`filters`가 그대로 동작하는지 확인합니다(PRD 16.2절 Phase 7 행).

### 범위 밖

| 항목 | 맡는 곳 | 이 스펙이 넘기는 것 |
| --- | --- | --- |
| 로그 보관·압축·디스크 사용률에 따른 정리(FR-LOG-02, `LogRetentionDays`·`LogCompressAfterDays`) | 7b LOG-001 | 없음 |
| 보낸 이벤트 기록 `sent-logs` 정리·압축(FR-COLLECT-12, COLL-001 BR-73) | 7b LOG-001 | 없음 |
| FR-LOG 나머지 점검 | 7b LOG-001 | 없음 |
| 포털 `health` 응답에 새 필드 더하기 | 하지 않음(Q10). 필요하면 포털 담당과 별도 스펙 | 상태 파일의 필드 이름(4.2절) |
| 지표 HTTP 주소를 다른 컴퓨터에 열기, 인증·TLS | 하지 않음(Q6). 필요하면 별도 스펙 | 수신 주소 규칙(BR-45) |
| 상태 파일과 `<ProgramData>` 폴더 권한 바로잡기 | Phase 8(INS) | 파일 이름(BR-28), 권한 규칙(BR-29) |
| 설정 키 `NtdsaiOffsets`(설치 때 계산값을 진단용으로 남기기) | Phase 8(INS) | `offsets` 출력 형식(4.4절) |
| DLL 안에서 잃은 수를 더하기 | PORTAL-005로 변경: EventsLost·OtherLost 증가분 포함, DiagnosticsLost 제외 | 상태 파일 failedCount도 같은 1시간 합 |
| `RestHeartbeatIntervalSec` | 쓰임이 확인될 때(PORTAL-001 Q21 그대로) | 없음 |
| functional 등급 테스트 | 뒤로 미룸 | HAR-002 |

### 현재 상태 (2026-12-01 코드 조사)

지금 코드는 상태 사유를 `purplex-agent/src/Purplex.Agent.Core/Applying/StatusReasons.cs`의 사유 모음에 담습니다. 사유는 "자리"(`StatusReasonSlot.cs`의 열거 값)마다 하나씩 들어가고, 자리의 순서가 곧 이어 붙이는 순서입니다. 포털 heartbeat·health는 보내는 순간 이 모음을 읽어 `status`·`message`를 만듭니다(`Core/Portal/PortalStatus.cs`, `Service/Portal/PortalReportSource.cs`). 주기적으로 상태를 점검하는 작업은 아직 없습니다. 모든 사유는 일이 생긴 곳이 바로 켜고 끕니다.

아래 표는 PRD FR-HEALTH-02의 사유를 PRD 순서대로 놓고, 지금 코드의 자리와 켜고 끄는 곳을 적은 것입니다.

| 순서 | PRD 사유 | 지금 자리 | 켜는 곳 | 끄는 곳 | 판단 |
| --- | --- | --- | --- | --- | --- |
| 1 | `AD server down: LSASS process not found` | 없음 | 없음 | 없음 | **빠짐** |
| 2 | `AD server down: port 445 unreachable` | 없음 | 없음 | 없음 | **빠짐** |
| 3 | `DLL not injected into LSASS`(`: <원인>`) | `Injection` | 시작 경로 실패(`Core/Startup/PathServices.cs`, `StartPathFailureReporter.cs`), 안전 잠금 거절(`Service/Hosting/LdapStartGuard.cs`, `Service/Bootstrap/AgentHostFactory.cs`) | 보호 시작 확인(`Core/Startup/ProtectionWaiter.cs`), 다시 연결(`Core/Startup/ReconnectPath.cs`) | 있음 |
| 4 | `LDAP rules file invalid: …` | `RulesFileInvalid` | `Core/Rules/StartupRuleSelector.cs`, `Core/Rules/RuleChangeProcessor.cs` | `RuleChangeProcessor.cs` | 있음 |
| 5 | `LDAP rules not applied by hook: …` | `RulesNotApplied` | `Core/Applying/ApplyTracker.cs`, `StartupRuleSelector.cs` | `ApplyTracker.cs` | 있음 |
| 6 | `RPC rules file invalid: …` | `RpcRulesFileInvalid` | `Core/Rules/RpcStartupSelector.cs`, `RuleChangeProcessor.cs`(RPC 설정) | `RuleChangeProcessor.cs` | 있음 |
| 7 | `RPC rules not applied by hook: …` | `RpcRulesNotApplied` | `Core/Applying/RpcApplyTracker.cs`, `RpcStartupSelector.cs`, `StartPathFailureReporter.cs`(RPC), `AgentHostFactory.cs` | `RpcApplyTracker.cs` | 있음 |
| 8 | `RPC platform filters not applied: …` / `… partially applied: …` | `PlatformFilters` | `Core/PlatformFilters/PlatformFilterReporter.cs` | 같은 파일 | 있음 |
| 9 | `Collector disconnected after 3 consecutive attempts: <채널>[ - <오류>]` | `LdapCollector`, `RpcCollector` | `Communication/Collector/CollectorEventTransport.cs` | 같은 파일 | 있음(LDAP 다음 RPC) |
| 10 | `Collector disconnected: WebSocket` | `PortalConnection` | `Service/Portal/PortalConnectionNotes.cs` | 같은 파일 | 있음 |
| 11 | `LDAP queue failure: …` | 없음 | 없음 | 없음 | **빠짐**(PIPE-001이 Phase 7로 넘김) |
| 12 | `RPC queue failure: …` | 없음 | 없음 | 없음 | **빠짐** |
| 13 | `agent-fail: unconsumed WAL records N exceed T` | `WalBacklog` | `Core/Wal/WalBacklogReason.cs` | 같은 파일 | 있음 |
| 14 | `[RPC ]Queue full 상태로 데이터 전송 불가` | 없음 | 없음 | 없음 | **빠짐**. 버퍼의 가득 참 표시는 있음(`Core/Events/BoundedEventBuffer.cs`의 `QueueFull`, LDAP `ReceiveBuffer.QueueFull`, RPC `RpcEventIntake.ReceiveFull`) |
| 15 | `RPC injection status unknown: …` | `RpcInjectionStatusUnknown` | `Core/Probing/ProbeOutcomeRecorder.cs` | 같은 파일 | 있음 |
| 16 | `RPC protection not injected: …` | `RpcNotInjected` | `ProbeOutcomeRecorder.cs` | 같은 파일 | 있음 |

조사에서 확인한 사실은 다음과 같습니다.

- **순서**: 지금 있는 자리 12개의 순서는 PRD 순서와 맞습니다. 빠진 6개는 PRD 순서의 1·2번(맨 앞), 11·12번(포털 연결 다음, WAL 앞), 14번(WAL 다음, RPC 주입 상태 앞)에 들어가야 합니다(BR-1).
- **Queue full**: LDAP 수신 버퍼는 가득 참이 켜지고 꺼질 때 로그를 남기지만(LDAP-001 BR-80), 가득 참 표시를 상태 사유로 옮기는 코드는 없습니다. RPC 수신 버퍼는 표시만 있고 로그도 사유도 없습니다(RPC-001 BR-41).
- **큐 실패**: WAL은 묶음 쓰기가 3번 실패하면 이벤트를 잃고 경고 L501을 남기며 쓰기 오류 수를 셉니다(`Core/Wal/WalBatchWriter.cs`, `EventWal.WriteErrorCount`). 이 실패를 사유로 올리는 코드는 없습니다.
- **LSASS·445**: 프로세스 목록 읽기 포트(`Core/Probing/IProcessInfoPort.cs`, 구현 `Injection/Processes/WindowsProcessInfoPort.cs`)는 있습니다. 445 포트를 확인하는 코드는 없습니다.
- **판정 주기**: `HealthCheckIntervalSec`는 아직 모르는 키로 경고만 남깁니다(PORTAL-001 BR-3).
- **숫자**: 처리 수·차단 수(`Core/Events/RuntimeCounters.cs`), 다섯 숫자(`Core/Portal/PortalEventCounter.cs`), 대기 수·잃은 수(`Service/Bootstrap/PortalTotalsWiring.cs`), 사용률(`Core/Portal/PortalUsageSampler.cs`)은 이미 있습니다. RPC 처리 수도 처리량 제한을 통과한 뒤에 셉니다(FR-HEALTH-04, PORTAL-001 BR-50). 이 스펙은 이 원천을 다시 씁니다.
- **명령**: `validate`·`injection`·`filters`·`filters remove`는 있습니다(`Core/Commands/CommandLineInterpreter.cs`, `Service/Commands/`). `status`와 `offsets`는 없습니다. 함수 위치 계산(`Core/Offsets/FunctionOffsetCalculator.cs`)은 결과를 로그로만 남깁니다.
- **지표**: `MetricsPort`는 읽고 검증만 하고 포트를 열지 않습니다(AGT-001 4.3절).

## 2. 용어

이 스펙에서 처음 나오는 말입니다. WAL, 잃음(유실), Collector는 `docs/glossary.md`에 있습니다.

- **상태 사유**: 에이전트 상태가 `fail`인 까닭을 적은 한 줄 글자입니다. 사유가 하나라도 있으면 상태는 `fail`입니다.
- **자리**: 상태 사유를 넣는 칸입니다. 자리마다 사유가 하나만 들어가고, 자리의 순서가 사유를 이어 붙이는 순서입니다.
- **판정**: 에이전트가 정해진 주기마다 하는 상태 점검 한 번입니다. 검사(LSASS, 445)를 하고, 잡아 둔 일(가득 참, 큐 실패)을 사유로 옮기고, 상태 정보를 만들어 상태 파일과 지표에 내놓습니다.
- **상태 정보(HealthInfo)**: 판정 한 번의 결과입니다. 상태, 사유, 숫자, 연결 여부를 담은 JSON 객체 하나입니다(4.2절).
- **상태 파일**: 서비스가 판정마다 상태 정보를 적는 파일 `<ProgramData>\agent-status.json`입니다. `status` 명령이 이 파일을 읽습니다.
- **잡아 두기**: 두 판정 사이에 잠깐 생겼다 사라진 일을 다음 판정까지 기억해 두는 것입니다. 예를 들어 버퍼가 5초 동안만 가득 찼어도 다음 판정은 "가득 찬 적이 있음"으로 보고 사유를 한 주기 동안 켭니다.
- **오래된 상태 파일**: 마지막 판정 시각이 지금보다 `intervalSec`의 3배를 넘게 지난 상태 파일입니다. 서비스가 멈췄거나 판정이 멈췄다는 뜻일 수 있습니다.
- **지표**: Prometheus가 HTTP로 가져가는 숫자 한 줄입니다. 이름과 값으로 되어 있습니다.
- **루프백 주소**: 같은 컴퓨터 안에서만 닿는 주소입니다(`localhost`, `127.0.0.1`). 다른 컴퓨터는 이 주소로 연결할 수 없습니다.

## 3. 동작 규칙

### 3.1 상태 사유의 자리와 순서

- BR-1: 에이전트는 상태 사유를 아래 20개 자리에 담고, 이 순서로 이어 붙입니다(FR-HEALTH-02). 굵게 쓴 6개가 이 스펙의 새 자리이고, 5-1번 "LDAP 규칙 적용 경고"는 PORTAL-004 BR-10이 더한 경고 사유 자리입니다. 5-2번 "LDAP 그룹 SID 경고"는 AGT-002 BR-19가 더한 경고 사유 자리입니다. 나머지 자리의 글자와 켜고 끄는 곳은 바뀌지 않습니다.

  | 순서 | 자리 | 사유 글자 | 근거 |
  | --- | --- | --- | --- |
  | 1 | **LSASS 없음** | `AD server down: LSASS process not found` | BR-8 |
  | 2 | **445 포트** | `AD server down: port 445 unreachable` | BR-9 |
  | 3 | LSASS 주입 | `DLL not injected into LSASS: <원인>` | LDAP-002 |
  | 4 | LDAP 규칙 파일 | `LDAP rules file invalid: …` | LDAP-002 |
  | 5 | LDAP 규칙 적용 | `LDAP rules not applied by hook: …` | LDAP-002 |
  | 5-1 | LDAP 규칙 적용 경고 | `LDAP rule config not updated: waiting` 또는 `…: no_response` | PORTAL-004 |
  | 5-2 | LDAP 그룹 SID 경고 | `LDAP group SID not resolved: <이름 목록>` | AGT-002 |
  | 6 | RPC 규칙 파일 | `RPC rules file invalid: …` | RPC-004 |
  | 7 | RPC 규칙 적용 | `RPC rules not applied by hook: …` | RPC-001·004 |
  | 8 | 내장 필터 | `RPC platform filters not applied: …` / `RPC platform filters partially applied: …` | RPC-005 |
  | 9 | LDAP Collector | `Collector disconnected after 3 consecutive attempts: ldap[ - <오류>]` | COLL-001 BR-57 |
  | 10 | RPC Collector | `Collector disconnected after 3 consecutive attempts: rpc[ - <오류>]` | COLL-001 BR-57 |
  | 11 | 포털 연결 | `Collector disconnected: WebSocket` | PORTAL-001 BR-25 |
  | 12 | **LDAP 큐 실패** | `LDAP queue failure: WAL에 쓰지 못했습니다 (<원인>)` | BR-13 |
  | 13 | **RPC 큐 실패** | `RPC queue failure: WAL에 쓰지 못했습니다 (<원인>)` | BR-13 |
  | 14 | WAL 적체 | `agent-fail: unconsumed WAL records <N> exceed <T>` | PIPE-001 BR-36 |
  | 15 | **LDAP 버퍼 가득 참** | `Queue full 상태로 데이터 전송 불가` | BR-12 |
  | 16 | **RPC 버퍼 가득 참** | `RPC Queue full 상태로 데이터 전송 불가` | BR-12 |
  | 17 | RPC 주입 상태 모름 | `RPC injection status unknown: …` | RPC-002 |
  | 18 | RPC 주입 빠짐 | `RPC protection not injected: …` | RPC-002 |

  - 9·10번은 지금처럼 자리 둘입니다. PRD는 한 줄로 적었지만 채널마다 따로 켜지므로 자리도 둘입니다. 15·16번도 같습니다. 그래서 PRD의 사유 16종이 자리 18개가 되고, 경고 자리 하나를 더해 AGT-002의 경고 자리를 또 더해 20개입니다.
  - 9·10번의 채널 글자(`ldap`·`rpc`)는 COLL-001이 정한 글자 그대로입니다. 이 스펙은 바꾸지 않습니다.
  - 예: LSASS 주입 사유와 LDAP 버퍼 가득 참과 포털 연결 사유가 함께 켜지면 순서는 `DLL not injected into LSASS: …`, `Collector disconnected: WebSocket`, `Queue full 상태로 데이터 전송 불가`입니다.
- BR-2: 상태와 메시지는 한 가지 규칙으로만 만듭니다. 사유가 없으면 상태는 `running`, 메시지는 `""`입니다. 실패 사유가 하나라도 있으면 상태는 `fail`, 경고 사유만 있으면 `warn`입니다(PORTAL-004 BR-13). 메시지는 켜진 사유 모두를 BR-1 순서대로 `; `(세미콜론과 공백 하나)로 이은 글자입니다(FR-HEALTH-01, PORTAL-001 BR-47). 포털 heartbeat·health, 상태 파일, `status` 명령이 모두 이 규칙 하나를 씁니다.
- BR-3: 사유가 켜지거나 바뀌면 경고 로그, 꺼지면 정보 로그를 한 번씩 남기는 규칙(LDAP-002 BR-99)은 새 자리 6개에도 그대로 적용됩니다.

### 3.2 판정 주기

- BR-4: 에이전트는 설정 키 `HealthCheckIntervalSec`를 `Agent` 구역에서 읽습니다. 기본값은 `30`, 허용은 `1~3600`의 정수입니다. 허용 밖이면 다른 설정 오류와 같은 문구 `설정 오류: Agent:HealthCheckIntervalSec 값 '<값>'이(가) 올바르지 않습니다 (허용: 1~3600)`를 남기고 시작하지 않습니다(종료 코드 1). 이 키는 더 이상 모르는 키 경고를 내지 않습니다. 서비스 시작 때 한 번 읽고, 바꾸면 다시 시작해야 반영됩니다.
- BR-5: 판정은 서비스 모드 호스트에서만 합니다. 서비스 모드 호스트는 Windows 서비스로 실행되고, 두 안전 잠금(LDAP-002 BR-71, RPC-004 BR-8) 중 하나 이상이 보호 시작을 허락한 호스트입니다. 이 호스트는 시작하자마자 판정을 한 번 하고, 그 뒤 `HealthCheckIntervalSec`마다 판정합니다. 판정은 보호 시작 경로(함수 위치 계산, 주입)를 기다리지 않습니다. 판정이 주기보다 오래 걸리면 다음 판정은 앞 판정이 끝난 뒤에 하고, 두 판정이 겹치지 않습니다. 명령 실행(`validate` 등)은 판정하지 않습니다.
  - 예: 주기 30초이면 시작 직후(0초), 30초, 60초에 판정합니다. 판정 안에서 445 검사가 2,000ms를 다 써도 다음 판정은 30초에 합니다.
  - 콘솔 호스트와, 두 안전 잠금이 모두 거절한 서비스(예: SYSTEM이 아닌 계정으로 실행한 서비스)는 판정 작업을 만들지 않습니다. 그래서 상태 파일을 쓰지 않고(멈출 때의 `off` 쓰기도 없음, BR-31), 지표 주소도 열지 않습니다(BR-44). 이런 호스트의 상태는 에이전트 로그의 거절 줄과, 서비스라면 포털 heartbeat의 사유(예: `DLL not injected into LSASS: …`)로 봅니다. 상태 파일이 없을 때의 `status` 안내는 Q19, 지난 실행이 남긴 상태 파일은 Q20입니다.
  - 까닭: 판정에 필요한 부품(LSASS·445 검사, 수신 버퍼, WAL, 규칙 장부, 사용률 계산)은 서비스 모드 호스트에만 조립됩니다. 부품이 없는 호스트에서 판정하면 거의 모든 값이 0인 상태 파일이 생겨 운영자가 헷갈립니다(2026-12-02 리뷰 1회차 결정).
- BR-6: 판정 한 번은 아래 순서로 합니다.
  1. LSASS 검사와 445 검사를 합니다(BR-8~BR-11). 결과로 1·2번 자리를 켜거나 끕니다.
  2. 지난 판정 뒤의 버퍼 가득 참을 15·16번 자리로 옮깁니다(BR-12).
  3. 지난 판정 뒤의 WAL 쓰기 실패를 12·13번 자리로 옮깁니다(BR-13).
  4. 그 순간의 사유 모음과 숫자로 상태 정보를 만듭니다(3.5절).
  5. 상태 정보를 상태 파일에 씁니다(3.7절).
  6. 상태 정보로 지표 값을 바꿉니다(BR-47).
  - 한 단계에서 예상하지 못한 예외가 나면 에이전트는 오류 H7을 60초에 한 줄까지 남기고(4.7절), 그 판정의 남은 단계를 건너뜁니다. 다음 판정은 주기대로 합니다. 판정의 실패는 보호와 이벤트 처리를 멈추지 않습니다.
- BR-7: 판정이 직접 켜고 끄는 자리는 1·2·12·13·15·16번 여섯뿐입니다. 나머지 12개 자리는 지금처럼 일이 생긴 곳이 바로 켜고 끕니다. 판정은 그 자리를 바꾸지 않고 읽기만 합니다.
  - 그래서 문제가 풀리면 사유가 저절로 꺼집니다(FR-HEALTH-06). 판정 자리는 다음 판정에서(많아야 `HealthCheckIntervalSec` 뒤), 나머지 자리는 각 스펙이 정한 때에 꺼집니다.

### 3.3 LSASS 검사와 445 검사

- BR-8: LSASS 검사는 프로세스 목록에 이미지 이름이 `lsass.exe`(대소문자 무시)인 프로세스가 하나라도 있는지 봅니다. 목록 읽기는 주입 조사가 쓰는 프로세스 목록 읽기(RPC-002)와 같은 것을 씁니다. 없으면 1번 자리에 `AD server down: LSASS process not found`를 켜고, 있으면 끕니다.
- BR-9: 445 검사는 `127.0.0.1`의 TCP 445 포트에 연결을 한 번 시도합니다. 2,000ms 안에 연결되면 바로 닫고 2번 자리를 끕니다. 연결이 거부되거나, 2,000ms가 지나거나, 그 밖의 소켓 오류가 나면 2번 자리에 `AD server down: port 445 unreachable`를 켭니다. 사유 글자에 원인을 붙이지 않습니다(PRD 글자 그대로).
  - 검사는 연결만 하고 SMB 메시지를 보내지 않습니다.
  - 예: 서버의 SMB 서비스(`LanmanServer`)를 멈추면 다음 판정에서 사유가 켜지고, 다시 시작하면 그다음 판정에서 꺼집니다.
- BR-10: 두 검사는 에이전트가 Windows 서비스로 실행될 때만 합니다. `ProtectionMode`와는 관계없습니다(Q11). 판정은 서비스 모드 호스트에서만 돌므로(BR-5) 운영에서는 판정마다 두 검사를 합니다. 다만 판정 한 번은 실행 형태를 입력으로 받고, 실행 형태가 서비스가 아니면 검사하지 않고 1·2번 자리를 켜지 않습니다. 개발 PC에서 엉뚱한 사유가 켜지지 않게 하는 안전장치입니다(S-14).
- BR-11: 검사 자체를 하지 못한 경우는 "없음"이나 "닿지 않음"으로 보지 않습니다.
  - 프로세스 목록을 읽지 못하면(오류 코드가 0이 아님, 또는 예외) 1번 자리를 그대로 두고 경고 H6(`<항목>` = `LSASS`)을 남깁니다.
  - 445 검사에서 소켓 오류가 아닌 예외(예: 소켓을 만들 수 없음)가 나면 2번 자리를 그대로 두고 경고 H6(`<항목>` = `445`)을 남깁니다.
  - H6은 항목마다 다시 성공할 때까지 한 번만 남깁니다.

### 3.4 버퍼 가득 참과 큐 실패

- BR-12: 판정은 LDAP 일반 이벤트 수신 버퍼(`PipeEventBufferCapacity`)와 RPC 일반 이벤트 수신 버퍼(`RpcEventBufferCapacity`)를 따로 봅니다. 아래 둘 중 하나가 참이면 그 버퍼의 자리를 켜고, 둘 다 거짓이면 끕니다(Q13).
  1. 판정하는 순간 버퍼의 가득 참 표시가 켜져 있습니다(LDAP-001 BR-80, RPC-001 BR-41).
  2. 지난 판정 뒤에 가득 참 표시가 한 번이라도 켜졌습니다(잡아 두기).
  - LDAP은 15번 자리 `Queue full 상태로 데이터 전송 불가`, RPC는 16번 자리 `RPC Queue full 상태로 데이터 전송 불가`입니다.
  - 관리 이벤트 버퍼(1,024개)는 보지 않습니다. 관리 버퍼 넘침은 지금처럼 오류 로그로 드러납니다.
  - 켜진 보호가 아니면(예: `Ldap` 모드의 RPC 버퍼) 그 버퍼는 없으므로 자리를 켜지 않습니다.
  - 예: 10:00:00과 10:00:30에 판정합니다. LDAP 버퍼가 10:00:10에 가득 찼다가 10:00:12에 90% 아래로 내려갔습니다. 10:00:30 판정은 사유를 켜고, 그 뒤 다시 가득 차지 않으면 10:01:00 판정이 끕니다.
- BR-13: 판정은 채널(LDAP·RPC)마다 지난 판정 뒤에 WAL 묶음 쓰기가 3번 모두 실패한 일(PIPE-001 BR-13)이 있었는지 봅니다. 디스크 사용률 상한(BR-42)에 막힌 것도 셉니다. 이때 이벤트는 잃지 않고 붙잡아 둡니다. 있었으면 그 채널의 자리(12·13번)를 켜고, 없었으면 끕니다(Q12).
  - 글자는 `<채널> queue failure: WAL에 쓰지 못했습니다 (<원인>)`이고, `<채널>`은 `LDAP` 또는 `RPC`입니다.
  - `<원인>`은 그 사이 마지막 실패의 원인입니다. 디스크 사용률 상한이면 `디스크 사용률 상한`, 예외면 예외 형식 이름(예: `IOException`)입니다. 예외 메시지는 넣지 않습니다. 메시지에 경로가 들어 있고 실패마다 글자가 바뀌어 BR-3의 로그가 쌓이기 때문입니다.
  - 아래 잃음은 큐 실패로 보지 않습니다. 쓰기 대기열 가득 참(PIPE-001 BR-9), 너무 큰 문서(BR-18), WAL에서 읽을 수 없음(BR-21·BR-22·BR-24), 멈출 때 옮기지 못함(BR-45). 이 잃음은 지금처럼 `failedCount`와 경고 로그로 드러납니다.
  - 예: LDAP 묶음이 10:00:05에 `IOException`으로, 10:00:20에 디스크 상한으로 3번씩 실패했으면 10:00:30 판정의 사유는 `LDAP queue failure: WAL에 쓰지 못했습니다 (디스크 사용률 상한)`입니다. 10:00:30~10:01:00에 실패가 없으면 10:01:00 판정이 끕니다.
- BR-14: 버퍼 가득 참과 큐 실패의 잡아 두기는 판정이 읽을 때 비웁니다. 그래서 한 번 생긴 일은 정확히 한 번의 판정에 사유로 나타나고, 같은 일이 이어지지 않으면 다음 판정에서 사유가 꺼집니다(FR-HEALTH-06).

### 3.5 상태 정보(HealthInfo)

- BR-15: 상태 정보는 4.2절의 필드 34개를 그 순서로 가집니다(FR-HEALTH-03). 필드마다 값의 원천은 4.2절 표에 적었습니다.
- BR-16: 다섯 숫자(`eventsPerSecond`, `eventsPerMinute`, `eventsPerHour`, `acceptedPerDay`, `failedCount`)와 `pendingQueueCount`는 PORTAL-001 BR-50~BR-54와 PIPE-001 BR-39·BR-40의 원천과 계산을 그대로 씁니다. 같은 순간에 읽으면 포털 heartbeat와 같은 값입니다. PORTAL-005 이후 상태 파일의 `eventsPerSecond`·`eventsPerMinute`·`eventsPerHour`·`failedCount`는 포털의 `eventsSecond`·`eventsMinute`·`eventsHour`·`failedCountHour`에 각각 대응합니다. 유실 수는 DLL과 에이전트의 최근 1시간 합이며 진단 유실은 제외합니다. 상태 파일의 필드 이름과 형식 버전은 유지합니다.
- BR-17: 처리 수는 초당 처리 상한(`MaxEventsPerSecond`)을 통과한 일반 이벤트만 셉니다. RPC도 LDAP과 같은 시점에 셉니다(FR-HEALTH-04). 관리 이벤트는 세지 않습니다. 이 규칙은 지금 코드와 같고, 이 스펙은 회귀 시험만 더합니다.
  - 예: `MaxEventsPerSecond`가 2인데 RPC 일반 이벤트 5개가 1초 안에 오면 처리 수는 2 늘고 잃은 수는 3 늡니다.
- BR-18: `totalProcessed`는 서비스 시작부터 지금까지의 처리 수(LDAP+RPC)이고, `blockedCount`는 그중 판정 결과가 차단(`block`)인 수, `allowedCount`는 `totalProcessed − blockedCount`입니다. 서비스가 다시 시작하면 0부터 셉니다.
- BR-19: 규칙 수와 규칙 버전은 에이전트가 그 채널의 공유 메모리에 마지막으로 쓴 규칙 문서의 값입니다(Q15). 규칙 버전은 문서의 `metadata.version`이고, 없으면 `""`입니다. 그 채널의 보호가 켜지지 않았거나 아직 쓴 문서가 없으면 규칙 수는 `0`, 버전은 `""`입니다. `lastRuleDeployedAt`은 LDAP·RPC 공유 메모리 쓰기가 마지막으로 성공한 시각이고, 없으면 `""`입니다. 시작 때 첫 쓰기도 넣습니다. 같은 문서를 새 일련번호로 다시 쓰는 일은 이 시각을 바꾸지 않습니다(PORTAL-004 BR-9).
- BR-20: 연결 여부 셋은 아래처럼 정합니다.
  - `dllInjected`: LDAP DLL이 보호 시작(`protection_added`)을 알린 뒤 보호 해제(`protection_removed`)나 연결 끊김이 없었으면 `true`입니다. LDAP 보호가 켜지지 않았으면 `false`입니다.
  - `grpcConnected`: 켜진 보호의 Collector 자리(9·10번)가 모두 꺼져 있으면 `true`입니다. 보호가 하나도 켜지지 않았으면 `false`입니다.
  - `portalConnected`: 포털 WebSocket 연결이 열려 있고 handshake를 마쳤으면 `true`입니다.
- BR-21: `rpcInjectedCount`와 `rpcMissingCount`는 마지막 주입 조사(RPC-002)의 injected 수와 missing 수입니다. 조사가 아직 없었거나, 마지막 조사가 실패했거나, RPC 보호가 켜지지 않았으면 둘 다 `0`입니다.
- BR-22: `debugMode`는 지금 에이전트의 로그 수준이 `Debug`이면 `true`입니다. 포털 `log_level_change`로 바꾼 수준도 반영합니다(PORTAL-003 BR-12~BR-17, Q14).
- BR-23: `queueSizeMb`는 LDAP·RPC 두 WAL 폴더의 세그먼트 파일 크기 합을 1,048,576으로 나눈 값입니다. 진행 위치 파일과 폴더 밖 파일은 넣지 않습니다. 폴더가 없으면 0입니다. 소수 셋째 자리에서 반올림해 둘째 자리까지 적습니다(PORTAL-001 BR-48과 같은 반올림, 정수면 소수점 없이).
  - 예: LDAP 세그먼트 3,145,728바이트와 RPC 세그먼트 524,288바이트이면 `3.5`입니다.
- BR-24: `cpuUsage`, `memoryUsage`, `diskUsage`는 PORTAL-001 BR-48의 계산식과 반올림을 씁니다. 단, CPU의 "지난 시간"은 이전 판정부터 지금까지이고, 첫 판정이면 프로세스 시작부터입니다. 포털 `health` 응답의 CPU 계산과 구간을 나누어 쓰지 않습니다. 서로의 구간을 짧게 만들지 않으려는 것입니다. 구하지 못한 값은 0이고 경고 L20 규칙(항목마다 성공할 때까지 한 번)을 따릅니다.
- BR-25: 상태 정보에는 포털 토큰, 개인키, 이벤트 내용(사용자, DN, 검색 조건, 원격 주소)을 넣지 않습니다(FR-LOG-05). 사유 글자에 들어 있는 프로세스 이름·PID·파일 경로·오류 코드는 지금처럼 넣습니다.

### 3.6 포털 heartbeat·health와의 관계

- BR-26: 포털 heartbeat(9개 필드)와 health(13개 필드)의 필드, 순서, 글자는 바뀌지 않습니다(FR-PORTAL-05·06, `contracts/portal-ws/`). 새 상태 정보 필드는 포털 응답에 싣지 않습니다(Q10).
- BR-27: 포털 heartbeat·health의 `status`·`message`는 지금처럼 보내는 순간의 사유 모음으로 BR-2 규칙을 써서 만듭니다(Q18). 새 사유 6개도 같은 모음에 들어가므로 포털 화면에 저절로 보입니다(PRD 16.2절 Phase 7 행).
  - 판정 자리(BR-7)는 판정 때만 바뀌므로, 포털 응답과 상태 파일의 `message`가 많아야 한 주기 동안 다를 수 있습니다. 예: 10:00:10에 Collector 사유가 꺼지면 10:00:15 heartbeat는 이미 꺼진 글자를 보내고, 상태 파일은 10:00:30 판정에서 바뀝니다.

### 3.7 상태 파일

- BR-28: 에이전트는 판정마다 상태 정보를 `<ProgramData>\agent-status.json`에 씁니다. 같은 폴더의 임시 파일에 다 쓰고 내려 쓴(flush) 뒤 이름을 바꿔 기존 파일을 한 번에 통째로 바꿉니다. 그래서 `status` 명령이 반쯤 쓴 파일을 읽지 않습니다. 형식은 4.2절입니다.
- BR-29: 에이전트는 상태 파일의 권한을 따로 정하지 않습니다. 파일은 `<ProgramData>` 폴더의 권한을 물려받습니다. `rule-apply-history.json`, `recent-events.jsonl`과 같은 방식입니다. 폴더 권한을 바로잡는 일은 Phase 8 설치 프로그램이 합니다(Q2).
- BR-30: 상태 파일을 쓰지 못하면 에이전트는 경고 H5를 남기고 계속합니다. H5는 다시 쓰는 데 성공할 때까지 한 번만 남깁니다. 쓰기 실패는 상태 사유를 켜지 않고, 보호와 이벤트 처리에 영향을 주지 않습니다.
- BR-31: 서비스가 멈출 때 판정 작업은 다른 멈춤 단계 뒤, `off` 쓰기 앞에 멈춥니다. 순서는 아래와 같습니다.
  1. 포털 연결, LDAP·RPC 보호 경로, Collector 전송(메모리 큐를 WAL로 옮기기), 내장 필터가 지금 순서대로 멈춥니다(PORTAL-001 BR-55, COLL-001 BR-78, PIPE-001 BR-44, RPC-005 BR-33).
  2. 판정 작업과 지표 주소가 멈춥니다(BR-50).
  3. 에이전트가 상태 파일을 한 번 씁니다. 이때 `status`는 `off`, `message`는 `graceful shutdown`이고, `reasons`는 그 순간의 사유 목록입니다. 나머지 필드는 그 순간의 값입니다. 포털 종료 heartbeat(PORTAL-001 BR-47)와 같은 글자입니다. 쓰기는 한 번만 시도하고, 실패하면 H5를 남기고 멈춤을 계속합니다.
  4. 마지막으로 Windows 이벤트 로그 복사가 멈춥니다(PIPE-001 BR-61).
  - 판정 작업을 맨 먼저 멈추지 않는 까닭: 판정 작업이 먼저 멈추게 하려면 보호 경로보다 늦게 등록해야 하고, 그러면 보호 경로의 멈춤 순서와 시간이 바뀝니다. RPC-004/S-25(두 시작 경로가 막혀 있어도 멈춤은 함께 10초만 기다림)가 지금 순서에 기대고 있습니다.
  - 그래서 1단계가 길어지면(예: WAL로 옮기기 최대 5,000ms) 그 사이에 판정이 한 번 더 돌 수 있습니다. 이 판정은 멈추는 중에 켜진 사유가 든 `fail` 상태를 쓰거나, 이미 정리된 부품을 읽다가 H7을 남길 수 있습니다. 3단계의 `off` 쓰기가 마지막에 덮어쓰므로 멈춘 뒤의 상태 파일은 `off`입니다. 다만 `reasons`에는 멈추는 동안 켜진 사유가 남을 수 있습니다.

### 3.8 `status` 명령

- BR-32: `purplex-agent.exe status`는 상태 파일을 읽어 보여 주기만 합니다. 서비스에 연결하지 않고, 판정하지 않고, 설정 파일을 읽지 않고, 로그 파일을 만들지 않습니다(AGT-001 BR-20). 상태 파일 경로는 `<ProgramData>\agent-status.json`으로 고정입니다(Q1).
- BR-33: 파일을 읽으면 표준 출력에 4.3절 형식으로 씁니다. 줄 순서는 `status:` 줄, 오래됨 경고 줄(BR-34, 해당할 때만), 사유마다 `reason:` 줄, 그다음 나머지 필드를 파일 순서대로 `<키>: <값>` 한 줄씩입니다.
- BR-34: 상태가 `off`가 아니고, 지금 시각에서 `timestamp`를 뺀 초(아래로 버림, 음수면 0)가 `intervalSec × 3`보다 크면 오래된 상태 파일입니다. 이때 `status:` 줄 바로 다음에 경고 줄을 씁니다(4.3절).
  - 예: `intervalSec`가 30이면 지난 시간 90초는 오래되지 않음, 91초는 오래됨입니다.
- BR-35: 종료 코드는 아래와 같습니다(Q3).

  | 경우 | 종료 코드 |
  | --- | --- |
  | 상태 `running`이고 오래되지 않음 | 0 |
  | 상태 `fail`, 상태 `warn`, 상태 `off`, 또는 오래된 상태 파일 | 1 |
  | 파일 없음, 읽지 못함, 형식 오류, 모르는 형식 버전, 잘못된 사용 | 2 |

- BR-36: 상태 파일을 읽어 보여 줄 수 없는 경우(파일 없음, 읽지 못함, 형식 오류, 모르는 형식 버전)의 출력은 표준 오류 한 줄이고 종료 코드 2입니다(4.3절의 오류 문구). 이때 표준 출력에는 아무것도 쓰지 않습니다.
  - "형식 오류"는 JSON 객체가 아니거나, 4.2절의 필드 중 하나가 없거나 형(문자열·정수·숫자·참거짓·문자열 배열)이 다른 경우입니다.
  - `formatVersion`은 정수 `1`만 지원합니다. 0과 음수를 포함해 1이 아닌 정수는 모르는 형식 버전으로 거부합니다.
  - 4.2절에 없는 키는 형식 오류가 아니고 출력하지 않습니다. 같은 형식 버전 안에서 필드를 덧붙여도 예전 명령이 읽게 하려는 것입니다.
- BR-37: `status` 뒤에 인수가 더 있으면 잘못된 사용입니다. 표준 오류에 도움말을 쓰고 종료 코드 2입니다.

### 3.9 `offsets` 명령

- BR-38: `purplex-agent.exe offsets`는 실행할 때마다 `<시스템 폴더>\ntdsai.dll`에서 함수 위치를 새로 계산합니다(Q4). 계산 방법은 서비스와 같습니다(LDAP-002 BR-5~BR-18: export 표 먼저, 못 찾은 키만 심볼, 실행 파일 폴더의 SDK `dbghelp.dll`·`symsrv.dll`, 심볼 조회 제한 300초). 서비스가 쓰는 값이나 상태 파일을 읽지 않습니다.
- BR-39: 심볼 경로는 인수로 받습니다. `offsets`만 쓰면 설정 키 `SymbolSearchPath`의 기본값 `srv*C:\Symbols*https://msdl.microsoft.com/download/symbols`를 씁니다. `offsets <심볼 경로>`이면 그 글자를 그대로 씁니다. 명령은 설정 파일을 읽지 않기 때문입니다(AGT-001 BR-20).
  - 예: 폐쇄망에서는 `purplex-agent.exe offsets srv*C:\Symbols`로 실행합니다.
- BR-40: 16개 키를 모두 찾으면 표준 출력에 머리줄 하나와 키마다 한 줄을 쓰고 종료 코드 0입니다(4.4절). 키 순서는 부록 A.10과 같습니다.
- BR-41: 계산이 실패하면 표준 출력에 `offsets-error: <원인>` 한 줄을 쓰고 종료 코드 1입니다(Q5). `<원인>`은 서비스 로그와 같은 글자입니다(4.4절).
- BR-42: `offsets` 뒤에 인수가 둘 이상이거나, 심볼 경로가 비어 있거나 공백뿐이면 잘못된 사용입니다. 표준 오류에 도움말을 쓰고 종료 코드 2입니다.
- BR-43: `offsets`는 DLL을 주입하지 않고, 공유 메모리와 규칙 파일을 건드리지 않고, 에이전트 로그 파일을 만들지 않습니다. 심볼 경로에 캐시 폴더가 있으면 DbgHelp가 그 폴더에 PDB를 받아 둘 수 있습니다(운영 문서에 적음). 관리자가 아니어도 실행할 수 있지만, 캐시 폴더에 쓸 권한이 없으면 심볼로 찾는 키는 찾지 못할 수 있습니다.

### 3.10 Prometheus 지표

- BR-44: 지표 주소는 판정과 같은 서비스 모드 호스트(BR-5)에서만 다룹니다. 콘솔 호스트와 두 안전 잠금이 모두 거절한 서비스는 주소를 열지 않고 H1·H2·H3도 남기지 않습니다. 서비스 모드 호스트에서 `MetricsPort`가 `0`이면 에이전트는 HTTP 주소를 열지 않고 정보 H2를 한 번 남깁니다. Production 프로필의 기본값이 0입니다(FR-CONFIG-02).
- BR-45: `MetricsPort`가 1~65535이면 에이전트는 서비스 모드 호스트가 시작할 때 루프백 주소 두 곳 `http://localhost:<port>/metrics`와 `http://127.0.0.1:<port>/metrics`에서 HTTP 요청을 받습니다. 다른 컴퓨터에서 닿는 주소는 열지 않습니다(Q6). 열면 정보 H1을 남깁니다.
  - "열지 않는다"는 다른 컴퓨터에서 온 요청에 지표를 답하지 않는다는 뜻입니다. 요청의 `Host` 머리글을 `localhost:<port>`로 바꿔 보내도 같습니다. 테스트 DC에서 S-63으로 확인합니다.
- BR-46: 에이전트는 요청에 아래처럼 답합니다. 요청 본문은 읽지 않습니다.

  | 요청 | 응답 |
  | --- | --- |
  | `GET /metrics` | 200, `Content-Type: text/plain; version=0.0.4; charset=utf-8`, 본문은 4.5절 |
  | 경로가 `/metrics`가 아닌 `GET` | 404, 빈 본문 |
  | `GET`이 아닌 방법 | 405, 빈 본문 |

  - 경로 비교는 대소문자를 구분하고, 쿼리 문자열은 무시합니다. 예: `GET /metrics?x=1`은 200, `GET /Metrics`는 404입니다.
- BR-47: 지표 값은 마지막 판정의 상태 정보에서 꺼냅니다(Q8). 요청이 올 때 새로 계산하거나 파일을 읽지 않습니다. 그래서 요청이 많아도 보호와 이벤트 처리에 일을 더하지 않습니다. 첫 판정 전에 온 요청은 모든 값을 0으로 답합니다.
- BR-48: 지표 4개의 뜻은 아래와 같습니다(FR-HEALTH-05, Q9).
  - `purplex_ldap_queue_pending`: LDAP 이벤트 중 아직 Collector에 가지 않은 수입니다. 메모리 큐에 든 LDAP 이벤트 수, LDAP WAL 쓰기 대기열 수, LDAP WAL의 못 보낸 이벤트 수를 더합니다.
  - `purplex_rpc_queue_pending`: 같은 세 가지의 RPC 쪽 합입니다.
    - 두 값을 더하면 같은 판정의 `pendingQueueCount`와 같습니다(PIPE-001 BR-39).
  - `purplex_ldap_queue_size_mb`: LDAP WAL 폴더의 세그먼트 파일 크기 합 ÷ 1,048,576입니다. 반올림은 BR-23과 같습니다.
  - `purplex_ldap_queue_write_errors_total`: 서비스 시작부터 LDAP WAL 묶음 쓰기 시도가 실패한 횟수입니다(PIPE-001 BR-13, 디스크 상한 포함). 줄지 않는 수(counter)입니다.
  - 보호가 켜지지 않은 채널의 값은 0입니다. 네 지표는 늘 모두 씁니다.
- BR-49: 지표 기능은 보호와 이벤트 처리에 영향을 주지 않습니다.
  - 주소를 열지 못하면(포트 사용 중, 접근 거부 등) 경고 H3을 남기고 다시 시도하지 않습니다. 서비스와 판정은 계속합니다. 상태 사유를 켜지 않습니다.
  - 요청 하나를 처리하다 예외가 나면 경고 H4를 60초에 한 줄까지 남기고 다음 요청을 받습니다.
  - 요청은 한 번에 하나씩 처리합니다. 응답이 짧은 텍스트라 동시 처리가 필요 없고, 요청이 몰려도 스레드가 늘지 않게 하려는 것입니다.
- BR-50: 서비스가 멈출 때 에이전트는 판정 작업과 함께 지표 주소를 닫습니다.

### 3.11 도움말과 기존 명령

- BR-51: 도움말에 `status`와 `offsets` 줄을 더합니다(4.6절). 다른 줄은 바뀌지 않습니다.
- BR-52: `validate`, `injection`, `filters`, `filters remove`, `-h`·`--help`, 설정 인수만 있는 호스트 실행의 해석과 출력과 종료 코드는 바뀌지 않습니다(PRD 16.2절 Phase 7 행의 회귀 확인).

### 3.12 시험

- BR-53: unit 등급(`@unit`, `@feature`)은 가짜 시계, 가짜 프로세스 목록, 가짜 445 연결, 가짜 수신 버퍼·WAL 숫자, 임시 폴더의 상태 파일만 씁니다. 상태 파일과 WAL 세그먼트를 임시 폴더에 쓰는 것은 외부 시스템이 아닙니다(HAR-002 BR-2). 기다림은 가짜 시계로 옮깁니다.
- BR-54: 실제 운영체제 자원을 쓰는 시험은 integration 등급입니다. 대상은 실제 프로세스 목록에서 `lsass.exe` 찾기, 실제 TCP 연결(시험이 루프백에 연 포트와 닫힌 포트), 실제 HTTP 수신(설정 값 `health.metricsPort`)입니다. 445 검사의 integration 시험은 실제 445가 아니라 시험이 연 루프백 포트로 같은 연결 코드를 확인합니다.
- BR-55: 테스트 DC에서만 볼 수 있는 것(실제 `ntdsai.dll`의 `offsets`, SMB 서비스를 멈췄을 때의 445 사유, 서비스 상태와 `status` 명령, Prometheus 주소)은 `@manual`입니다.
- BR-56: 상태 파일·`status` 출력·`offsets` 출력·지표 텍스트 예시(`contracts/agent-health/`, 4.8절)는 C#만 쓰고 읽습니다. 시나리오 태그는 `@unit @csharp`입니다(PIPE-001 BR-77과 같은 방식).

## 4. 경계 계약

### 4.1 계약 목록

| 계약 | 쓰는 쪽 | 읽는 쪽 | 변경 |
| --- | --- | --- | --- |
| 상태 사유 자리와 글자 | 에이전트 Core(`purplex-agent/src/Purplex.Agent.Core/Applying/`의 자리, 새 판정 코드) | 포털 heartbeat·health의 `status`·`message`, 상태 파일, `status` 명령 | 새 자리 6개(BR-1). 기존 글자와 순서는 그대로 |
| 상태 파일 `<ProgramData>\agent-status.json` | 에이전트 Service의 판정 작업(바이트 만들기는 Core, 파일 쓰기는 Infrastructure) | 같은 `purplex-agent.exe`의 `status` 명령(읽기·해석은 Core, 파일 열기는 Service 명령) | 새로 생김(4.2절), 예시 `contracts/agent-health/` |
| `status` 명령 출력·종료 코드 | 에이전트 Service(`purplex-agent/src/Purplex.Agent.Service/Commands/`), 글자 만들기는 Core | 운영자, 모니터링 스크립트 | 새로 생김(4.3절) |
| `offsets` 명령 출력·종료 코드 | 에이전트 Service(`Commands/`), 계산은 Core(`Core/Offsets/`), 심볼은 Infrastructure(지금 구현) | 운영자 | 새로 생김(4.4절) |
| 지표 HTTP 응답 | 에이전트 Communication(새 HTTP 수신 어댑터), 텍스트 만들기는 Core | Prometheus | 새로 생김(4.5절) |
| 도움말 | 에이전트 Service(`Commands/HelpText.cs`) | 운영자 | 두 명령 줄 추가(4.6절) |
| 설정 키 `HealthCheckIntervalSec` | 운영자·설치 프로그램(`appsettings.override.json`) | 에이전트 Core 설정 읽기(`Core/Settings/`) | 새 키(BR-4) |
| 운영 로그 H1~H7 | 에이전트 | 운영자 | 새로 생김(4.7절) |

- 포털 메시지(`contracts/portal-ws/`), 규칙 공유 메모리, LDAP·RPC 이벤트 파이프 NDJSON, `purplex-rules.dll` C 내보내기, `injection`·`filters` 출력, Collector gRPC 규격, WAL 디스크 형식은 바뀌지 않습니다. 네이티브 코드는 바뀌지 않습니다.

### 4.2 상태 파일

상태 파일은 UTF-8 JSON 객체 하나입니다. BOM과 줄바꿈이 없고, 키와 값 사이에 공백을 넣지 않습니다. 키는 아래 순서로 늘 모두 씁니다. 시각은 UTC로 바꾸고 초 아래를 버려 `yyyy-MM-ddTHH:mm:ssZ`로 적습니다(PORTAL-001 BR-43). 시각이 없으면 `""`입니다.

| 순서 | 키 | 형 | 뜻과 원천 |
| --- | --- | --- | --- |
| 1 | `formatVersion` | 정수 | 형식 버전. 지금은 `1` |
| 2 | `agentId` | 문자열 | 설정의 에이전트 ID(포털 봉투의 `agentId`와 같음) |
| 3 | `timestamp` | 문자열 | 이 판정을 한 시각 |
| 4 | `intervalSec` | 정수 | `HealthCheckIntervalSec` |
| 5 | `status` | 문자열 | `running`, `warn`, `fail`, `off`(BR-2, BR-31, PORTAL-004 BR-14) |
| 6 | `message` | 문자열 | BR-2의 메시지. `off`이면 `graceful shutdown` |
| 7 | `reasons` | 문자열 배열 | 사유를 BR-1 순서로. 없으면 `[]` |
| 8 | `startedAt` | 문자열 | 서비스 시작 시각(PORTAL-001 BR-43) |
| 9 | `uptimeSec` | 정수 | `timestamp` − `startedAt`(초, 아래로 버림) |
| 10 | `pendingQueueCount` | 정수 | BR-16 |
| 11 | `queueSizeMb` | 숫자 | BR-23 |
| 12 | `eventsPerSecond` | 정수 | BR-16 |
| 13 | `eventsPerMinute` | 정수 | BR-16 |
| 14 | `eventsPerHour` | 정수 | BR-16 |
| 15 | `acceptedPerDay` | 정수 | BR-16 |
| 16 | `failedCount` | 정수 | BR-16(최근 1시간, 10초 단위, 재시작하면 0) |
| 17 | `totalProcessed` | 정수 | BR-18 |
| 18 | `allowedCount` | 정수 | BR-18 |
| 19 | `blockedCount` | 정수 | BR-18 |
| 20 | `lastEventAt` | 문자열 | 처리 수에 마지막으로 들어간 일반 이벤트를 처리한 시각 |
| 21 | `ldapRuleCount` | 정수 | BR-19 |
| 22 | `ldapRuleVersion` | 문자열 | BR-19 |
| 23 | `rpcRuleCount` | 정수 | BR-19 |
| 24 | `rpcRuleVersion` | 문자열 | BR-19 |
| 25 | `lastRuleDeployedAt` | 문자열 | BR-19 |
| 26 | `cpuUsage` | 숫자 | BR-24 |
| 27 | `memoryUsage` | 숫자 | BR-24 |
| 28 | `diskUsage` | 숫자 | BR-24 |
| 29 | `debugMode` | 참거짓 | BR-22 |
| 30 | `dllInjected` | 참거짓 | BR-20 |
| 31 | `grpcConnected` | 참거짓 | BR-20 |
| 32 | `portalConnected` | 참거짓 | BR-20 |
| 33 | `rpcInjectedCount` | 정수 | BR-21 |
| 34 | `rpcMissingCount` | 정수 | BR-21 |

- 문자열 안의 한글은 `\uXXXX`로 바꾸지 않고 그대로 씁니다(`JavaScriptEncoder.UnsafeRelaxedJsonEscaping`과 같은 결과). 운영자가 파일을 직접 열어도 사유를 읽을 수 있게 하려는 것입니다. 큰따옴표, 역슬래시, 제어 문자는 JSON 규칙대로 이스케이프합니다.
- 숫자 필드(`queueSizeMb`, 세 사용률)는 BR-23의 반올림을 하고 정수면 소수점 없이 씁니다.

아래는 보기 쉽게 줄을 나눈 예입니다. 실제 파일은 공백과 줄바꿈이 없는 한 줄입니다.

```json
{
  "formatVersion": 1,
  "agentId": "DC01",
  "timestamp": "2026-12-01T09:00:30Z",
  "intervalSec": 30,
  "status": "fail",
  "message": "Collector disconnected: WebSocket; Queue full 상태로 데이터 전송 불가",
  "reasons": ["Collector disconnected: WebSocket", "Queue full 상태로 데이터 전송 불가"],
  "startedAt": "2026-12-01T08:00:00Z",
  "uptimeSec": 3630,
  "pendingQueueCount": 12,
  "queueSizeMb": 0,
  "eventsPerSecond": 3,
  "eventsPerMinute": 120,
  "eventsPerHour": 5400,
  "acceptedPerDay": 5400,
  "failedCount": 7,
  "totalProcessed": 5400,
  "allowedCount": 5390,
  "blockedCount": 10,
  "lastEventAt": "2026-12-01T09:00:29Z",
  "ldapRuleCount": 4,
  "ldapRuleVersion": "2026.11.02-1",
  "rpcRuleCount": 2,
  "rpcRuleVersion": "",
  "lastRuleDeployedAt": "2026-12-01T08:00:05Z",
  "cpuUsage": 0.42,
  "memoryUsage": 1.25,
  "diskUsage": 61.3,
  "debugMode": false,
  "dllInjected": true,
  "grpcConnected": true,
  "portalConnected": false,
  "rpcInjectedCount": 18,
  "rpcMissingCount": 0
}
```

### 4.3 `status` 출력

출력은 UTF-8입니다. 줄 끝은 콘솔의 기본 줄바꿈(`WriteLine`)입니다. 위 4.2절 예를 2026-12-01T09:00:42Z에 읽으면 표준 출력은 아래와 같고 종료 코드는 1입니다.

```text
status: fail
reason: Collector disconnected: WebSocket
reason: Queue full 상태로 데이터 전송 불가
agentId: DC01
timestamp: 2026-12-01T09:00:30Z (12초 전)
intervalSec: 30
startedAt: 2026-12-01T08:00:00Z
uptimeSec: 3630
pendingQueueCount: 12
queueSizeMb: 0
eventsPerSecond: 3
eventsPerMinute: 120
eventsPerHour: 5400
acceptedPerDay: 5400
failedCount: 7
totalProcessed: 5400
allowedCount: 5390
blockedCount: 10
lastEventAt: 2026-12-01T09:00:29Z
ldapRuleCount: 4
ldapRuleVersion: 2026.11.02-1
rpcRuleCount: 2
rpcRuleVersion: -
lastRuleDeployedAt: 2026-12-01T08:00:05Z
cpuUsage: 0.42
memoryUsage: 1.25
diskUsage: 61.3
debugMode: false
dllInjected: true
grpcConnected: true
portalConnected: false
rpcInjectedCount: 18
rpcMissingCount: 0
```

- `formatVersion`, `status`, `message`, `reasons`는 나머지 필드 줄에 다시 쓰지 않습니다. 메시지는 `reason:` 줄들과 같은 내용이기 때문입니다.
- 빈 문자열은 `-`로, 참거짓은 `true`/`false`로, 숫자는 파일에 적힌 글자 그대로 씁니다.
- `timestamp` 줄 끝에는 ` (<지난 초>초 전)`을 붙입니다.
- 오래된 상태 파일이면 `status:` 줄 다음에 아래 한 줄이 들어갑니다. `<n>`은 지난 초, `<m>`은 `intervalSec × 3`입니다.

  `warning: 상태 파일이 <n>초 동안 갱신되지 않았습니다 (기준 <m>초). 서비스가 멈췄거나 응답하지 않을 수 있습니다`

표준 오류 문구(종료 코드 2)는 아래와 같습니다. `<경로>`는 상태 파일의 전체 경로입니다.

| 경우 | 문구 |
| --- | --- |
| 파일 없음 | `상태 파일이 없습니다: <경로>. 서비스가 실행 중인지 확인하세요` |
| 읽지 못함(권한, 잠김 등) | `상태 파일을 읽을 수 없습니다: <경로> (<예외 메시지>)` |
| 형식 오류 | `상태 파일 형식이 올바르지 않습니다: <경로> (<첫 오류>)` |
| 모르는 형식 버전 | `상태 파일 형식 버전 <v>은(는) 이 명령이 읽지 못합니다: <경로>` |
| `status` 뒤 여분 인수 | 도움말 |

- 형식 오류의 `<첫 오류>`는 `JSON이 아닙니다`, `<키> 없음`, `<키> 형이 다름` 중 처음 만난 것입니다. 키는 4.2절 순서로 확인합니다.
- 상태 파일이 없는 까닭에는 서비스가 멈춘 경우 말고도, 판정을 하지 않는 호스트(BR-5)가 있습니다. "파일 없음" 문구를 이 경우에 맞게 바꿀지는 Q19입니다. 정하기 전까지 문구는 위 표 그대로입니다.

### 4.4 `offsets` 출력

성공하면 표준 출력은 아래와 같고 종료 코드는 0입니다. `<n>`은 export 표에서 찾은 함수 수, `<m>`은 심볼로 찾은 함수 수이며 둘의 합은 14입니다(LDAP-002 BR-12).

```text
offsets: file=C:\Windows\System32\ntdsai.dll export=<n> symbol=<m>
addRequest=358560
delRequest=359120
modifyRequest=360448
modifyDNRequest=361904
compareRequest=362816
searchRequest=481272
searchRequestVersion=2
extendedRequest=492032
extendedRequestVersion=5
init=300112
cleanup=301520
setSecurityContextAtts=305664
getUserNameA=410880
getUserSIDFromCurrentToken=411392
impersonateAnyClient=412160
unImpersonateAnyClient=412544
```

- 값은 10진수입니다(부록 A.10). 위 숫자는 형식 설명용 예이고 서버마다 다릅니다.
- `file=` 뒤는 실제로 읽은 파일의 전체 경로입니다.

실패하면 표준 출력에 한 줄을 쓰고 종료 코드는 1입니다.

| 경우 | 출력 |
| --- | --- |
| `ntdsai.dll`을 읽지 못함(없음 포함) | `offsets-error: ntdsai.dll을 읽지 못했습니다 (<경로>): <예외 메시지>` |
| 키를 하나 이상 찾지 못함 | `offsets-error: 함수 위치를 찾지 못했습니다: <키>, <키>, …`(이 절의 키 순서) |

- 두 원인은 서비스 로그(LDAP-002 BR-11, 함수 위치 계산의 오류 로그)와 같은 글자입니다. 파일을 읽지 못하면 모든 키를 찾지 못하지만, 출력은 앞의 한 줄만 씁니다.

### 4.5 지표 텍스트

본문은 Prometheus 텍스트 형식 0.0.4입니다. UTF-8이고 줄 끝은 `\n`이며 마지막 줄도 `\n`으로 끝납니다. 지표마다 `# HELP`, `# TYPE`, 값 줄 세 줄을 아래 순서로 씁니다. 값은 정수면 소수점 없이, `purplex_ldap_queue_size_mb`는 BR-23의 반올림으로 씁니다. 아래 예는 4.2절 예와 같은 판정에서 나온 값입니다.

```text
# HELP purplex_ldap_queue_pending LDAP 이벤트 중 아직 Collector에 가지 않은 수
# TYPE purplex_ldap_queue_pending gauge
purplex_ldap_queue_pending 12
# HELP purplex_ldap_queue_size_mb LDAP WAL 세그먼트 파일 크기 합(MB)
# TYPE purplex_ldap_queue_size_mb gauge
purplex_ldap_queue_size_mb 0
# HELP purplex_ldap_queue_write_errors_total LDAP WAL 쓰기 시도가 실패한 횟수(서비스 시작부터)
# TYPE purplex_ldap_queue_write_errors_total counter
purplex_ldap_queue_write_errors_total 0
# HELP purplex_rpc_queue_pending RPC 이벤트 중 아직 Collector에 가지 않은 수
# TYPE purplex_rpc_queue_pending gauge
purplex_rpc_queue_pending 0
```

### 4.6 도움말

`Service/Commands/HelpText.cs`의 사용법 줄에서 `        purplex-agent filters [remove]` 다음에 아래 두 줄을 더합니다.

```text
        purplex-agent status
        purplex-agent offsets [<심볼 경로>]
```

설명 줄에서 `  filters remove  …` 다음에 아래 두 줄을 더합니다.

```text
  status          서비스가 마지막으로 쓴 상태를 출력합니다 (running 0, fail·off·오래됨 1, 상태 파일 문제·잘못된 사용 2)
  offsets [<심볼 경로>]  이 서버의 ntdsai.dll에서 함수 위치를 계산해 출력합니다 (성공 0, 실패 1, 잘못된 사용 2)
```

### 4.7 로그 문구 (글자 그대로)

| ID | 수준 | 문구 | 남기는 때 |
| --- | --- | --- | --- |
| H1 | INF | `지표 HTTP 주소를 열었습니다: http://localhost:<port>/metrics` | BR-45 |
| H2 | INF | `지표 HTTP 주소를 열지 않습니다 (MetricsPort 0)` | BR-44, 시작 때 한 번 |
| H3 | WRN | `지표 HTTP 주소를 열지 못했습니다: http://localhost:<port>/metrics (<예외 형식 이름>)` | BR-49 |
| H4 | WRN | `지표 요청을 처리하지 못했습니다 (<예외 형식 이름>)` | BR-49, 60초에 한 줄 |
| H5 | WRN | `상태 파일을 쓰지 못했습니다: <경로> (<예외 형식 이름>)` | BR-30·BR-31, 성공할 때까지 한 번 |
| H6 | WRN | `상태 검사를 하지 못했습니다 (<항목>): <원인>` | BR-11, 항목마다 성공할 때까지 한 번. `<항목>`은 `LSASS` 또는 `445`, `<원인>`은 `오류 <코드>` 또는 예외 형식 이름 |
| H7 | ERR | `상태 판정 중 오류가 났습니다: <예외 형식 이름>` | BR-6, 60초에 한 줄 |

- 어느 문구에도 토큰과 이벤트 내용을 넣지 않습니다(FR-LOG-05).
- "60초에 한 줄"은 앞 줄을 남긴 뒤 60초 이상 지났을 때만 같은 문구를 다시 남긴다는 뜻입니다. 그 사이에 같은 일이 생기면 로그 없이 넘어갑니다. 예: 판정이 0초·30초·60초에 실패하면 H7은 0초와 60초에 한 줄씩 남습니다.

### 4.8 `contracts/agent-health/` 예시 파일

test-engineer가 만듭니다. 쓰는 쪽과 읽는 쪽이 모두 C# 에이전트라 `@unit @csharp` 시험이 읽습니다(BR-56). 저장소는 `contracts/**`를 LF로 체크아웃합니다(`.gitattributes`). 그래서 `status-output-fail.txt`와 `offsets-output.txt`는 줄 단위로 비교하고(줄 끝 글자는 비교하지 않음), JSON과 `metrics.txt`는 바이트로 비교합니다.

| 파일 | 내용 | 읽는 시험 |
| --- | --- | --- |
| `README.md` | 이 폴더의 파일과 근거 절(HEALTH-001 4.2~4.5절) | 없음 |
| `agent-status-running.json` | 사유 없는 상태 파일 한 줄(4.2절 형식) | 상태 파일 만들기(바이트 비교), `status` 읽기 |
| `agent-status-fail.json` | 4.2절 예의 실제 한 줄 | 상태 파일 만들기, `status` 읽기 |
| `status-output-fail.txt` | 4.3절 출력 예(지금 시각 2026-12-01T09:00:42Z) | `status` 출력 만들기(줄 단위 비교) |
| `offsets-output.txt` | 4.4절 성공 출력 예(`export=12 symbol=2`) | `offsets` 출력 만들기(줄 단위 비교) |
| `metrics.txt` | 4.5절 본문 예 | 지표 텍스트 만들기(바이트 비교) |

## 5. 비기능·안전

- **보호에 영향 없음**: 판정, 상태 파일, `status`, 지표는 읽기 전용 관찰 기능입니다. 실패해도 규칙 적용, 주입, 이벤트 처리, 포털·Collector 통신을 멈추거나 바꾸지 않습니다. fail-open/closed 방향은 바뀌지 않습니다.
- **판정 비용**: 판정 한 번은 프로세스 목록 한 번, 루프백 TCP 연결 한 번(최대 2,000ms), WAL 폴더 파일 목록 두 번, 상태 파일 쓰기 한 번입니다. 30초 주기에서 CPU 부담은 무시할 만합니다. 판정은 배경 작업에서 하고 처리 단계와 보내기 작업을 기다리게 하지 않습니다.
- **445 연결**: 30초마다 루프백으로 TCP 연결을 열고 바로 닫습니다. SMB 메시지를 보내지 않으므로 인증 시도나 보안 로그 항목이 생기지 않을 것으로 봅니다. 테스트 DC에서 확인합니다(S-59).
- **지표 주소**: 루프백에만 엽니다(BR-45). 인증이 없으므로 같은 컴퓨터의 사용자는 큐 수를 읽을 수 있습니다. 큐 수는 비밀이 아닙니다. 다른 컴퓨터에서 읽을 수 있게 하려면 별도 결정이 필요합니다(Q6). 요청은 하나씩 처리하고 본문을 읽지 않습니다(BR-49).
- **상태 파일 권한**: 파일 권한은 폴더를 따릅니다(BR-29). 파일에는 비밀이 없지만, 일반 사용자가 폴더에 쓸 수 있으면 파일을 바꿔 `status` 출력을 속일 수 있습니다. `status`는 보여 주기만 하므로 보호에는 영향이 없습니다. Phase 8이 폴더 권한을 좁힙니다.
- **비밀**: 상태 파일, 출력, 지표, 로그에 포털 토큰·개인키·이벤트 내용을 넣지 않습니다(BR-25, FR-LOG-05).
- **`offsets`의 부작용**: 심볼 서버 접속과 캐시 폴더 쓰기는 서비스와 같습니다. 폐쇄망에서 기본 심볼 경로를 쓰면 접속 실패로 끝나며, 최대 300초 기다릴 수 있습니다(LDAP-002 BR-18·BR-19).

## 6. 수락 기준

- AC-1: 사유 자리 20개가 BR-1 순서로 이어 붙고, 새 사유 6개의 글자가 BR-1 표와 같습니다 → S-01, S-02
- AC-2: 상태는 사유가 없으면 `running`과 `""`, 있으면 `fail`과 `; `로 이은 글자이고, 포털·상태 파일·`status`가 같은 규칙을 씁니다 → S-03, S-33
- AC-3: `HealthCheckIntervalSec`의 기본값·허용 범위·오류 문구가 BR-4와 같고, 더 이상 모르는 키 경고를 내지 않습니다 → S-04, S-05, S-06
- AC-4: 판정은 서비스 모드 호스트에서 시작 직후와 주기마다 하고, 한 단계의 예외는 H7만 남기고 다음 판정을 막지 않습니다 → S-07, S-08
- AC-5: LSASS가 없으면 `AD server down: LSASS process not found`가 켜지고, 다시 보이면 다음 판정에서 꺼집니다. 목록을 읽지 못하면 자리를 그대로 두고 H6을 한 번 남깁니다 → S-09, S-10, S-11, S-15
- AC-6: 445 연결이 2,000ms 안에 되지 않으면 `AD server down: port 445 unreachable`가 켜지고, 연결되면 다음 판정에서 꺼집니다 → S-12, S-13, S-16
- AC-7: 판정 한 번은 실행 형태가 서비스가 아니면 LSASS·445 검사를 하지 않습니다 → S-14
- AC-8: 버퍼 가득 참은 판정 순간이나 지난 판정 뒤에 켜졌으면 LDAP·RPC 각각의 글자로 켜지고, 다시 생기지 않으면 다음 판정에서 꺼집니다 → S-17, S-18, S-19
- AC-9: WAL 묶음 쓰기가 3번 실패해 잃으면 그 채널의 `queue failure` 사유가 원인과 함께 켜지고, 다른 잃음은 켜지 않으며, 다음 주기에 실패가 없으면 꺼집니다 → S-20, S-21, S-22
- AC-10: 새 사유가 켜지면 포털 heartbeat `message`에도 보이고, 포털 heartbeat·health의 필드 구성은 그대로입니다 → S-23, S-34
- AC-11: 상태 파일이 4.2절의 34개 필드를 순서대로 가지며, 예시 파일과 바이트가 같습니다 → S-24, S-25
- AC-12: 숫자 필드가 BR-16~BR-18·BR-23의 원천과 계산을 따르고, RPC 처리 수는 처리량 제한을 통과한 것만 셉니다 → S-26, S-27, S-28
- AC-13: 규칙 수·버전, 연결 여부, RPC 주입 수, 디버그 모드가 BR-19~BR-22대로입니다 → S-29, S-30, S-31, S-32
- AC-14: 상태 파일은 통째로 바뀌고, 쓰기 실패는 H5를 한 번만 남기며, 멈출 때 `off`와 `graceful shutdown`을 씁니다. 파일에 비밀과 이벤트 내용이 없습니다 → S-35, S-36, S-37, S-38
- AC-15: `status`가 4.3절 형식으로 출력하고 BR-35의 종료 코드로 끝나며, 오래된 파일 기준이 `intervalSec × 3` 초과입니다 → S-39, S-40, S-41, S-42
- AC-16: 상태 파일이 없거나 읽지 못하거나 형식이 틀리거나 버전을 모르면, 또는 인수가 더 있으면 4.3절의 표준 오류와 종료 코드 2입니다 → S-43, S-44
- AC-17: `offsets`가 성공하면 머리줄과 16줄을 A.10 순서로 쓰고 0, 실패하면 `offsets-error:` 한 줄과 1, 잘못된 사용은 2입니다. 심볼 경로 인수는 글자 그대로 쓰입니다 → S-45, S-46, S-47, S-48, S-49
- AC-18: 테스트 DC(WS2022·WS2016)에서 `offsets` 결과가 서비스 시작 로그의 결과와 같습니다 → S-60, S-61
- AC-19: 지표 텍스트가 4.5절과 같고, 값은 마지막 판정에서 꺼내며, 두 pending의 합이 `pendingQueueCount`와 같습니다 → S-50, S-51
- AC-20: `MetricsPort` 0이면 주소를 열지 않고 H2를 남깁니다. 열지 못하면 H3을 남기고 서비스와 판정은 계속됩니다 → S-52, S-54
- AC-21: `GET /metrics`는 200과 정해진 Content-Type, 다른 경로는 404, 다른 방법은 405입니다 → S-53, S-55
- AC-22: 도움말에 두 명령이 더해지고, 기존 명령의 해석·출력·종료 코드는 그대로입니다 → S-56, S-57
- AC-23: 실제 운영체제 자원(프로세스 목록, TCP 연결, HTTP 수신)으로도 같은 결과가 나옵니다 → S-15, S-16, S-55
- AC-24: 테스트 DC에서 서비스 상태, 445 사유의 켜짐과 꺼짐, 멈춘 뒤의 `status`, 지표 주소를 사람이 확인합니다 → S-58, S-59, S-62, S-63

## 7. 영향 경계와 담당

| 경계 | 담당 | 테스트 프로젝트 |
| --- | --- | --- |
| Core 순수 로직: 사유 자리 6개와 순서(BR-1), 상태·메시지 규칙(BR-2), 설정 키(BR-4), 판정 단계 순서와 예외 처리(BR-6), 검사 결과를 자리로 옮기기(BR-8~BR-11), 잡아 두기와 비우기(BR-12~BR-14), 큐 실패 글자(BR-13), 상태 정보 만들기와 필드 계산(BR-15~BR-25), 상태 파일 바이트 쓰기·읽기·형식 오류(4.2절, BR-36), `status` 출력 글자와 종료 코드 판단(BR-33~BR-35, 4.3절), `offsets` 출력 글자(4.4절), 지표 텍스트와 요청 응답 표(BR-46~BR-48, 4.5절), 명령 해석(BR-37·BR-42), 로그 문구(4.7절) | core-engineer | `Purplex.Agent.Core.Tests`(`@unit`, `contracts/agent-health/` 읽기, 가짜 시계·포트) |
| Core 포트(새 인터페이스): 445 연결 확인, 상태 파일 쓰기(임시 파일과 이름 바꾸기), WAL 폴더 세그먼트 크기 합. 프로세스 목록은 기존 포트를 씀 | core-engineer(포트), adapter-engineer(구현) | 위와 같음 |
| Infrastructure: 상태 파일 쓰기, 세그먼트 크기 읽기 | adapter-engineer | `Purplex.Agent.Core.Tests`(`@unit`, 임시 폴더) |
| Communication: 루프백 TCP 445 연결 확인, 지표 HTTP 수신(`HttpListener`, Q7) | adapter-engineer | `Purplex.Agent.Communication.Tests`(`@unit`, 요청 처리는 Core 응답 표를 부름), `Purplex.Agent.Integration.Tests`(`@integration`, 실제 TCP·HTTP) |
| Injection: 기존 프로세스 목록 읽기를 LSASS 검사에 연결(코드 변경 없음 예상) | adapter-engineer | `Purplex.Agent.Integration.Tests`(`@integration`, 실제 프로세스 목록) |
| Service: 판정 작업 조립과 주기(BR-5), 서비스 모드 확인(BR-10), 잡아 두기 원천 연결(수신 버퍼·WAL), 상태 정보 원천 연결(BR-16~BR-22), 멈춤 때 `off` 쓰기(BR-31), 지표 주소 시작·멈춤(BR-44·BR-45·BR-50), `status`·`offsets` 명령 실행과 도움말(BR-32~BR-43, BR-51) | adapter-engineer | `Purplex.Agent.Service.Tests`(`@unit`, `Features/`의 `@feature`: 가짜 시계·가짜 포털 세션·임시 폴더) |
| 의존 방향, 가변 콜백 속성 금지(A8), 협력자 묶음 금지(A11), 쌍둥이 타입 금지(A12) | adapter-engineer | `Purplex.Agent.Architecture.Tests` |
| 예시 파일 `contracts/agent-health/`(4.8절) | test-engineer | `Purplex.Agent.Core.Tests` |
| 테스트 DC 시험 | 사람 | `docs/e2e-test-scenario.md`(S-58~S-63) |

- 네이티브(C++) 코드와 테스트는 바뀌지 않습니다. native-engineer의 일은 없습니다.
- 새 NuGet 패키지는 없습니다. `HttpListener`와 `TcpClient`는 .NET 8 기본 라이브러리에 있습니다(Q7).

### 7.1 clean-room

- 원본 제품의 상태 수집·지표·진단 명령 코드는 동작(사유 글자, 지표 이름, 판정 주기)을 확인하는 데만 씁니다. 타입·멤버 이름, 주석, 파일 나누기를 옮기지 않습니다.
- 원본 제품과 다르게 정한 것: 상태 파일로 `status` 명령에 넘기기(Q1), 루프백에만 지표 열기(Q6), 판정 결과로 지표 답하기(Q8), 버퍼 가득 참과 큐 실패의 잡아 두기(Q13), `offsets` 명령이 매번 새로 계산하기(Q4).
- 원본 제품의 상태·지표 타입 이름을 금지어 목록에 더할지는 Q17입니다.

## 8. 승인 지점

`docs/harness-guide.md` 13.4절 기준입니다.

1. **스펙 승인**: 상태를 `approved`로 바꾸기 전에는 테스트도 구현도 시작하지 않습니다. 사용자 위임에 따라 메인 세션이 9절의 질문을 권장안으로 정하고 변경 이력에 남깁니다.
2. **경계 계약 변경(새 형식)**: 상태 파일(4.2절), `status`·`offsets` 출력과 종료 코드(4.3·4.4절), 지표 텍스트(4.5절), 도움말(4.6절), 새 사유 6개(BR-1), 설정 키 `HealthCheckIntervalSec`(BR-4)가 새로 생깁니다. 사유 글자와 지표 이름은 포털 화면과 모니터링이 그대로 쓰므로 한 번 정하면 바꾸지 않습니다(FR-PORTAL-14).
3. **테스트 기대값 변경**: 없을 것으로 봅니다. 다만 `HealthCheckIntervalSec`를 모르는 키로 다루던 설정 시험(PORTAL-001 BR-3 관련)과 도움말 줄을 그대로 비교하는 시험이 있으면 기대값이 바뀝니다. 그 스펙의 시나리오와 변경 이력을 먼저 고칩니다(10절).
4. **안전 방향 — 사람 확인 권장**: 새 네트워크 수신 주소(루프백, 인증 없음, Q6), 30초마다 루프백 445 연결(5절), 상태 파일 권한을 폴더에 맡김(Q2). fail-open/closed 동작은 바뀌지 않습니다.
5. **clean-room 목록 변경**: 금지어 추가 여부(Q17).
6. **하네스 변경**: `tools/gates/AffectedTargets.ps1`에 `contracts/agent-health/` 매핑(네이티브 테스트 없음, C# `Purplex.Agent.Core.Tests`·`Purplex.Agent.Service.Tests`), `AGENTS.md` 계약 표와 Tests 표, `contracts/README.md`, `cross-boundary-contracts` Skill 표, `tools/integration/integration-tests.example.json`의 새 값 `health.metricsPort`(10절, Q16).
7. **새 NuGet 의존성**: 없습니다(Q7에서 대안 Kestrel을 고르면 생김).
8. **멈추는 관문 — 사람이 함**: 테스트 DC 시험(S-58~S-63). 개발 PC에서 서비스를 띄우거나 SMB 서비스를 멈추지 않습니다. `git commit`·`push`는 사용자가 요청할 때만 합니다.

## 9. 확인 필요 질문

각 질문에 권장안을 적었습니다. 위의 BR은 권장안으로 썼습니다.

- **Q1. `status` 명령은 실행 중인 서비스의 상태를 어떻게 얻을까요?** 권장: 서비스가 판정마다 상태 파일 `<ProgramData>\agent-status.json`을 쓰고 명령이 읽습니다(BR-28, BR-32). 이유는 셋입니다. ① 보안: 새로 여는 통로가 없습니다. Named Pipe는 권한(DACL)을 새로 정하고 서비스 안에 요청을 받는 서버를 두어야 하며, 잘못 열면 LSASS가 있는 DC에 새 공격 면이 생깁니다. ② 간단함: 명령은 파일 하나를 읽고, 서비스가 멈췄거나 죽었어도 마지막 상태와 그 시각을 보여 줄 수 있습니다(오래됨 경고). ③ 지표 HTTP를 읽는 방법은 Production 기본값이 `MetricsPort` 0이라 쓸 수 없고, 명령이 설정 파일을 읽지 않으므로 포트도 모릅니다. 대안: 로컬 Named Pipe로 서비스에 물어 지금 순간의 상태를 받습니다. 값이 최신이지만 서비스가 응답하지 않으면 아무것도 볼 수 없고, 파이프 권한·시간 제한·요청 형식을 새로 정해야 합니다.
- **Q2. 상태 파일의 권한을 따로 정할까요?** 권장: 정하지 않고 `<ProgramData>` 폴더 권한을 따릅니다(BR-29). 파일에 비밀이 없고, `rule-apply-history.json`과 `recent-events.jsonl`도 같은 방식이며, 폴더 권한은 Phase 8이 바로잡습니다. 관리자가 아닌 운영자도 `status`를 쓸 수 있습니다(AGT-001 BR-20의 취지). 대안: SYSTEM·Administrators만 모든 권한(상속 안 함)으로 만듭니다. 위조는 막지만 `status`에 관리자 권한이 필요하고 권한 코드와 시험이 늡니다.
- **Q3. `status`의 종료 코드와 오래됨 기준은?** 권장: running 0, fail·off·오래됨 1, 파일 문제·잘못된 사용 2(BR-35), 오래됨은 `intervalSec × 3` 초과(BR-34). 모니터링 스크립트가 0이 아니면 경고로 처리할 수 있고, 2는 지금 표의 "파일을 읽지 못함"과 뜻이 같습니다. 3배는 판정이 한두 번 늦어도 경고하지 않으려는 여유입니다. 대안: 출력만 하고 언제나 0(`injection`처럼). 스크립트가 글자를 해석해야 합니다.
- **Q4. `offsets`는 무엇을 보여 줄까요?** 권장: 실행할 때마다 서비스와 같은 방법으로 새로 계산합니다(BR-38). 서비스가 시작하지 못했거나 함수 위치를 못 구했을 때 원인을 찾는 진단 명령이기 때문입니다. 심볼 경로는 인수로 받고 없으면 기본값을 씁니다(BR-39, 명령은 설정 파일을 읽지 않음). 대안: 서비스가 계산한 결과를 상태 파일에 넣고 명령이 읽습니다. 빠르지만 서비스가 돌지 않으면 볼 수 없고 상태 파일에 진단 값이 섞입니다.
- **Q5. `offsets` 실패의 종료 코드는?** 권장: 1(BR-41). 지금 표에서 1은 "결과가 거부·실패"를 뜻하고(`validate` 거부), 출력은 `injection-error:`처럼 표준 출력 한 줄입니다. 대안: 새 종료 코드 5를 둡니다. 원인 구분은 분명하지만 종료 코드 표가 늘어납니다.
- **Q6. 지표 HTTP는 어디에서 받을까요?** 권장: 루프백(`localhost`, `127.0.0.1`)에서만 받습니다(BR-45). DC에 인증 없는 새 네트워크 주소를 여는 것은 보안 결정이고, Production 기본값은 이미 0(끔)이며, Local/Dev는 개발·시험용입니다. 원격 Prometheus가 읽어야 하면 같은 서버의 수집 프로그램이 대신 읽어 넘기거나, 별도 스펙으로 수신 주소 설정 키를 더합니다. 대안: 모든 주소(`http://+:<port>/`)에서 받습니다. 원격 Prometheus가 바로 읽지만 방화벽 규칙과 인증 없는 노출을 사람이 승인해야 합니다.
- **Q7. HTTP 수신을 무엇으로 만들까요?** 권장: .NET 기본 라이브러리의 `HttpListener`(Windows의 http.sys 사용)입니다. 새 패키지가 없고(MSI 크기와 공급망 그대로), 서비스는 LocalSystem이라 URL 예약(`netsh http add urlacl`)이 필요 없습니다. 개발 PC에서 일반 사용자로 돌리는 integration 시험은 `localhost` 접두어로 돌리고, 접근 거부가 나면 그 케이스를 실패로 보고해 사람이 확인합니다(연결 실패를 건너뜀으로 바꾸지 않음). 대안 1: `TcpListener`로 최소 HTTP를 직접 처리합니다. 권한 문제는 없지만 HTTP 해석을 직접 만들어야 합니다. 대안 2: ASP.NET Core Kestrel. 기능은 많지만 프레임워크 참조가 새로 생기고 배포가 커집니다.
- **Q8. 지표 값은 언제 계산할까요?** 권장: 판정 때 만든 상태 정보에서 꺼냅니다(BR-47). 요청이 처리 경로에 일을 더하지 않고(FR-HEALTH-05 "핵심 처리에 영향 없음"), 상태 파일·지표·`status`가 한 순간의 같은 값을 보여 줍니다. 값은 많아야 한 주기(30초) 늦습니다. 대안: 요청마다 새로 계산합니다. 값은 최신이지만 요청마다 WAL 폴더 파일 목록을 읽습니다.
- **Q9. `purplex_ldap_queue_pending`에는 무엇을 넣을까요?** 권장: LDAP 쪽의 메모리 큐 수 + WAL 쓰기 대기열 + WAL 못 보낸 수(BR-48). 두 채널 값을 더하면 포털 `pendingQueueCount`와 같아져 화면끼리 숫자가 맞습니다. 메모리 큐는 LDAP·RPC가 함께 쓰므로 이벤트의 채널로 나눠 셉니다. 대안: WAL 못 보낸 수만 넣습니다. 정상일 때 늘 0이라 "큐가 쌓이는지"를 보지 못합니다.
- **Q10. 상태 정보(HealthInfo)를 포털 `health` 응답에도 실을까요?** 권장: 싣지 않습니다(BR-26). FR-PORTAL-06이 `health` 필드 13개를 순서까지 정했고, 그 형식은 `contracts/portal-ws/`로 고정되어 있습니다. 상태 정보 전체는 상태 파일과 `status`로 봅니다. 대안: FR-PORTAL-14("포털은 모르는 필드를 무시")에 기대어 `health` 끝에 새 필드를 덧붙입니다. 포털 담당 확인과 예시 파일 변경이 필요합니다.
- **Q11. LSASS·445 검사는 어떻게, 언제 할까요?** 권장: LSASS는 프로세스 목록에서 `lsass.exe` 이름 찾기, 445는 `127.0.0.1:445` TCP 연결 2,000ms(BR-8·BR-9), 서비스 모드에서만, `ProtectionMode`와 관계없이(BR-10). 이름 찾기는 보호 프로세스인 LSASS를 열 필요가 없고, 루프백 연결은 방화벽 영향 없이 "SMB가 연결을 받는가"를 봅니다. 개발 PC 콘솔 실행에서 엉뚱한 사유가 켜지지 않게 서비스 모드로 제한합니다. 시험은 가짜 포트로 unit, 실제 프로세스 목록과 루프백 포트로 integration, 실제 SMB 중지는 DC `@manual`입니다. 대안: 445는 연결 대신 TCP 수신 목록(`GetExtendedTcpTable`)에서 445 LISTEN을 찾습니다. 연결을 만들지 않지만 "받는 중"과 "닿음"이 다를 수 있고 P/Invoke가 늡니다.
- **Q12. `LDAP queue failure`·`RPC queue failure`는 무엇을 뜻할까요?** PRD는 글자만 있습니다(PIPE-001 BR-38이 Phase 7로 넘김). 권장: WAL 묶음 쓰기 3번 실패(디스크 상한 포함)로 이벤트를 잃은 일(BR-13). 이것이 "큐(WAL)가 제 일을 못 함"이고, 다른 잃음은 이미 `failedCount`와 로그로 드러납니다. 대안: 모든 WAL 쪽 잃음(쓰기 대기열 가득 참 포함)으로 켭니다. 너무 큰 문서 하나에도 사유가 켜져 운영자가 혼란스러울 수 있습니다.
- **Q13. 버퍼 가득 참과 큐 실패를 판정 순간 값으로만 볼까요?** 권장: 판정 사이에 생긴 일을 잡아 두었다가 다음 판정에 한 번 보여 줍니다(BR-12~BR-14). 30초 안에 생겼다 사라진 일도 상태 파일과 포털에 한 주기 동안 보이고, 다음 주기에 저절로 꺼져 FR-HEALTH-06을 지킵니다. 대안: 판정 순간의 표시만 봅니다. 큐 실패는 "실패 중" 표시가 따로 없어 순간 값으로는 거의 보이지 않습니다.
- **Q14. `debugMode`는 무엇을 뜻할까요?** 권장: 에이전트 로그 수준이 `Debug`인지(BR-22). 포털이 `log_level_change`로 바꾸는 값이라 포털 화면과 맞습니다. 대안: LDAP 규칙의 `settings.debug`(DLL 상세 로그)입니다. 규칙 파일과 `ldap-hook.log`로 이미 확인할 수 있습니다.
- **Q15. 규칙 수·버전은 어느 문서의 값일까요?** 권장: 에이전트가 공유 메모리에 마지막으로 쓴 문서(BR-19). LDAP·RPC가 같은 기준이고, DLL이 적용했는지는 사유(5·7번 자리)가 따로 알려 줍니다. 대안: DLL 적용이 확인된 문서(LDAP은 적용 이력). RPC는 프로세스가 여럿이라 하나로 정하기 어렵습니다.
- **Q16. 예시 파일을 어디에 둘까요?** 권장: 새 폴더 `contracts/agent-health/` 하나에 상태 파일·`status` 출력·`offsets` 출력·지표 텍스트를 함께 둡니다(4.8절). 쓰는 쪽과 읽는 쪽이 모두 C# 에이전트라 하네스 매핑이 하나로 끝납니다(`contracts/event-wal/`과 같은 방식). 대안: `contracts/agent-status/`와 `contracts/metrics/`로 나눕니다. 매핑이 둘이 됩니다.
- **Q17. 원본 제품의 상태·지표 관련 이름을 금지어 목록에 더할까요?** 권장: 구현 전에 adapter-engineer가 원본 제품의 상태 수집·지표 노출·진단 명령 타입 이름을 모아 `tools/cleanroom/legacy-identifiers.txt`에 더합니다(PIPE-001 Q16, COLL-001 Q28과 같은 결정). 대안: 목록은 그대로 두고 리뷰로만 봅니다.
- **Q18. 포털 heartbeat·health의 `status`·`message`도 판정 결과를 쓸까요?** 권장: 지금처럼 보내는 순간의 사유 모음을 읽습니다(BR-27). 같은 모음과 같은 규칙(BR-2)이므로 원천은 하나이고, 이벤트로 켜지는 사유는 판정을 기다리지 않고 바로 포털에 보입니다. 판정 자리 6개만 판정 때 바뀝니다. 대안: 마지막 판정 결과를 보냅니다. 상태 파일과 늘 같지만 포털이 최대 30초 늦게 봅니다.
- **Q19. 상태 파일이 없을 때의 `status` 안내 문구를 바꿀까요?** (2026-12-02 리뷰 1회차) BR-5에 따라 두 안전 잠금이 모두 거절한 서비스는 실행 중이어도 상태 파일을 쓰지 않습니다. 지금 문구 `상태 파일이 없습니다: <경로>. 서비스가 실행 중인지 확인하세요`는 이때 운영자를 엉뚱한 곳으로 이끕니다. 서비스는 실행 중이기 때문입니다. 권장: `상태 파일이 없습니다: <경로>. 서비스가 실행 중이 아니거나, 이 호스트에서 판정을 하지 않는 실행 형태일 수 있습니다 (콘솔 실행, 안전 잠금이 두 보호를 모두 거절한 서비스). 에이전트 로그를 확인하세요`. 종료 코드 2는 그대로입니다. 대안: 문구를 그대로 두고 운영 문서에만 이 경우를 적습니다. 시험과 코드는 그대로지만 명령 출력만 보는 운영자는 원인을 놓칩니다. 바꾸면 함께 고칠 곳은 이 스펙 4.3절 표, `scenarios.md` S-43 예시 표, `docs/operations.md` "명령 출력과 종료 코드" 표, `purplex-agent/src/Purplex.Agent.Service/Commands/StatusCommand.cs`, `purplex-agent/tests/Purplex.Agent.Service.Tests/Commands/StatusCommandTests.cs`입니다. `contracts/agent-health/`의 예시 파일에는 이 문구가 없습니다.
- **Q20. 두 안전 잠금이 모두 거절한 서비스에서 지난 실행의 상태 파일을 어떻게 할까요?** (2026-12-02 리뷰 1회차) 이 서비스는 상태 파일을 쓰지 않으므로 지난 실행이 남긴 파일이 그대로 있습니다. 지난 실행이 정상으로 멈췄으면 파일은 `off`이고, `status`는 오래됨 경고 없이 `status: off`와 종료 코드 1을 보입니다(BR-34는 `off`를 오래됨으로 보지 않음). 운영자는 서비스가 멈췄다고 오해할 수 있습니다. 권장: 지금은 그대로 두고 운영 문서에 적습니다. 포털 heartbeat와 에이전트 로그가 거절 사유를 보여 주고, 파일을 지우는 동작을 새로 만들지 않아도 되기 때문입니다. 대안: 판정하지 않는 서비스가 시작할 때 남은 상태 파일을 지웁니다. 운영자가 옛 상태를 보지 않게 되지만 파일 지우기가 새로 생기고 Q19 문구가 꼭 필요해집니다.

## 10. 승인 뒤 함께 고칠 기준 문서 (PRD 반영 필요 목록)

이 스펙은 아래 문서를 고치지 않았습니다. 승인 뒤 메인 세션이 같은 변경에서 고치도록 맡깁니다.

| 문서·위치 | 지금 | 바꿀 내용 | 근거 |
| --- | --- | --- | --- |
| `docs/specs/README.md` | 접두어 9개, HEALTH-001 행 없음 | 접두어 `HEALTH`(상태 판정·지표·운영 명령) 추가, 표에 HEALTH-001 행 추가 | 이 스펙 |
| PRD FR-HEALTH-01 | 30초마다 수집·판정 | 판정 단계, 판정 자리와 이벤트 자리, 상태 파일 | BR-5~BR-7, BR-28 |
| PRD FR-HEALTH-02 | 사유 글자 목록 | 큐 실패 글자(`WAL에 쓰지 못했습니다 (<원인>)`)와 뜻, LDAP·RPC Queue full 글자 둘, 자리 18개 | BR-1, BR-12, BR-13 |
| PRD FR-HEALTH-03 | 필드 목록 | 상태 파일 필드 이름·순서·원천(4.2절), 포털 `health`에는 싣지 않음 | BR-15~BR-26 |
| PRD FR-HEALTH-05 | 포트와 지표 이름 | 루프백 주소, 지표 뜻, 판정 값 사용, 실패해도 계속 | BR-44~BR-50 |
| PRD FR-PIPE-04 | "상태 응답에 보여 주는 일은 Phase 7" | 잡아 두기와 글자 | BR-12 |
| PRD FR-INSTALL-13 | 명령 목록 | `status`·`offsets` 출력과 종료 코드, `offsets [<심볼 경로>]` | BR-32~BR-43 |
| PRD 5.9절 설정 표 | `HealthCheckIntervalSec`는 "쓰는 단계에서 더함" | 허용 1~3600, Phase 7a가 읽음 | BR-4 |
| PRD D-41 | "Phase 7 전까지 상태 사유와 함수 위치 결과는 로그로만" | Phase 7a에서 상태 파일·`status`·`offsets`로 봄 | 목표 4·5 |
| `docs/operations.md` | "상태 사유" 절이 `status`는 Phase 7이라 적음, 설정 표에 `MetricsPort`는 "포트는 열지 않음", `HealthCheckIntervalSec`는 모르는 키 | 새 절 "상태 판정과 상태 파일", "`status`·`offsets` 명령", "Prometheus 지표", 사유 18자리 표, 명령 출력·종료 코드 표에 두 명령 행, 설정 표 갱신, 로그 H1~H7 | 3장, 4장 |
| `docs/e2e-test-scenario.md` | `offsets` 명령은 Phase 7에서 생긴다고 적음(LDAP-002/S-72) | S-58~S-63 행 추가 | BR-55 |
| `contracts/agent-health/`, `contracts/README.md` | 없음 | 예시 파일(4.8절), 폴더 설명 행 | BR-56 |
| `AGENTS.md` 계약 표·Tests 표, `cross-boundary-contracts` Skill | 없음 | 상태 파일·지표 행, `contracts/agent-health/` 매핑 | 8절 6항 |
| `tools/gates/AffectedTargets.ps1`, `tools/tests/Test-RunGates.ps1` | 모르는 계약 종류는 네이티브 전부 | `contracts/agent-health/`는 네이티브 없음, `Purplex.Agent.Core.Tests`·`Purplex.Agent.Service.Tests` | 8절 6항 |
| `tools/integration/integration-tests.example.json` | 없음 | `health.metricsPort`(예: `"19101"`) | BR-54 |
| `docs/glossary.md` | 없음 | 상태 사유, 상태 파일, 판정 | 2장 |

## 변경 이력

| 날짜 | 변경 | 사유 |
| --- | --- | --- |
| 2026-12-01 | 초안 작성(draft). 현재 코드 조사(사유 자리 12개가 PRD 순서와 맞고 6개가 빠짐), BR-1~BR-56, AC-1~AC-24, 시나리오 S-01~S-63, 확인 질문 Q1~Q18 | 사용자 요청 "prd의 phase 7 구현을 시작해줘", `artifacts/00-input.md`(Phase 7을 7a HEALTH-001과 7b LOG-001로 나눔) |
| 2026-12-01 | 승인(approved). 확인 질문 Q1~Q18을 모두 권장안으로 결정: Q1 상태 파일 `<ProgramData>\agent-status.json`(Named Pipe 없음), Q2 폴더 권한 상속, Q3 종료 코드 0/1/2·오래됨 `intervalSec×3`, Q4 `offsets`는 실행마다 새로 계산·심볼 경로 인수, Q5 실패 종료 코드 1, Q6 지표는 루프백에서만, Q7 `HttpListener`(새 패키지 없음), Q8 판정 결과 값 사용, Q9 채널별 pending = 메모리 큐 몫 + WAL 쓰기 대기열 + WAL 못 보낸 수, Q10 포털 `health`에 싣지 않음, Q11 `lsass.exe` 이름 찾기·`127.0.0.1:445` 2,000ms·서비스 모드만, Q12 queue failure는 WAL 묶음 쓰기 3번 실패 잃음, Q13 판정 사이 일을 잡아 다음 판정에 한 번, Q14 `debugMode`는 에이전트 로그 수준 Debug, Q15 공유 메모리에 마지막으로 쓴 문서, Q16 `contracts/agent-health/` 한 폴더, Q17 구현 전 금지어 추가, Q18 포털은 보내는 순간의 사유 모음. 사람 확인 권장으로 남김: Q6 루프백 전용(원격 Prometheus는 별도 스펙), Q11 30초마다 루프백 445 연결, Q2 상태 파일 권한 | 사용자 위임(2026-11-04)에 따라 메인 세션이 결정. 근거는 9절 각 질문의 권장 이유(보안상 새 통로·원격 노출을 만들지 않음, 새 의존성 없음, 기존 포털 계약 유지) |
| 2026-12-02 | 리뷰 1회차 반영(상태 approved 유지). BR-5: 판정은 서비스 모드 호스트(Windows 서비스이고 두 안전 잠금 중 하나 이상이 허락)에서만 돌고, 콘솔 호스트와 두 잠금이 모두 거절한 서비스는 판정·상태 파일·`off` 쓰기·지표 주소가 없음. BR-10을 판정 한 번의 안전장치로 다시 씀(S-14 그대로). BR-44·BR-45를 서비스 모드 호스트로 한정하고, BR-45에 "다른 컴퓨터의 요청에는 `Host` 머리글을 바꿔도 지표를 답하지 않음"을 풀어 씀. BR-31을 실제 멈춤 순서(포털·보호 경로·Collector 전송·내장 필터 → 판정 작업·지표 주소 → `off` 쓰기 → 이벤트 로그 복사)로 고치고, 멈추는 동안 판정이 한 번 더 돌 수 있음을 적음. AC-4·AC-7 문장, 4.3절 설명 한 줄, Q19(파일 없음 안내 문구)·Q20(거절된 서비스에 남은 상태 파일) 추가. S-63에 다른 컴퓨터에서 `Host: localhost`로 속인 요청 확인을 더함(`docs/e2e-test-scenario.md` 같은 행). 같은 내용으로 `docs/operations.md`와 PRD FR-HEALTH-01·05, 5.9절 `MetricsPort` 행을 고침. 시험 기대값과 문구는 바꾸지 않음 | `artifacts/final/review-report.md` Major 2(판정 범위가 코드와 다름) → 메인 세션 결정 (나): 판정 부품이 서비스 모드 호스트에만 있음. Minor 6(멈춤 순서) → 메인 세션 결정: 실제 구현 순서가 맞음, RPC-004/S-25 때문에 판정을 맨 먼저 멈출 수 없음. Major 1(지표 원격 접근)의 S-63 보강 |
| 2026-12-08 | PORTAL-004 승인 반영: BR-1에 경고 자리를 더해 19개, BR-2·4.2절·BR-35에 상태 `warn`, BR-19에 같은 문서의 다시 쓰기는 배포 시각을 바꾸지 않음. 시나리오 S-01을 19개로 고침. S-03의 기대값은 그대로 | PORTAL-004 10절(바뀌는 기존 규칙·시나리오) |
| 2026-12-09 | 상태 사유 자리 20개로 고침(AGT-002 BR-19의 `LDAP group SID not resolved` 경고 자리) | AGT-002 승인 |
| 2026-12-18 | BR-36을 형식 버전 1만 허용하도록 고침. 0·음수도 종료 코드 2로 거부하며 S-43에 예시를 추가 | 사용자 승인: PRD·구현 대조 검토의 권장안 반영 |
