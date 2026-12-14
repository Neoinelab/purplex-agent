# PORTAL-004 시나리오

이 문서는 스펙의 동작을 테스트할 수 있는 예로 적습니다. 처음 보는 개발자도 읽을 수 있게 씁니다(`docs/dev/writing-guide.md` 5.2절).

규칙: 시나리오마다 첫 줄 태그 = ID 하나 + 검증 수준 하나(`@unit` / `@feature` / `@contract` / `@manual`) + 언어(`@csharp` / `@native`).
When은 하나, Then은 확인할 수 있는 결과만. 아래에서 `T`는 `LdapRuleApplyTimeoutSec`이고 따로 적지 않으면 10입니다. "가짜 DLL 보고 공급자"와 "메모리 모의 포털"은 PORTAL-002 BR-48의 가짜이고, "가짜 공유 메모리"는 쓴 일련번호와 바이트를 기록합니다(BR-54). 예의 일련번호는 문서B를 8로 쓰고, 다시 쓰기가 9·10·11, 되돌림이 12입니다.

## 1. LDAP 다시 쓰기와 응답 없음

이 절은 LDAP DLL이 보고하지 않을 때 같은 문서를 새 일련번호로 3번 더 쓰고 40초에 되돌리는지, 그 갱신의 어느 일련번호 보고든 결과로 받는지 확인합니다. 근거는 BR-1~BR-5입니다.

```gherkin
Feature: 에이전트는 응답하지 않는 LDAP DLL에 같은 규칙을 새 일련번호로 3번 더 쓴 뒤 되돌린다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-01 @unit @csharp
  Scenario Outline: 보고가 없으면 10초마다 같은 문서를 새 일련번호로 다시 쓰고 40초에 출처별로 처리한다
    Given DLL이 연결돼 있고 마지막 적용 문서가 문서A이며, 출처가 <source>인 문서B를 일련번호 8로 썼다
    When 가짜 시계가 <elapsed>초 지난다
    Then 처음 쓰기 뒤 가짜 공유 메모리에 쓰인 것은 <writes>이다
    And 규칙 파일 처리는 <file>이다
    And 경고 사유는 <warn>이고 실패 사유 "LDAP rules not applied by hook: …"는 켜지지 않았다

    Examples:
      | source      | elapsed | writes                                                     | file          | warn                                      |
      | 포털 배포   | 9       | 없음                                                       | 없음          | 없음                                      |
      | 포털 배포   | 10      | 문서B 일련번호 9                                            | 없음          | LDAP rule config not updated: waiting     |
      | 포털 배포   | 39      | 문서B 일련번호 9, 10, 11                                    | 없음          | LDAP rule config not updated: waiting     |
      | 포털 배포   | 40      | 문서B 일련번호 9, 10, 11과 문서A 일련번호 12(출처 되돌림)      | .bak으로 복원 | LDAP rule config not updated: no_response |
      | 운영자 편집 | 40      | 문서B 일련번호 9, 10, 11과 문서A 일련번호 12(출처 되돌림)      | 그대로        | LDAP rule config not updated: no_response |
      | 시작        | 40      | 문서B 일련번호 9, 10, 11                                    | 그대로        | LDAP rule config not updated: no_response |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-004/S-02 @feature @csharp
  Scenario: 응답하지 않는 DLL에 보낸 LDAP 배포는 바로 성공으로 답하고 40초에 공유 메모리를 되돌린다
    Given 가짜 DLL이 보고하지 않는다
    When 메모리 모의 포털이 LDAP 문서 L1을 배포한다
    Then 응답은 header.success true, message "Configuration updated successfully"이다
    And 40초 뒤 공유 메모리는 이전 문서로 다시 쓰이고 ldap-rules.json은 L1이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-03 @unit @csharp
  Scenario Outline: 갱신이 쓴 어느 일련번호의 일치하는 보고든 확인이고 경고를 끈다
    Given 출처 포털 배포의 문서B를 일련번호 8로 썼고 가짜 시계가 25초 지나 9와 10으로 다시 썼다
    When 일련번호 <seq>의 네 값이 같은 config_updated를 받는다
    Then 문서B가 마지막 적용 문서이고 적용 이력에 sequence <seq>인 항목이 하나 더해진다
    And 경고 사유가 없다
    And 가짜 시계가 40초까지 지나도 더 쓰지 않는다

    Examples:
      | seq |
      | 8   |
      | 10  |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-04 @unit @csharp
  Scenario Outline: 다시 쓰기 중의 거부와 불일치는 지금처럼 처리하고 경고를 끈다
    Given 출처 포털 배포의 문서B를 일련번호 8로 썼고 가짜 시계가 15초 지나 9로 다시 써서 경고 waiting이 켜졌다
    When <report>를 받는다
    Then 경고 사유가 없다
    And 실패 사유는 "<reason>"이다
    And 되돌림은 <rollback>이다

    Examples:
      | report                                                   | reason                                                                       | rollback |
      | 일련번호 9, 문서B 해시, 이유 "bad"의 config_rejected        | LDAP rules not applied by hook: DLL이 거부함 (일련번호 9, 해시 <문서B 해시>): bad | 함       |
      | 일련번호 8, RulesetHash가 다른 config_updated              | LDAP rules not applied by hook: 해시 불일치 (일련번호 8)                       | 하지 않음 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-45 @unit @csharp
  Scenario Outline: 결과가 정해진 뒤 온 같은 갱신의 보고와 다른 문서의 보고는 결과가 아니다
    Given 출처 포털 배포의 문서B를 일련번호 8로 쓰고 9로 다시 썼다
    And <first>를 받아 결과가 정해졌다
    When <second>를 받는다
    Then 적용 이력 항목 수와 상태 사유와 공유 메모리 쓰기는 바뀌지 않는다

    Examples:
      | first                                       | second                                                  |
      | 일련번호 8의 일치하는 config_updated          | 일련번호 9의 일치하는 config_updated                      |
      | 일련번호 8의 일치하는 config_updated          | 일련번호 9, 문서B 해시의 config_rejected                   |
      | 일련번호 9, 문서B 해시의 config_rejected       | 일련번호 8, 문서B 해시의 config_rejected                   |
      | 아무것도(진행 중)                            | 일련번호 9, 다른 문서 해시의 config_rejected               |
```

## 2. 연결 끊김, 새 문서, 쓰기 실패, 적용 이력

이 절은 재는 중 연결이 끊기거나 새 문서가 들어올 때, 다시 쓰기가 실패할 때, 적용 이력과 배포 시각이 어떻게 되는지 확인합니다. 근거는 BR-4·BR-6·BR-7·BR-9입니다.

```gherkin
Feature: 에이전트는 DLL이 연결된 동안에만 다시 쓰기를 센다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-05 @unit @csharp
  Scenario Outline: 끊기면 멈추고 다시 연결되면 다시 쓰기를 처음부터 센다
    Given 일련번호 8의 문서B를 DLL이 연결된 상태에서 썼다
    When <events>
    Then 이 갱신의 다시 쓰기 수는 <rewrites>이고 응답 없음은 <decided>이다

    Examples:
      | events                                               | rewrites | decided |
      | 15초 지나고 끊긴 뒤 1시간 지남                         | 1        | 아님    |
      | 15초 지나고 끊겼다 연결되고 29초 지남                   | 3        | 아님    |
      | 15초 지나고 끊겼다 연결되고 40초 지남                   | 4        | 맞음    |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-06 @unit @csharp
  Scenario: 새 문서를 쓰면 이전 갱신이 끝나고 새 갱신이 처음부터 센다
    Given 일련번호 8의 문서B를 쓰고 15초가 지나 9로 다시 썼다
    When 출처 운영자 편집의 문서C를 일련번호 10으로 쓰고 가짜 시계가 9초 지난다
    Then 문서C 갱신의 다시 쓰기 수는 0이다
    And 경고 사유가 없다
    And 문서B에 대한 다시 쓰기와 되돌림은 더 일어나지 않는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-46 @unit @csharp
  Scenario: 다시 쓰기의 공유 메모리 쓰기가 실패해도 실패 사유 없이 갱신을 이어 간다
    Given 출처 포털 배포의 문서B를 일련번호 8로 썼고 가짜 공유 메모리는 두 번째 다시 쓰기만 실패한다
    When 가짜 시계가 40초 지난다
    Then 가짜 공유 메모리에 성공한 다시 쓰기는 문서B 두 번이다
    And 20초에 경고 로그 "후킹 설정 문서를 공유 메모리에 쓰지 못했습니다: "로 시작하는 줄이 한 번 있다
    And 40초 전에는 실패 사유 "LDAP rules not applied by hook: …"가 한 번도 켜지지 않았다
    And 40초에 응답 없음이 정해지고 경고 사유는 "LDAP rule config not updated: no_response"이다
    And 실패 기록의 attempts는 3이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-47 @unit @csharp
  Scenario: 다시 쓰기가 있어도 적용 이력은 한 항목이고 배포 시각은 처음 쓰기 때다
    Given 출처 포털 배포의 문서B를 10:00:00에 일련번호 8로 썼고 10:00:10과 10:00:20에 9와 10으로 다시 썼다
    When 일련번호 9와 10의 일치하는 config_updated를 차례로 받는다
    Then 적용 이력에 더해진 항목은 하나이고 sequence는 9이다
    And 상태 정보의 lastRuleDeployedAt은 10:00:00이다
```

## 3. 경고 자리의 켜고 끄기와 늦은 보고

이 절은 경고 사유가 남거나 사라지는 때와, 응답 없음으로 끝난 갱신의 늦은 보고를 확인합니다. 근거는 BR-6·BR-8·BR-12입니다.

```gherkin
Feature: 에이전트는 LDAP 규칙 적용 경고를 정해진 때에 켜고 끈다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-07 @unit @csharp
  Scenario Outline: 응답 없음 경고는 다음 새 문서가 확인될 때까지 남는다
    Given 문서B가 일련번호 8~11로 응답 없음이 되어 문서A를 일련번호 12, 출처 되돌림으로 썼다
    When <event>
    Then 경고 사유는 <warn>이다

    Examples:
      | event                                                           | warn                                      |
      | 일련번호 12의 일치하는 config_updated를 받는다                     | LDAP rule config not updated: no_response |
      | 출처 운영자 편집의 문서C를 일련번호 13으로 쓴다                     | LDAP rule config not updated: no_response |
      | 문서C를 일련번호 13으로 쓰고 일치하는 config_updated를 받는다        | 없음                                      |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-08 @unit @csharp
  Scenario: 응답 없음 뒤 늦게 온 보고는 성공이 아니고 되돌린 문서를 한 번만 다시 쓴다
    Given 문서B가 일련번호 8~11로 응답 없음이 되어 문서A를 일련번호 12로 되돌렸다
    When 일련번호 10의 config_updated를 받고 이어서 일련번호 11의 config_updated를 받는다
    Then 문서B는 마지막 적용 문서가 아니다
    And 공유 메모리에 문서A가 일련번호 13, 출처 되돌림으로 한 번만 쓰인다
    And 경고 사유는 "LDAP rule config not updated: no_response"이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-09 @unit @csharp
  Scenario Outline: 되돌린 문서가 응답하지 않아도 더 되돌리지 않고 앞선 사유를 지킨다
    Given 앞선 사유가 <before>이고 문서A를 일련번호 12, 출처 되돌림으로 썼다
    When 가짜 시계가 40초 지난다
    Then 공유 메모리에는 문서A의 다시 쓰기 13, 14, 15만 더 쓰이고 파일 쓰기는 없다
    And 상태는 <status>이다

    Examples:
      | before                                  | status |
      | 없음                                    | warn   |
      | 거부의 실패 사유                          | warn   |
      | 경고 no_response                         | warn   |
```

## 4. 상태 결정과 자리 순서

이 절은 실패·경고 사유로 상태와 메시지를 만드는 규칙과 자리 20개의 순서를 확인합니다. 근거는 BR-10·BR-11·BR-13입니다.

```gherkin
Feature: 에이전트는 실패 사유와 경고 사유로 상태를 정한다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-10 @unit @csharp
  Scenario Outline: 실패가 있으면 fail, 경고만 있으면 warn, 없으면 running이다
    Given 켜진 사유가 <reasons>이다
    When 에이전트가 상태와 메시지를 만든다
    Then 상태는 "<status>"이고 메시지는 "<message>"이다

    Examples:
      | reasons                                          | status  | message                                                                            |
      | 없음                                             | running |                                                                                    |
      | 경고 waiting                                     | warn    | LDAP rule config not updated: waiting                                              |
      | 경고 no_response, 포털 연결                        | fail    | 규칙 갱신 실패: LDAP rule config not updated: no_response; Collector disconnected: WebSocket |
      | LDAP 규칙 적용(거부), 경고 no_response              | warn    | 규칙 갱신 실패: LDAP rules not applied by hook: DLL이 거부함 (일련번호 8, 해시 h): x; 규칙 갱신 실패: LDAP rule config not updated: no_response |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-11 @unit @csharp
  Scenario: 자리 20개에 사유를 거꾸로 넣어도 경고 자리는 5번과 6번 사이에 놓인다
    Given 자리 20개에 사유를 마지막 자리부터 하나씩 넣었다
    When 에이전트가 사유 목록을 읽는다
    Then 목록은 HEALTH-001 BR-1 순서이고 경고 사유는 "LDAP rules not applied by hook" 자리 바로 뒤, "RPC rules file invalid" 자리 바로 앞이다
    And 자리는 정확히 20개이다
```

## 5. `warn`이 보이는 곳

이 절은 heartbeat, 상태 파일, `status` 명령에 `warn`이 보이는 모양을 확인합니다. 근거는 BR-14·BR-15입니다.

```gherkin
Feature: 운영자와 포털은 warn 상태를 같은 글자로 본다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-12 @unit @csharp
  Scenario: 경고만 켜진 heartbeat의 바이트가 계약 예시와 같다
    Given heartbeat-running.agent.json과 같은 숫자와 경고 사유 "LDAP rule config not updated: no_response"
    When 에이전트가 heartbeat 봉투를 만든다
    Then 만든 바이트가 contracts/portal-ws/heartbeat-warn.agent.json과 같다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-13 @unit @csharp
  Scenario: 경고만 켜진 상태 파일의 바이트가 계약 예시와 같다
    Given agent-status-running.json과 같은 값과 경고 사유 "LDAP rule config not updated: no_response"
    When 에이전트가 상태 파일 내용을 만든다
    Then 만든 바이트가 contracts/agent-health/agent-status-warn.json과 같다
    And formatVersion은 1이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-14 @unit @csharp
  Scenario: status 명령은 warn 상태 파일을 보여 주고 종료 코드 1로 끝난다
    Given contracts/agent-health/agent-status-warn.json 내용과 timestamp에서 10초 지난 시각
    When status 명령의 출력을 만든다
    Then 첫 줄은 "status: warn"이고 다음 줄은 "reason: LDAP rule config not updated: no_response"이다
    And 오래됨 경고 줄이 없다
    And 종료 코드는 1이다
    And contracts/agent-health/metrics.txt와 같은 값의 지표 텍스트에는 상태 값 줄이 없다
```

## 6. 배포 응답과 배포 차례

이 절은 40초 기다림이 다른 메시지와 뒤의 배포에 주는 영향을 확인합니다. 근거는 BR-17·BR-18입니다.

```gherkin
Feature: 응답하지 않는 LDAP DLL을 기다리는 동안에도 포털 메시지를 처리한다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-15 @unit @csharp
  Scenario: 응답 없음 배포 응답의 바이트가 계약 예시와 같다
    Given LDAP 배포 결과가 응답 없음이고 쓴 수는 4, 되돌림 표시가 없으며 T는 10이다
    When 에이전트가 응답 봉투를 만든다
    Then 만든 바이트가 contracts/portal-ws/ldap-config-push-noresponse.agent.json과 같다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-004/S-16 @feature @csharp
  Scenario: LDAP 배포가 응답 없는 DLL을 기다리는 동안 health와 조회에 바로 답한다
    Given 서비스 호스트, 가짜 DLL 보고 공급자는 연결돼 있지만 보고를 보내지 않는다
    And 메모리 모의 포털이 ldap_config_push를 보냈고 가짜 시계가 25초 지났다
    When 메모리 모의 포털이 health와 ldap_config_pull을 보낸다
    Then 두 응답이 배포 응답보다 먼저 온다
    And 조회 응답의 ruleUpdated는 false이고 notInjectedReason에 reason "waiting", attempts 3인 LDAP 항목이 있다
    And health 응답의 status는 "warn"이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-004/S-17 @feature @csharp
  Scenario: 응답 없는 DLL에 몰린 LDAP 배포 셋은 기다리지 않고 모두 성공으로 답한다
    Given 가짜 DLL이 보고하지 않는다
    When LDAP 배포 셋을 이어서 보낸다
    Then 셋 다 바로 성공이고 ldap-rules.json은 마지막 문서이다
```

## 7. 조회 응답의 형식과 `ruleUpdated`

이 절은 `notInjectedReason`의 자리·키·글자와 `ruleUpdated`의 새 조건을 확인합니다. 근거는 BR-20~BR-25입니다.

```gherkin
Feature: 포털은 조회 응답에서 적용되지 않은 대상과 이유를 본다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-18 @unit @csharp
  Scenario Outline: 조회 응답의 바이트가 계약 예시와 같다
    Given 예시 값 agentId "DC01", agentIp "10.0.70.5"와 <입력>
    When 에이전트가 조회 응답 봉투를 만든다
    Then 만든 바이트가 contracts/portal-ws/<파일>과 같다

    Examples:
      | 입력                                          | 파일                                      |
      | PRD B.5 조회 결과, 항목 없음, ruleUpdated true    | ldap-config-pull.agent.json               |
      | version 없는 RPC 조회, 항목 없음                 | rpc-config-pull-noversion.agent.json      |
      | LDAP 거부 기록 하나                             | ldap-config-pull-rejected.agent.json      |
      | RPC 통로 준비 안 됨과 spoolsv.exe(1234) 3번 실패  | rpc-config-pull-items.agent.json          |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-19 @unit @csharp
  Scenario: 항목은 정렬하고 100개까지 담고 DLL 글자를 다듬는다
    Given RPC 항목 재료가 processId null 하나와 PID 5000부터 4800까지 거꾸로 201개이고, 그중 PID 4800의 거부 이유는 "a\nb"로 시작하는 300글자이다
    When 에이전트가 notInjectedReason을 만든다
    Then 항목은 100개이고 첫 항목의 processId는 null, 둘째는 4800이다
    And PID 4800 항목의 detail에는 "a\u000Ab"가 있고 이유 부분은 256 코드 단위에서 잘려 "…"로 끝난다
    And 각 항목의 키 순서는 protection, reason, processId, processName, attempts, detail, occurredAt이다
    And occurredAt은 "yyyy-MM-ddTHH:mm:ssZ" 형식이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-20 @unit @csharp
  Scenario Outline: ruleUpdated는 지금 조건과 항목 없음이 모두 맞을 때만 참이다
    Given <종류>의 지금 조건은 <조건>이고 항목 수는 <항목>이다
    When 에이전트가 ruleUpdated를 판단한다
    Then 결과는 <값>이다

    Examples:
      | 종류 | 조건 | 항목 | 값    |
      | LDAP | 맞음 | 0    | true  |
      | LDAP | 맞음 | 1    | false |
      | LDAP | 틀림 | 0    | false |
      | RPC  | 맞음 | 0    | true  |
      | RPC  | 맞음 | 150  | false |
      | RPC  | 틀림 | 0    | false |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-004/S-21 @feature @csharp
  Scenario: LDAP 배포가 거부된 뒤의 조회는 거짓과 rejected 항목을 답한다
    Given 서비스 호스트, 디스크는 문서 L0이고 L0이 적용 이력 맨 앞이다
    And 가짜 DLL 보고 공급자는 새 문서에 이유 "rule parse failed"의 config_rejected를 보내고 되돌린 문서에는 일치하는 config_updated를 보낸다
    And 메모리 모의 포털이 문서 L1의 ldap_config_push를 보내 M14 응답을 받았다
    When 메모리 모의 포털이 ldap-config-pull.portal.json을 보낸다
    Then document는 문서 L0이다
    And ruleUpdated는 false이다
    And notInjectedReason은 reason "rejected", processName "lsass.exe", detail이 "LDAP DLL이 규칙을 거부했습니다 (일련번호"로 시작하고 ": rule parse failed"로 끝나는 항목 하나이다
```

## 8. LDAP 항목

이 절은 PRD 16.5절 LDAP 표의 상황이 이유 값으로 바뀌는지 확인합니다. 근거는 BR-26~BR-28·BR-51입니다.

```gherkin
Feature: 에이전트는 LSASS의 상황을 미적용 항목 하나로 알린다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-22 @unit @csharp
  Scenario Outline: LDAP 상황마다 이유와 시도 수와 글자가 정해진다
    Given LDAP 상황이 <상황>이다
    When 에이전트가 LDAP 항목을 만든다
    Then 항목은 reason "<reason>", attempts <attempts>, detail "<detail>"이다

    Examples:
      | 상황                                              | reason      | attempts | detail                                                                         |
      | 실행 계정이 SYSTEM이 아님                           | skipped     | 0        | 실행 계정이 SYSTEM이 아닙니다                                                     |
      | 함수 위치를 구하지 못함                              | skipped     | 0        | 함수 위치를 구하지 못했습니다                                                      |
      | LSASS가 RunAsPPL                                  | skipped     | 0        | LSASS가 보호 프로세스라 주입을 건너뛰었습니다 (RunAsPPL 확인 필요)                    |
      | 주입 두 번째 시도 중                                | waiting     | 2        | LSASS에 DLL을 주입하는 중입니다                                                   |
      | 주입 3번 실패(대상 열기, 오류 5)                     | fail        | 3        | 주입 실패 (단계 대상 열기, 오류 5, RunAsPPL 확인 필요)                             |
      | protection_added 30초 초과, 시도 1번                 | time_over   | 1        | protection_added 시간 초과 (30초)                                                |
      | 갱신이 8로 쓰고 9로 다시 씀, 연결됨                    | waiting     | 2        | LDAP DLL의 적용 보고를 기다립니다 (일련번호 9)                                     |
      | 갱신이 8로 씀, 연결 없음                             | waiting     | 1        | LDAP DLL의 이벤트 파이프 연결을 기다립니다 (일련번호 8)                             |
      | 응답 없음 기록 일련번호 8~11, 해시 h                   | no_response | 4        | LDAP DLL이 같은 규칙을 4번 써도 응답하지 않았습니다 (일련번호 8~11, 해시 h)           |
      | 불일치 일련번호 8, 쓴 수 1                            | fail        | 1        | LDAP DLL이 보고한 해시가 에이전트와 다릅니다 (일련번호 8)                           |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-23 @unit @csharp
  Scenario: DLL이 LSASS에 없는 이유가 규칙 기록보다 먼저 보인다
    Given 저장된 거부 기록이 있고, 이번 시작에서 LSASS 주입 3번이 모두 실패했다
    When 에이전트가 LDAP 항목을 만든다
    Then 항목은 하나이고 reason은 "fail", attempts는 3이다
```

## 9. 남겨 두는 미적용 기록

이 절은 되돌린 뒤의 기록이 적용 이력 파일에 저장되고, 다시 시작해도 남고, 정해진 출처로만 지워지는지 확인합니다. 근거는 BR-29~BR-35입니다.

```gherkin
Feature: 되돌린 규칙의 실패 이유는 에이전트를 다시 시작해도 남는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-24 @unit @csharp
  Scenario: 기록과 이력은 서로를 지우지 않는다
    Given 임시 폴더의 rule-apply-history.json에 이력 항목 2개가 있다
    When notApplied에 응답 없음 기록을 쓰고, 이어서 이력 항목 하나를 더한다
    Then 파일의 schemaVersion은 1이다
    And history는 3개이고 새 항목이 맨 앞이다
    And notApplied는 4.3절 키(reason, processId, attempts, detail, occurredAt, sequence, documentHash)를 가진 쓴 그대로의 기록이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-004/S-25 @feature @csharp
  Scenario: 거부로 되돌린 기록은 다시 시작한 뒤의 조회에도 보인다
    Given S-21처럼 문서 L1이 거부되어 L0으로 되돌린 서비스 호스트를 멈췄다
    And 같은 임시 폴더로 서비스 호스트를 다시 시작했고 시작 문서 L0이 확인됐다
    When 메모리 모의 포털이 ldap-config-pull.portal.json을 보낸다
    Then ruleUpdated는 false이고 notInjectedReason에 reason "rejected" 항목이 하나 있다
    And 상태 사유에는 LDAP 규칙 적용 실패 사유와 경고 사유가 없다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-26 @unit @csharp
  Scenario Outline: 기록은 포털 배포와 운영자 편집의 확인으로만 지워진다
    Given 저장된 응답 없음 기록이 있다
    When 출처 <source>의 문서가 확인된다
    Then 기록은 <result>

    Examples:
      | source              | result  |
      | 시작                | 남는다  |
      | 되돌림              | 남는다  |
      | 포털 배포            | 지워진다 |
      | 포털 배포(선적재)     | 지워진다 |
      | 운영자 편집          | 지워진다 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-27 @unit @csharp
  Scenario Outline: 기록이 깨졌으면 무시하고 이력은 그대로 읽는다
    Given rule-apply-history.json의 history는 정상이고 notApplied는 <value>이다
    When 에이전트가 파일을 읽는다
    Then 미적용 기록은 없다
    And history의 맨 앞 항목으로 ruleUpdated를 판단한다
    And 경고 로그는 <log>이다

    Examples:
      | value                       | log                                                                 |
      | 키 없음                     | 없음                                                                |
      | null                        | 없음                                                                |
      | "x"(글자)                   | 적용 이력 파일의 미적용 기록을 읽지 못해 무시합니다: notApplied 형식이 다름 |
      | reason이 빠진 객체            | 적용 이력 파일의 미적용 기록을 읽지 못해 무시합니다: reason 없음           |
```

## 10. RPC 항목

이 절은 PRD 16.5절 RPC 표의 상황이 항목으로 바뀌는지, 조사 캐시가 없을 때 어떤 줄만 만드는지 확인합니다. 근거는 BR-36~BR-40입니다.

```gherkin
Feature: 에이전트는 RPC 프로세스마다 적용되지 않은 이유를 알린다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-28 @unit @csharp
  Scenario Outline: RPC 상황마다 이유와 시도 수와 글자가 정해진다
    Given 현재 RPC 문서는 일련번호 9이고 마지막 조사에서 프로세스 svc.exe(900)는 <분류>이며 <상황>이다
    When 에이전트가 RPC 항목을 만든다
    Then svc.exe(900)의 항목은 reason "<reason>", attempts <attempts>, detail "<detail>"이다

    Examples:
      | 분류       | 상황                                   | reason      | attempts | detail                                            |
      | missing    | 시도 기록 없음                          | waiting     | 0        | 주입을 기다립니다                                    |
      | missing    | 스레드 만들기 오류 5로 1번 실패            | waiting     | 1        | 주입을 다시 시도합니다 (단계 스레드 만들기, 오류 5)       |
      | missing    | 스레드 만들기 오류 5로 3번 실패            | fail        | 3        | 주입 실패 (단계 스레드 만들기, 오류 5)                  |
      | missing    | 스레드 대기 30초 초과 1번                 | time_over   | 1        | 원격 로드 시간 초과 (30초)                            |
      | missing    | 예외 IOException 1번                     | fail        | 1        | 주입 중 예외 (IOException)                           |
      | injected   | 일련번호 9를 거부, 이유 "bad"              | rejected    | 1        | DLL이 거부함 (일련번호 9, 해시 <해시>): bad            |
      | injected   | 다른 해시를 보고                         | fail        | 1        | 해시 불일치 (일련번호 9)                              |
      | injected   | 적용 보고 없음 결과에 있음                 | no_response | 1        | 적용 보고 없음 (일련번호 9)                           |
      | injected   | 처음 injected이고 아직 보고 없음           | waiting     | 1        | 적용 보고를 기다립니다 (일련번호 9)                    |
      | injected   | 일련번호 9를 적용함                       | 없음        | -        | -                                                 |
      | protected  | 보호 프로세스                            | 없음        | -        | -                                                 |
      | wow64      | 32비트                                  | 없음        | -        | -                                                 |
      | unreadable | 정보를 읽지 못함                         | 없음        | -        | -                                                 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-29 @unit @csharp
  Scenario Outline: 통로가 준비되지 않았거나 LSASS를 건너뛰면 그 항목을 만든다
    Given <상황>
    When 에이전트가 RPC 항목을 만든다
    Then 항목은 processId <pid>, processName <name>, reason "<reason>", detail "<detail>"이다

    Examples:
      | 상황                                             | pid  | name      | reason  | detail                                          |
      | 현재 RPC 문서가 아직 없음                          | null | null      | waiting | 규칙 통로가 준비되지 않았습니다                     |
      | lsass.exe(712)가 missing이고 크래시 방지 표시로 건너뜀 | 712  | lsass.exe | skipped | 크래시 반복 방지 표시 때문에 LSASS를 건너뛰었습니다   |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-30 @unit @csharp
  Scenario Outline: 조사 캐시가 없으면 스스로 보고한 프로세스와 시도 기록의 실패를 담는다
    Given 조사 상태가 <조사>이고, 통로는 준비됐으며, svc.exe(900)는 현재 문서를 거부했고, spoolsv.exe(1234)는 시도 기록에서 3번 실패했다
    When 에이전트가 RPC 항목을 만든다
    Then 항목은 svc.exe(900)의 rejected(attempts 1)와 spoolsv.exe(1234)의 fail(attempts 3) 둘이다

    Examples:
      | 조사            |
      | 꺼짐(주기 0)     |
      | 아직 첫 조사 전  |
      | 마지막 조사 실패 |
```

## 11. 주입할 수 없는 RPC 프로세스

이 절은 보호·32비트·정보를 읽지 못한 프로세스가 `ruleUpdated`를 바꾸지 않고 경고 로그를 한 번만 남기는지 확인합니다. 근거는 BR-41~BR-44입니다.

```gherkin
Feature: 원래 주입할 수 없는 RPC 프로세스는 경고 로그에만 남는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-31 @unit @csharp
  Scenario: 보호·32비트·모름 프로세스가 있어도 나머지가 적용하면 ruleUpdated는 참이다
    Given 파일과 현재 RPC 문서의 해시가 같고, injected인 lsass.exe(712)와 spoolsv.exe(2048)가 현재 문서를 적용했다
    And 마지막 조사에서 csrss.exe(600)은 protected, app32.exe(3000)은 wow64, Registry(100)은 unreadable이다
    When 에이전트가 rpc_config_pull의 응답 payload를 만든다
    Then ruleUpdated는 true이고 notInjectedReason은 []이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-32 @unit @csharp
  Scenario Outline: 경고 로그는 프로세스마다 한 번이다
    Given 첫 조사에서 csrss.exe(600, 생성 시각 t1)이 protected, app32.exe(3000)이 wow64, Registry(100, 생성 시각 모름)가 unreadable이어서 W1·W2·W3을 한 번씩 남겼다
    When <event>
    Then 새로 남은 경고는 <logs>이다

    Examples:
      | event                                                                  | logs                                                                  |
      | 같은 결과의 조사가 두 번 더 성공한다                                       | 없음                                                                  |
      | 주입 후보 처리에서 csrss.exe(600, t1)을 보호 프로세스라 건너뛴다              | 없음                                                                  |
      | 다음 조사에서 csrss.exe(600, t2)가 protected이다                            | RPC 보호 프로세스(PPL)라 DLL을 주입하지 않습니다: csrss.exe(600)          |
      | 다음 조사에 csrss.exe(600, t1)이 없고 그다음 조사에 다시 보인다               | RPC 보호 프로세스(PPL)라 DLL을 주입하지 않습니다: csrss.exe(600)          |
      | 서비스를 다시 시작한 뒤 첫 조사가 같은 결과이다                               | W1·W2·W3 한 번씩                                                      |
```

## 12. RPC 주입 다시 시도

이 절은 다시 시도하는 조건, 출처, 횟수, 그리고 다시 시도하지 않는 경우를 확인합니다. 근거는 BR-45~BR-50입니다.

```gherkin
Feature: 에이전트는 DLL이 없는 RPC 프로세스에 3번까지 주입을 시도한다

  # 위치: Purplex.Agent.Core.Tests (Features) / 등급: unit
  @PORTAL-004/S-33 @feature @csharp
  Scenario: 확실한 실패는 정기 조사마다 한 번씩 모두 3번까지 시도한다
    Given 가짜 주입 시도는 svc101.exe(101)에 늘 "스레드 만들기" 오류 5를 돌려준다
    And 새 프로세스 알림으로 첫 시도를 했다
    When 정기 조사가 svc101.exe(101)를 missing으로 세 번 보낸다
    Then 주입 시도는 모두 3번이다
    And 정보 로그 "RPC DLL 주입을 다시 시도합니다 (svc101.exe(101), 2/3번째)"와 "RPC DLL 주입을 다시 시도합니다 (svc101.exe(101), 3/3번째)"가 있다
    And 경고 로그 "RPC DLL 주입을 3번 모두 실패해 더 시도하지 않습니다 (svc101.exe(101), 단계 스레드 만들기, 오류 5)"가 한 번 있다

  # 위치: Purplex.Agent.Core.Tests (Features) / 등급: unit
  @PORTAL-004/S-34 @feature @csharp
  Scenario Outline: 결과를 알 수 없는 실패와 LSASS는 다시 시도하지 않는다
    Given 첫 시도의 결과가 <result>이다
    When 정기 조사가 그 프로세스를 missing으로 두 번 보낸다
    Then 주입 시도는 1번이다

    Examples:
      | result                                           |
      | 스레드 대기 30초 초과                              |
      | 스레드가 끝난 뒤 모듈 목록 읽기 실패                 |
      | 예외 IOException                                  |
      | lsass.exe 전체 경로의 프로세스에서 대상 열기 오류 5   |

  # 위치: Purplex.Agent.Core.Tests (Features) / 등급: unit
  @PORTAL-004/S-35 @feature @csharp
  Scenario Outline: 정기 조사가 아닌 후보와 조사를 끈 경우는 다시 시도하지 않는다
    Given svc101.exe(101)의 첫 시도가 "대상 열기" 오류 5로 실패했고 조사 주기는 <interval>초이다
    When <source>가 svc101.exe(101)를 두 번 보낸다
    Then 주입 시도는 1번이다

    Examples:
      | interval | source              |
      | 60       | 새 프로세스 알림      |
      | 60       | 시작 때 전체 조회     |
      | 0        | 새 프로세스 알림      |

  # 위치: Purplex.Agent.Core.Tests (Features) / 등급: unit
  @PORTAL-004/S-36 @feature @csharp
  Scenario: 정기 조사 한 번에 같은 프로세스는 한 번만 시도한다
    Given svc101.exe(101)의 첫 시도가 "대상 열기" 오류 5로 실패했다
    When 같은 정기 조사 결과에서 온 후보와 새 프로세스 알림 후보가 대기열에서 합쳐져 처리된다
    Then 그 조사 동안 svc101.exe(101)에 대한 시도는 1번 늘어난다

  # 위치: Purplex.Agent.Core.Tests (Features) / 등급: unit
  @PORTAL-004/S-37 @feature @csharp
  Scenario: 로드한 DLL이 스스로 빠지면 다시 시도한다
    Given svc101.exe(101)의 첫 시도가 성공했고, 그 프로세스가 Reason "후킹을 시작하지 못했습니다"의 protection_removed를 보냈다
    When 정기 조사가 svc101.exe(101)를 missing으로 보낸다
    Then 두 번째 주입 시도를 한다
    And 그 전의 RPC 항목은 reason "waiting", detail "주입을 다시 시도합니다 (DLL이 보호를 해제했습니다 (후킹을 시작하지 못했습니다))"이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-38 @unit @csharp
  Scenario: 확정 공백 사유는 시도 수를 덧붙이고 다시 시도를 기다리지 않는다
    Given spoolsv.exe(1234)는 2번 시도했고 svchost.exe(2200)은 시도 기록이 없다
    When 두 프로세스가 두 조사 연속 missing이다
    Then 상태 사유는 "RPC protection not injected: spoolsv.exe(1234, 시도 2번, 이유: 주입 실패 (단계 대상 열기, 오류 5)), svchost.exe(2200)"이다
```

## 13. DLL 해제 사유 나누기

이 절은 해제 사유 글자로 `time_over`와 `fail`을 가르는 규칙과, 그 글자를 네이티브와 에이전트가 같은 예시 파일로 확인하는지 봅니다. 근거는 BR-51입니다.

```gherkin
Feature: 에이전트는 DLL의 해제 사유로 시간 초과와 실패를 가른다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-39 @unit @csharp
  Scenario Outline: 정확히 세 글자만 time_over이다
    Given protection_removed의 Reason이 "<reason>"이다
    When 에이전트가 이유 값을 정한다
    Then 결과는 "<value>"이다

    Examples:
      | reason                                       | value     |
      | 첫 후킹 설정 문서 대기 시간 초과 (10초)          | time_over |
      | 첫 후킹 설정 문서 대기 시간 초과 (25초)          | time_over |
      | 첫 후킹 설정 문서 대기 시간 초과                 | fail      |
      | 첫 RPC 규칙 문서 대기 시간 초과 (25초)           | time_over |
      | 첫 RPC 규칙 문서 대기 시간 초과                  | fail      |
      | 규칙 DLL을 준비하지 못했습니다                   | fail      |
      | 후킹할 RPC 진입점이 없습니다                     | fail      |
      | DLL 작업 오류                                  | fail      |

  # 위치: Purplex.Agent.Core.Tests, purplex-rpc/tests, purplex-ldap/tests / 등급: unit
  @PORTAL-004/S-40 @contract @native @csharp
  Scenario: 해제 사유 예시 파일을 네이티브와 에이전트가 함께 읽는다
    Given contracts/ldap-event/protection-removed-timeout.jsonl과 contracts/rpc-event/protection-removed-timeout.jsonl
    When 양쪽 시험이 이 예시 파일을 읽는다
    Then 네이티브 시험이 같은 필드로 만든 이벤트 줄은 예시 파일과 바이트가 같다
    And RPC DLL 시작 시험이 25초 초과 때 보내는 사유와 LDAP core의 첫 문서 대기 시간 초과 사유 상수는 각 예시 파일의 Reason과 같다
    And 에이전트는 두 줄 모두 "time_over"로 정한다
```

## 14. 로그와 비밀

이 절은 새 로그 문구가 글자 그대로인지, 비밀이 섞이지 않는지 확인합니다. 근거는 BR-53과 4.5절입니다.

```gherkin
Feature: 운영자는 정해진 문구의 로그로 다시 쓰기와 다시 시도를 본다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-41 @unit @csharp
  Scenario Outline: 로그 문구가 4.5절과 같다
    Given <상황>
    When 에이전트가 로그를 남긴다
    Then 로그 한 줄은 "<문구>"이다
    And 로그에 예외 메시지 "비밀 경로"와 규칙 문서 내용이 없다

    Examples:
      | 상황                                          | 문구                                                                                  |
      | 일련번호 9 뒤 두 번째 다시 쓰기                   | LDAP DLL의 적용 보고가 없어 같은 규칙을 새 일련번호로 다시 씁니다 (일련번호 9 → 10, 2/3)    |
      | 일련번호 8~11, 해시 h의 응답 없음                 | 규칙이 적용되지 않았습니다 (일련번호 11, 해시 h): 응답 없음 (같은 규칙을 4번 씀)             |
      | 미적용 기록 쓰기가 메시지 "비밀 경로"의 IOException | 미적용 기록을 적용 이력 파일에 쓰지 못했습니다: IOException                               |
      | 이름이 빈 wow64 프로세스 PID 3000               | RPC 32비트 프로세스라 DLL을 주입하지 않습니다: ?(3000)                                    |
```

## 15. DLL이 있는지 알 수 없거나 조사 결과가 없을 때

이 절은 보호가 빠졌을 수 있는 상황에서 조회가 "적용됨"으로 답하거나 이유를 숨기지 않는지 확인합니다. 근거는 BR-23·BR-24, BR-27의 2a줄과 되돌림 갱신 규칙, BR-39입니다. "조사 상태"의 "꺼짐"은 `RpcInjectionProbeIntervalSec`이 0 이하인 설정입니다.

```gherkin
Feature: 에이전트는 DLL이 있는지 알 수 없으면 적용됐다고 답하지 않고 아는 실패를 숨기지 않는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-48 @unit @csharp
  Scenario Outline: LDAP ruleUpdated는 DLL이 연결돼 있지 않으면 거짓이고 가짜 항목을 만들지 않는다
    Given 적용 이력 맨 앞은 지금 파일과 <이력>이고 DLL은 이벤트 파이프에 <연결>이며, 주입 상황·진행 중인 갱신·실패 기록이 없다
    When 에이전트가 ldap_config_pull의 응답 payload를 만든다
    Then ruleUpdated는 <값>이고 notInjectedReason은 []이다

    Examples:
      | 이력 | 연결        | 값    |
      | 같음 | 연결 없음   | false |
      | 같음 | 연결됨      | true  |
      | 다름 | 연결됨      | false |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-004/S-49 @feature @csharp
  Scenario Outline: DLL 연결이 없는 서비스 호스트의 LDAP 조회는 적용 이력이 같아도 거짓이다
    Given 적용 이력 맨 앞이 규칙 파일과 같은 서비스 호스트가 <상황>이다
    When 메모리 모의 포털이 ldap-config-pull.portal.json을 보낸다
    Then ruleUpdated는 false이고 notInjectedReason은 []이다
    And 주입을 정하기 전의 상황에서 DLL이 연결되면 ruleUpdated는 true이다

    Examples:
      | 상황                                                       |
      | 다시 시작한 직후라 LDAP 시작 경로가 아직 주입을 정하지 않음    |
      | 시작 문서를 확인한 뒤 DLL의 파이프 연결이 끊김                |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-50 @unit @csharp
  Scenario Outline: LDAP 시작 경로가 예외로 끝나면 DLL 연결이 없을 때 fail 항목이 된다
    Given <경로> 시작 경로가 <때> InvalidOperationException으로 끝났고 LDAP DLL은 <연결>이다
    When 에이전트가 LDAP 항목을 만든다
    Then 결과는 <항목>이다

    Examples:
      | 경로 | 때              | 연결      | 항목                                                                       |
      | LDAP | 주입을 정하기 전  | 연결 없음 | fail, attempts 0, processId null, "시작 경로 오류 (InvalidOperationException)" |
      | LDAP | 주입 시도 중      | 연결 없음 | fail, attempts 1, processId 1234, "시작 경로 오류 (InvalidOperationException)" |
      | LDAP | 주입을 정하기 전  | 연결됨    | 항목 없음                                                                    |
      | RPC  | 주입을 정하기 전  | 연결 없음 | 항목 없음                                                                    |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-004/S-51 @feature @csharp
  Scenario: 시작 경로가 실패한 서비스 호스트의 LDAP 조회는 fail 항목을 답하고 DLL이 연결되면 그 항목이 없다
    Given 적용 이력 맨 앞이 규칙 파일과 같고, 다시 시작한 서비스 호스트의 LDAP 시작 경로가 InvalidOperationException으로 끝났다
    When 메모리 모의 포털이 ldap-config-pull.portal.json을 보낸다
    Then ruleUpdated는 false이고 항목은 reason "fail", attempts 0, detail "시작 경로 오류 (InvalidOperationException)" 하나이다
    And DLL이 연결된 뒤의 조회는 항목이 없고 ruleUpdated는 true이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-52 @unit @csharp
  Scenario Outline: 되돌리는 동안에도 거부와 응답 없음 항목이 보인다
    Given 문서B를 8로 쓴 갱신이 <상황>이다
    When 에이전트가 LDAP 항목을 만든다
    Then 항목은 reason "<reason>", attempts <attempts>이고 detail과 시각은 그 실패가 정해진 때의 것이다

    Examples:
      | 상황                                      | reason      | attempts |
      | 거부, 되돌림 대기                          | rejected    | 1        |
      | 거부, 되돌림 중 끊김                       | rejected    | 1        |
      | 운영자 편집 거부, 되돌림 대기               | rejected    | 1        |
      | 응답 없음, 되돌림 대기                      | no_response | 4        |
      | 응답 없음, 되돌림 중 끊김                   | no_response | 4        |
      | 응답 없음, 늦은 보고로 다시 쓴 되돌림 대기    | no_response | 4        |
      | 응답 없음, 되돌림도 응답 없음                | no_response | 4        |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-53 @unit @csharp
  Scenario Outline: 되돌림이 아닌 새 갱신이 진행 중이면 waiting 항목이다
    Given 거부 기록이 있고 <상황>이다
    When 에이전트가 LDAP 항목을 만든다
    Then 항목은 reason "waiting", attempts 1, detail "<detail>"이다

    Examples:
      | 상황                              | detail                                              |
      | 거부 뒤 새 배포, 연결됨             | LDAP DLL의 적용 보고를 기다립니다 (일련번호 10)         |
      | 거부 뒤 새 운영자 편집, 연결 끊김    | LDAP DLL의 이벤트 파이프 연결을 기다립니다 (일련번호 10) |
      | 저장한 거부 기록, 다시 시작한 뒤의 시작 문서 | LDAP DLL의 적용 보고를 기다립니다 (일련번호 8)          |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-54 @unit @csharp
  Scenario Outline: 조사 캐시가 없어도 아는 실패와 스스로 빠진 DLL은 항목이 된다
    Given 조사 상태가 <조사>이고 <프로세스>가 <상황>이다
    When 에이전트가 RPC 항목을 만든다
    Then 항목은 reason "<reason>", attempts <attempts>, detail "<detail>"이다

    Examples:
      | 조사                        | 프로세스            | 상황                        | reason    | attempts | detail                                                        |
      | 꺼짐                        | spoolsv.exe(1234) | 확실한 실패 1번               | fail      | 1        | 주입 실패 (단계 스레드 만들기, 오류 5)                              |
      | 첫 조사 전, 마지막 조사 실패   | spoolsv.exe(1234) | 확실한 실패 1번               | waiting   | 1        | 주입을 다시 시도합니다 (단계 스레드 만들기, 오류 5)                   |
      | 꺼짐, 마지막 조사 실패         | spoolsv.exe(1234) | 확실한 실패 3번               | fail      | 3        | 주입 실패 (단계 스레드 만들기, 오류 5)                              |
      | 첫 조사 전                   | spoolsv.exe(1234) | 30초 초과                    | time_over | 1        | 원격 로드 시간 초과 (30초)                                        |
      | 꺼짐                        | spoolsv.exe(1234) | 예외 IOException             | fail      | 1        | 주입 중 예외 (IOException)                                       |
      | 꺼짐                        | spoolsv.exe(1234) | 성공 뒤 해제                  | fail      | 1        | DLL이 보호를 해제했습니다 (후킹을 시작하지 못했습니다)                 |
      | 첫 조사 전                   | spoolsv.exe(1234) | 성공 뒤 해제                  | waiting   | 1        | 주입을 다시 시도합니다 (DLL이 보호를 해제했습니다 (후킹을 시작하지 못했습니다)) |
      | 꺼짐                        | spoolsv.exe(1234) | 성공 뒤 25초 초과 해제          | time_over | 1        | DLL이 보호를 해제했습니다 (첫 RPC 규칙 문서 대기 시간 초과 (25초))        |
      | 꺼짐                        | spoolsv.exe(1234) | 시도 없이 해제 보고             | fail      | 0        | DLL이 보호를 해제했습니다 (후킹을 시작하지 못했습니다)                 |
      | 꺼짐, 첫 조사 전, 마지막 조사 실패 | lsass.exe(712)    | 크래시 방지 표시로 건너뜀        | skipped   | 0        | 크래시 반복 방지 표시 때문에 LSASS를 건너뛰었습니다                    |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-55 @unit @csharp
  Scenario Outline: 조사 캐시가 없을 때 성공했거나 현재 문서를 적용한 프로세스는 담지 않는다
    Given 조사 상태가 <조사>이고 svc.exe(900)는 3번 실패했으며 spoolsv.exe(1234)는 <상황>이다
    When 에이전트가 RPC 항목을 만든다
    Then 항목은 svc.exe(900)의 것 하나이다

    Examples:
      | 조사             | 상황                      |
      | 꺼짐             | 성공, 보고 없음             |
      | 첫 조사 전        | 성공, 보고 없음             |
      | 꺼짐             | 실패 뒤 현재 문서 적용 보고   |
      | 마지막 조사 실패   | 실패 뒤 현재 문서 적용 보고   |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @PORTAL-004/S-56 @feature @csharp
  Scenario: 조사를 끈 서비스 호스트의 RPC 조회는 실패한 프로세스를 fail 항목으로 답한다
    Given RpcInjectionProbeIntervalSec이 0이고, svc101.exe(101)의 주입이 한 번 실패했으며, 다른 프로세스는 현재 문서를 적용했다
    When 메모리 모의 포털이 rpc_config_pull을 보낸다
    Then ruleUpdated는 false이고 svc101.exe(101) 항목은 reason "fail", attempts 1이다
```

## 16. 테스트 DC 확인

이 절은 개발 PC에서 할 수 없는 실제 주입과 DLL 동작을 사람이 테스트 DC에서 확인합니다. `docs/e2e-test-scenario.md`에 같은 ID 항목을 둡니다.

```gherkin
Feature: 테스트 DC에서 적용 상태 보고가 실제로 동작한다

  @PORTAL-004/S-42 @manual @csharp
  Scenario: LDAP DLL이 응답하지 않으면 같은 규칙을 3번 더 쓰고 40초 뒤 되돌리며 warn을 보인다
    Given 테스트 DC에 에이전트가 설치돼 LSASS에 DLL이 들어 있고, 디버거로 LSASS의 규칙 수신 스레드를 멈출 수 있다
    When 규칙 수신 스레드를 멈춘 채 포털에서 LDAP 규칙을 배포한다
    Then 에이전트 로그에 L1이 세 번 있고 40초 무렵 배포 응답이 바뀐 M15이며 규칙 파일이 이전 문서로 돌아간다
    And heartbeat와 purplex-agent status의 상태가 warn이고 status 종료 코드는 1이다
    And 조회 응답에 no_response 항목이 있고 서비스를 다시 시작해도 남는다
    And 스레드를 풀면 DLL이 되돌린 문서를 적용하고, 다음 배포가 확인되면 항목이 사라진다
    And DLL이 첫 후킹 설정 문서를 10초 넘게 받지 못해 빠지는 경우의 protection_removed 사유가 "첫 후킹 설정 문서 대기 시간 초과 (10초)"와 같다

  @PORTAL-004/S-43 @manual @csharp
  Scenario: DLL을 막은 RPC 서비스에 3번까지만 주입을 시도한다
    Given 테스트 DC에서 백신이나 코드 무결성 정책이 spoolsv.exe에 purplex-rpc.dll 로드를 막는다
    When 서비스를 시작하고 정기 조사를 세 주기 넘게 기다린다
    Then 에이전트 로그에 spoolsv.exe의 주입 시도가 3번이고 R2 경고가 한 번 있다
    And 조회 응답의 spoolsv.exe 항목은 reason "fail", attempts 3이고 ruleUpdated는 false이다
    And lsass.exe에는 다시 시도가 없다

  @PORTAL-004/S-44 @manual @csharp
  Scenario: 보호 프로세스는 경고 로그만 남기고 ruleUpdated를 막지 않는다
    Given 테스트 DC에서 다른 RPC 대상은 모두 주입되어 현재 문서를 적용했다
    When 정기 조사가 여러 번 돈 뒤 rpc_config_pull을 보낸다
    Then 에이전트 로그에 csrss.exe 같은 보호 프로세스의 W1이 프로세스마다 한 번씩만 있다
    And ruleUpdated는 true이고 notInjectedReason은 []이다
```

## 규칙 갱신 실패의 상태

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-57 @unit @csharp
  Scenario: 규칙 갱신 실패만 있으면 warn이고 message에 규칙 갱신 실패를 붙인다
    Given 상태 사유가 규칙 적용 실패, 규칙 파일 오류, 내장 필터 실패, no_response 가운데 하나이다
    When 상태와 message를 만든다
    Then status는 "warn"이고 message는 "규칙 갱신 실패: <사유>"이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @PORTAL-004/S-58 @unit @csharp
  Scenario: 주입 실패나 시작 실패가 있으면 fail이고 규칙 갱신 실패 표시는 그 사유에 붙지 않는다
    Given 주입 실패 또는 보호 시작 실패 사유와 규칙 적용 실패 사유가 함께 있다
    When 상태와 message를 만든다
    Then status는 "fail"이고 "규칙 갱신 실패: "는 규칙 적용 실패 사유에만 붙는다
