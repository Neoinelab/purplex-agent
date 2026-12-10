# PORTAL-003 시나리오

이 문서는 에이전트가 포털의 로그 메시지 다섯 가지를 처리하고, 포털 REST로 Collector 목록을 묻는 동작을 테스트할 수 있는 예로 적습니다. 동작 규칙은 같은 폴더의 `spec.md`에 있고, 이 문서는 그 규칙의 입력과 기대 결과를 보여 줍니다.

규칙: 시나리오마다 첫 줄 태그에 ID 하나, 검증 수준 하나, 언어를 적습니다. When은 하나만 쓰고, Then에는 확인할 수 있는 결과만 씁니다. 각 시나리오 위의 `# 위치:` 주석은 테스트를 둘 곳과 등급입니다.

- `@unit`: Core의 순수 계산, 또는 임시 폴더의 실제 파일을 읽는 Infrastructure 부품을 직접 부르는 단위 테스트입니다. unit 등급이며 빌드 단계에서 돕니다. 포털과의 계약 예시 파일을 바이트로 비교하는 시험도 여기에 듭니다(spec.md BR-57).
- `@feature`: 실제 Core와 Service 조립을 쓰고, 네트워크·시계·드라이브 사용률만 가짜로 바꾼 시험입니다. 로그 폴더는 임시 폴더이고, 에이전트는 그 폴더에 실제 로그 파일을 씁니다. unit 등급이며 `Purplex.Agent.Service.Tests`의 `Features/`에 둡니다.
- `@integration`: 실제 운영체제 소켓을 쓰는 루프백 모의 포털이나 실제 포털을 쓰는 시험입니다. `tools/run-integration-tests.ps1`로만 돌리고, PORTAL-001 4.6절의 설정 값이 있을 때만 돕니다.
- `@manual`: 사람이 테스트 DC와 실제 포털로 실행합니다. 같은 ID의 항목을 `docs/e2e-test-scenario.md`에 둡니다.
- functional 등급은 지금 구현하지 않으므로 `@functional`이 없습니다.

표기 약속입니다.

- "메모리 모의 포털", "가짜 시계", "서비스 호스트", "토큰 T"(`tok-9f3a-SECRET`)는 PORTAL-001 시나리오의 표기 약속과 같습니다. 서비스 호스트는 따로 적지 않으면 포털에 연결된 상태이고 설정 `LogLevel`은 `Information`입니다.
- "메모리 REST 모의 포털"은 HTTP 요청을 네트워크로 보내지 않고 메모리에서 받아, 테스트가 정한 응답 코드·본문·지연을 돌려주는 가짜입니다. 받은 요청의 방법, 주소, 헤더를 기록합니다(spec.md BR-55).
- "로그 폴더"는 임시 폴더입니다. 설정 `LogPath`는 `<로그 폴더>\agent-.log`입니다. 오늘 날짜는 2026-11-19(현지)라서 에이전트가 쓰는 파일은 `agent-20261119.log`입니다.
- "가짜 드라이브 사용률"은 로그 폴더 드라이브의 사용률(백분율 숫자) 또는 "구하지 못함(예외 형식)"을 테스트가 정하는 가짜입니다. 따로 적지 않으면 50입니다.
- 포털 메시지는 `log_runtime{lines:3}`처럼 줄여 적습니다. 실제로는 `{"messageType":"log_runtime","data":{"lines":3}}`입니다.
- 로그는 spec.md 4.4절의 ID(L301~L317), 응답 문구는 4.5절의 ID(R1~R11)로 부릅니다. PORTAL-001의 로그는 "PORTAL-001 L8"처럼 부릅니다.
- 계약 예시 파일은 `contracts/portal-ws/`, `contracts/portal-rest/` 아래 파일 이름으로 부릅니다.

시나리오를 검증 수준별로 나누면 아래와 같습니다.

| 수준 | 등급 | 수 | 시나리오 |
| --- | --- | --- | --- |
| `@unit @csharp` | unit | 23 | S-01, S-02, S-06, S-07, S-12~S-15, S-19, S-20, S-28, S-29, S-32~S-35, S-39, S-43, S-44, S-47~S-49, S-52 |
| `@feature @csharp` | unit | 33 | S-03~S-05, S-08~S-11, S-16~S-18, S-21~S-27, S-30, S-31, S-36~S-38, S-40~S-42, S-45, S-46, S-50, S-51, S-53~S-55, S-58 |
| `@integration @csharp` | integration | 3 | S-56, S-57, S-63 |
| `@manual @csharp` | 등급 밖(사람) | 4 | S-59~S-62 |
| 합계 | | 63 | |

## 1. 로그 수준 바꾸기

이 절은 `log_level_change`가 수준을 바꾸거나 거부하는 경우와, 디스크가 거의 찼을 때 DEBUG를 막는 기준을 확인합니다. 근거는 BR-8~BR-17입니다.

```gherkin
Feature: 에이전트는 포털 요청으로 실행 중에 로그 수준을 바꾼다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-003/S-01 @unit @csharp
  Scenario Outline: 포털이 보낸 수준 글자를 에이전트 수준으로 읽는다
    Given 요청의 level 글자 "<글자>"
    When 에이전트가 수준 글자를 읽는다
    Then 결과는 "<결과>"이다

    Examples:
      | 글자 | 결과 |
      | ERROR | Error |
      | warn | Warning |
      | WARNING | Warning |
      | Info | Information |
      | INFORMATION | Information |
      | debug | Debug |
      | TRACE | 허용되지 않음 |
      | VERBOSE | 허용되지 않음 |
      | FATAL | 허용되지 않음 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-003/S-02 @unit @csharp
  Scenario Outline: 에이전트 수준을 포털 글자로 적는다
    Given 에이전트 수준 <수준>
    When 에이전트가 포털 글자로 바꾼다
    Then 결과는 "<글자>"이다

    Examples:
      | 수준 | 글자 |
      | Debug | DEBUG |
      | Information | INFO |
      | Warning | WARN |
      | Error | ERROR |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-003/S-03 @feature @csharp
  Scenario: INFO에서 DEBUG로 바꾸면 응답이 오고 그 뒤 디버그 줄이 파일에 남는다
    Given 메모리 모의 포털에 연결된 서비스 호스트
    And 응답을 받기 전 로그 파일에는 DBG 줄이 없다
    When 포털이 log_level_change{level:"DEBUG"}를 보낸다
    Then 에이전트가 보낸 응답의 payload는 {"header":{"success":true,"message":""},"previous":"INFO","current":"DEBUG"}이다
    And 응답 뒤에 에이전트 범주가 남긴 디버그 줄이 로그 파일에 [DBG]로 남는다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-003/S-04 @feature @csharp
  Scenario Outline: 바꾼 수준에서도 프레임워크 범주는 Warning과 새 수준 중 높은 쪽을 따른다
    Given 메모리 모의 포털에 연결된 서비스 호스트
    And 포털이 log_level_change{level:"<새 수준>"}를 보내 성공 응답을 받았다
    When 범주 "Microsoft.Hosting.Lifetime"이 <줄 수준> 줄을 남긴다
    Then 그 줄이 로그 파일에 <남음>

    Examples:
      | 새 수준 | 줄 수준 | 남음 |
      | DEBUG | Information | 없다 |
      | DEBUG | Warning | 있다 |
      | ERROR | Warning | 없다 |
      | ERROR | Error | 있다 |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-003/S-05 @feature @csharp
  Scenario: 허용되지 않는 수준은 R1로 거부하고 수준을 그대로 둔다
    Given 메모리 모의 포털에 연결된 서비스 호스트
    When 포털이 log_level_change{level:"TRACE"}를 보낸다
    Then 응답의 payload는 {"header":{"success":false,"message":"허용되지 않는 레벨: TRACE. ERROR, WARN, INFO, DEBUG만 사용 가능합니다."},"previous":"INFO","current":"INFO"}이다
    And 경고 L302 "로그 수준 변경 요청을 거부했습니다: 허용되지 않는 레벨: TRACE. ERROR, WARN, INFO, DEBUG만 사용 가능합니다."가 남는다
    And 그 뒤 에이전트 범주의 디버그 줄은 로그 파일에 남지 않는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-003/S-06 @unit @csharp
  Scenario Outline: level 필드가 없으면 R2로 거부한다
    Given 지금 수준이 Information이고 포털 요청 "<요청>"
    When 에이전트가 수준 변경 요청을 판단한다
    Then 응답의 header는 {"success":false,"message":"level 필드가 없습니다. ERROR, WARN, INFO, DEBUG만 사용 가능합니다."}이다
    And previous와 current는 둘 다 "INFO"이다

    Examples:
      | 요청 |
      | {"messageType":"log_level_change"} |
      | {"messageType":"log_level_change","data":{}} |
      | {"messageType":"log_level_change","data":{"level":""}} |
      | {"messageType":"log_level_change","data":{"level":3}} |
      | {"messageType":"log_level_change","data":{"Level":"DEBUG"}} |
      | {"messageType":"log_level_change","data":"DEBUG"} |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-003/S-07 @unit @csharp
  Scenario Outline: 로그 드라이브 사용률의 정수가 기준 이상이면 DEBUG 전환을 거부한다
    Given 로그 드라이브 사용률 <사용률>%와 LogDiskThresholdPercent <기준>
    When 에이전트가 <요청 수준>으로 바꾸는 요청을 판단한다
    Then 결과는 <결과>이다

    Examples:
      | 사용률 | 기준 | 요청 수준 | 결과 |
      | 94.99 | 95 | DEBUG | 허용 |
      | 95.0 | 95 | DEBUG | 거부, message "디스크 사용률 95% >= 95%. DEBUG 전환이 차단되었습니다." |
      | 99.6 | 95 | DEBUG | 거부, message "디스크 사용률 99% >= 95%. DEBUG 전환이 차단되었습니다." |
      | 92.0 | 90 | DEBUG | 거부, message "디스크 사용률 92% >= 90%. DEBUG 전환이 차단되었습니다." |
      | 99.6 | 95 | INFO | 허용 |
      | 100.0 | 100 | DEBUG | 거부, message "디스크 사용률 100% >= 100%. DEBUG 전환이 차단되었습니다." |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-003/S-08 @feature @csharp
  Scenario: 디스크가 거의 찼으면 DEBUG 전환을 거부하고 수준을 그대로 둔다
    Given 가짜 드라이브 사용률이 96.2인 서비스 호스트
    When 포털이 log_level_change{level:"DEBUG"}를 보낸다
    Then 응답의 글자는 contracts/portal-ws/log-level-change-disk.agent.json과 바이트까지 같다
    And 경고 L302 "로그 수준 변경 요청을 거부했습니다: 디스크 사용률 96% >= 95%. DEBUG 전환이 차단되었습니다."가 남는다
    And 그 뒤 에이전트 범주의 디버그 줄은 로그 파일에 남지 않는다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-003/S-09 @feature @csharp
  Scenario: 드라이브 사용률을 구하지 못하면 DEBUG 전환을 허용하고 경고한다
    Given 가짜 드라이브 사용률이 "구하지 못함(IOException)"인 서비스 호스트
    When 포털이 log_level_change{level:"DEBUG"}를 보낸다
    Then 응답의 header는 {"success":true,"message":""}이고 current는 "DEBUG"이다
    And 경고 L303 "로그 드라이브 사용률을 구하지 못해 DEBUG 전환을 허용합니다: IOException"이 남는다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-003/S-10 @feature @csharp
  Scenario Outline: 수준을 바꾼 기록 L301은 바꾸기 전이나 뒤 중 하나라도 정보 수준을 남길 때만 파일에 있다
    Given 설정 LogLevel이 <설정>인 서비스 호스트
    When 포털이 log_level_change{level:"<요청>"}를 보낸다
    Then 로그 파일에 "로그 수준을 바꿨습니다: <이전> -> <요청>" 줄이 <남음>

    Examples:
      | 설정 | 이전 | 요청 | 남음 |
      | Information | INFO | DEBUG | 있다 |
      | Information | INFO | ERROR | 있다 |
      | Error | ERROR | INFO | 있다 |
      | Error | ERROR | WARN | 없다 |
      | Warning | WARN | ERROR | 없다 |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-003/S-11 @feature @csharp
  Scenario: 다시 시작하면 바꾼 수준이 아니라 설정 LogLevel을 쓴다
    Given 설정 LogLevel이 Information인 서비스 호스트가 포털 요청으로 DEBUG가 된 뒤 멈췄다
    When 같은 설정으로 서비스 호스트를 다시 시작하고 포털이 log_level_change{level:"INFO"}를 보낸다
    Then 응답의 previous는 "INFO"이다
    And 다시 시작한 뒤 에이전트 범주의 디버그 줄은 로그 파일에 남지 않는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-003/S-12 @unit @csharp
  Scenario Outline: LogDiskThresholdPercent의 기본값은 95이고 허용 밖이면 설정 오류이다
    Given Agent:LogDiskThresholdPercent가 "<값>"인 설정 값
    When 에이전트가 설정을 만든다
    Then 결과는 <결과>이다

    Examples:
      | 값 | 결과 |
      | (키 없음) | 오류 없음, 값 95 |
      | 1 | 오류 없음, 값 1 |
      | 100 | 오류 없음, 값 100 |
      | 0 | 오류 "설정 오류: Agent:LogDiskThresholdPercent 값 '0'이(가) 올바르지 않습니다 (허용: 1~100)" |
      | 101 | 오류 "설정 오류: Agent:LogDiskThresholdPercent 값 '101'이(가) 올바르지 않습니다 (허용: 1~100)" |
      | abc | 오류 "설정 오류: Agent:LogDiskThresholdPercent 값 'abc'이(가) 올바르지 않습니다 (허용: 1~100)" |
```

## 2. 최근 로그와 실시간 로그

이 절은 `log_runtime`이 돌려주는 최근 줄과, 그 뒤 `log_runtime_appended`로 새 줄을 보내는 규칙을 확인합니다. 근거는 BR-18~BR-28입니다.

```gherkin
Feature: 에이전트는 최근 로그를 돌려주고 새로 쓰인 줄을 2초마다 보낸다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit (임시 폴더)
  @PORTAL-003/S-13 @unit @csharp
  Scenario: 파일 끝에서 빈 줄을 뺀 줄을 순서대로 읽는다
    Given 로그 폴더의 agent-20261119.log 내용이 "a\r\nb\r\n\r\nc\r\nd\r\n"이다
    When 에이전트가 이 파일의 끝에서 3줄을 읽는다
    Then 결과는 ["b","c","d"]이다
    And 같은 파일에서 10줄을 읽으면 결과는 ["a","b","c","d"]이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-003/S-14 @unit @csharp
  Scenario Outline: lines 값이 없으면 200이고 1~5000 정수만 받는다
    Given 포털 요청 "<요청>"
    When 에이전트가 log_runtime 요청을 판단한다
    Then 결과는 <결과>이다

    Examples:
      | 요청 | 결과 |
      | {"messageType":"log_runtime"} | 200줄 |
      | {"messageType":"log_runtime","data":{"lines":1}} | 1줄 |
      | {"messageType":"log_runtime","data":{"lines":5000}} | 5000줄 |
      | {"messageType":"log_runtime","data":{"lines":0}} | 실패, message "lines는 1~5000 사이의 정수여야 합니다" |
      | {"messageType":"log_runtime","data":{"lines":5001}} | 실패, message "lines는 1~5000 사이의 정수여야 합니다" |
      | {"messageType":"log_runtime","data":{"lines":"10"}} | 실패, message "lines는 1~5000 사이의 정수여야 합니다" |
      | {"messageType":"log_runtime","data":{"lines":2.5}} | 실패, message "lines는 1~5000 사이의 정수여야 합니다" |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit (임시 폴더)
  @PORTAL-003/S-15 @unit @csharp
  Scenario: 압축 파일이 아닌 로그 파일 가운데 이름이 가장 큰 파일이 최근 파일이다
    Given 로그 폴더에 agent-20261118.log, agent-20261119.log, agent-20261120.log.gz, agent-20261121.logx, other.log가 있다
    When 에이전트가 최근 파일을 고른다
    Then 결과는 agent-20261119.log이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-003/S-16 @feature @csharp
  Scenario: log_runtime에 최근 줄로 응답하고 2초 뒤 새 줄을 log_runtime_appended로 보낸다
    Given 메모리 모의 포털에 연결된 서비스 호스트
    And 로그 폴더의 agent-20261119.log 끝 두 줄이 "2026-11-19 10:00:00.123 +09:00 [INF] line-1"과 "2026-11-19 10:00:01.456 +09:00 [WRN] line-2"이다
    And 포털이 log_runtime{lines:2}를 보내 응답을 받았다
    And 그 파일에 "2026-11-19 10:00:02.789 +09:00 [INF] line-3\r\n"이 더해졌다
    When 가짜 시계를 2초 옮긴다
    Then 첫 응답의 글자는 contracts/portal-ws/log-runtime.agent.json과 바이트까지 같다
    And 그다음 보낸 메시지의 글자는 contracts/portal-ws/log-runtime-appended.agent.json과 바이트까지 같다
    And 정보 L305 "실시간 로그 전송을 시작합니다: agent-20261119.log (최근 2줄 보냄)"이 남는다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-003/S-17 @feature @csharp
  Scenario: 로그 파일이 없으면 빈 줄 목록으로 성공 응답하고 실시간 전송을 시작하지 않는다
    Given 로그 폴더가 비어 있고 로그 파일을 열지 못한 서비스 호스트
    And 포털이 log_runtime{lines:2}를 보냈다
    When 가짜 시계를 10초 옮긴다
    Then 응답의 글자는 contracts/portal-ws/log-runtime-empty.agent.json과 바이트까지 같다
    And log_runtime_appended는 하나도 나가지 않는다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-003/S-18 @feature @csharp
  Scenario: 최근 파일을 읽지 못하면 실패 응답하고 실시간 전송을 시작하지 않는다
    Given 로그 폴더의 agent-20261119.log를 다른 프로그램이 읽기까지 막아 잠근 서비스 호스트
    When 포털이 log_runtime{lines:2}를 보낸다
    Then 응답의 header.success는 false이고 message는 "IOException: "으로 시작한다
    And 응답의 lines는 []이다
    And 경고 L308 "로그 파일을 읽지 못했습니다 (log_runtime): IOException: …"이 남는다
    And 가짜 시계를 4초 옮겨도 log_runtime_appended는 나가지 않는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-003/S-19 @unit @csharp
  Scenario Outline: 지난 위치 뒤의 줄바꿈으로 끝난 줄만 새 줄이다
    Given 지난 위치 뒤에 쓰인 바이트 "<바이트>"
    When 에이전트가 새 줄을 뽑는다
    Then 보낼 줄은 <줄>이고 위치는 <앞으로 간 바이트>바이트 앞으로 간다

    Examples:
      | 바이트 | 줄 | 앞으로 간 바이트 |
      | x\r\ny\r\n | ["x","y"] | 6 |
      | x\r\nyy | ["x"] | 3 |
      | yy | [] | 0 |
      | \r\n\r\nz\n | ["z"] | 6 |
      | (줄바꿈으로 끝난 줄 150개, 줄 1~150) | 줄 51~150의 100개 | 모든 바이트 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-003/S-20 @unit @csharp
  Scenario Outline: 최근 파일이 바뀌거나 줄어들면 정해진 곳부터 읽는다
    Given <상황>
    When 에이전트가 새 줄을 뽑는다
    Then 보낼 줄은 <줄>이다

    Examples:
      | 상황 | 줄 |
      | 지난 파일 agent-20261119.log 위치 뒤에 "p\nq"가 남았고 새 최근 파일 agent-20261120.log 내용이 "r\n"이다 | ["p","q","r"] |
      | 같은 파일의 지난 위치가 100인데 파일 크기가 4이고 내용이 "s\nt\n"이다 | ["s","t"] |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-003/S-21 @feature @csharp
  Scenario: 실시간 전송은 2초마다 확인하고 새 줄이 없으면 보내지 않는다
    Given 실시간 전송이 시작된 서비스 호스트
    And 그 뒤 로그 파일에 줄 하나가 더해졌다
    When 가짜 시계를 1.9초 옮긴 뒤 다시 0.1초 옮기고, 그 뒤 2초를 더 옮긴다
    Then 1.9초까지는 log_runtime_appended가 나가지 않는다
    And 2초가 된 순간 log_runtime_appended가 한 번 나간다
    And 4초가 된 순간에는 새 줄이 없으므로 아무것도 나가지 않는다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-003/S-22 @feature @csharp
  Scenario: 실시간 전송은 보낼 때마다 로그를 남기지 않아 스스로 새 줄을 만들지 않는다
    Given 수준이 DEBUG로 바뀌고 실시간 전송이 시작된 서비스 호스트
    And 그 뒤 로그 파일에 줄 하나가 더해졌다
    When 가짜 시계를 20초 옮긴다
    Then log_runtime_appended는 한 번만 나간다
    And 그동안 로그 파일에 더해진 줄 가운데 실시간 전송이 남긴 줄은 없다
```

## 3. 실시간 로그가 멈추는 경우

이 절은 실시간 전송이 하나만 돌고, 정해진 네 경우에 멈추는지를 확인합니다. 근거는 BR-29·BR-30입니다.

```gherkin
Feature: 에이전트의 실시간 로그 전송은 하나만 돌고 정해진 경우에 멈춘다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-003/S-23 @feature @csharp
  Scenario: log_runtime_stop을 받으면 멈추고 성공 응답을 보낸다
    Given 실시간 전송이 시작된 서비스 호스트
    And 포털이 log_runtime_stop을 보냈다
    And 그 뒤 로그 파일에 줄 하나가 더해졌다
    When 가짜 시계를 10초 옮긴다
    Then log_runtime_stop 응답의 글자는 contracts/portal-ws/log-runtime-stop.agent.json과 바이트까지 같다
    And 응답 뒤에 log_runtime_appended는 나가지 않는다
    And 정보 L306 "실시간 로그 전송을 멈췄습니다: log_runtime_stop"이 남는다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-003/S-24 @feature @csharp
  Scenario: 실시간 전송이 없어도 log_runtime_stop에 성공 응답한다
    Given 실시간 전송이 시작되지 않은 서비스 호스트
    When 포털이 log_runtime_stop을 보낸다
    Then 응답의 payload는 {"header":{"success":true,"message":""}}이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-003/S-25 @feature @csharp
  Scenario: log_runtime을 두 번 받아도 실시간 전송은 하나만 돌아 같은 줄을 두 번 보내지 않는다
    Given 메모리 모의 포털에 연결된 서비스 호스트
    And 포털이 log_runtime{lines:5}를 보내고 응답을 받은 뒤 log_runtime{lines:5}를 다시 보내 응답을 받았다
    And 그 뒤 로그 파일에 "only-once" 줄이 더해졌다
    When 가짜 시계를 4초 옮긴다
    Then 모든 log_runtime_appended의 lines를 합치면 "only-once"를 담은 줄은 하나뿐이다
    And 정보 L306 "실시간 로그 전송을 멈췄습니다: 새 log_runtime 요청"이 한 번 남는다
    And 두 번째 요청이 lines 0으로 실패하면 첫 실시간 전송은 계속 돈다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-003/S-26 @feature @csharp
  Scenario: 연결이 끊기면 실시간 전송이 멈추고 다시 연결해도 저절로 시작하지 않는다
    Given 실시간 전송이 시작된 서비스 호스트
    And 메모리 모의 포털이 Close 프레임을 보내 연결이 끊겼다
    And 에이전트가 다시 연결해 register를 보냈다
    And 그 뒤 로그 파일에 줄 하나가 더해졌다
    When 가짜 시계를 10초 옮긴다
    Then 다시 연결한 뒤 log_runtime_appended는 나가지 않는다
    And 정보 L306 "실시간 로그 전송을 멈췄습니다: 포털 연결 끊김"이 남는다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-003/S-27 @feature @csharp
  Scenario: 서비스가 멈추기 시작하면 종료 heartbeat보다 먼저 실시간 전송이 멈춘다
    Given 실시간 전송이 시작되고 로그 파일에 보내지 않은 새 줄이 있는 서비스 호스트
    When 서비스가 멈춘다
    Then 종료 heartbeat(status "off") 뒤에 log_runtime_appended는 없다
    And 정보 L306 "실시간 로그 전송을 멈췄습니다: 서비스 멈춤"이 남는다
```

## 4. 로그 파일 목록

이 절은 `log_file_list`가 로그 파일만, 정해진 필드와 순서로 돌려주는지 확인합니다. 근거는 BR-31~BR-34입니다.

```gherkin
Feature: 에이전트는 로그 폴더의 로그 파일 목록을 돌려준다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit (임시 폴더)
  @PORTAL-003/S-28 @unit @csharp
  Scenario: 로그 폴더 바로 아래의 로그 파일만 목록에 든다
    Given 로그 폴더에 agent-20261117.log.gz, agent-20261118.log, agent-20261119.log, agent-1.logx, notes.txt가 있다
    And 로그 폴더의 하위 폴더 old에 agent-20261101.log가 있다
    When 에이전트가 로그 파일 목록을 만든다
    Then 목록의 fileName은 agent-20261117.log.gz, agent-20261118.log, agent-20261119.log 세 개뿐이다
    And 각 fileSize는 그 파일의 바이트 수이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-003/S-29 @unit @csharp
  Scenario: 목록은 고친 시각이 늦은 파일이 먼저이고 시각이 같으면 이름의 거꾸로이며 시각은 초 아래를 버린 UTC이다
    Given 파일 정보 세 개
      | 이름 | 고친 시각 |
      | agent-20261118.log | 2026-11-18 23:59:59.900 +09:00 |
      | agent-20261119.log | 2026-11-19 10:02:03.987 +09:00 |
      | agent-20261117.log.gz | 2026-11-19 10:02:03.987 +09:00 |
    When 에이전트가 목록 응답을 만든다
    Then 순서는 agent-20261119.log, agent-20261117.log.gz, agent-20261118.log이다
    And agent-20261119.log의 fileDate는 "2026-11-19T01:02:03Z"이다
    And agent-20261118.log의 fileDate는 "2026-11-18T14:59:59Z"이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-003/S-30 @feature @csharp
  Scenario: 로그 폴더가 없으면 R6으로 실패 응답한다
    Given 설정 LogPath의 폴더가 지워진 서비스 호스트
    When 포털이 log_file_list를 보낸다
    Then 응답의 payload는 {"header":{"success":false,"message":"Log directory not found"},"files":[]}이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-003/S-31 @feature @csharp
  Scenario: 목록 응답은 예시 파일과 같은 모양이고 L309를 남긴다
    Given 로그 폴더에 agent-20261119.log(2048바이트, 고친 시각 2026-11-19T01:02:03Z)와 agent-20261112.log.gz(512바이트, 고친 시각 2026-11-12T15:00:00Z)만 있는 서비스 호스트
    And 에이전트가 쓰는 로그는 다른 폴더로 향한다
    When 포털이 log_file_list를 보낸다
    Then 응답의 글자는 contracts/portal-ws/log-file-list.agent.json과 바이트까지 같다
    And 정보 L309 "로그 파일 목록을 보냈습니다: 2개"가 남는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-003/S-32 @unit @csharp
  Scenario Outline: LogPath의 이름 틀로 로그 파일인지 판단한다
    Given LogPath 파일 이름 "<틀>"
    When 에이전트가 이름 "<이름>"이 로그 파일인지 판단한다
    Then 결과는 <결과>이다

    Examples:
      | 틀 | 이름 | 결과 |
      | agent-.log | agent-20261119.log | 로그 파일 |
      | agent-.log | AGENT-20261119.LOG | 로그 파일 |
      | agent-.log | agent-20261117.log.gz | 압축 로그 파일 |
      | agent-.log | agent-20261119_001.log | 로그 파일 |
      | agent-.log | agent-.log | 아님 |
      | agent-.log | agent-1.logx | 아님 |
      | agent-.log | agent-1.log.zip | 아님 |
      | agent-.log | notes.txt | 아님 |
      | agent-.log | ldap-hook.log | 아님 |
      | purplex-.txt | purplex-20261119.txt | 로그 파일 |
      | purplex-.txt | purplex-20261119.txt.gz | 압축 로그 파일 |
      | purplex-.txt | agent-20261119.log | 아님 |
```

## 5. 로그 파일 내려받기

이 절은 파일 이름 검사로 로그 폴더 밖을 읽지 않는지, 조각 나누기와 순서가 규칙대로인지 확인합니다. 근거는 BR-35~BR-43입니다.

```gherkin
Feature: 에이전트는 로그 파일을 1.5MB 조각으로 나눠 보낸다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-003/S-33 @unit @csharp
  Scenario Outline: 파일 이름 검사는 로그 폴더 바로 아래의 로그 파일만 통과시킨다
    Given LogPath 파일 이름 "agent-.log"와 포털 요청의 내용 <내용>
    When 에이전트가 내려받기 이름을 검사한다
    Then 결과는 <결과>이다

    Examples:
      | 내용 | 결과 |
      | {} | 거부, message "fileName is required" |
      | {"fileName":""} | 거부, message "fileName is required" |
      | {"fileName":7} | 거부, message "fileName is required" |
      | {"filename":"agent-20261119.log"} | 거부, message "fileName is required" |
      | {"fileName":"../appsettings.json"} | 거부, message "Invalid path: ../appsettings.json" |
      | {"fileName":"..\\..\\Windows\\win.ini"} | 거부, message "Invalid path: ..\\..\\Windows\\win.ini" |
      | {"fileName":"C:\\Windows\\win.ini"} | 거부, message "Invalid path: C:\\Windows\\win.ini" |
      | {"fileName":"sub\\agent-20261119.log"} | 거부, message "Invalid path: sub\\agent-20261119.log" |
      | {"fileName":"agent-20261119.log:secret"} | 거부, message "Invalid path: agent-20261119.log:secret" |
      | {"fileName":".."} | 거부, message "Invalid path: .." |
      | {"fileName":"appsettings.json"} | 거부, message "Invalid path: appsettings.json" |
      | {"fileName":"agent-\u0001.log"} | 거부, message "Invalid path: agent-\\u0001.log" |
      | {"fileName":"agent-<300글자의 a>.log"} | 거부, message는 "Invalid path: "로 시작하고 256 코드 단위로 잘려 "…"로 끝남 |
      | {"fileName":"agent-20261119.log"} | 통과 |
      | {"fileName":"AGENT-20261119.LOG"} | 통과 |
      | {"fileName":"agent-20261117.log.gz"} | 통과 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-003/S-34 @unit @csharp
  Scenario Outline: 조각 수는 1,572,864바이트 단위로 올림하고 빈 파일도 조각 하나이다
    Given 보낼 바이트 <바이트>개
    When 에이전트가 조각을 나눈다
    Then totalChunks는 <조각 수>이고 마지막 조각은 <마지막>바이트이다

    Examples:
      | 바이트 | 조각 수 | 마지막 |
      | 0 | 1 | 0 |
      | 1 | 1 | 1 |
      | 1572864 | 1 | 1572864 |
      | 1572865 | 2 | 1 |
      | 3145728 | 2 | 1572864 |
      | 10485760 | 7 | 1048576 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-003/S-35 @unit @csharp
  Scenario: 조각의 chunkData를 풀어 chunkIndex 순서로 이으면 원래 바이트이다
    Given 0부터 255를 되풀이한 바이트 3,500,000개
    When 에이전트가 조각을 나눈다
    Then chunkIndex는 0, 1, 2이고 totalChunks는 모두 3이다
    And 각 chunkData는 줄바꿈 없는 Base64이다
    And 세 chunkData를 Base64로 풀어 순서대로 이으면 원래 바이트 3,500,000개와 같다
    And 바이트 "line-1\n" 하나를 나누면 chunkData는 "bGluZS0xCg=="이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-003/S-36 @feature @csharp
  Scenario: 3MB 로그 파일은 조각 메시지 두 개로 차례대로 나간다
    Given 로그 폴더에 3,145,728바이트의 agent-20261118.log가 있는 서비스 호스트
    When 포털이 log_file_download{fileName:"agent-20261118.log"}를 보낸다
    Then log_file_download 메시지가 두 개 나간다
    And 첫 메시지의 payload 키 순서는 header, chunkIndex, totalChunks, chunkData이다
    And 두 메시지의 chunkIndex는 0과 1, totalChunks는 둘 다 2, header는 {"success":true,"message":""}이다
    And 두 chunkData를 풀어 이으면 파일의 바이트와 같다
    And 정보 L311 "로그 파일을 보냅니다: agent-20261118.log (3145728바이트, 조각 2개)"가 남는다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-003/S-37 @feature @csharp
  Scenario: 없는 로그 파일은 R9로 실패 응답한다
    Given 로그 폴더에 agent-20261101.log가 없는 서비스 호스트
    When 포털이 log_file_download{fileName:"agent-20261101.log"}를 보낸다
    Then 응답의 payload는 {"header":{"success":false,"message":"File not found: agent-20261101.log"},"chunkIndex":0,"totalChunks":0}이다
    And 경고 L310 "로그 파일 내려받기 요청을 거부했습니다: File not found: agent-20261101.log"가 남는다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-003/S-38 @feature @csharp
  Scenario: 로그 폴더 밖의 실제 파일을 가리키는 이름은 거부하고 조각을 하나도 보내지 않는다
    Given 로그 폴더의 부모 폴더에 appsettings.json이 있고, 로그 폴더 옆 폴더 logs2에 agent-20261119.log가 있는 서비스 호스트
    When 포털이 log_file_download{fileName:"../appsettings.json"}을 보낸다
    Then 응답의 글자는 contracts/portal-ws/log-file-download-error.agent.json과 바이트까지 같다
    And chunkData가 있는 메시지는 나가지 않는다
    And fileName "..\\logs2\\agent-20261119.log"를 보내도 message "Invalid path: ..\\logs2\\agent-20261119.log"로 거부한다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit (임시 폴더)
  @PORTAL-003/S-39 @unit @csharp
  Scenario Outline: 보낼 바이트는 많아야 10MB이고 큰 압축 파일은 거부한다
    Given 로그 폴더의 <파일>이 <크기>바이트이다
    When 에이전트가 보낼 바이트를 읽는다
    Then 결과는 <결과>이다

    Examples:
      | 파일 | 크기 | 결과 |
      | agent-20261118.log | 10485760 | 파일 전체 10485760바이트 |
      | agent-20261118.log | 12000000 | 파일의 마지막 10485760바이트(1514240번째 바이트부터) |
      | agent-20261117.log.gz | 10485760 | 파일 전체 10485760바이트 |
      | agent-20261117.log.gz | 10485761 | 거부, message "File too large: agent-20261117.log.gz (10485761 bytes, limit 10485760)" |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-003/S-40 @feature @csharp
  Scenario: 조각을 보내는 동안 파일에 더해진 줄은 보내지 않는다
    Given 로그 폴더에 2,000,000바이트의 agent-20261119.log가 있는 서비스 호스트
    And 메모리 모의 포털은 첫 조각을 받은 순간 그 파일에 1,000바이트를 더한다
    When 포털이 log_file_download{fileName:"agent-20261119.log"}를 보낸다
    Then totalChunks는 2이다
    And 두 chunkData를 풀어 이으면 요청을 받은 순간의 2,000,000바이트와 같다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-003/S-41 @feature @csharp
  Scenario Outline: 조각을 보내는 중에 끊기거나 멈추면 남은 조각을 보내지 않고 다시 보내지도 않는다
    Given 로그 폴더에 10,485,760바이트의 agent-20261118.log가 있는 서비스 호스트
    And 메모리 모의 포털은 세 번째 조각(chunkIndex 2)을 받은 순간 <사건>
    When 포털이 log_file_download{fileName:"agent-20261118.log"}를 보낸다
    Then 나간 조각의 chunkIndex는 0, 1, 2뿐이다
    And 경고 L312 "로그 파일 보내기를 멈췄습니다: agent-20261118.log (조각 3/7개 보냄, <원인>)"이 남는다
    And 에이전트가 다시 연결한 뒤에도 chunkIndex 3~6은 나가지 않는다

    Examples:
      | 사건 | 원인 |
      | Close 프레임을 보내 연결을 끊는다 | 포털 연결 끊김 |
      | 서비스 멈춤을 시작시킨다 | 서비스 멈춤 |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-003/S-42 @feature @csharp
  Scenario: 조각 사이에 heartbeat가 끼어 나가도 조각 순서는 유지된다
    Given 로그 폴더에 4,718,592바이트의 agent-20261118.log가 있는 서비스 호스트
    And 메모리 모의 포털은 조각 메시지마다 보내기를 HeartbeatIntervalSec보다 길게 늦춘다
    When 포털이 log_file_download{fileName:"agent-20261118.log"}를 보낸다
    Then 포털이 받은 메시지 가운데 heartbeat가 조각 메시지 사이에 하나 이상 있다
    And 조각 메시지만 골라 보면 chunkIndex는 0, 1, 2 순서이고 totalChunks는 모두 3이다
    And 어떤 메시지의 프레임도 다른 메시지와 섞이지 않는다
```

## 6. 응답 모양과 계약 예시

이 절은 다섯 메시지의 응답이 같은 이름과 `header`로 시작하고, 예시 파일과 글자가 같은지 확인합니다. 근거는 BR-1~BR-7, BR-57입니다.

```gherkin
Feature: 에이전트의 로그 메시지 글자는 포털과의 계약 예시와 같다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-003/S-43 @unit @csharp
  Scenario Outline: 에이전트가 만든 로그 메시지는 예시 파일과 바이트까지 같다
    Given 예시 값(agentId "DC01", agentIp "10.0.70.5")과 <입력>
    When 에이전트가 보낼 메시지를 만든다
    Then 글자는 contracts/portal-ws/<파일>에서 끝 줄바꿈을 지운 바이트와 같다

    Examples:
      | 입력 | 파일 |
      | 수준 변경 성공 INFO에서 DEBUG | log-level-change.agent.json |
      | 수준 변경 디스크 거부(사용률 96, 기준 95, 지금 INFO) | log-level-change-disk.agent.json |
      | 최근 줄 두 개(line-1, line-2) | log-runtime.agent.json |
      | 로그 파일 없음 | log-runtime-empty.agent.json |
      | 새 줄 하나(line-3) | log-runtime-appended.agent.json |
      | log_runtime_stop 응답 | log-runtime-stop.agent.json |
      | 파일 두 개 목록 | log-file-list.agent.json |
      | 바이트 "line-1\n"의 조각 | log-file-download-chunk.agent.json |
      | 이름 "../appsettings.json" 거부 | log-file-download-error.agent.json |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-003/S-44 @unit @csharp
  Scenario Outline: 포털 요청 예시를 읽고 같은 messageType으로 header부터 응답한다
    Given contracts/portal-ws/<요청 파일>의 글자
    When 에이전트가 요청을 읽고 응답을 만든다
    Then 응답의 messageType은 "<messageType>"이다
    And 응답 payload의 첫 키는 "header"이다

    Examples:
      | 요청 파일 | messageType |
      | log-level-change.portal.json | log_level_change |
      | log-runtime.portal.json | log_runtime |
      | log-runtime-stop.portal.json | log_runtime_stop |
      | log-file-list.portal.json | log_file_list |
      | log-file-download.portal.json | log_file_download |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-003/S-45 @feature @csharp
  Scenario: 포털이 보낸 log_runtime_appended는 모르는 메시지로 무시한다
    Given 메모리 모의 포털에 연결된 서비스 호스트
    When 포털이 {"messageType":"log_runtime_appended","data":{"lines":["x"]}}를 보낸다
    Then 경고 PORTAL-001 L8 "알 수 없는 포털 메시지를 무시합니다: log_runtime_appended"가 남는다
    And 에이전트는 응답하지 않고 연결을 유지한다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-003/S-46 @feature @csharp
  Scenario Outline: 처리가 붙은 로그 메시지에는 아직 처리하지 않는다는 경고가 남지 않는다
    Given 메모리 모의 포털에 연결된 서비스 호스트
    When 포털이 contracts/portal-ws/<요청 파일>의 메시지를 보낸다
    Then 경고 PORTAL-001 L17은 남지 않는다
    And 에이전트는 messageType "<messageType>"으로 응답한다

    Examples:
      | 요청 파일 | messageType |
      | log-level-change.portal.json | log_level_change |
      | log-runtime.portal.json | log_runtime |
      | log-runtime-stop.portal.json | log_runtime_stop |
      | log-file-list.portal.json | log_file_list |
      | log-file-download.portal.json | log_file_download |
```

## 7. Collector 목록

이 절은 포털 REST로 Collector 목록을 묻는 요청, 응답을 읽는 규칙과 경고, 묻는 때와 실패의 영향을 확인합니다. 근거는 BR-44~BR-54입니다.

```gherkin
Feature: 에이전트는 포털 REST로 실행 중인 Collector 목록을 묻는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-003/S-47 @unit @csharp
  Scenario Outline: 응답 배열에서 실행 중이고 형식이 맞는 노드만 남기고 경고를 정한다
    Given 응답 본문 <본문>
    When 에이전트가 Collector 응답을 읽는다
    Then 실행 중인 노드는 <노드>이다
    And 남는 경고는 <경고>이다

    Examples:
      | 본문 | 노드 | 경고 |
      | contracts/portal-rest/collectors-running.portal.json | c1(10.0.80.11:3030), c2(10.0.80.12:3030) | 없음. 정보 L313 "Collector 목록을 받았습니다: 실행 중 2개 (10.0.80.11:3030, 10.0.80.12:3030)" |
      | contracts/portal-rest/collectors-mixed.portal.json | c1(10.0.80.11:3030) | L316 "상태 값이 없는 Collector 노드를 건너뜁니다: 2번째 노드 (id c2)" |
      | contracts/portal-rest/collectors-none.portal.json | 없음 | L315 "실행 중(RUNNING)인 Collector가 없습니다 (받은 노드 0개)" |
      | [{"id":"c1","ip":"10.0.80.11","grpcPort":3030,"status":"STOPPED"}] | 없음 | L315 "실행 중(RUNNING)인 Collector가 없습니다 (받은 노드 1개)" |
      | [{"id":"c1","ip":" 10.0.80.11 ","grpcPort":3030,"status":"running"}] | c1(10.0.80.11:3030) | 없음 |
      | [{"id":"c1","ip":"10.0.80.11","grpcPort":3030,"status":null}] | 없음 | L316 "상태 값이 없는 Collector 노드를 건너뜁니다: 1번째 노드 (id c1)"와 L315 |
      | [{"id":"c1","ip":"10.0.80.11","grpcPort":0,"status":"RUNNING"}] | 없음 | L317 "형식이 잘못된 Collector 노드를 건너뜁니다: 1번째 노드 (id c1): grpcPort가 1~65535 정수가 아님"과 L315 |
      | [{"id":"c1","ip":"","grpcPort":3030,"status":"RUNNING"}] | 없음 | L317 "… 1번째 노드 (id c1): ip 없음"과 L315 |
      | [5] | 없음 | L317 "형식이 잘못된 Collector 노드를 건너뜁니다: 1번째 노드 (id ): 객체가 아님"과 L315 |
      | [{"Id":"c1","IP":"10.0.80.11","GrpcPort":3030,"Status":"RUNNING"}] | 없음 | L316 "… 1번째 노드 (id )"와 L315 |
      | status가 없는 노드 25개의 배열 | 없음 | L316 20줄, 그리고 L315 "실행 중(RUNNING)인 Collector가 없습니다 (받은 노드 25개) (건너뛴 노드 5개)" |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-003/S-48 @unit @csharp
  Scenario Outline: 배열이 아니거나 너무 큰 응답은 요청 실패이다
    Given 응답 본문 <본문>
    When 에이전트가 Collector 응답을 읽는다
    Then 결과는 실패이고 원인은 "<원인>"이다

    Examples:
      | 본문 | 원인 |
      | not json | 응답이 JSON 배열이 아님 |
      | {"items":[]} | 응답이 JSON 배열이 아님 |
      | (빈 글자) | 응답이 JSON 배열이 아님 |
      | 1,048,577바이트의 배열 | 응답이 상한 1048576바이트를 넘음 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-003/S-49 @unit @csharp
  Scenario Outline: 요청 주소는 기준 주소 뒤에 /api/cluster/collectors/running을 붙인다
    Given ServerPortalUrl "<주소>"
    When 에이전트가 Collector 목록 요청 주소를 만든다
    Then 결과는 "<요청 주소>"이다

    Examples:
      | 주소 | 요청 주소 |
      | https://mgmt-server:443 | https://mgmt-server:443/api/cluster/collectors/running |
      | http://10.0.0.9:18080/ | http://10.0.0.9:18080/api/cluster/collectors/running |
      | https://portal.example/purplex | https://portal.example/purplex/api/cluster/collectors/running |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-003/S-50 @feature @csharp
  Scenario: 요청은 GET에 Bearer 헤더를 싣고 5초 안에 답이 없으면 시간 초과로 실패한다
    Given 토큰 T를 읽은 서비스 호스트
    And 메모리 REST 모의 포털이 Collector 요청에 6초 뒤에 답한다
    When 서비스가 시작하고 가짜 시계를 6초 옮긴다
    Then 메모리 REST 모의 포털이 받은 요청은 GET "https://mgmt-server:443/api/cluster/collectors/running" 하나이다
    And 그 요청의 헤더 Authorization은 "Bearer tok-9f3a-SECRET", Accept는 "application/json"이다
    And 경고 L314 "포털에서 Collector 목록을 받지 못했습니다: 시간 초과 (5000ms)"가 남는다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-003/S-51 @feature @csharp
  Scenario Outline: 성공이 아닌 응답 코드는 그 코드로 실패를 알린다
    Given 메모리 REST 모의 포털이 Collector 요청에 HTTP <코드>로 답하는 서비스 호스트
    When 서비스가 시작한다
    Then 경고 L314 "포털에서 Collector 목록을 받지 못했습니다: <원인>"이 남는다
    And 에이전트가 메모리에 둔 실행 중인 노드 목록은 비어 있다

    Examples:
      | 코드 | 원인 |
      | 401 | HTTP 401 (포털 토큰을 확인하세요) |
      | 404 | HTTP 404 |
      | 503 | HTTP 503 |

  # 위치: Purplex.Agent.Communication.Tests / 등급: unit
  @PORTAL-003/S-52 @unit @csharp
  Scenario Outline: Collector 요청의 인증서 판단은 포털 WebSocket과 같은 포털 TLS 규칙을 쓴다
    Given 설정 <설정>과 테스트가 메모리에서 만든 서버 인증서 <인증서>
    When REST 어댑터와 WebSocket 어댑터가 각각 이 인증서를 판단한다
    Then 두 판단은 모두 <결과>이다

    Examples:
      | 설정 | 인증서 | 결과 |
      | PortalInsecureSkipVerify true | 자체 서명, 이름 mgmt-server | 수락 |
      | TlsCaCertPath가 사내 CA | 사내 CA 서명, 이름 mgmt-server | 수락 |
      | TlsCaCertPath가 사내 CA | 사내 CA 서명, 이름 other-host | 수락 |
      | TlsCaCertPath가 사내 CA | 다른 CA 서명, 이름 mgmt-server | 거부 |
      | 둘 다 기본값 | 자체 서명, 이름 mgmt-server | 거부 |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-003/S-53 @feature @csharp
  Scenario: 서비스 시작 때 WebSocket 연결을 기다리지 않고 Collector 목록을 한 번만 묻는다
    Given 메모리 모의 포털이 WebSocket 핸드셰이크를 늘 HTTP 503으로 거부하는 서비스 호스트
    And 메모리 REST 모의 포털이 contracts/portal-rest/collectors-running.portal.json으로 답한다
    And 설정 ClusterDiscoveryIntervalSec가 0이다(다시 묻기를 끈 상태, COLL-001 BR-35)
    When 서비스가 시작하고 가짜 시계를 120초 옮긴다
    Then 메모리 REST 모의 포털이 받은 Collector 요청은 하나이다
    And 정보 L313이 남는다
    And 에이전트가 메모리에 둔 실행 중인 노드 목록은 c1(10.0.80.11:3030), c2(10.0.80.12:3030)이다
    And 서비스 시작은 Collector 응답을 기다리지 않고 끝난다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-003/S-54 @feature @csharp
  Scenario: Collector 목록을 받지 못해도 보호와 포털 연결과 상태 사유에 영향이 없다
    Given 메모리 REST 모의 포털이 Collector 요청에 HTTP 503으로 답하는 서비스 호스트
    And 설정 ClusterDiscoveryIntervalSec가 0이다(다시 묻기를 끈 상태, COLL-001 BR-35)
    When 서비스가 시작하고 포털 WebSocket에 연결된다
    Then 서비스는 실행 중이다
    And LDAP·RPC 보호 시작 경로가 Collector 목록이 없을 때와 같은 결과로 진행된다
    And heartbeat의 status는 "running"이고 message는 ""이다
    And 에이전트는 Collector 목록을 다시 묻지 않는다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-003/S-55 @feature @csharp
  Scenario: 콘솔 실행과 운영 명령은 Collector 목록을 묻지 않는다
    Given 메모리 REST 모의 포털
    When 에이전트를 서비스 모드가 아닌 콘솔 호스트로 시작해 10초 뒤 멈춘다
    Then 메모리 REST 모의 포털이 받은 요청은 없다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration (portal.mockLoopback)
  @PORTAL-003/S-56 @integration @csharp
  Scenario: 루프백 모의 포털의 실제 HTTP로 Collector 목록을 받는다
    Given 127.0.0.1의 빈 포트에 연 루프백 모의 포털이 GET /api/cluster/collectors/running에 contracts/portal-rest/collectors-mixed.portal.json으로 답한다
    And ServerPortalUrl은 "http://127.0.0.1:<포트>"이고 토큰은 T이다
    When 에이전트의 REST 어댑터가 Collector 목록을 묻는다
    Then 루프백 모의 포털이 받은 요청의 헤더 Authorization은 "Bearer tok-9f3a-SECRET"이다
    And 실행 중인 노드는 c1(10.0.80.11:3030) 하나이고 L316이 하나 남는다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration (portal.url)
  @PORTAL-003/S-57 @integration @csharp
  Scenario: 실제 포털에서 Collector 목록을 받아 읽는다
    Given 설정 값 portal.url과 비밀 PURPLEX_IT_SECRET_PORTAL_TOKEN
    When 에이전트의 REST 어댑터가 Collector 목록을 묻는다
    Then 요청은 실패하지 않는다
    And 결과는 실행 중인 노드 목록(빈 목록 포함)이고, 모든 노드의 grpcPort는 1~65535이다
```

## 8. 토큰이 새지 않음

이 절은 이 스펙이 더한 출력 어디에도 토큰이 들어가지 않는지 실제 흐름으로 확인합니다. 근거는 BR-54입니다.

```gherkin
Feature: 로그 기능과 Collector 목록은 토큰을 어디에도 남기지 않는다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-003/S-58 @feature @csharp
  Scenario: 토큰 T로 로그 기능과 Collector 목록을 모두 돌려도 T는 어디에도 없다
    Given 토큰 T를 읽고 수준이 DEBUG로 바뀐 서비스 호스트
    And 메모리 REST 모의 포털이 Collector 요청에 HTTP 401로 답한다
    And 포털이 log_runtime{lines:5000}, log_file_list, 오늘 로그 파일의 log_file_download를 차례로 보냈다
    When 가짜 시계를 10초 옮긴 뒤 서비스가 멈춘다
    Then 로그 폴더의 모든 파일 바이트에 "tok-9f3a-SECRET"이 없다
    And 에이전트가 보낸 모든 메시지 글자와, 모든 chunkData를 풀어 이은 바이트에 "tok-9f3a-SECRET"이 없다
    And 수집한 모든 로그 줄과 예외 메시지에 "tok-9f3a-SECRET"이 없다
```

## 9. 실제 포털과 루프백 시험

이 절은 실제 소켓과 실제 포털에서 로그 메시지가 동작하는지 확인합니다. 사람 시험은 테스트 DC에서 합니다. 근거는 BR-56입니다.

```gherkin
Feature: 실제 환경에서 포털 로그 기능이 동작한다

  # 위치: docs/e2e-test-scenario.md / 등급: 사람
  @PORTAL-003/S-59 @manual @csharp
  Scenario: 포털 화면에서 로그 수준을 DEBUG로 바꾸면 DC의 로그 파일에 DBG 줄이 생긴다
    Given 테스트 DC에 설치된 에이전트가 포털에 running으로 보인다
    When 운영자가 포털 화면에서 이 에이전트의 로그 수준을 DEBUG로 바꾼다
    Then 포털 화면이 성공과 이전 수준 INFO, 현재 수준 DEBUG를 보여 준다
    And DC의 C:\ProgramData\PurpleXAgent\logs\agent-<오늘>.log에 [DBG] 줄이 생긴다
    And 서비스를 다시 시작하면 [DBG] 줄이 더 생기지 않는다

  # 위치: docs/e2e-test-scenario.md / 등급: 사람
  @PORTAL-003/S-60 @manual @csharp
  Scenario: 포털 로그 보기 화면이 최근 줄과 새 줄을 보여 주고 닫으면 전송이 멈춘다
    Given 테스트 DC의 에이전트가 포털에 연결되어 있다
    When 운영자가 포털 로그 보기 화면을 열고 DC에서 규칙 파일을 고쳐 로그 줄을 만든 뒤 화면을 닫는다
    Then 화면을 연 직후 최근 줄이 보이고, 고친 뒤 몇 초 안에 새 줄이 보인다
    And 화면을 닫은 뒤 DC 로그에 "실시간 로그 전송을 멈췄습니다: log_runtime_stop"이 남는다

  # 위치: docs/e2e-test-scenario.md / 등급: 사람
  @PORTAL-003/S-61 @manual @csharp
  Scenario: 포털에서 로그 파일 목록을 보고 내려받은 파일이 DC의 파일과 같다
    Given 테스트 DC의 로그 폴더에 2MB가 넘는 지난 날짜 로그 파일이 있다
    When 운영자가 포털에서 로그 파일 목록을 열고 그 파일을 내려받는다
    Then 목록에 그 파일의 이름, 크기, 날짜가 DC와 같게 보인다
    And 내려받은 파일의 SHA-256이 DC에서 Get-FileHash로 구한 값과 같다

  # 위치: docs/e2e-test-scenario.md / 등급: 사람
  @PORTAL-003/S-62 @manual @csharp
  Scenario: 에이전트를 다시 시작하면 포털 로그 보기의 새 줄이 멈춘다
    Given 포털 로그 보기 화면이 열려 새 줄을 받고 있다
    When 운영자가 DC에서 PurplexAgent 서비스를 다시 시작한다
    Then 다시 시작한 뒤에는 화면에 새 줄이 오지 않는다
    And 화면을 다시 열면 최근 줄과 새 줄을 다시 받는다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration (portal.mockLoopback)
  @PORTAL-003/S-63 @integration @csharp
  Scenario: 루프백 모의 포털의 실제 WebSocket으로 로그 파일 조각을 받는다
    Given 127.0.0.1의 빈 포트에 연 루프백 모의 포털과 임시 로그 폴더의 3,145,728바이트 agent-20261118.log
    And 에이전트가 루프백 모의 포털에 연결해 register를 보냈다
    When 루프백 모의 포털이 log_file_download{fileName:"agent-20261118.log"}를 보낸다
    Then 루프백 모의 포털은 log_file_download 메시지 두 개를 chunkIndex 0, 1 순서로 받는다
    And 두 chunkData를 풀어 이으면 파일의 바이트와 같다
```
