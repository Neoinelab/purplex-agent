# COLL-001 시나리오

이 문서는 스펙의 동작을 테스트할 수 있는 예로 적습니다. 처음 보는 개발자도 읽을 수 있게 씁니다(`docs/dev/writing-guide.md` 5.2절).

- 시나리오마다 첫 줄 태그에 ID 하나, 검증 수준 하나, 언어를 적습니다. 수준은 `@unit`(코드 한 덩어리), `@feature`(실제 Core와 어댑터를 조립하고 외부 경계만 가짜로 바꿈), `@contract`(C#과 C++가 같은 예시 파일을 읽음), `@integration`(외부 시스템 하나와 연동), `@manual`(사람이 테스트 DC에서 시험)입니다. 언어는 `@native`(C++)와 `@csharp`(C#)입니다.
- `@unit`·`@feature`·`@contract`는 unit 등급이라 빌드 단계에서 돌고 소켓을 쓰지 않습니다(BR-79). `@integration`은 `tools/run-integration-tests.ps1`이 돌립니다(BR-80·BR-81). `@manual`은 `docs/e2e-test-scenario.md`에 같은 ID의 행을 둡니다.
- 각 시나리오 위의 `# 위치:` 주석은 테스트를 둘 곳입니다.
- When은 하나만 쓰고, Then에는 확인할 수 있는 결과만 씁니다.
- 시간은 가짜 시계의 밀리초로 적습니다. "0ms"는 시나리오가 시작한 시각입니다.
- "메모리 gRPC 호출 가짜"는 BR-79의 가짜입니다. 노드 주소마다 연결 실패, 쓰기 지연, 끊김, 닫기 응답을 테스트가 정하고, 받은 호출 경로·메시지·연결 수를 기록합니다.
- 별도 말이 없으면 에이전트 ID는 `DC01`, `agent_ip`는 `10.0.70.5`, `GrpcTls`는 `false`, 설정은 기본값입니다.

| 수준·언어 | 등급 | 수 | 시나리오 |
| --- | --- | --- | --- |
| `@contract @native @csharp` | unit | 1 | S-01 |
| `@unit @native` | unit | 2 | S-02, S-03 |
| `@unit @csharp` | unit | 57 | S-04~S-22, S-24~S-26, S-28, S-30~S-44, S-46~S-52, S-54~S-60, S-75, S-76, S-78, S-80~S-82 |
| `@feature @csharp` | unit | 9 | S-23, S-27, S-29, S-45, S-53, S-61, S-62, S-73, S-74 |
| `@integration @csharp` | integration | 6 | S-63~S-68 |
| `@manual` | 등급 밖 | 4 | S-69~S-72 |
| 합계 | | 79 | |

## 1. 맞은 규칙 JSON 없애기

이 절은 LDAP DLL이 이벤트 줄에서 `MatchedRuleJson`을 빼고, 에이전트가 예전 줄도 계속 읽고, 규칙 DLL이 그 함수를 내보내지 않는지 확인합니다. 근거는 BR-1~BR-8입니다.

```gherkin
Feature: LDAP 이벤트에는 맞은 규칙의 이름만 남고 JSON은 만들지 않는다

  # 위치: purplex-ldap-tests(event_line_tests.cpp) + Purplex.Agent.Core.Tests(Events/LdapEventLineReaderTests.cs)
  @COLL-001/S-01 @contract @native @csharp
  Scenario Outline: 고친 이벤트 예시를 양쪽이 같게 만들고 읽는다
    Given contracts/ldap-event/<id>.jsonl과 <id>.fields.tsv에 MatchedRuleJson 키와 행이 없다
    When 네이티브가 필드 값으로 줄을 만들고 C#이 예시 줄을 읽는다
    Then 네이티브가 만든 바이트는 .jsonl과 같다
    And C#이 읽은 값은 .fields.tsv의 모든 행과 같다
    Examples:
      | id                    |
      | search-blocked        |
      | add-allowed           |
      | modifydn              |
      | extended              |
      | escape                |
      | search-limit-exceeded |

  # 위치: purplex-ldap-tests(event_line_tests.cpp)
  @COLL-001/S-02 @unit @native
  Scenario: 차단 이벤트 줄의 키는 20개이고 RulesetHash 다음이 ExemptedRuleIndex다
    Given 맞은 규칙 이름이 "LAPS 비밀번호 읽기 차단"이고 판정이 Blocked인 검색 이벤트
    When 일반 이벤트 줄을 만든다
    Then 줄의 키는 4.3절 표의 20개가 그 순서대로다
    And 줄에 "MatchedRuleJson" 글자가 없다
    And "MatchedRuleName":"LAPS 비밀번호 읽기 차단" 뒤에 "Overrode", "RulesetHash", "ExemptedRuleIndex"가 차례로 온다

  # 위치: purplex-ldap-tests(event_line_tests.cpp)
  @COLL-001/S-03 @unit @native
  Scenario Outline: 줄 상한 4 MiB는 키가 빠진 뒤에도 그대로다
    Given 줄바꿈을 포함해 <size>바이트가 되도록 Dn, Filter, NewDn, Oid, ExemptedRuleName에 긴 글을 나눠 담은 이벤트
    When 일반 이벤트 줄을 만든다
    Then 결과는 <result>다
    Examples:
      | size    | result |
      | 4194304 | built  |
      | 4194305 | dropped |

  # 위치: Purplex.Agent.Core.Tests(Events/LdapEventLineReaderTests.cs)
  @COLL-001/S-04 @unit @csharp
  Scenario: 예전 DLL이 보낸 MatchedRuleJson 키가 있는 줄도 읽는다
    Given search-blocked.jsonl의 RulesetHash 뒤에 "MatchedRuleJson":"{\"name\":\"x\"}"를 끼운 줄
    When 에이전트가 줄을 읽는다
    Then 줄은 버려지지 않고 읽기 실패 수는 0이다
    And 읽은 값은 search-blocked.fields.tsv의 모든 행과 같다

  # 위치: Purplex.Agent.Core.Tests(Rules/), 실제 purplex-rules.dll을 읽음(외부 시스템 아님, HAR-002 BR-2)
  @COLL-001/S-05 @unit @csharp
  Scenario: 규칙 DLL은 맞은 규칙 JSON 함수를 내보내지 않는다
    Given 빌드한 purplex-rules.dll
    When 내보내기 "purplex_rules_policy_rule_json"과 "purplex_rules_policy_rule_name"을 찾는다
    Then purplex_rules_policy_rule_json은 없고 purplex_rules_policy_rule_name은 있다
    And purplex_rules_abi_version()은 1이다
```

## 2. 통신 규격 파일

이 절은 빌드한 메시지 정의가 규격 표와 같고, 호출 경로가 BR-10대로인지 확인합니다. Collector 쪽 코드는 저장소에 없으므로 C#만 확인합니다(BR-83). 근거는 BR-9~BR-16입니다.

```gherkin
Feature: 에이전트와 Collector는 같은 필드 번호를 쓴다

  # 위치: Purplex.Agent.Communication.Tests(Collector/)
  @COLL-001/S-06 @unit @csharp
  Scenario: 빌드한 메시지 정의는 field-numbers.tsv와 같다
    Given contracts/collector-grpc/field-numbers.tsv
    When 빌드한 LdapEvent, RpcEvent, IngestSummary, ClusterMembersRequest, CollectorMember, ClusterMembersReply의 정의를 표와 비교한다
    Then 메시지마다 필드 이름, 번호, 형식, 반복 여부가 표와 같고 표에 없는 필드가 없다
    And LdapEvent는 번호 30과 이름 "matched_rule_json"을 예약한다
    And RpcEvent는 번호 10, 16, 24를 예약한다

  # 위치: Purplex.Agent.Communication.Tests(Collector/)
  @COLL-001/S-07 @unit @csharp
  Scenario Outline: 세 호출의 경로와 방식
    Given 빌드한 클라이언트 코드
    When <서비스>의 <메서드> 정의를 읽는다
    Then 호출 경로는 "<경로>"이고 방식은 <방식>이다
    And 메시지 형식의 C# 네임스페이스는 Purplex.Agent.Grpc다
    Examples:
      | 서비스              | 메서드            | 경로                                                        | 방식              |
      | LdapEventCollector  | IngestEvents      | /purplex.collector.v1.LdapEventCollector/IngestEvents       | 클라이언트 스트리밍 |
      | RpcEventCollector   | IngestRpcEvents   | /purplex.collector.v1.RpcEventCollector/IngestRpcEvents     | 클라이언트 스트리밍 |
      | AgentClusterService | GetClusterMembers | /purplex.collector.v1.AgentClusterService/GetClusterMembers | 요청 하나 응답 하나 |
```

## 3. 이벤트를 메시지로 바꾸기

이 절은 정규화된 이벤트가 4.4절 표대로 보낼 값이 되는지 확인합니다. 예시 파일은 `contracts/collector-grpc/`의 `.fields.tsv`입니다. 근거는 BR-17~BR-32입니다.

```gherkin
Feature: Collector는 DLL이 본 사실을 정해진 필드로 받는다

  # 위치: Purplex.Agent.Core.Tests(Collector/) + Purplex.Agent.Communication.Tests(Collector/, 같은 값을 메시지로 옮긴 결과)
  @COLL-001/S-08 @unit @csharp
  Scenario: LDAP 차단 검색을 바꾼다
    Given contracts/ldap-event/search-blocked.jsonl을 읽어 정규화한 이벤트
    When 보낼 값을 만들고 메시지로 옮긴다
    Then 메시지의 필드는 ldap-search-blocked.fields.tsv의 모든 행과 같다
    And 30번 필드는 메시지에 없다

  # 위치: Purplex.Agent.Core.Tests(Collector/)
  @COLL-001/S-10 @unit @csharp
  Scenario Outline: LDAP Operation을 event_type으로 바꾼다
    Given Operation이 "<operation>"인 LDAP 이벤트
    When 보낼 값을 만든다
    Then event_type은 "<event_type>"이다
    Examples:
      | operation          | event_type         |
      | search             | LDAP_SEARCH_CALL   |
      | add                | LDAP_ADD_CALL      |
      | delete             | LDAP_DELETE_CALL   |
      | modify             | LDAP_MODIFY_CALL   |
      | modifydn           | LDAP_MODIFYDN_CALL |
      | compare            | LDAP_COMPARE_CALL  |
      | extended           | LDAP_EXTENDED_CALL |

  # 위치: Purplex.Agent.Core.Tests(Collector/) + Purplex.Agent.Communication.Tests(Collector/)
  @COLL-001/S-11 @unit @csharp
  Scenario Outline: RPC 이벤트를 바꾼다
    Given contracts/rpc-event/<입력>.jsonl을 읽어 정규화한 이벤트
    When 보낼 값을 만들고 메시지로 옮긴다
    Then 메시지의 필드는 contracts/collector-grpc/<기대>.fields.tsv의 모든 행과 같다
    Examples:
      | 입력             | 기대                 |
      | call-blocked-tcp | rpc-call-blocked-tcp |
      | call-ipv6        | rpc-call-ipv6        |

  # 위치: Purplex.Agent.Core.Tests(Collector/)
  @COLL-001/S-12 @unit @csharp
  Scenario: message_id는 이벤트 하나에 한 번만 정한다
    Given 처리 단계가 메모리 큐에 넣으며 message_id를 붙인 LDAP 이벤트 E1과 E2
    When E1의 보낼 값을 두 번 만들고 E2의 보낼 값을 한 번 만든다
    Then 세 message_id는 모두 정규식 ^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$에 맞는다
    And E1의 두 값은 같고 E2의 값은 E1과 다르다
    And 각 값은 그 이벤트에 붙은 message_id와 같다

  # 위치: Purplex.Agent.Core.Tests(Collector/)
  @COLL-001/S-13 @unit @csharp
  Scenario Outline: 주소를 IPv4 형식에 맞춘다
    Given 주소 글자 "<받은 글자>"
    When 주소를 맞춘다
    Then 결과는 "<보내는 글자>"다
    Examples:
      | 받은 글자        | 보내는 글자   |
      | 10.0.0.5         | 10.0.0.5      |
      | ::ffff:10.0.0.5  | 10.0.0.5      |
      | ::1              | 127.0.0.1     |
      | fe80::1%4        | fe80::1       |
      | 2001:DB8::1      | 2001:db8::1   |
      |                  |               |
      | not-an-ip        | not-an-ip     |

  # 위치: Purplex.Agent.Core.Tests(Collector/)
  @COLL-001/S-14 @unit @csharp
  Scenario Outline: 시각과 요청 값 크기를 바꾼다
    Given Timestamp <ms>, RequestValueSize <size>인 LDAP 이벤트
    When 보낼 값을 만든다
    Then timestamp는 초 <초>, 나노초 <나노초>이고 request_value_size는 <보낼 크기>다
    Examples:
      | ms            | size       | 초         | 나노초    | 보낼 크기  |
      | 1700000000123 | 0          | 1700000000 | 123000000 | 0          |
      | 1700000000000 | 2147483647 | 1700000000 | 0         | 2147483647 |
      | 1700000000999 | 2147483648 | 1700000000 | 999000000 | 2147483647 |

  # 위치: Purplex.Agent.Core.Tests(Collector/)
  @COLL-001/S-15 @unit @csharp
  Scenario Outline: RPC Operation을 event_type으로 바꾼다
    Given Operation이 "<operation>"이고 Action이 "<action>"인 RPC 이벤트
    When 보낼 값을 만든다
    Then event_type은 "<event_type>"이다
    Examples:
      | operation          | action  | event_type         |
      | call               | Allowed | RPC_CALL           |
      | call               | Blocked | RPC_CALL           |

  # 위치: Purplex.Agent.Communication.Tests(Collector/)
  @COLL-001/S-77 @unit @csharp
  Scenario Outline: 에이전트 자체에 대한 이벤트는 Collector로 보내지 않는다
    Given 전송 대상 노드가 <노드 수>개인 전송 창구와 <채널>의 <operation> 이벤트
    When 이벤트를 보낸다
    Then 결과는 "보냄"이다
    And 어느 노드에도 스트림을 열지 않고 보낸 이벤트 기록도 남지 않는다
    Examples:
      | 채널 | operation          | 노드 수 |
      | LDAP | dll_counters       | 1       |
      | LDAP | config_updated     | 1       |
      | LDAP | config_rejected    | 1       |
      | LDAP | protection_added   | 1       |
      | LDAP | protection_removed | 1       |
      | RPC  | dll_counters       | 1       |
      | RPC  | config_updated     | 1       |
      | RPC  | config_rejected    | 1       |
      | RPC  | protection_added   | 1       |
      | RPC  | protection_removed | 1       |
      | RPC  | dll_counters       | 0       |

  # 위치: Purplex.Agent.Core.Tests(Collector/)
  @COLL-001/S-16 @unit @csharp
  Scenario Outline: 인증 번호를 이름으로 바꾼다
    Given AuthnLevel <level>, AuthnSvc <svc>인 RPC 호출 이벤트
    When 보낼 값을 만든다
    Then authn_level은 "<level 이름>"이고 authn_svc는 "<svc 이름>"이다
    Examples:
      | level | svc | level 이름    | svc 이름     |
      | 1     | 0   | NONE          | NONE         |
      | 2     | 9   | CONNECT       | NEGOTIATE    |
      | 3     | 10  | CALL          | WINNT        |
      | 4     | 14  | PKT           | GSS_SCHANNEL |
      | 5     | 16  | PKT_INTEGRITY | KERBEROS     |
      | 6     | 30  | PKT_PRIVACY   | 30           |
      | 0     | -1  | UNKNOWN       | UNKNOWN      |
      | -1    | 16  | UNKNOWN       | KERBEROS     |
      | 7     | 10  | UNKNOWN       | WINNT        |

  # 위치: Purplex.Agent.Core.Tests(Collector/)
  @COLL-001/S-17 @unit @csharp
  Scenario Outline: 판정, 심각도, 맞은 규칙 이름
    Given <채널> 이벤트의 Action "<Action>"과 MatchedRuleName "<이름>"
    When 보낼 값을 만든다
    Then action은 "<action>", matched_rule_name은 "<이름>"이고 RPC의 level은 "<level>"이다
    Examples:
      | 채널 | Action  | 이름          | action | level       |
      | LDAP | Blocked | LAPS 차단     | block  | (없음)      |
      | LDAP | Allowed | 관리자 허용   | allow  | (없음)      |
      | LDAP | Allowed |               | allow  | (없음)      |
      | RPC  | Blocked | DRSUAPI 차단  | block  | Warning     |
      | RPC  | Allowed | IPv6 허용     | allow  | Information |
      | RPC  | Allowed |               | allow  | Information |

  # 위치: Purplex.Agent.Core.Tests(Collector/) + Purplex.Agent.Communication.Tests(Collector/)
  @COLL-001/S-19 @unit @csharp
  Scenario: 4,194,304바이트를 넘는 메시지는 보내지 않는다
    Given 메시지 바이트가 4194305바이트가 되도록 Filter를 늘린 LDAP 이벤트와 정상 노드 A
    When 전송 창구에 이벤트를 넘긴다
    Then 결과는 "보낼 수 없음"이고 원인은 "메시지가 상한 4194304바이트를 넘음 (4194305바이트)"이다
    And A에는 아무것도 쓰지 않았다
    And 경고 L407 "너무 큰 이벤트를 Collector로 보내지 않았습니다: LDAP gRPC LDAP_SEARCH_CALL (4194305바이트, 상한 4194304)"가 남고 Filter 글자는 로그에 없다
```

## 4. Collector 찾기와 목록 다시 묻기

이 절은 전송 대상을 정하는 순서, 주기적인 다시 묻기, 포털이 안 될 때 Collector에게 묻기, 로그 줄이기, 전송 대상 반영을 확인합니다. 포털은 메모리 REST 모의 포털입니다. 근거는 BR-33~BR-42입니다.

```gherkin
Feature: 포털이 꺼져도 에이전트는 보낼 Collector를 찾는다

  # 위치: Purplex.Agent.Core.Tests(Collector/)
  @COLL-001/S-20 @unit @csharp
  Scenario Outline: 채널의 전송 대상을 정한다
    Given 찾은 목록 <찾은 목록>, LdapCollectorUrls <LDAP 비상>, RpcCollectorUrls <RPC 비상>
    When LDAP과 RPC의 전송 대상을 정한다
    Then LDAP 대상은 <LDAP 대상>이고 RPC 대상은 <RPC 대상>이다
    Examples:
      | 찾은 목록                     | LDAP 비상             | RPC 비상              | LDAP 대상                                      | RPC 대상              |
      | [10.0.80.11:3030, 10.0.80.12:3030] | [http://10.9.0.1:3030] | []                   | [http://10.0.80.11:3030, http://10.0.80.12:3030] | [http://10.0.80.11:3030, http://10.0.80.12:3030] |
      | []                            | [http://10.9.0.1:3030] | [http://10.9.0.2:3030] | [http://10.9.0.1:3030]                         | [http://10.9.0.2:3030] |
      | []                            | [http://10.9.0.1:3030] | []                   | [http://10.9.0.1:3030]                         | 없음                  |
      | []                            | []                    | []                   | 없음                                           | 없음                  |

  # 위치: Purplex.Agent.Core.Tests(Collector/)
  @COLL-001/S-21 @unit @csharp
  Scenario Outline: 노드를 주소로 바꾼다
    Given 노드 ip "<ip>", 포트 <port>, GrpcTls <tls>
    When 노드 주소를 만든다
    Then 주소는 "<주소>"다
    Examples:
      | ip                       | port | tls   | 주소                                   |
      | 10.0.80.11               | 3030 | false | http://10.0.80.11:3030                 |
      | 10.0.80.11               | 3030 | true  | https://10.0.80.11:3030                |
      | fd00::11                 | 3030 | true  | https://[fd00::11]:3030                |
      | Collector-A.corp.example | 3030 | false | http://collector-a.corp.example:3030   |

  # 위치: Purplex.Agent.Core.Tests(Settings/)
  @COLL-001/S-22 @unit @csharp
  Scenario Outline: ClusterDiscoveryIntervalSec 값 규칙
    Given ClusterDiscoveryIntervalSec 설정 "<값>"
    When 설정을 읽는다
    Then 결과는 <결과>다
    Examples:
      | 값    | 결과                                                                                                         |
      | (없음) | 10초마다 다시 묻기                                                                                           |
      | 0     | 다시 묻지 않음                                                                                               |
      | -5    | 다시 묻지 않음                                                                                               |
      | 3     | 5초마다 다시 묻기, 경고 없음                                                                                 |
      | 5     | 5초마다 다시 묻기                                                                                            |
      | 86400 | 86400초마다 다시 묻기                                                                                        |
      | 86401 | 설정 오류 "설정 오류: Agent:ClusterDiscoveryIntervalSec 값 '86401'이(가) 올바르지 않습니다 (허용: 86400 이하의 정수)" |
      | abc   | 설정 오류 "설정 오류: Agent:ClusterDiscoveryIntervalSec 값 'abc'이(가) 올바르지 않습니다 (허용: 86400 이하의 정수)"   |

  # 위치: Purplex.Agent.Service.Tests(Features/CollectorDiscoveryFeature.cs)
  @COLL-001/S-23 @feature @csharp
  Scenario: 목록은 앞 묻기가 끝난 때부터 주기마다 하나씩 다시 묻는다
    # Given
    Given 서비스 모드, ClusterDiscoveryIntervalSec 10, 모의 포털이 첫 요청에 3000ms 걸려 응답한다
    # When
    When 0ms에 서비스를 시작하고 가짜 시계를 30000ms까지 흘린다
    # Then
    Then 포털 요청 시각은 0ms, 13000ms, 23000ms다(첫 응답이 3000ms에 끝남)
    And 같은 순간에 진행 중인 요청은 언제나 하나 이하다

  # 위치: Purplex.Agent.Core.Tests(Collector/)
  @COLL-001/S-24 @unit @csharp
  Scenario: 포털이 실패하면 찾은 목록, 비상 주소 순서로 Collector에게 묻는다
    Given 찾은 목록 [A, B], LdapCollectorUrls [B, E], RpcCollectorUrls [F], 포털 묻기 실패
    And A는 시간 초과, B는 구성원 [{"node_id":"b","ip":"10.0.80.12","grpc_port":3030},{"node_id":"c","ip":"10.0.80.13","grpc_port":3030}]를 돌려준다
    When 목록 갱신을 한 번 한다
    Then GetClusterMembers를 A, B 순서로 묻고 E와 F에는 묻지 않는다
    And 찾은 목록은 [10.0.80.12:3030, 10.0.80.13:3030]이다
    And A에 대해 경고 L410 "Collector에게서 목록을 받지 못했습니다: http://A: 응답 시간 초과 (5000ms)"를, B에 대해 정보 L411을 남긴다

  # 위치: Purplex.Agent.Core.Tests(Collector/)
  @COLL-001/S-25 @unit @csharp
  Scenario Outline: 아무도 답하지 않으면 직전 목록을 쓴다
    Given 찾은 목록 <이전>, 비상 주소 [E], 포털 묻기 실패, 모든 GetClusterMembers 실패
    When 목록 갱신을 한 번 한다
    Then 찾은 목록은 <이후>이고 LDAP 전송 대상은 <LDAP 대상>이다
    Examples:
      | 이전                | 이후                | LDAP 대상                 |
      | [10.0.80.11:3030]   | [10.0.80.11:3030]   | [http://10.0.80.11:3030]  |
      | []                  | []                  | [E]                       |

  # 위치: Purplex.Agent.Core.Tests(Collector/)
  @COLL-001/S-26 @unit @csharp
  Scenario: 실행 중 0개 응답과 형식이 잘못된 구성원
    Given 포털이 실행 중인 노드 0개를 돌려주고, 찾은 목록 [A]가 구성원 [{"node_id":"x","ip":" ","grpc_port":3030},{"node_id":"y","ip":"10.0.80.14","grpc_port":0},{"node_id":"z","ip":"10.0.80.15","grpc_port":3030}]를 돌려준다
    When 목록 갱신을 한 번 한다
    Then 찾은 목록은 [10.0.80.15:3030]이다
    And 경고 L413 "형식이 잘못된 Collector 구성원을 건너뜁니다: 1번째 (node_id x): ip 없음"과 "… 2번째 (node_id y): grpc_port가 1~65535가 아님"이 남는다

  # 위치: Purplex.Agent.Service.Tests(Features/CollectorDiscoveryFeature.cs)
  @COLL-001/S-27 @feature @csharp
  Scenario: 같은 결과의 묻기는 로그를 되풀이하지 않는다
    # Given
    Given ClusterDiscoveryIntervalSec 10, 모의 포털이 매번 collectors-mixed.portal.json을 돌려주다가 네 번째부터 collectors-running.portal.json을 돌려준다
    # When
    When 서비스를 시작하고 가짜 시계를 35000ms까지 흘린다
    # Then
    Then L316과 L313(실행 중 1개)은 첫 묻기에서 한 번씩만 남는다
    And 네 번째 묻기에서 L313 "Collector 목록을 받았습니다: 실행 중 2개 (10.0.80.11:3030, 10.0.80.12:3030)"이 한 번 남는다

  # 위치: Purplex.Agent.Core.Tests(Collector/)
  @COLL-001/S-28 @unit @csharp
  Scenario: 전송 대상은 TopologyRefreshIntervalSec 안에 반영하고 비어 있으면 바로 반영한다
    Given TopologyRefreshIntervalSec 60, LDAP 전송 대상이 비어 있음
    And 1000ms에 찾은 목록이 [A, B]가 되고, 70000ms에 [B, C]가 된다
    When 가짜 시계를 130000ms까지 흘린다
    Then 1000ms에 LDAP 대상이 [A, B]가 되고 L401이 남는다
    And 70000ms~119999ms 동안 대상은 [A, B]이고, 120000ms 주기에 [B, C]가 되며 L401이 한 번 남는다
    And B의 스트림은 새로 열리지 않고, A의 스트림은 닫기가 시작되며 실패 수는 그대로다

  # 위치: Purplex.Agent.Service.Tests(Features/CollectorDiscoveryFeature.cs)
  @COLL-001/S-29 @feature @csharp
  Scenario: 목록 묻기가 계속 실패해도 상태는 running이다
    # Given
    Given 서비스 모드, 모의 포털이 늘 HTTP 503, 모든 GetClusterMembers 실패, 이벤트 없음
    # When
    When 가짜 시계를 60000ms까지 흘리고 포털이 health를 요청한다
    # Then
    Then 응답의 status는 "running"이고 message에 "Collector"가 없다
```

## 5. 보내기

이 절은 라운드 로빈 순서, 다음 노드로 넘기기, 시간 제한, 쉬는 시간, 연결 나눠 쓰기, 스트림 버리기를 확인합니다. 노드는 메모리 gRPC 호출 가짜입니다. 근거는 BR-43~BR-52입니다.

```gherkin
Feature: 한 Collector가 죽어도 다른 Collector로 이벤트가 간다

  # 위치: Purplex.Agent.Communication.Tests(Collector/)
  @COLL-001/S-30 @unit @csharp
  Scenario: 정상 노드 셋에 돌아가며 보내고 채널마다 따로 센다
    Given LDAP·RPC 전송 대상 [A, B, C], 모두 정상
    When LDAP 이벤트 4개, RPC 이벤트 2개, LDAP 이벤트 2개를 차례로 넘긴다
    Then LDAP 이벤트는 A, B, C, A, B, C로 갔다
    And RPC 이벤트는 A, B로 갔다
    And 모든 결과는 "보냄"이다

  # 위치: Purplex.Agent.Communication.Tests(Collector/)
  @COLL-001/S-31 @unit @csharp
  Scenario: 고른 노드가 끊기면 같은 이벤트를 다음 노드로 넘긴다
    Given LDAP 전송 대상 [A, B, C], B는 쓰기 때 연결이 끊긴다
    When LDAP 이벤트 0과 1을 차례로 넘긴다
    Then 이벤트 0은 A로, 이벤트 1은 B에서 실패한 뒤 C로 갔고 두 결과는 "보냄"이다
    And 이벤트 1의 message_id는 B와 C에 보낸 값이 같다
    And 경고 L403 "Collector로 보내지 못했습니다: LDAP gRPC http://B: gRPC Unavailable: <상세>"가 한 번 남는다

  # 위치: Purplex.Agent.Communication.Tests(Collector/)
  @COLL-001/S-32 @unit @csharp
  Scenario: 쓰기가 5000ms 안에 끝나지 않으면 다음 노드로 넘긴다
    Given LDAP 전송 대상 [A, B], A는 연결은 되지만 쓰기에 응답하지 않는다
    When 0ms에 LDAP 이벤트 하나를 넘기고 가짜 시계를 5000ms 흘린다
    Then 5000ms에 A 시도가 원인 "쓰기 시간 초과 (5000ms)"로 실패하고 이벤트는 B로 간다
    And 결과는 "보냄"이고 A의 스트림은 버려졌다

  # 위치: Purplex.Agent.Communication.Tests(Collector/)
  @COLL-001/S-33 @unit @csharp
  Scenario: 연결이 5000ms 안에 맺어지지 않으면 실패다
    Given LDAP 전송 대상 [A], A는 연결에 응답하지 않는다
    When 0ms에 LDAP 이벤트 하나를 넘기고 가짜 시계를 5000ms 흘린다
    Then 결과는 "다시 보낼 수 있음"이고 원인은 "연결 시간 초과 (5000ms)"다

  # 위치: Purplex.Agent.Core.Tests(Collector/)
  @COLL-001/S-34 @unit @csharp
  Scenario: 실패한 노드의 쉬는 시간은 두 배씩 늘고 성공하면 처음으로 돌아간다
    Given ReconnectInitialDelaySec 1, ReconnectMaxDelaySec 60인 노드 A
    When A가 8번 연달아 실패하고, 쉬는 시간이 끝난 뒤 한 번 성공하고, 다시 한 번 실패한다
    Then 실패 뒤 쉬는 시간은 1000, 2000, 4000, 8000, 16000, 32000, 60000, 60000ms였다
    And 성공 때 정보 L404 "Collector로 다시 보내기 시작했습니다: LDAP gRPC http://A"가 남는다
    And 마지막 실패 뒤 쉬는 시간은 1000ms다

  # 위치: Purplex.Agent.Communication.Tests(Collector/)
  @COLL-001/S-35 @unit @csharp
  Scenario Outline: 보낼 노드가 없으면 네트워크를 쓰지 않는다
    Given <상황>
    When LDAP 이벤트 하나를 넘긴다
    Then 결과는 "다시 보낼 수 있음"이고 원인은 "<원인>"이다
    And 가짜에 연결 시도가 기록되지 않는다
    And LDAP 연속 실패 수는 <센 수>만큼 늘었다
    Examples:
      | 상황                                   | 원인                                         | 센 수 |
      | 전송 대상 [A, B]가 모두 쉬는 시간이다 | 모든 Collector가 다시 연결을 기다리는 중입니다 | 0     |
      | 전송 대상이 없다                       | 연결할 Collector가 없습니다                  | 1     |

  # 위치: Purplex.Agent.Core.Tests(Collector/)
  @COLL-001/S-36 @unit @csharp
  Scenario: 같은 원인의 실패는 L403을 한 번만 남긴다
    Given LDAP 전송 대상 [A], 쉬는 시간이 끝날 때마다 A가 "연결 시간 초과 (5000ms)"로 실패하다가 네 번째부터 "gRPC Unavailable: refused"로 실패한다
    When A 시도가 다섯 번 실패한다
    Then L403은 두 번 남는다: 첫 실패의 "연결 시간 초과 (5000ms)"와 네 번째의 "gRPC Unavailable: refused"

  # 위치: Purplex.Agent.Communication.Tests(Collector/)
  @COLL-001/S-37 @unit @csharp
  Scenario: LDAP 스트림과 RPC 스트림은 노드 하나의 연결을 나눠 쓴다
    Given LDAP·RPC 전송 대상 [A]
    When LDAP 이벤트 하나와 RPC 이벤트 하나를 넘긴다
    Then A에 연결은 하나만 맺었고 스트림은 IngestEvents 하나와 IngestRpcEvents 하나다

  # 위치: Purplex.Agent.Communication.Tests(Collector/CollectorConcurrentSendTests.cs)
  @COLL-001/S-80 @unit @csharp
  Scenario: 새 이벤트의 쓰기가 멈춰 있어도 WAL 이벤트는 다른 스트림으로 나간다
    Given LDAP 전송 대상 [A], 새 이벤트 하나의 쓰기가 끝나지 않고 있다
    When 같은 채널의 WAL 이벤트를 넘긴다
    Then WAL 이벤트의 결과는 "보냄"이고 새 이벤트는 아직 끝나지 않았다
    And A에 연결은 하나이고 IngestEvents 스트림은 둘이다

  # 위치: Purplex.Agent.Communication.Tests(Collector/CollectorConcurrentSendTests.cs)
  @COLL-001/S-81 @unit @csharp
  Scenario: 두 작업이 같은 노드에 동시에 연결해도 연결은 하나만 남는다
    Given LDAP 전송 대상 [A], 새 이벤트와 WAL 이벤트가 함께 A에 연결하는 중이다
    When 두 연결이 모두 맺어진다
    Then 두 이벤트의 결과는 "보냄"이고 연결 하나는 바로 닫혔다
    And 전송 대상에서 A를 빼면 남은 연결도 닫힌다

  # 위치: Purplex.Agent.Communication.Tests(Collector/CollectorConcurrentSendTests.cs)
  @COLL-001/S-82 @unit @csharp
  Scenario: 두 작업이 같은 노드에서 함께 실패하면 실패를 한 번만 센다
    Given LDAP 전송 대상 [A], 새 이벤트와 WAL 이벤트의 쓰기가 함께 멈춰 있다
    When 두 쓰기가 5000ms를 넘겨 모두 실패한다
    Then LDAP의 연속 실패 수는 1이다

  # 위치: Purplex.Agent.Communication.Tests(Collector/)
  @COLL-001/S-38 @unit @csharp
  Scenario Outline: 어떤 예외든 스트림을 버리고 다음에 새로 연다
    Given LDAP 전송 대상 [A], A의 첫 스트림 쓰기가 <예외>를 던진다
    When 쉬는 시간 뒤 LDAP 이벤트를 하나 더 넘긴다
    Then 첫 스트림은 닫기 응답을 기다리지 않고 버려졌고 두 번째 이벤트는 새 스트림으로 갔다
    Examples:
      | 예외                                  |
      | RpcException(Unavailable)             |
      | RpcException(Internal)                |
      | IOException                           |
      | InvalidOperationException             |
      | ObjectDisposedException               |
```

## 6. 스트림 교체

이 절은 이벤트 수와 시간으로 스트림을 바꾸고, 닫기 응답을 배경에서 처리하는지 확인합니다. 근거는 BR-51~BR-53입니다.

```gherkin
Feature: 스트림을 오래 쓰지 않는다

  # 위치: Purplex.Agent.Communication.Tests(Collector/)
  @COLL-001/S-39 @unit @csharp
  Scenario: GrpcStreamMaxMessages에 이르면 스트림을 닫는다
    Given GrpcStreamMaxMessages 3, LDAP 전송 대상 [A], A는 닫을 때마다 {accepted_count: 받은 수, failed_count: 0}을 돌려준다
    When LDAP 이벤트 7개를 넘긴다
    Then A의 스트림은 셋이고 각각 이벤트 3개, 3개, 1개를 받았다
    And 닫힌 두 스트림마다 정보 L405 "Collector 스트림을 닫았습니다: LDAP gRPC http://A (보냄 3, 받음 3, 실패 0)"이 남는다

  # 위치: Purplex.Agent.Communication.Tests(Collector/)
  @COLL-001/S-40 @unit @csharp
  Scenario Outline: GrpcStreamMaxAgeMinutes가 지나면 다음 쓰기 전에 바꾼다
    Given GrpcStreamMaxAgeMinutes 60, 0ms에 A의 LDAP 스트림을 열었다
    When <시각>ms에 LDAP 이벤트 하나를 넘긴다
    Then 이벤트는 <스트림>으로 갔다
    Examples:
      | 시각    | 스트림       |
      | 3599999 | 처음 스트림  |
      | 3600000 | 새 스트림    |

  # 위치: Purplex.Agent.Communication.Tests(Collector/)
  @COLL-001/S-41 @unit @csharp
  Scenario Outline: 닫기 응답에 따라 경고하고 닫기는 보내기를 막지 않는다
    Given GrpcStreamMaxMessages 2, A가 첫 스트림 닫기에 <닫기 동작>
    When 0ms에 LDAP 이벤트 3개를 차례로 넘긴다
    Then 세 번째 이벤트는 0ms에 새 스트림으로 갔다
    And <로그>가 남는다
    And 세 이벤트의 결과는 모두 "보냄"이다
    Examples:
      | 닫기 동작                                      | 로그                                                                                          |
      | {accepted_count: 1, failed_count: 1}을 돌려줌   | L405 "… (보냄 2, 받음 1, 실패 1)"과 L406 "Collector가 일부 이벤트를 받지 못했습니다: LDAP gRPC http://A (보냄 2, 받음 1, 실패 1)" |
      | {accepted_count: 1, failed_count: 0}을 돌려줌   | L405 "… (보냄 2, 받음 1, 실패 0)"과 L406                                                       |
      | 10000ms 동안 응답 없음                           | 10000ms에 L408 "Collector 스트림 닫기를 마치지 못했습니다: LDAP gRPC http://A: 응답 시간 초과 (10000ms)" |
```

## 7. 상태 사유

이 절은 채널마다 3번 연속 실패하면 상태 사유를 켜고, 성공하면 끄고, 정해진 순서로 이어 붙이는지 확인합니다. 근거는 BR-54~BR-57입니다.

```gherkin
Feature: 운영자는 Collector 연결이 끊긴 것을 포털에서 본다

  # 위치: Purplex.Agent.Core.Tests(Collector/)
  @COLL-001/S-42 @unit @csharp
  Scenario Outline: 연속 실패 3번에서 사유를 켠다
    Given LDAP 채널이 시도 <n>번을 연달아 실패했고 마지막 원인은 "연결 시간 초과 (5000ms)"다
    When 상태 사유를 모은다
    Then 사유는 <사유>다
    Examples:
      | n | 사유                                                                                    |
      | 2 | 없음                                                                                    |
      | 3 | "Collector disconnected after 3 consecutive attempts: LDAP gRPC - 연결 시간 초과 (5000ms)" |
      | 5 | "Collector disconnected after 3 consecutive attempts: LDAP gRPC - 연결 시간 초과 (5000ms)" |

  # 위치: Purplex.Agent.Core.Tests(Collector/)
  @COLL-001/S-43 @unit @csharp
  Scenario: 원인이 바뀌면 사유 글자도 바뀌고 성공하면 꺼진다
    Given RPC 채널 사유가 "… RPC gRPC - 연결 시간 초과 (5000ms)"로 켜져 있다
    When 원인 "gRPC Unavailable: refused"로 한 번 더 실패하고, 그다음 이벤트 하나를 보낸다
    Then 실패 뒤 사유는 "Collector disconnected after 3 consecutive attempts: RPC gRPC - gRPC Unavailable: refused"다
    And 보낸 뒤 사유는 없고 RPC 연속 실패 수는 0이다

  # 위치: Purplex.Agent.Core.Tests(Applying/)
  @COLL-001/S-44 @unit @csharp
  Scenario: 사유 순서
    Given 켜진 사유: 포털 WebSocket, RPC Collector, LDAP Collector, Windows 내장 RPC 필터 일부 적용
    When 상태 사유를 이어 붙인다
    Then 순서는 "RPC platform filters partially applied: …; Collector disconnected after 3 consecutive attempts: LDAP gRPC - …; Collector disconnected after 3 consecutive attempts: RPC gRPC - …; Collector disconnected: WebSocket"이다

  # 위치: Purplex.Agent.Service.Tests(Features/CollectorTransportFeature.cs)
  @COLL-001/S-45 @feature @csharp
  Scenario: Collector가 모두 꺼지면 포털 상태가 fail이 된다
    # Given
    Given 서비스 모드, 모의 포털 목록 [A], A는 모든 연결을 거부, LDAP 이벤트 3개가 파이프로 들어옴
    # When
    When 포털이 health를 요청한다
    # Then
    Then 응답의 status는 "fail"이고 message에 "Collector disconnected after 3 consecutive attempts: LDAP gRPC - "가 들어 있다
```

## 8. 암호화(mTLS)

이 절은 인증서 설정 오류, 연결마다 파일 읽기, 서버 인증서 검증 세 갈래, 경고를 확인합니다. 인증서는 테스트가 메모리나 임시 폴더에 만듭니다. 근거는 BR-58~BR-64입니다.

```gherkin
Feature: 인증서가 없으면 암호화 없이 보내지 않는다

  # 위치: Purplex.Agent.Communication.Tests(Collector/)
  @COLL-001/S-46 @unit @csharp
  Scenario Outline: 인증서나 개인키 경로가 비면 연결하지 않는다
    Given GrpcTls true, GrpcTlsCertPath "<cert>", GrpcTlsKeyPath "<key>", LDAP 전송 대상 [https://A]
    When LDAP 이벤트 하나를 넘긴다
    Then 클라이언트 인증서 없이 https://A에 연결해 결과는 "보냄"이다
    And 오류 로그에 "<원인>"이 남고 http:// 연결은 없다
    And LDAP 연속 실패 수는 0이다
    Examples:
      | cert                       | key                        | 원인                                                                    |
      |                            | C:\t\client.key            | mTLS 클라이언트 인증서가 설정되지 않았습니다 (GrpcTlsCertPath가 비어 있음) |
      | C:\t\client.crt            |                            | mTLS 클라이언트 개인키가 설정되지 않았습니다 (GrpcTlsKeyPath가 비어 있음)  |

  # 위치: Purplex.Agent.Communication.Tests(Collector/), 임시 폴더
  @COLL-001/S-47 @unit @csharp
  Scenario: 인증서 파일을 고치면 다시 시작하지 않아도 다음 연결부터 쓴다
    Given GrpcTls true, 임시 폴더의 client.crt가 PEM이 아닌 글자, client.key는 정상
    When LDAP 이벤트를 넘기고, client.crt를 짝이 맞는 인증서로 바꾼 뒤, 연결을 놓고 이벤트를 하나 더 넘긴다
    Then 첫 연결은 인증서 없이 열리고 오류 로그에 "mTLS 클라이언트 인증서를 읽지 못했습니다: <임시 폴더>\client.crt (CryptographicException)"이 남는다
    And 두 번째 연결은 바뀐 인증서를 내밀었고 결과는 "보냄"이다
    And 로그와 원인 어디에도 인증서·개인키 내용이 없다

  # 위치: Purplex.Agent.Communication.Tests(Collector/)
  @COLL-001/S-48 @unit @csharp
  Scenario Outline: 서버 인증서 검증 세 갈래
    Given GrpcInsecureSkipVerify <skip>, GrpcTlsCaCertPath <ca>, 연결 주소 https://10.0.80.11:3030
    When 서버가 <서버 인증서>를 내민다
    Then 연결은 <결과>다
    Examples:
      | skip  | ca         | 서버 인증서                                   | 결과 |
      | true  | 빈 값      | 아무 CA도 서명하지 않은 인증서                 | 수락 |
      | false | 사설 CA P  | P가 서명하고 IP 10.0.80.11이 들어 있는 인증서 | 수락 |
      | false | 사설 CA P  | P가 서명하고 IP 10.0.80.99만 들어 있는 인증서 | 수락 |
      | false | 사설 CA P  | 다른 사설 CA Q가 서명한 인증서                | 거부 |
      | false | 빈 값      | P가 서명한 인증서(Windows가 P를 모름)         | 거부 |
      | false | 사설 CA P  | Windows는 신뢰하지만 P로 이어지지 않는 인증서  | 거부 |

  # 위치: Purplex.Agent.Communication.Tests(Collector/)
  @COLL-001/S-49 @unit @csharp
  Scenario: CA 파일을 읽지 못하면 서버 인증서를 검증하지 않고 연결한다
    Given GrpcTls true, 인증서·개인키 정상, GrpcTlsCaCertPath가 없는 파일 C:\t\missing-ca.crt
    When LDAP 이벤트 하나를 넘긴다
    Then 검증 생략으로 연결해 결과는 "보냄"이다
    And 오류 로그에 "Collector CA 인증서를 읽지 못했습니다: C:\t\missing-ca.crt (FileNotFoundException)"이 남는다

  # 위치: Purplex.Agent.Core.Tests/Collector
  @COLL-001/S-78 @unit @csharp
  Scenario: gRPC 인증서 경로가 비면 Tls 경로를 대신 쓴다
    Given TlsCertPath, TlsKeyPath, TlsCaCertPath만 설정하고 GrpcTls*Path는 비어 있다
    When Collector TLS 설정을 만든다
    Then 세 경로는 Tls 값이고, GrpcTls*Path를 설정하면 그 값이 우선한다

  # 위치: Purplex.Agent.Service.Tests(Bootstrap/)
  @COLL-001/S-50 @unit @csharp
  Scenario Outline: 검증 생략 경고는 TLS를 쓸 때 시작에서 한 번만 남긴다
    Given GrpcTls <tls>, GrpcInsecureSkipVerify <skip>
    When 서비스 모드로 조립하고 LDAP 이벤트 10개를 보낸다
    Then 경고 L409는 <수>번 남는다
    Examples:
      | tls   | skip  | 수 |
      | true  | true  | 1  |
      | true  | false | 0  |
      | false | true  | 0  |
```

## 9. 전송 결과와 지금의 실패 처리

이 절은 전송 결과 세 가지, consumer의 실패 세기, 이벤트마다 경고하지 않는 규칙을 확인합니다. 근거는 BR-65~BR-68입니다. PIPE-001 뒤로는 "다시 보낼 수 있음"과 예외를 실패로 세지 않고 WAL 쓰기 대기열에 넣으므로(PIPE-001 BR-7·BR-40) S-51~S-53의 기대값이 그에 맞게 바뀌었습니다.

```gherkin
Feature: 보내지 못한 이벤트 중 다시 보낼 수 없는 것만 세고 버린다

  # 위치: Purplex.Agent.Core.Tests(Events/EventConsumerTests.cs)
  @COLL-001/S-51 @unit @csharp
  Scenario: consumer는 보낼 수 없는 결과만 세고 다시 보낼 수 있는 이벤트는 WAL 쓰기 대기열에 넣는다
    Given 메모리 큐에 LDAP 이벤트 4개, 가짜 전송 창구가 차례로 보냄, 다시 보낼 수 있음, 보낼 수 없음, 보냄을 돌려준다
    When consumer가 큐를 비운다
    Then consumer의 실패 수는 1이고 큐는 비어 있다
    And LDAP 쓰기 대기열에는 두 번째 이벤트 하나가 들어 있다
    And consumer는 경고를 남기지 않았다

  # 위치: Purplex.Agent.Core.Tests(Events/EventConsumerTests.cs)
  @COLL-001/S-52 @unit @csharp
  Scenario Outline: 전송 창구의 예외
    Given 가짜 전송 창구가 <동작>
    When consumer가 이벤트 3개를 0ms, 1000ms, 61000ms에 처리한다
    Then 실패 수는 <실패 수>이고 경고 L414는 <L414 수>번 남는다
    And 예외를 던진 이벤트는 LDAP 쓰기 대기열에 <쓰기 대기열 수>개 들어 있다(취소는 consumer가 멈추기 전에 보내던 이벤트 하나, PIPE-001 BR-8)
    Examples:
      | 동작                                         | 실패 수 | L414 수 | 쓰기 대기열 수 |
      | 늘 InvalidOperationException을 던진다         | 0       | 2       | 3              |
      | 서비스 멈춤 토큰이 취소된 뒤 취소 예외를 던진다 | 0       | 0       | 1              |

  # 위치: Purplex.Agent.Service.Tests(Features/CollectorTransportFeature.cs)
  @COLL-001/S-53 @feature @csharp
  Scenario: Collector가 꺼진 동안 이벤트 1000개는 WAL에 들어가고 실패로 세지 않으며 경고는 몇 줄뿐이다
    # Given
    Given 서비스 모드, 전송 대상 [A, B], 둘 다 모든 연결을 거부, QueueDirectory는 임시 폴더
    # When
    When LDAP 이벤트 1000개가 파이프로 들어와 consumer가 모두 처리하고 쓰기 작업이 모두 쓴다
    # Then
    Then 포털 상태의 failedCountHour는 0이고 pendingQueueCount는 1000이다
    And LDAP WAL의 못 보낸 이벤트는 1000개다
    And 로그 파일의 L403은 2줄(A, B 한 번씩)이고 이벤트마다 남는 경고는 없다
```

## 10. 보낸 이벤트 기록

이 절은 `SentEventLogEnabled`가 켜졌을 때 보낸 이벤트만 정해진 형식으로 남는지 확인합니다. 파일은 임시 폴더에 씁니다. 근거는 BR-69~BR-73입니다.

```gherkin
Feature: 운영자는 실제로 보낸 이벤트의 증거를 남길 수 있다

  # 위치: Purplex.Agent.Core.Tests(Collector/SentEventLogTests.cs), 임시 폴더
  @COLL-001/S-54 @unit @csharp
  Scenario: 보낸 LDAP·RPC 이벤트를 날짜별 파일에 한 줄씩 남긴다
    Given SentEventLogEnabled true, 로컬 날짜 2026-11-30, UTC 2026-11-30T01:02:03.456Z
    When message_id 3f2b8c1e-6a4d-4f0b-9c2e-7d1a5b6e8f90인 LDAP 검색 이벤트를 https://10.0.80.11:3030에 보내고 RPC 호출 이벤트 하나를 보낸 뒤 1000ms가 지난다
    Then sent-logs\ldap-sent-20261130.log의 내용은 "2026-11-30T01:02:03.456Z\t3f2b8c1e-6a4d-4f0b-9c2e-7d1a5b6e8f90\tLDAP_SEARCH_CALL\thttps://10.0.80.11:3030\n"이다
    And sent-logs\rpc-sent-20261130.log에 RPC_CALL 줄 하나가 있다
    And 두 파일은 BOM이 없고 사용자·DN·검색 조건 글자가 없다

  # 위치: Purplex.Agent.Core.Tests(Collector/SentEventLogTests.cs), 임시 폴더
  @COLL-001/S-55 @unit @csharp
  Scenario: 기본값(false)이면 폴더와 파일을 만들지 않는다
    Given SentEventLogEnabled 기본값
    When LDAP 이벤트 하나를 보낸다
    Then sent-logs 폴더가 없다

  # 위치: Purplex.Agent.Core.Tests(Collector/SentEventLogTests.cs), 임시 폴더
  @COLL-001/S-56 @unit @csharp
  Scenario: 보낸 이벤트만 남기고 기록 실패는 전송에 영향이 없다
    Given SentEventLogEnabled true, 기록 파일을 다른 프로세스가 쓰기 잠금으로 열었다
    When 이벤트 셋을 넘기고(보냄, 다시 보낼 수 있음, 보냄) 2000ms가 지난다
    Then 세 전송 결과는 그대로 보냄, 다시 보낼 수 있음, 보냄이다
    And 경고 L412 "보낸 이벤트 기록을 쓰지 못했습니다: <경로> (IOException)"는 한 번만 남는다
    And 잠금을 푼 뒤 보낸 이벤트의 줄은 message_id 자리가 "-"다
```

## 11. 설정 키

이 절은 새 설정 키의 기본값, 허용 범위, 오류 문구, 목록 키를 확인합니다. 근거는 BR-74~BR-76과 4.6절입니다.

```gherkin
Feature: 운영자가 적은 Collector 설정을 시작 전에 검사한다

  # 위치: Purplex.Agent.Core.Tests(Settings/)
  @COLL-001/S-57 @unit @csharp
  Scenario Outline: 새 키의 기본값
    Given Agent 구역에 아무 키도 없다
    When 설정을 읽는다
    Then <키>의 값은 <기본값>이다
    Examples:
      | 키                         | 기본값   |
      | LdapCollectorUrls          | 빈 목록  |
      | RpcCollectorUrls           | 빈 목록  |
      | ClusterDiscoveryIntervalSec | 10      |
      | TopologyRefreshIntervalSec | 60       |
      | GrpcStreamMaxMessages      | 10000    |
      | GrpcStreamMaxAgeMinutes    | 60       |
      | GrpcTls                    | false    |
      | GrpcTlsCertPath            | ""       |
      | GrpcTlsKeyPath             | ""       |
      | GrpcTlsCaCertPath          | ""       |
      | GrpcInsecureSkipVerify     | false    |
      | SentEventLogEnabled        | false    |

  # 위치: Purplex.Agent.Core.Tests(Settings/)
  @COLL-001/S-58 @unit @csharp
  Scenario Outline: 허용 밖의 값은 정해진 문구로 시작하지 않는다
    Given Agent:<키> 값 "<값>"
    When 설정을 읽는다
    Then 오류 "설정 오류: Agent:<키> 값 '<값>'이(가) 올바르지 않습니다 (허용: <허용>)"가 나고 서비스는 시작하지 않는다
    Examples:
      | 키                      | 값        | 허용                    |
      | TopologyRefreshIntervalSec | 5      | 10~3600 정수            |
      | GrpcStreamMaxMessages   | 0         | 1~1000000 정수          |
      | GrpcStreamMaxAgeMinutes | 1441      | 1~1440 정수             |
      | GrpcTls                 | yes       | true, false             |
      | GrpcTlsCertPath         | certs\a.crt | 빈 값 또는 절대 경로  |

  # 위치: Purplex.Agent.Core.Tests(Settings/)
  @COLL-001/S-59 @unit @csharp
  Scenario: 목록 키의 항목은 모르는 키가 아니고 ServerGrpcUrls는 모르는 키다
    Given Agent:LdapCollectorUrls:0 "http://10.9.0.1:3030", Agent:LdapCollectorUrls:1 "http://10.9.0.2:3030", Agent:ServerGrpcUrls:0 "http://10.9.0.3:3030"
    When 설정을 읽는다
    Then LdapCollectorUrls는 [http://10.9.0.1:3030, http://10.9.0.2:3030]이다
    And 모르는 키 경고에는 Agent:ServerGrpcUrls:0만 있다

  # 위치: Purplex.Agent.Core.Tests(Settings/)
  @COLL-001/S-79 @unit @csharp
  Scenario: 없앤 GrpcOutputMode 키는 모르는 키로 알리고 시작한다
    Given Agent:GrpcOutputMode "raw"
    When 설정을 읽는다
    Then 설정 오류가 없다
    And 모르는 키 경고에는 Agent:GrpcOutputMode만 있다

  # 위치: Purplex.Agent.Core.Tests(Settings/)
  @COLL-001/S-60 @unit @csharp
  Scenario Outline: 비상 주소 형식
    Given GrpcTls <tls>, Agent:RpcCollectorUrls:0 "<주소>"
    When 설정을 읽는다
    Then 결과는 <결과>다
    Examples:
      | tls   | 주소                              | 결과 |
      | false | http://10.0.80.11:3030            | 받음 |
      | false | http://10.0.80.11:3030/           | 받음 |
      | true  | https://collector-a:3030          | 받음 |
      | false | https://10.0.80.11:3030           | 오류 "설정 오류: Agent:RpcCollectorUrls:0 값 'https://10.0.80.11:3030'이(가) 올바르지 않습니다 (허용: GrpcTls에 맞는 http:// 또는 https://로 시작하고 포트가 있으며 경로·쿼리·조각·사용자 정보가 없는 절대 URL)" |
      | false | http://10.0.80.11                 | 같은 형식의 오류 |
      | false | http://10.0.80.11:3030/ingest     | 같은 형식의 오류 |
      | false | http://u:p@10.0.80.11:3030        | 같은 형식의 오류 |
```

## 12. 시작과 멈춤

이 절은 서비스가 Collector 전송 창구를 쓰고, 시작이 Collector를 기다리지 않고, 멈출 때 정해진 시간 안에 스트림을 닫는지 확인합니다. 근거는 BR-77·BR-78입니다.

```gherkin
Feature: Collector 상태와 관계없이 서비스는 시작하고 멈춘다

  # 위치: Purplex.Agent.Service.Tests(Features/CollectorTransportFeature.cs)
  @COLL-001/S-61 @feature @csharp
  Scenario: 서비스 조립은 Collector 전송 창구를 쓰고 시작은 Collector를 기다리지 않는다
    # Given
    Given 서비스 모드, ProtectionMode Both, 모의 포털 목록 [A], A는 연결에 응답하지 않는다
    # When
    When 서비스를 시작하고 LDAP 이벤트 하나가 들어온다
    # Then
    Then 서비스 시작은 A 응답을 기다리지 않고 끝난다
    And 이벤트는 A로 보내려고 시도되었다(수만 세는 전송 창구가 아니다)

  # 위치: Purplex.Agent.Service.Tests(Features/CollectorTransportFeature.cs)
  @COLL-001/S-62 @feature @csharp
  Scenario: 멈출 때 열린 스트림을 5000ms 안에 닫는다
    # Given
    Given LDAP·RPC 스트림이 A에 열려 있고 A는 닫기에 응답하지 않으며, 목록 묻기가 진행 중이다
    # When
    When 0ms에 서비스를 멈춘다
    # Then
    Then 목록 요청은 로그 없이 취소된다
    And 5000ms에 스트림을 버리고 멈춤이 끝나며 실패 수는 늘지 않는다
```

## 13. 실제 연동 (integration)

이 절은 실제 소켓과 실제 Collector로 전송을 확인합니다. 루프백 모의 Collector는 `127.0.0.1`의 빈 포트에 여는 gRPC 서버이고, `contracts/collector-grpc/purplex_collector_v1.proto`로 만든 서버 코드를 씁니다. 근거는 BR-80·BR-81입니다.

```gherkin
Feature: 실제 HTTP/2 연결로 Collector에 이벤트가 도착한다

  # 위치: Purplex.Agent.Integration.Tests(Collector/), collector.mockLoopback·collector.tlsCertPath·collector.tlsKeyPath·collector.tlsCaCertPath가 있을 때만
  @COLL-001/S-63 @integration @csharp
  Scenario: 루프백 모의 Collector와 mTLS로 연결한다
    Given 시험용 CA가 서명한 서버 인증서(IP 127.0.0.1)와 클라이언트 인증서를 요구하는 루프백 모의 Collector
    When GrpcTls true와 시험용 인증서 경로로 LDAP 이벤트 하나를 보낸다
    Then 서버는 클라이언트 인증서를 받았고 이벤트 하나를 받았다
    And 서버 인증서를 다른 CA로 바꾸면 결과는 "다시 보낼 수 있음"이다

  # 위치: Purplex.Agent.Integration.Tests(Collector/), collector.mockLoopback이 true일 때만
  @COLL-001/S-64 @integration @csharp
  Scenario: 루프백 모의 Collector가 LDAP·RPC 이벤트를 정해진 필드로 받는다
    Given 암호화 없는 루프백 모의 Collector, GrpcStreamMaxMessages 2
    When search-blocked LDAP 이벤트 3개와 call-blocked-tcp RPC 이벤트 하나를 보내고 서비스를 멈춘다
    Then 서버가 받은 LDAP 메시지는 ldap-search-blocked.fields.tsv와 같고 RPC 메시지는 rpc-call-blocked-tcp.fields.tsv와 같다
    And 서버는 IngestEvents 스트림 둘(이벤트 2개, 1개)과 IngestRpcEvents 스트림 하나를 받았고, 연결은 하나였다

  # 위치: Purplex.Agent.Integration.Tests(Collector/), collector.mockLoopback이 true일 때만
  @COLL-001/S-65 @integration @csharp
  Scenario: 루프백 모의 Collector 하나를 멈추면 다른 하나로 넘어간다
    Given 루프백 모의 Collector 둘 X·Y가 전송 대상이다
    When LDAP 이벤트 10개를 보내는 도중 다섯 번째 뒤에 X를 멈추고, 나머지를 보낸 뒤 Y도 멈추고 이벤트 3개를 더 보낸다
    Then 처음 10개는 모두 "보냄"이고 X 정지 뒤의 이벤트는 Y가 받았다
    And Y 정지 뒤 LDAP 상태 사유 "Collector disconnected after 3 consecutive attempts: LDAP gRPC - …"가 켜진다

  # 위치: Purplex.Agent.Integration.Tests(Collector/), collector.mockLoopback이 true일 때만
  @COLL-001/S-66 @integration @csharp
  Scenario: 루프백 모의 Collector에게 목록을 묻는다
    Given 구성원 [{"node_id":"m1","ip":"127.0.0.1","grpc_port":<Y 포트>}]를 돌려주는 루프백 모의 Collector X를 비상 주소로 적고, 포털 묻기는 실패한다
    When 목록 갱신을 한 번 한다
    Then X는 /purplex.collector.v1.AgentClusterService/GetClusterMembers 요청을 받았다
    And 찾은 목록은 [127.0.0.1:<Y 포트>]다

  # 위치: Purplex.Agent.Integration.Tests(Collector/), collector.url이 있을 때만(TLS 값이 있으면 mTLS로)
  @COLL-001/S-67 @integration @csharp
  Scenario: 실제 Collector가 새 서비스 이름으로 이벤트를 받는다
    Given collector.url의 실제 Collector
    When LDAP 이벤트 하나와 RPC 이벤트 하나를 보내고 두 스트림을 닫는다
    Then 두 닫기 응답의 accepted_count는 1이고 failed_count는 0이다

  # 위치: Purplex.Agent.Integration.Tests(Collector/), collector.url과 TLS 값 셋이 모두 있을 때만
  @COLL-001/S-68 @integration @csharp
  Scenario: 실제 Collector와 시험용 인증서로 mTLS 연결한다
    Given collector.url이 https:// 주소이고 collector.tlsCertPath·collector.tlsKeyPath·collector.tlsCaCertPath가 있다
    When GrpcTls true로 LDAP 이벤트 하나를 보낸다
    Then 결과는 "보냄"이다
    And GrpcTlsCertPath를 비우고 다시 보내면 원인은 "mTLS 클라이언트 인증서가 설정되지 않았습니다 (GrpcTlsCertPath가 비어 있음)"이고 암호화 없는 연결 시도는 없다
```

## 14. 실제 서버 시험 (manual)

이 절은 테스트 DC와 실제 Collector로 사람이 확인하는 일입니다. `docs/e2e-test-scenario.md`에 같은 ID의 행을 둡니다. 근거는 BR-82입니다.

```gherkin
Feature: 테스트 DC의 에이전트가 실제 Collector 클러스터와 동작한다

  @COLL-001/S-69 @manual @csharp
  Scenario: 설치 인증서로 mTLS를 쓰고 인증서가 없으면 평문으로 보내지 않는다
    Given 테스트 DC, GrpcTls true, 인증서 경로가 <ProgramData>\certs\client.crt·client.key·collector-ca.crt, 노드 IP가 든 Collector 인증서
    When 에이전트를 시작하고 LDAP 검색을 일으킨 뒤, client.crt 이름을 바꾸고 Collector 노드를 다시 시작해 연결을 끊은 다음 다시 검색을 일으킨다
    Then 처음 검색 이벤트는 Collector에 도착한다
    And 이름을 바꾼 뒤에는 L403에 C3 원인이 남고, 패킷 캡처에 암호화 없는 gRPC 연결이 없다
    And 이름을 되돌리면 서비스를 다시 시작하지 않아도 전송이 돌아온다

  @COLL-001/S-70 @manual @csharp
  Scenario: Collector 프로세스를 죽이거나 네트워크를 막으면 다른 노드로 넘어가고 상태가 바뀐다
    Given 테스트 DC와 실행 중인 Collector 노드 셋
    When 노드 하나의 프로세스를 죽이고, 다른 노드 하나는 방화벽으로 응답을 막고, 마지막으로 남은 노드까지 멈춘 뒤 다시 모두 살린다
    Then 노드 하나·둘이 멈춘 동안 이벤트는 남은 노드에 도착하고 포털 상태는 running이다
    And 모두 멈추면 포털 상태가 fail이고 사유는 "Collector disconnected after 3 consecutive attempts: LDAP gRPC - …"다
    And 노드가 돌아오면 사람이 손대지 않아도 running으로 돌아온다

  @COLL-001/S-71 @manual @csharp
  Scenario: Collector 호환 시험
    Given 새 서비스 경로와 purplex_collector_v1.proto를 반영한 Collector, 테스트 DC
    When LDAP 차단 검색, LDAP 허용 검색, RPC 차단 호출, 규칙 배포를 일으킨다
    Then Collector가 모든 이벤트를 저장하고 event_type RPC_CALL, 인증 이름, Scope 글자를 받아들인다
    And LDAP 이벤트에 matched_rule_name이 있고 맞은 규칙 JSON은 어디에도 없다
    And 재부팅 전 LSASS에 남은 예전 LDAP DLL이 보낸 이벤트도 Collector에 도착한다

  @COLL-001/S-72 @manual @csharp
  Scenario: 보낸 이벤트 기록을 켜면 날짜별 파일이 생긴다
    Given 테스트 DC, SentEventLogEnabled true
    When LDAP 검색과 RPC 호출을 일으키고 Collector 쪽 저장 내역과 비교한다
    Then C:\ProgramData\PurpleXAgent\sent-logs\에 ldap-sent-<오늘>.log와 rpc-sent-<오늘>.log가 있고 줄의 message_id가 Collector 저장 내역에 있다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @COLL-001/S-73 @feature @csharp
  Scenario: 주소로 쓸 수 없는 노드 ip는 건너뛰고 전송과 목록 다시 묻기는 계속된다
    Given 메모리 REST 모의 포털이 실행 중인 노드 두 개를 돌려준다: c1의 ip "10.0.80.11:3030", c2의 ip "10.0.80.12"(둘 다 grpc_port 3030)
    And 메모리 gRPC 호출 가짜가 c2의 이벤트를 받는다
    When 서비스가 시작하고 LDAP 이벤트 하나를 보내고 가짜 시계를 ClusterDiscoveryIntervalSec(10초)만큼 두 번 옮긴다
    Then 경고 L413 "형식이 잘못된 Collector 구성원을 건너뜁니다: 1번째 (node_id c1): ip가 주소가 아님"이 남는다
    And 전송 대상은 c2 하나이고 이벤트는 c2에 도착한다
    And 포털이 받은 Collector 목록 요청은 세 번이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @COLL-001/S-74 @feature @csharp
  Scenario: agent_ip는 포털 봉투와 같은 원천에서 보낼 때마다 읽는다
    Given 로컬 IPv4 조회가 처음에는 실패해 포털 봉투의 agentIp가 "0.0.0.0"인 서비스 호스트
    When LDAP 이벤트 하나를 보내고, 로컬 IPv4 조회가 "10.0.1.20"을 돌려주게 바뀐 뒤 포털 세션이 다시 열리고 이벤트 하나를 더 보낸다
    Then 첫 메시지의 agent_ip는 "0.0.0.0"이고 둘째 메시지의 agent_ip는 "10.0.1.20"이다
    And 둘째 메시지의 agent_ip는 그때 포털 봉투의 agentIp와 같다

  # 위치: Purplex.Agent.Service.Tests/Collector / 등급: unit
  @COLL-001/S-75 @unit @csharp
  Scenario: 목록 묻기에서 예상하지 못한 예외가 나면 L415를 남기고 다음 주기에 다시 묻는다
    Given 포털 목록 묻기가 처음 한 번 InvalidOperationException("boom")을 던진다
    When 목록 다시 묻기 반복이 한 주기를 돈다
    Then 경고 L415 "Collector 목록을 묻다가 예상하지 못한 예외가 났습니다: InvalidOperationException: boom"이 한 번 남는다
    And 다음 주기에 포털에 다시 묻는다

  # 위치: Purplex.Agent.Service.Tests/Portal / 등급: unit
  @COLL-001/S-76 @unit @csharp
  Scenario: 처음 값을 구하는 동안 포털 세션이 새 값을 구하면 새 값이 남는다
    Given 로컬 IPv4 조회가 첫 호출에서는 멈춰 있다가 "0.0.0.0"을 돌려주고, 둘째 호출은 곧바로 "10.0.1.20"을 돌려준다
    When Collector가 처음 값을 읽기 시작한 뒤 포털 세션이 값을 새로 구하고, 그다음 첫 호출이 끝난다
    Then 그 뒤에 읽는 값은 "10.0.1.20"이다
```
