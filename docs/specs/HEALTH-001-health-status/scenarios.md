# HEALTH-001 시나리오

이 문서는 스펙의 동작을 테스트할 수 있는 예로 적습니다. 처음 보는 개발자도 읽을 수 있게 씁니다(`docs/dev/writing-guide.md` 5.2절).

- 시나리오마다 첫 줄 태그에 ID 하나, 검증 수준 하나, 언어를 적습니다. 수준은 `@unit`(코드 한 덩어리), `@feature`(실제 Core와 어댑터를 조립하고 외부 경계만 가짜로 바꿈), `@integration`(외부 시스템 하나와 연동), `@manual`(사람이 테스트 DC에서 시험)입니다. 언어는 모두 `@csharp`입니다. 이 스펙은 네이티브 코드를 바꾸지 않습니다.
- `@unit`·`@feature`는 unit 등급이라 빌드 단계에서 돕니다. 상태 파일과 WAL 세그먼트는 임시 폴더에 씁니다(BR-53). `@integration`은 `tools/run-integration-tests.ps1`이 돌립니다(BR-54). `@manual`은 `docs/e2e-test-scenario.md`에 같은 ID의 행을 둡니다(BR-55).
- 각 시나리오 위의 `# 위치:` 주석은 테스트를 둘 곳의 제안입니다. 파일 이름은 담당 Agent가 정해도 됩니다. 프로젝트는 스펙 7절 표를 따릅니다.
- When은 하나만 쓰고, Then에는 확인할 수 있는 결과만 씁니다.
- "판정"은 스펙 2장의 상태 점검 한 번입니다. 시간은 가짜 시계로 옮깁니다. "0초"는 시나리오가 시작한 시각입니다.
- 별도 말이 없으면 에이전트 ID는 `DC01`, 서비스 시작 시각은 `2026-12-01T08:00:00Z`, `HealthCheckIntervalSec`는 30, `ProtectionMode`는 `Both`, 실행 형태는 Windows 서비스입니다. 가짜 프로세스 목록에는 `lsass.exe`가 있고, 가짜 445 연결은 성공합니다.

| 수준·언어 | 등급 | 수 | 시나리오 |
| --- | --- | --- | --- |
| `@unit @csharp` | unit | 49 | S-01~S-06, S-08~S-14, S-17~S-22, S-24~S-32, S-34~S-36, S-38~S-53, S-56, S-57 |
| `@feature @csharp` | unit | 5 | S-07, S-23, S-33, S-37, S-54 |
| `@integration @csharp` | integration | 3 | S-15, S-16, S-55 |
| `@manual @csharp` | 등급 밖 | 6 | S-58~S-63 |
| 합계 | | 63 | |

## 1. 상태 사유의 자리와 순서

이 절은 사유 자리 20개가 PRD 순서로 이어 붙는지, 새 사유 6개의 글자가 정확한지, 상태와 메시지를 만드는 규칙이 하나인지 확인합니다. 근거는 BR-1~BR-3입니다.

```gherkin
Feature: 운영자는 상태 사유를 늘 같은 순서와 글자로 본다

  # 위치: Purplex.Agent.Core.Tests(Applying/StatusReasonsOrderTests.cs)
  @HEALTH-001/S-01 @unit @csharp
  Scenario: 자리 20개에 사유를 거꾸로 넣어도 PRD 순서로 이어 붙는다
    Given 사유 모음이 비어 있다
    When 마지막 자리부터 1번 자리까지 거꾸로 차례로 사유 "R19"부터 "R01"을 넣는다
    Then 사유 목록은 "R01", "R02", … "R19" 순서다
    And 1번은 LSASS 없음, 2번은 445 포트, 6번은 LDAP 규칙 적용 경고, 13·14번은 LDAP·RPC 큐 실패, 16·17번은 LDAP·RPC 버퍼 가득 참 자리다

  # 위치: Purplex.Agent.Core.Tests(Health/HealthReasonTextTests.cs)
  @HEALTH-001/S-02 @unit @csharp
  Scenario Outline: 새 사유 여섯 개의 글자는 스펙 표와 같다
    Given 판정 입력이 "<case>"이다
    When 판정이 사유를 정한다
    Then 자리 "<slot>"의 사유 글자는 "<text>"이다
    Examples:
      | case                                | slot              | text                                                          |
      | 프로세스 목록에 lsass.exe 없음      | LSASS 없음        | AD server down: LSASS process not found                       |
      | 445 연결 거부                       | 445 포트          | AD server down: port 445 unreachable                          |
      | LDAP WAL 묶음 3번 실패(IOException) | LDAP 큐 실패      | LDAP queue failure: WAL에 쓰지 못했습니다 (IOException)        |
      | RPC WAL 묶음 3번 실패(디스크 상한)  | RPC 큐 실패       | RPC queue failure: WAL에 쓰지 못했습니다 (디스크 사용률 상한)  |
      | LDAP 수신 버퍼 가득 참              | LDAP 버퍼 가득 참 | Queue full 상태로 데이터 전송 불가                             |
      | RPC 수신 버퍼 가득 참               | RPC 버퍼 가득 참  | RPC Queue full 상태로 데이터 전송 불가                         |

  # 위치: Purplex.Agent.Core.Tests(Health/HealthStatusRuleTests.cs)
  @HEALTH-001/S-03 @unit @csharp
  Scenario Outline: 사유 목록으로 상태와 메시지를 만든다
    Given 사유 목록이 <reasons>이다
    When 상태와 메시지를 만든다
    Then 상태는 "<status>"이고 메시지는 "<message>"이다
    Examples:
      | reasons                                                                   | status  | message                                                              |
      | 비어 있음                                                                 | running |                                                                      |
      | "Collector disconnected: WebSocket" 하나                                  | fail    | Collector disconnected: WebSocket                                    |
      | "Collector disconnected: WebSocket", "Queue full 상태로 데이터 전송 불가" | fail    | Collector disconnected: WebSocket; Queue full 상태로 데이터 전송 불가 |
```

## 2. 판정 주기와 설정 키

이 절은 `HealthCheckIntervalSec`를 읽고 검증하는지, 판정이 시작 직후와 주기마다 도는지, 한 단계의 예외가 다음 판정을 막지 않는지 확인합니다. 근거는 BR-4~BR-6입니다.

```gherkin
Feature: 에이전트는 정해진 주기마다 스스로 상태를 점검한다

  # 위치: Purplex.Agent.Core.Tests(Settings/HealthSettingTests.cs)
  @HEALTH-001/S-04 @unit @csharp
  Scenario Outline: 판정 주기 값을 받는다
    Given 설정 Agent:HealthCheckIntervalSec가 "<value>"이다
    When 설정을 읽는다
    Then 판정 주기는 <seconds>초다
    Examples:
      | value  | seconds |
      | (없음) | 30      |
      | 1      | 1       |
      | 3600   | 3600    |

  # 위치: Purplex.Agent.Core.Tests(Settings/HealthSettingTests.cs)
  @HEALTH-001/S-05 @unit @csharp
  Scenario Outline: 허용 밖의 판정 주기는 설정 오류다
    Given 설정 Agent:HealthCheckIntervalSec가 "<value>"이다
    When 설정을 읽는다
    Then 설정 오류 "설정 오류: Agent:HealthCheckIntervalSec 값 '<value>'이(가) 올바르지 않습니다 (허용: 1~3600)"가 나온다
    Examples:
      | value |
      | 0     |
      | 3601  |
      | -5    |
      | abc   |

  # 위치: Purplex.Agent.Core.Tests(Settings/UnknownKeyFinderTests.cs)
  @HEALTH-001/S-06 @unit @csharp
  Scenario: 판정 주기 키는 더 이상 모르는 키가 아니다
    Given 설정 파일에 Agent:HealthCheckIntervalSec 60과 Agent:RestHeartbeatIntervalSec 5가 있다
    When 모르는 키를 찾는다
    Then 모르는 키는 RestHeartbeatIntervalSec 하나뿐이다

  # 위치: Purplex.Agent.Service.Tests(Features/HealthCheckFeature.cs)
  @HEALTH-001/S-07 @feature @csharp
  Scenario: 판정은 시작 직후 한 번, 그 뒤 30초마다 한다
    Given 판정 작업과 임시 폴더의 상태 파일 쓰기를 조립했고, 주입은 끝나지 않은 채 멈춰 있다
    When 호스트를 시작하고 가짜 시계를 60초 옮긴다
    Then 상태 파일은 세 번 쓰였고 timestamp는 차례로 08:00:00Z, 08:00:30Z, 08:01:00Z다
    And 판정은 주입이 끝나기를 기다리지 않았다

  # 위치: Purplex.Agent.Core.Tests(Health/HealthCheckRoundTests.cs)
  @HEALTH-001/S-08 @unit @csharp
  Scenario: 판정 한 단계의 예외는 오류 로그만 남기고 다음 판정을 막지 않는다
    Given 상태 정보를 만드는 단계가 0초·30초·60초 판정에서 InvalidOperationException을 던지고 90초 판정부터는 정상이다
    When 0초, 30초, 60초, 90초에 판정한다
    Then 오류 로그 "상태 판정 중 오류가 났습니다: InvalidOperationException"은 0초와 60초에 한 줄씩, 모두 두 줄이다
    And 0초·30초·60초 판정은 상태 파일을 쓰지 않았고 90초 판정은 썼다
```

## 3. LSASS 검사와 445 검사

이 절은 두 검사의 결과가 사유로 켜지고 꺼지는지, 검사를 하지 못하면 사유를 바꾸지 않는지, 콘솔 실행에서는 검사하지 않는지 확인합니다. 근거는 BR-8~BR-11입니다.

```gherkin
Feature: 에이전트는 AD 서버가 살아 있는지 스스로 본다

  # 위치: Purplex.Agent.Core.Tests(Health/LsassCheckTests.cs)
  @HEALTH-001/S-09 @unit @csharp
  Scenario Outline: 프로세스 목록에서 lsass.exe를 이름으로 찾는다
    Given 가짜 프로세스 목록이 <names>이다
    When 판정한다
    Then LSASS 없음 자리는 <state>이다
    Examples:
      | names                     | state                                            |
      | "System", "lsass.exe"     | 꺼짐                                             |
      | "System", "LSASS.EXE"     | 꺼짐                                             |
      | "System", "services.exe"  | "AD server down: LSASS process not found"로 켜짐 |
      | "System", "lsass.exe.bak" | "AD server down: LSASS process not found"로 켜짐 |

  # 위치: Purplex.Agent.Core.Tests(Health/LsassCheckTests.cs)
  @HEALTH-001/S-10 @unit @csharp
  Scenario: LSASS가 다시 보이면 다음 판정에서 사유가 꺼진다
    Given 0초 판정에서 프로세스 목록에 lsass.exe가 없어 LSASS 없음 사유가 켜졌다
    When 프로세스 목록에 lsass.exe가 다시 생긴 뒤 30초 판정을 한다
    Then LSASS 없음 자리는 꺼졌고 상태는 running이다
    And 정보 로그 "상태 사유 해제: AD server down: LSASS process not found"가 한 줄 있다

  # 위치: Purplex.Agent.Core.Tests(Health/LsassCheckTests.cs)
  @HEALTH-001/S-11 @unit @csharp
  Scenario: 프로세스 목록을 읽지 못하면 사유를 그대로 두고 경고를 한 번만 남긴다
    Given 0초 판정에서 LSASS 없음 사유가 켜졌고, 그 뒤 가짜 프로세스 목록이 오류 코드 5를 돌려준다
    When 30초와 60초에 판정한다
    Then LSASS 없음 사유는 그대로 켜져 있다
    And 경고 "상태 검사를 하지 못했습니다 (LSASS): 오류 5"는 한 줄뿐이다

  # 위치: Purplex.Agent.Core.Tests(Health/Port445CheckTests.cs)
  @HEALTH-001/S-12 @unit @csharp
  Scenario Outline: 445 연결 결과로 사유를 켜고 끈다
    Given 0초 판정 뒤 445 포트 사유가 "<before>"이고, 가짜 445 연결의 결과가 "<result>"이다
    When 30초에 판정한다
    Then 445 포트 자리는 <after>이다
    Examples:
      | before | result                 | after                                          |
      | 꺼짐   | 연결됨                 | 꺼짐                                           |
      | 꺼짐   | 연결 거부              | "AD server down: port 445 unreachable"로 켜짐 |
      | 꺼짐   | 2,000ms 안에 응답 없음 | "AD server down: port 445 unreachable"로 켜짐 |
      | 켜짐   | 연결됨                 | 꺼짐                                           |

  # 위치: Purplex.Agent.Core.Tests(Health/Port445CheckTests.cs)
  @HEALTH-001/S-13 @unit @csharp
  Scenario: 소켓 오류가 아닌 예외면 445 사유를 그대로 두고 경고를 남긴다
    Given 445 포트 사유가 꺼져 있고, 가짜 445 연결이 NotSupportedException을 던진다
    When 판정한다
    Then 445 포트 자리는 꺼진 그대로다
    And 경고 "상태 검사를 하지 못했습니다 (445): NotSupportedException"이 한 줄 있다

  # 위치: Purplex.Agent.Core.Tests(Health/HealthCheckRoundTests.cs)
  @HEALTH-001/S-14 @unit @csharp
  Scenario: 콘솔 호스트에서는 LSASS·445 검사를 하지 않는다
    Given 실행 형태가 콘솔 호스트이고, 가짜 프로세스 목록에 lsass.exe가 없고, 가짜 445 연결은 거부한다
    When 판정한다
    Then 가짜 프로세스 목록과 가짜 445 연결은 한 번도 불리지 않았다
    And LSASS 없음과 445 포트 자리는 꺼져 있다

  # 위치: Purplex.Agent.Integration.Tests(Health/LsassCheckIntegrationTests.cs)
  @HEALTH-001/S-15 @integration @csharp
  Scenario: 실제 프로세스 목록에서 lsass.exe를 찾는다
    Given 이 컴퓨터의 실제 프로세스 목록 읽기를 쓴다(외부 시스템: Windows 프로세스 목록)
    When LSASS 검사를 한다
    Then LSASS 없음 자리는 꺼져 있고 경고 H6은 없다

  # 위치: Purplex.Agent.Integration.Tests(Health/PortCheckIntegrationTests.cs)
  @HEALTH-001/S-16 @integration @csharp
  Scenario: 실제 TCP 연결로 열린 루프백 포트와 닫힌 포트를 구분한다
    Given 시험이 127.0.0.1의 빈 포트에 TCP 수신을 열었고, 또 다른 빈 포트는 닫혀 있다(외부 시스템: Windows TCP)
    When 445 검사와 같은 연결 코드로 두 포트를 차례로 확인한다
    Then 열린 포트는 "닿음", 닫힌 포트는 "닿지 않음"이다
    And 닫힌 포트의 확인은 2,500ms 안에 끝난다
```

## 4. 버퍼 가득 참과 큐 실패

이 절은 버퍼 가득 참과 WAL 쓰기 실패가 판정 사이에 생겨도 다음 판정에 한 번 보이고, 다시 생기지 않으면 꺼지는지, 큐 실패가 아닌 잃음은 사유를 켜지 않는지 확인합니다. 근거는 BR-12~BR-14입니다.

```gherkin
Feature: 운영자는 이벤트가 버려지는 순간을 놓치지 않는다

  # 위치: Purplex.Agent.Core.Tests(Health/QueueFullLatchTests.cs)
  @HEALTH-001/S-17 @unit @csharp
  Scenario Outline: 판정 순간 가득 찬 버퍼는 채널별 글자로 사유를 켠다
    Given 판정 순간 LDAP 버퍼 가득 참은 <ldap>, RPC 버퍼 가득 참은 <rpc>이다
    When 판정한다
    Then 사유 목록의 버퍼 가득 참 사유는 <reasons>이다
    Examples:
      | ldap | rpc  | reasons                                                                        |
      | 켜짐 | 꺼짐 | "Queue full 상태로 데이터 전송 불가"                                            |
      | 꺼짐 | 켜짐 | "RPC Queue full 상태로 데이터 전송 불가"                                        |
      | 켜짐 | 켜짐 | "Queue full 상태로 데이터 전송 불가", "RPC Queue full 상태로 데이터 전송 불가" |
      | 꺼짐 | 꺼짐 | 없음                                                                            |

  # 위치: Purplex.Agent.Core.Tests(Health/QueueFullLatchTests.cs)
  @HEALTH-001/S-18 @unit @csharp
  Scenario: 두 판정 사이에 잠깐 가득 찼던 버퍼는 다음 판정에 한 번 보인다
    Given 0초에 판정했고, LDAP 버퍼가 10초에 가득 찼다가 12초에 용량의 90% 아래로 내려갔다
    When 30초와 60초에 판정한다
    Then 30초 판정 뒤 사유 목록에 "Queue full 상태로 데이터 전송 불가"가 있다
    And 60초 판정 뒤에는 그 사유가 없다

  # 위치: Purplex.Agent.Core.Tests(Health/QueueFullLatchTests.cs)
  @HEALTH-001/S-19 @unit @csharp
  Scenario: 켜지지 않은 보호의 버퍼는 보지 않는다
    Given ProtectionMode가 Ldap이라 RPC 수신 버퍼가 없다
    When 판정한다
    Then RPC 버퍼 가득 참 자리는 꺼져 있고 판정은 예외 없이 끝난다

  # 위치: Purplex.Agent.Core.Tests(Health/QueueFailureLatchTests.cs)
  @HEALTH-001/S-20 @unit @csharp
  Scenario Outline: WAL 묶음 쓰기가 3번 실패하면 그 채널의 큐 실패 사유가 켜진다
    Given 0초에 판정했고, 그 뒤 30초 전까지 <failures>
    When 30초에 판정한다
    Then 사유 목록의 큐 실패 사유는 <reasons>이다
    Examples:
      | failures                                                             | reasons                                                                  |
      | LDAP 묶음이 IOException으로 3번 실패했다                             | "LDAP queue failure: WAL에 쓰지 못했습니다 (IOException)"                 |
      | LDAP 묶음이 5초에 IOException, 20초에 디스크 상한으로 3번씩 실패했다 | "LDAP queue failure: WAL에 쓰지 못했습니다 (디스크 사용률 상한)"          |
      | RPC 묶음이 UnauthorizedAccessException으로 3번 실패했다              | "RPC queue failure: WAL에 쓰지 못했습니다 (UnauthorizedAccessException)" |
      | LDAP 묶음이 2번 실패한 뒤 3번째에 성공했다                           | 없음                                                                     |

  # 위치: Purplex.Agent.Core.Tests(Health/QueueFailureLatchTests.cs)
  @HEALTH-001/S-21 @unit @csharp
  Scenario Outline: 쓰기 실패가 아닌 잃음은 큐 실패 사유를 켜지 않는다
    Given 0초에 판정했고, 그 뒤 LDAP 채널에서 "<loss>"로 이벤트를 잃었다
    When 30초에 판정한다
    Then LDAP 큐 실패 자리는 꺼져 있다
    Examples:
      | loss                 |
      | 쓰기 대기열 가득 참  |
      | 너무 큰 문서         |
      | WAL에서 읽을 수 없음 |
      | 멈출 때 옮기지 못함  |

  # 위치: Purplex.Agent.Core.Tests(Health/QueueFailureLatchTests.cs)
  @HEALTH-001/S-22 @unit @csharp
  Scenario: 다음 주기에 실패가 없으면 큐 실패 사유가 꺼진다
    Given 30초 판정에서 "LDAP queue failure: WAL에 쓰지 못했습니다 (IOException)"이 켜졌다
    When 30초부터 60초 사이에 WAL 쓰기 실패 없이 60초에 판정한다
    Then LDAP 큐 실패 자리는 꺼졌다
    And 정보 로그 "상태 사유 해제: LDAP queue failure: WAL에 쓰지 못했습니다 (IOException)"이 한 줄 있다

  # 위치: Purplex.Agent.Service.Tests(Features/HealthCheckFeature.cs)
  @HEALTH-001/S-23 @feature @csharp
  Scenario: 판정이 켠 사유가 다음 포털 heartbeat에 보인다
    Given 판정 작업, 사유 모음, 가짜 포털 세션을 조립했고, LDAP 수신 버퍼가 가득 차 있다
    When 30초 판정 뒤 heartbeat 차례가 온다
    Then 가짜 포털 세션이 받은 heartbeat의 status는 "fail", message는 "Queue full 상태로 데이터 전송 불가"다
    And heartbeat payload의 필드는 status, startedAt, message, eventsSecond, eventsMinute, eventsHour, acceptedPerDay, failedCountHour, pendingQueueCount 아홉 개 그대로다
```

## 5. 상태 정보(HealthInfo)

이 절은 상태 파일의 필드와 바이트가 4.2절과 예시 파일대로인지, 숫자와 연결 여부의 원천이 맞는지 확인합니다. 근거는 BR-15~BR-25, 4.2절입니다.

```gherkin
Feature: 운영자는 상태 파일 하나로 에이전트의 지금 상태를 본다

  # 위치: Purplex.Agent.Core.Tests(Health/HealthInfoDocumentTests.cs)
  @HEALTH-001/S-24 @unit @csharp
  Scenario: 사유가 없는 상태 정보는 예시 파일과 바이트가 같다
    Given contracts/agent-health/agent-status-running.json과 같은 값의 상태 정보
    When 상태 파일 바이트를 만든다
    Then 만든 바이트는 contracts/agent-health/agent-status-running.json과 같다
    And 키는 formatVersion부터 rpcMissingCount까지 34개이고 4.2절 순서다

  # 위치: Purplex.Agent.Core.Tests(Health/HealthInfoDocumentTests.cs)
  @HEALTH-001/S-25 @unit @csharp
  Scenario: 사유가 있는 상태 정보는 한글을 그대로 쓰고 예시 파일과 바이트가 같다
    Given 스펙 4.2절 예의 상태 정보(사유 두 개, rpcRuleVersion "", cpuUsage 0.42)
    When 상태 파일 바이트를 만든다
    Then 만든 바이트는 contracts/agent-health/agent-status-fail.json과 같다
    And 바이트 안에 "\u"로 바꾼 한글이 없다

  # 위치: Purplex.Agent.Core.Tests(Health/HealthInfoBuilderTests.cs)
  @HEALTH-001/S-26 @unit @csharp
  Scenario: 숫자 필드는 포털 heartbeat와 같은 원천으로 센다
    Given 서비스 시작부터 일반 이벤트 5,400개를 처리했고 그중 10개가 차단이며, 같은 순간의 포털 숫자는 eventsSecond 3, eventsMinute 120, eventsHour 5400, acceptedPerDay 5400, failedCountHour 7, pendingQueueCount 12다
    When 09:00:30Z에 상태 정보를 만든다
    Then 다섯 숫자와 pendingQueueCount는 포털 숫자와 같다
    And totalProcessed는 5400, blockedCount는 10, allowedCount는 5390이다
    And uptimeSec는 3630이다

  # 위치: Purplex.Agent.Core.Tests(Events/RpcThrottleCountTests.cs)
  @HEALTH-001/S-27 @unit @csharp
  Scenario: RPC 처리 수는 처리량 제한을 통과한 이벤트만 센다
    Given MaxEventsPerSecond가 2이다
    When 같은 1초 안에 RPC 일반 이벤트 5개를 처리 단계에 넣는다
    Then RPC 처리 수는 2 늘고 잃은 수는 3 늘었다
    And 상태 정보의 totalProcessed도 2 늘었다

  # 위치: Purplex.Agent.Core.Tests(Health/HealthInfoBuilderTests.cs)
  @HEALTH-001/S-28 @unit @csharp
  Scenario Outline: WAL 크기는 두 폴더의 세그먼트 크기 합을 MB로 적는다
    Given LDAP WAL 폴더의 세그먼트 크기 합이 <ldap>바이트, RPC WAL 폴더의 세그먼트 크기 합이 <rpc>바이트다
    When 상태 정보를 만든다
    Then queueSizeMb는 <mb>이다
    Examples:
      | ldap      | rpc       | mb   |
      | 3145728   | 524288    | 3.5  |
      | 0         | 0         | 0    |
      | 1048577   | 0         | 1    |
      | 5243      | 0         | 0.01 |
      | 5242      | 0         | 0    |
      | 폴더 없음 | 폴더 없음 | 0    |

  # 위치: Purplex.Agent.Core.Tests(Health/HealthInfoBuilderTests.cs)
  @HEALTH-001/S-29 @unit @csharp
  Scenario Outline: 규칙 수·버전은 공유 메모리에 마지막으로 쓴 문서의 값이다
    Given ProtectionMode가 <mode>이고, LDAP 공유 메모리에 마지막으로 쓴 문서는 규칙 4개·버전 "2026.11.02-1"(08:00:05Z), RPC는 규칙 2개·버전 없음(08:00:03Z)이다
    When 상태 정보를 만든다
    Then ldapRuleCount <lc>, ldapRuleVersion "<lv>", rpcRuleCount <rc>, rpcRuleVersion "<rv>", lastRuleDeployedAt "<at>"이다
    Examples:
      | mode | lc | lv           | rc | rv | at                   |
      | Both | 4  | 2026.11.02-1 | 2  |    | 2026-12-01T08:00:05Z |
      | Ldap | 4  | 2026.11.02-1 | 0  |    | 2026-12-01T08:00:05Z |
      | Rpc  | 0  |              | 2  |    | 2026-12-01T08:00:03Z |

  # 위치: Purplex.Agent.Core.Tests(Health/HealthInfoBuilderTests.cs)
  @HEALTH-001/S-30 @unit @csharp
  Scenario Outline: 연결 여부 세 가지
    Given <given>
    When 상태 정보를 만든다
    Then <field>는 <value>이다
    Examples:
      | given                                                         | field           | value |
      | LDAP DLL이 protection_added를 알렸고 그 뒤 해제나 끊김이 없다 | dllInjected     | true  |
      | LDAP DLL이 protection_added 뒤 protection_removed를 알렸다    | dllInjected     | false |
      | ProtectionMode가 Rpc다                                        | dllInjected     | false |
      | LDAP·RPC Collector 자리가 모두 꺼져 있다                      | grpcConnected   | true  |
      | RPC Collector 자리가 켜져 있다                                | grpcConnected   | false |
      | 포털 WebSocket이 열려 있고 handshake를 마쳤다                 | portalConnected | true  |
      | 포털 연결이 끊겨 다시 연결을 기다린다                         | portalConnected | false |

  # 위치: Purplex.Agent.Core.Tests(Health/HealthInfoBuilderTests.cs)
  @HEALTH-001/S-31 @unit @csharp
  Scenario Outline: RPC 주입 수는 마지막 조사 결과다
    Given <probe>
    When 상태 정보를 만든다
    Then rpcInjectedCount는 <injected>, rpcMissingCount는 <missing>이다
    Examples:
      | probe                                        | injected | missing |
      | 마지막 조사가 injected 18개, missing 2개였다 | 18       | 2       |
      | 마지막 조사가 프로세스 목록을 읽지 못했다    | 0        | 0       |
      | 아직 조사를 한 번도 하지 않았다              | 0        | 0       |

  # 위치: Purplex.Agent.Core.Tests(Health/HealthInfoBuilderTests.cs)
  @HEALTH-001/S-32 @unit @csharp
  Scenario: 디버그 모드는 지금 로그 수준을 따른다
    Given 시작 때 로그 수준은 Information이고, 포털 log_level_change로 DEBUG로 바꿨다
    When 바꾸기 전과 바꾼 뒤에 상태 정보를 하나씩 만든다
    Then debugMode는 바꾸기 전 false, 바꾼 뒤 true다
```

## 6. 포털과 같은 규칙

이 절은 포털 응답과 상태 파일이 같은 사유 모음과 같은 규칙에서 나오는지, 포털 응답의 형식은 그대로인지 확인합니다. 근거는 BR-2, BR-26, BR-27입니다.

```gherkin
Feature: 포털과 상태 파일은 같은 상태를 말한다

  # 위치: Purplex.Agent.Service.Tests(Features/HealthCheckFeature.cs)
  @HEALTH-001/S-33 @feature @csharp
  Scenario: 사유가 바뀌지 않은 순간에는 포털 heartbeat와 상태 파일의 상태·메시지가 같다
    Given 포털 연결 사유와 RPC 주입 빠짐 사유가 켜져 있고, 판정 작업과 가짜 포털 세션을 조립했다
    When 30초에 판정하고 같은 순간 heartbeat를 보낸다
    Then 상태 파일의 status·message와 heartbeat의 status·message가 같다
    And message는 "Collector disconnected: WebSocket; RPC protection not injected: spoolsv.exe(2048)"이다

  # 위치: Purplex.Agent.Core.Tests(Portal/PortalMessagesTests.cs)
  @HEALTH-001/S-34 @unit @csharp
  Scenario: 새 사유가 있어도 포털 health 응답은 13개 필드 그대로다
    Given 사유 "AD server down: port 445 unreachable"이 켜져 있다
    When 포털 health 응답을 만든다
    Then payload의 필드는 header, status, message, 다섯 숫자, pendingQueueCount, cpuUsage, diskUsage, memoryUsage, startedAt 13개이고 그 순서다
    And message는 "AD server down: port 445 unreachable"이다
```

## 7. 상태 파일 쓰기

이 절은 상태 파일이 한 번에 통째로 바뀌는지, 쓰기 실패가 경고 한 번으로 끝나는지, 멈출 때 `off`를 쓰는지, 비밀과 이벤트 내용이 없는지 확인합니다. 근거는 BR-25, BR-28~BR-31입니다.

```gherkin
Feature: 상태 파일은 늘 온전한 한 판정의 결과를 담는다

  # 위치: Purplex.Agent.Core.Tests(Health/StatusFileWriterTests.cs)
  @HEALTH-001/S-35 @unit @csharp
  Scenario: 상태 파일은 임시 파일을 거쳐 통째로 바뀐다
    Given 임시 폴더에 이전 판정의 상태 파일이 있고, 새 파일을 다 쓰기 전에 쓰기가 IOException으로 실패한다
    When 판정이 상태 파일을 쓴다
    Then 상태 파일의 내용은 이전 판정의 내용 그대로다
    And 폴더에 임시 파일이 남지 않았다

  # 위치: Purplex.Agent.Core.Tests(Health/StatusFileWriterTests.cs)
  @HEALTH-001/S-36 @unit @csharp
  Scenario: 상태 파일 쓰기 실패는 성공할 때까지 경고를 한 번만 남긴다
    Given 상태 파일 쓰기가 0초·30초에 실패하고 60초에 성공하고 90초에 다시 실패한다
    When 0초, 30초, 60초, 90초에 판정한다
    Then 경고 "상태 파일을 쓰지 못했습니다: <경로> (IOException)"은 0초와 90초에 한 줄씩, 모두 두 줄이다
    And 어느 판정도 상태 사유를 켜지 않았다

  # 위치: Purplex.Agent.Service.Tests(Features/HealthCheckFeature.cs)
  @HEALTH-001/S-37 @feature @csharp
  Scenario: 서비스가 멈추면 마지막으로 off를 쓴다
    Given 판정 작업을 조립해 시작했고, 사유 "Collector disconnected: WebSocket"이 켜져 있다
    When 호스트를 멈춘다
    Then 상태 파일의 status는 "off", message는 "graceful shutdown"이다
    And reasons는 ["Collector disconnected: WebSocket"]이다
    And 멈춘 뒤에는 판정이 더 돌지 않는다

  # 위치: Purplex.Agent.Core.Tests(Health/HealthInfoDocumentTests.cs)
  @HEALTH-001/S-38 @unit @csharp
  Scenario: 상태 파일에는 토큰과 이벤트 내용이 없다
    Given 포털 토큰 "tok-123456"을 읽었고, 마지막 LDAP 이벤트의 DN은 "CN=Admin,DC=corp,DC=local", 검색 조건은 "(objectClass=user)"다
    When 상태 파일 바이트를 만든다
    Then 바이트에 "tok-123456", "CN=Admin", "(objectClass=user)"가 없다
    And 키는 4.2절의 34개뿐이다
```

## 8. `status` 명령

이 절은 `status`가 상태 파일을 4.3절 형식으로 보여 주고, 오래된 파일과 상태에 따라 종료 코드가 맞는지, 파일 문제를 표준 오류로 알리는지 확인합니다. 근거는 BR-32~BR-37, 4.3절입니다.

```gherkin
Feature: 운영자는 명령 하나로 서비스의 마지막 상태를 본다

  # 위치: Purplex.Agent.Core.Tests(Health/StatusOutputTests.cs)
  @HEALTH-001/S-39 @unit @csharp
  Scenario: fail 상태 파일을 예시 출력대로 보여 주고 1로 끝낸다
    Given 상태 파일이 contracts/agent-health/agent-status-fail.json이고 지금은 2026-12-01T09:00:42Z다
    When status 출력을 만든다
    Then 출력 줄은 contracts/agent-health/status-output-fail.txt의 줄과 같다
    And 종료 코드는 1이다

  # 위치: Purplex.Agent.Core.Tests(Health/StatusOutputTests.cs)
  @HEALTH-001/S-40 @unit @csharp
  Scenario: 새 running 상태 파일이면 경고와 사유 줄 없이 0으로 끝낸다
    Given 상태 파일이 contracts/agent-health/agent-status-running.json이고 timestamp가 지금보다 5초 앞이다
    When status 출력을 만든다
    Then 첫 줄은 "status: running"이고 "warning:"과 "reason:"으로 시작하는 줄이 없다
    And 종료 코드는 0이다

  # 위치: Purplex.Agent.Core.Tests(Health/StatusOutputTests.cs)
  @HEALTH-001/S-41 @unit @csharp
  Scenario Outline: 지난 시간이 intervalSec의 3배를 넘으면 오래된 상태 파일이다
    Given 사유가 없고 상태가 "<status>", intervalSec가 30인 상태 파일의 timestamp가 지금보다 <age>초 앞이다
    When status 출력을 만든다
    Then 둘째 줄은 <second>이고 종료 코드는 <code>이다
    Examples:
      | status  | age  | second                                                                                                        | code |
      | running | 90   | "agentId: DC01"                                                                                               | 0    |
      | running | 91   | "warning: 상태 파일이 91초 동안 갱신되지 않았습니다 (기준 90초). 서비스가 멈췄거나 응답하지 않을 수 있습니다" | 1    |
      | off     | 1000 | "agentId: DC01"                                                                                               | 1    |

  # 위치: Purplex.Agent.Core.Tests(Health/StatusOutputTests.cs)
  @HEALTH-001/S-42 @unit @csharp
  Scenario: 빈 글자·미래 시각·모르는 키를 정해진 대로 다룬다
    Given running 상태 파일의 lastEventAt이 "", timestamp가 지금보다 3초 뒤이고, 4.2절에 없는 키 "extraField"가 끝에 있다
    When status 출력을 만든다
    Then "lastEventAt: -" 줄이 있다
    And timestamp 줄은 " (0초 전)"으로 끝난다
    And "extraField"가 들어간 줄이 없고 종료 코드는 0이다

  # 위치: Purplex.Agent.Service.Tests(Commands/StatusCommandTests.cs)
  @HEALTH-001/S-43 @unit @csharp
  Scenario Outline: 상태 파일을 읽어 보여 줄 수 없으면 표준 오류에 까닭을 쓰고 2로 끝낸다
    Given 임시 폴더의 상태 파일이 "<file>"이다
    When status 명령을 실행한다
    Then 표준 오류 한 줄이 "<message>"로 시작하고 표준 출력은 비어 있다
    And 종료 코드는 2다
    Examples:
      | file                            | message                                                              |
      | 없음                            | 상태 파일이 없습니다: <경로>. 서비스가 실행 중인지 확인하세요         |
      | 다른 프로세스가 공유 없이 잠금  | 상태 파일을 읽을 수 없습니다: <경로> (                               |
      | "not json"                      | 상태 파일 형식이 올바르지 않습니다: <경로> (JSON이 아닙니다)          |
      | agentId 키가 빠짐               | 상태 파일 형식이 올바르지 않습니다: <경로> (agentId 없음)             |
      | intervalSec가 "30"(문자열)      | 상태 파일 형식이 올바르지 않습니다: <경로> (intervalSec 형이 다름)    |
      | formatVersion이 2               | 상태 파일 형식 버전 2은(는) 이 명령이 읽지 못합니다: <경로>           |
      | formatVersion이 0               | 상태 파일 형식 버전 0은(는) 이 명령이 읽지 못합니다: <경로>           |
      | formatVersion이 -1              | 상태 파일 형식 버전 -1은(는) 이 명령이 읽지 못합니다: <경로>          |

  # 위치: Purplex.Agent.Core.Tests(Commands/CommandLineInterpreterTests.cs)
  @HEALTH-001/S-44 @unit @csharp
  Scenario: status 뒤에 인수가 더 있으면 잘못된 사용이다
    Given 인수가 "status", "now"이다
    When 명령을 해석하고 실행한다
    Then 표준 오류에 도움말이 나오고 종료 코드는 2다
```

## 9. `offsets` 명령

이 절은 `offsets`가 서비스와 같은 계산으로 함수 위치를 보여 주고, 실패와 잘못된 사용을 정해진 출력과 종료 코드로 알리는지 확인합니다. 근거는 BR-38~BR-43, 4.4절입니다.

```gherkin
Feature: 운영자는 이 서버에서 함수 위치를 구할 수 있는지 바로 확인한다

  # 위치: Purplex.Agent.Service.Tests(Commands/OffsetsCommandTests.cs)
  @HEALTH-001/S-45 @unit @csharp
  Scenario: 16개 키를 모두 찾으면 머리줄과 16줄을 쓰고 0으로 끝낸다
    Given 가짜 ntdsai.dll 파일과 가짜 심볼이 export 12개·심볼 2개로 4.4절 예의 위치를 돌려주고, 파일 경로는 C:\Windows\System32\ntdsai.dll이다
    When offsets 명령을 실행한다
    Then 표준 출력 줄은 contracts/agent-health/offsets-output.txt의 줄과 같다
    And 종료 코드는 0이다

  # 위치: Purplex.Agent.Service.Tests(Commands/OffsetsCommandTests.cs)
  @HEALTH-001/S-46 @unit @csharp
  Scenario: ntdsai.dll을 읽지 못하면 한 줄 오류를 쓰고 1로 끝낸다
    Given 가짜 ntdsai.dll 읽기가 FileNotFoundException("Could not find file")을 던진다
    When offsets 명령을 실행한다
    Then 표준 출력은 "offsets-error: ntdsai.dll을 읽지 못했습니다 (C:\Windows\System32\ntdsai.dll): Could not find file" 한 줄이다
    And 종료 코드는 1이다

  # 위치: Purplex.Agent.Service.Tests(Commands/OffsetsCommandTests.cs)
  @HEALTH-001/S-47 @unit @csharp
  Scenario: 찾지 못한 키를 A.10 순서로 적고 1로 끝낸다
    Given 가짜 심볼이 cleanup과 init을 찾지 못한다
    When offsets 명령을 실행한다
    Then 표준 출력은 "offsets-error: 함수 위치를 찾지 못했습니다: init, cleanup" 한 줄이다
    And 종료 코드는 1이다

  # 위치: Purplex.Agent.Service.Tests(Commands/OffsetsCommandTests.cs)
  @HEALTH-001/S-48 @unit @csharp
  Scenario Outline: 심볼 경로는 인수를 글자 그대로 쓰고, 없으면 기본값을 쓴다
    Given 인수가 <args>이다
    When offsets 명령을 실행한다
    Then 가짜 심볼이 받은 심볼 경로는 "<path>"이다
    Examples:
      | args                        | path                                                       |
      | "offsets"                   | srv*C:\Symbols*https://msdl.microsoft.com/download/symbols |
      | "offsets", "srv*C:\Symbols" | srv*C:\Symbols                                             |

  # 위치: Purplex.Agent.Core.Tests(Commands/CommandLineInterpreterTests.cs)
  @HEALTH-001/S-49 @unit @csharp
  Scenario Outline: offsets의 잘못된 사용
    Given 인수가 <args>이다
    When 명령을 해석한다
    Then 결과는 잘못된 사용(종료 코드 2, 표준 오류에 도움말)이다
    Examples:
      | args                                 |
      | "offsets", "srv*C:\Symbols", "extra" |
      | "offsets", ""                        |
      | "offsets", "   "                     |
```

## 10. Prometheus 지표

이 절은 지표 텍스트가 4.5절과 같은지, 값이 마지막 판정에서 오는지, 주소를 열지 않거나 열지 못해도 서비스가 계속되는지, 요청에 정해진 대로 답하는지 확인합니다. 근거는 BR-44~BR-50, 4.5절입니다.

```gherkin
Feature: 모니터링 도구는 큐 상태를 숫자로 가져간다

  # 위치: Purplex.Agent.Core.Tests(Health/MetricsTextTests.cs)
  @HEALTH-001/S-50 @unit @csharp
  Scenario: 지표 텍스트는 예시 파일과 바이트가 같다
    Given 판정 결과의 LDAP pending 12, LDAP WAL 크기 0바이트, LDAP 쓰기 오류 0, RPC pending 0
    When 지표 텍스트를 만든다
    Then 만든 바이트는 contracts/agent-health/metrics.txt와 같고 마지막 바이트는 "\n"이다

  # 위치: Purplex.Agent.Core.Tests(Health/MetricsTextTests.cs)
  @HEALTH-001/S-51 @unit @csharp
  Scenario Outline: 지표 값은 마지막 판정에서 꺼내고 두 pending의 합은 pendingQueueCount다
    Given ProtectionMode가 <mode>이고, 마지막 판정 때 LDAP 쪽은 메모리 큐 7개·쓰기 대기열 2개·WAL 못 보낸 수 3개·쓰기 오류 시도 5번이며, RPC 쪽은 <rpc>이다
    When 판정 뒤에 숫자가 더 바뀌고 지표 요청이 온다
    Then 지표 값은 ldap_queue_pending <lp>, rpc_queue_pending <rp>, ldap_queue_write_errors_total <we>로 마지막 판정 때의 값이다
    And 같은 판정의 pendingQueueCount는 <sum>이다
    Examples:
      | mode | rpc                                              | lp | rp | we | sum |
      | Both | 메모리 큐 3개·쓰기 대기열 1개·WAL 못 보낸 수 4개 | 12 | 8  | 5  | 20  |
      | Ldap | 부품이 없음(RPC 보호가 켜지지 않음)              | 12 | 0  | 5  | 12  |

  # 위치: Purplex.Agent.Service.Tests(Hosting/MetricsEndpointStartTests.cs)
  @HEALTH-001/S-52 @unit @csharp
  Scenario: MetricsPort가 0이면 주소를 열지 않는다
    Given 설정 MetricsPort가 0이다
    When 호스트를 시작한다
    Then 가짜 HTTP 수신은 한 번도 열리지 않았다
    And 정보 로그 "지표 HTTP 주소를 열지 않습니다 (MetricsPort 0)"이 한 줄 있다

  # 위치: Purplex.Agent.Core.Tests(Health/MetricsResponseTests.cs)
  @HEALTH-001/S-53 @unit @csharp
  Scenario Outline: 요청 방법과 경로로 응답을 정한다
    Given 판정을 한 번 마쳤다
    When 요청 "<method> <path>"가 온다
    Then 응답 코드는 <code>이고 본문은 <body>이다
    Examples:
      | method | path         | code | body                                                                  |
      | GET    | /metrics     | 200  | 4.5절 형식, Content-Type "text/plain; version=0.0.4; charset=utf-8"   |
      | GET    | /metrics?x=1 | 200  | 4.5절 형식                                                             |
      | GET    | /Metrics     | 404  | 빈 본문                                                                |
      | GET    | /            | 404  | 빈 본문                                                                |
      | POST   | /metrics     | 405  | 빈 본문                                                                |

  # 위치: Purplex.Agent.Service.Tests(Features/HealthCheckFeature.cs)
  @HEALTH-001/S-54 @feature @csharp
  Scenario: 지표 주소를 열지 못해도 서비스와 판정은 계속된다
    Given MetricsPort가 9101이고, 가짜 HTTP 수신 열기가 HttpListenerException을 던진다
    When 호스트를 시작하고 가짜 시계를 30초 옮긴다
    Then 경고 "지표 HTTP 주소를 열지 못했습니다: http://localhost:9101/metrics (HttpListenerException)"이 한 줄 있다
    And 상태 파일은 두 번 쓰였고 상태 사유는 켜지지 않았다

  # 위치: Purplex.Agent.Integration.Tests(Health/MetricsEndpointIntegrationTests.cs)
  @HEALTH-001/S-55 @integration @csharp
  Scenario: 실제 HTTP 수신이 루프백 두 주소에서 지표를 답한다
    Given 설정 값 health.metricsPort의 포트로 지표 주소를 열었고 판정을 한 번 마쳤다(외부 시스템: Windows HTTP 수신)
    When http://localhost:<port>/metrics, http://127.0.0.1:<port>/metrics, http://localhost:<port>/other에 GET을 보낸다
    Then 앞의 두 요청은 200이고 Content-Type은 "text/plain; version=0.0.4; charset=utf-8"이며 본문에 지표 이름 4개가 있다
    And 세 번째 요청은 404다
```

## 11. 도움말과 기존 명령

이 절은 도움말에 두 명령이 더해지고, 기존 명령의 해석이 그대로인지 확인합니다. 근거는 BR-51·BR-52, 4.6절입니다.

```gherkin
Feature: 운영자는 도움말에서 모든 진단 명령을 찾는다

  # 위치: Purplex.Agent.Service.Tests(Commands/CommandRunnerTests.cs)
  @HEALTH-001/S-56 @unit @csharp
  Scenario: 도움말에 status와 offsets가 있고 다른 줄은 그대로다
    Given 인수가 "--help"이다
    When 명령을 실행한다
    Then 표준 출력의 사용법 줄은 validate, 설정 인수, --help, injection, filters [remove], status, offsets [<심볼 경로>] 순서다
    And 설명 줄에 "  status          서비스가 마지막으로 쓴 상태를 출력합니다 (running 0, fail·off·오래됨 1, 상태 파일 문제·잘못된 사용 2)"와 "  offsets [<심볼 경로>]  이 서버의 ntdsai.dll에서 함수 위치를 계산해 출력합니다 (성공 0, 실패 1, 잘못된 사용 2)"가 filters remove 줄 다음에 있다
    And 종료 코드는 0이다

  # 위치: Purplex.Agent.Core.Tests(Commands/CommandLineInterpreterTests.cs)
  @HEALTH-001/S-57 @unit @csharp
  Scenario Outline: 기존 명령과 새 명령의 해석
    Given 인수가 <args>이다
    When 명령을 해석한다
    Then 실행 형태는 "<plan>"이다
    Examples:
      | args                        | plan                    |
      | (없음)                      | 호스트                  |
      | "--Agent:LogLevel=Debug"    | 호스트                  |
      | "validate", "a.json"        | validate a.json         |
      | "injection"                 | injection               |
      | "filters"                   | filters                 |
      | "filters", "remove"         | filters remove          |
      | "--help"                    | 도움말                  |
      | "status"                    | status                  |
      | "offsets"                   | offsets(기본 심볼 경로) |
      | "offsets", "srv*C:\Symbols" | offsets(srv*C:\Symbols) |
      | "health"                    | 모르는 명령 health      |
```

## 12. 테스트 DC 시험

이 절은 실제 DC에서만 볼 수 있는 것을 사람이 확인합니다. 근거는 BR-55입니다. 시험 전에 테스트 DC의 스냅샷을 만듭니다.

```gherkin
Feature: 운영자는 실제 DC에서 상태와 진단 명령을 믿을 수 있다

  @HEALTH-001/S-58 @manual @csharp
  Scenario: 정상 DC에서 status는 running을 보인다
    Given 테스트 DC에 에이전트를 설치하고 서비스를 시작한 지 1분이 지났다
    When 관리자 명령 창에서 purplex-agent.exe status를 실행한다
    Then 첫 줄은 "status: running"이고 종료 코드는 0이다
    And dllInjected는 true, timestamp는 30초 안이며, 포털 화면의 상태도 running이다

  @HEALTH-001/S-59 @manual @csharp
  Scenario: SMB 서비스를 멈추면 445 사유가 켜지고 다시 시작하면 꺼진다
    Given 서비스가 running이고, 보안 이벤트 로그에 127.0.0.1에서 온 로그온 항목이 5분 동안 늘지 않았음을 확인했다
    When LanmanServer 서비스를 멈추고 40초 뒤 status를 실행한 다음, LanmanServer를 다시 시작하고 40초 뒤 status를 다시 실행한다
    Then 첫 status에 "reason: AD server down: port 445 unreachable"이 있고 포털 heartbeat message에도 같은 글자가 있다
    And 둘째 status는 "status: running"이다

  @HEALTH-001/S-60 @manual @csharp
  Scenario: WS2022에서 offsets 결과가 서비스 시작 로그와 같다
    Given WS2022 테스트 DC에서 서비스가 시작했고, 에이전트 로그에 "함수 위치를 구했습니다 (export <n>개, 심볼 <m>개, searchRequestVersion <v>, extendedRequestVersion <v>)"가 있다
    When 관리자 명령 창에서 purplex-agent.exe offsets를 실행한다
    Then 머리줄의 export·symbol 수와 searchRequestVersion·extendedRequestVersion 줄이 로그와 같고 종료 코드는 0이다

  @HEALTH-001/S-61 @manual @csharp
  Scenario: WS2016에서 offsets 결과가 서비스 시작 로그와 같다
    Given WS2016 테스트 DC에서 서비스가 시작했고, 에이전트 로그에 함수 위치를 구했다는 줄이 있다
    When 관리자 명령 창에서 purplex-agent.exe offsets를 실행한다
    Then 머리줄의 export·symbol 수와 두 버전 줄이 로그와 같고 종료 코드는 0이다

  @HEALTH-001/S-62 @manual @csharp
  Scenario: 서비스를 멈추면 off, 프로세스가 죽으면 오래됨을 보인다
    Given 서비스가 running이다
    When 서비스를 멈춘 뒤 status를 실행하고, 서비스를 다시 시작해 1분 뒤 작업 관리자로 purplex-agent.exe를 강제로 끝내고 2분 뒤 status를 실행한다
    Then 첫 status는 "status: off"이고 종료 코드는 1이다
    And 둘째 status의 둘째 줄은 "warning: 상태 파일이"로 시작하고 종료 코드는 1이다

  @HEALTH-001/S-63 @manual @csharp
  Scenario: Dev 프로필은 루프백에서만 지표를 답하고 Production은 열지 않는다
    Given 프로필 Dev로 서비스를 시작했고, DC의 Windows 방화벽이 TCP 9101 들어오기를 막지 않음을 확인했다
    When DC에서 curl http://localhost:9101/metrics를, 다른 컴퓨터에서 curl http://<DC IP>:9101/metrics와 curl -H "Host: localhost:9101" http://<DC IP>:9101/metrics를 실행하고, 프로필을 Production으로 바꿔 다시 시작한 뒤 DC에서 같은 요청을 한다
    Then DC의 첫 요청은 200이고 지표 4개가 있다
    And 다른 컴퓨터의 두 요청은 지표 응답을 받지 못한다(연결 거부, 응답 없이 끊김, 지표 본문이 없는 오류 응답은 통과하고, 200과 지표 본문을 받으면 실패다)
    And Production의 요청은 연결되지 않고 에이전트 로그에 "지표 HTTP 주소를 열지 않습니다 (MetricsPort 0)"이 있다
```
