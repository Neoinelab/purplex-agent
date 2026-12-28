# RPC-001 시나리오

이 문서는 RPC 통로와 계약의 동작을 테스트할 수 있는 예로 적습니다. 동작 규칙은 같은 폴더의 `spec.md`에 있고, 이 문서는 그 규칙의 입력과 기대 결과를 보여 줍니다. LDAP-001에서 그대로 가져온 동작(spec.md 3.1절)은 LDAP-001의 시나리오가 이미 확인하므로 여기서 다시 적지 않습니다. 여기에는 RPC에서 달라지는 동작만 있습니다.

규칙: 시나리오마다 첫 줄 태그에 ID 하나, 검증 수준 하나(`@unit` / `@contract` / `@integration`), 언어(`@native` / `@csharp`)를 적습니다. `@contract`는 C#과 C++가 같은 예시 파일을 읽는 시나리오라 두 언어를 함께 적습니다. When은 하나만 쓰고, Then에는 확인할 수 있는 결과만 씁니다. 각 시나리오 위의 `# 위치:` 주석은 테스트를 둘 곳과 등급입니다.

- 등급은 HAR-002의 표와 같습니다. `@unit`과 `@contract`는 unit 등급이고 빌드 단계에서 돕니다. `@integration`은 integration 등급이고 `tools/run-integration-tests.ps1`로만 돕니다.
- 이 스펙은 RPC 프로세스, 주입, hook 본문을 쓰지 않으므로 `@manual`이 없습니다. functional 등급은 지금 구현하지 않으므로 `@functional`도 없습니다.
- integration 테스트는 SYSTEM이 아닌 계정으로 돕니다. 그래서 운영 프로필의 "접근 거부"를 개발 PC에서 그대로 확인할 수 있습니다.

표기 약속입니다.

- `h(x)`는 바이트 `x`의 FNV-1a 64비트 해시를 해시 글자(16자리 소문자 16진수)로 쓴 값입니다.
- `b2-1`, `b2-2`는 `contracts/rules/appendix-b/`의 부록 B.2.1, B.2.2 규칙 파일입니다. `b2-1 문서`는 `b2-1.canonical.json`의 바이트를 끝 줄바꿈 없이 읽은 RPC 문서입니다.
- `DRSUAPI`는 인터페이스 UUID `e3514235-4b06-11d1-ab04-00c04fc2dcd2`입니다.
- "Fake 메모리 창"은 메모리 배열로 만든 공유 메모리 대역입니다. 지정한 단계에서 실패할 수 있습니다.
- "Fake 시계"는 테스트가 시간을 직접 옮기는 `TimeProvider`입니다.
- "Fake 파이프 연결"은 연결 PID와 받은 바이트를 테스트가 정하는 파이프 연결입니다.
- `P(<이름>, <pid>)`는 `ProcessName`이 `<이름>`, `ProcessID`가 `<pid>`인 RPC 관리 이벤트 줄입니다.
- `c×n`은 글자 `c`를 n개 이어 쓴 글자입니다. 예: `x×3`은 `xxx`입니다.
- `(LF)`는 줄바꿈 한 글자(U+000A), `(TAB)`은 탭 한 글자(U+0009), `(U+XXXX)`는 그 번호의 글자 하나입니다. 반면 `\u000A`처럼 역슬래시로 시작하는 글자는 그 6글자 자체를 뜻합니다.
- `…`은 U+2026 한 글자입니다.
- "시험 프로필"은 spec.md BR-65의 이름 앞머리와 현재 사용자를 쓰는 통로 프로필입니다. "운영 프로필 권한"은 4.1절의 권한을 쓰되 이름만 시험용으로 바꾼 통로 프로필입니다.

시나리오를 검증 수준별로 나누면 아래와 같습니다.

| 수준 | 등급 | 수 | 시나리오 |
| --- | --- | --- | --- |
| `@unit @native` | unit | 8 | S-11~S-15, S-17~S-19 |
| `@unit @csharp` | unit | 64 | S-01~S-04, S-06~S-10, S-20~S-57, S-63~S-79 |
| `@contract @native @csharp` | unit | 2 | S-05, S-16 |
| `@integration @csharp` | integration | 5 | S-58~S-62 |
| 합계 | | 79 | |

## 1. 통로 프로필과 권한

이 절은 RPC 운영 프로필의 이름과 권한 값, 먼저 있던 객체의 DACL 비교를 확인합니다. 근거는 BR-2~7과 4.1절입니다. OS 객체를 만들지 않고 프로필과 DACL 값만 비교하므로 unit 등급입니다.

```gherkin
Feature: RPC 통로는 SYSTEM만 쓰고 정해진 주체만 정해진 권한으로 읽는다

  # 위치: Purplex.Agent.Communication.Tests / 등급: unit
  @RPC-001/S-01 @unit @csharp
  Scenario: RPC 운영 프로필의 이름이 4.1절과 같다
    Given RPC 운영 프로필
    When 공유 메모리, 변경 알림, 이벤트 파이프의 이름을 읽는다
    Then 이름은 각각 "Global\PurplexRpcRules", "Global\PurplexRpcRulesChanged", "\\.\pipe\PurplexRpcEvents"이다

  # 위치: Purplex.Agent.Communication.Tests / 등급: unit
  @RPC-001/S-02 @unit @csharp
  Scenario Outline: RPC 운영 프로필의 주체와 권한 값이 4.1절과 같다
    Given RPC 운영 프로필
    When <object>의 쓰는 주체, 읽기 주체, 허용 소유자를 읽는다
    Then 쓰는 주체는 S-1-5-18 하나이고 권한은 전체 권한이다
    And 읽기 주체는 S-1-5-32-544와 S-1-5-80-0 두 개이고 둘 다 권한 값이 <mask>이다
    And 허용 소유자는 S-1-5-18과 S-1-5-32-544이다

    Examples:
      | object        | mask       |
      | 공유 메모리   | 0x00020004 |
      | 변경 알림     | 0x00120000 |
      | 이벤트 파이프 | 0x00120082 |

  # 위치: Purplex.Agent.Communication.Tests / 등급: unit
  @RPC-001/S-03 @unit @csharp
  Scenario: 읽기 주체를 더해도 LDAP 운영 프로필은 바뀌지 않는다
    Given LDAP 운영 프로필
    When 세 객체의 이름, 쓰는 주체, 읽기 주체, 허용 소유자를 읽는다
    Then 이름과 쓰는 주체와 허용 소유자는 LDAP-001 4.1절과 같다
    And 읽기 주체는 없다

  # 위치: Purplex.Agent.Communication.Tests / 등급: unit
  @RPC-001/S-04 @unit @csharp
  Scenario Outline: 먼저 있던 객체의 DACL은 읽기 권한 값까지 같아야 쓴다
    Given RPC 운영 프로필의 공유 메모리와, <dacl>인 보안 설명자
    When 먼저 있던 객체의 DACL을 기대와 비교한다
    Then 결과는 <result>이다

    Examples:
      | dacl                                                                    | result                                                     |
      | 상속 끊김, SYSTEM 전체 권한, 두 읽기 주체 0x00020004                    | 같음                                                       |
      | 위와 같되 S-1-5-80-0의 권한이 0x00020006                                | 다름: 객체 권한이 기대와 다릅니다 (Global\PurplexRpcRules) |
      | 위와 같되 S-1-5-32-544의 ACE가 없음                                     | 다름: 객체 권한이 기대와 다릅니다 (Global\PurplexRpcRules) |
      | 위와 같되 Everyone(S-1-1-0) 0x00020004 ACE가 더 있음                    | 다름: 객체 권한이 기대와 다릅니다 (Global\PurplexRpcRules) |
      | 위와 같되 S-1-5-80-0의 권한이 전체 권한                                 | 다름: 객체 권한이 기대와 다릅니다 (Global\PurplexRpcRules) |
      | 위와 같되 상속이 끊기지 않음                                            | 다름: 객체 권한이 기대와 다릅니다 (Global\PurplexRpcRules) |
      | 위와 같되 S-1-5-80-0에 대한 거부 ACE 0x00000002가 더 있음               | 다름: 객체 권한이 기대와 다릅니다 (Global\PurplexRpcRules) |
```

## 2. RPC 공유 메모리의 문서

이 절은 규칙 파일이 RPC 문서가 되어 공유 메모리 칸에 올라가는 과정을 확인합니다. 근거는 BR-9~14입니다. S-05는 C#이 쓴 머리말과 네이티브가 읽은 결과를 같은 예시 파일로 맞춥니다.

```gherkin
Feature: 에이전트는 정규화된 RpcRuleSet 바이트를 그대로 공유 메모리에 올린다

  # 위치: Purplex.Agent.Core.Tests, purplex-rpc-tests / 등급: unit
  @RPC-001/S-05 @contract @native @csharp
  Scenario: RPC 머리말 예시를 양쪽이 같게 만들고 읽는다
    Given contracts/shared-rule-memory/rpc-seq1.hex와 b2-1 문서
    When C#이 b2-1 문서를 확인 주기 1, 줄 상한 8192, 일련번호 1로 바이트 배열에 쓰고 네이티브가 그 예시를 읽는다
    Then C#이 만든 머리말 128바이트는 예시 파일과 같다
    And 네이티브는 일련번호 1, 문서 길이, 문서 해시 h(b2-1 문서), 확인 주기 1, 줄 상한 8192를 얻는다
    And 네이티브가 그 문서를 kind 2로 컴파일한 정책 해시는 contracts/rules/appendix-b/b2-1.hash의 값과 같다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-06 @unit @csharp
  Scenario Outline: 규칙 파일을 RPC 문서로 바꾸면 정규화 바이트와 같다
    Given 규칙 파일 <file>
    When 에이전트가 RPC 문서를 만들어 Fake 메모리 창에 쓴다
    Then 칸의 문서 바이트는 <canonical>의 바이트(끝 줄바꿈 제외)와 같다
    And 칸 정보의 문서 해시는 <hash>와 같다

    Examples:
      | file                                         | canonical                                              | hash                                       |
      | contracts/rules/rpc-empty.canonical.json     | contracts/rules/rpc-empty.canonical.json               | h(rpc-empty.canonical.json 바이트)         |
      | contracts/rules/appendix-b/b2-1.json         | contracts/rules/appendix-b/b2-1.canonical.json         | contracts/rules/appendix-b/b2-1.hash의 값  |
      | contracts/rules/appendix-b/b2-2.json         | contracts/rules/appendix-b/b2-2.canonical.json         | contracts/rules/appendix-b/b2-2.hash의 값  |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-07 @unit @csharp
  Scenario Outline: 검증이나 정규화에 실패한 파일은 공유 메모리에 쓰지 않는다
    Given 일련번호 3의 RPC 문서가 올라가 있는 Fake 메모리 창
    When 에이전트가 <file>로 RPC 문서를 만들어 쓰려 한다
    Then 쓰기는 실패하고 오류 문구는 <error>이다
    And 머리말 일련번호는 3 그대로이다

    Examples:
      | file                                                  | error                                                                          |
      | kind가 LdapRuleSet인 규칙 파일                        | RULE-001의 kind 오류 문구                                                      |
      | contracts/rules/extra/rpc-alias-unresolved.json       | contracts/rules/extra/rpc-alias-unresolved.errors.txt의 문구                   |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-08 @unit @csharp
  Scenario Outline: 정규화한 문서가 1048576바이트를 넘으면 쓰지 않는다
    Given 일련번호 3의 RPC 문서가 올라가 있는 Fake 메모리 창
    And 정규화 결과가 <size>바이트인 규칙 파일
    When 에이전트가 그 파일로 RPC 문서를 만들어 쓰려 한다
    Then 결과는 <result>이다

    Examples:
      | size    | result                                                                               |
      | 1048576 | 성공, 일련번호 4                                                                     |
      | 1048577 | 실패, "RPC 규칙 문서: 크기가 상한 1048576바이트를 넘었습니다 (1048577바이트)", 일련번호 3 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-09 @unit @csharp
  Scenario: RPC 칸 정보에 RPC 설정 값이 적힌다
    Given RuleCheckIntervalSec 7, NativeEventQueueMaxLines 65536, RpcNativeEventQueueMaxLines 300인 설정
    When 에이전트가 b2-1 문서를 RPC Fake 메모리 창에 쓴다
    Then 칸 정보의 확인 주기는 7이다
    And 칸 정보의 줄 상한은 300이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-10 @unit @csharp
  Scenario: RPC 공유 메모리에 쓰지 못하면 사유가 켜지고 다음 성공에서 꺼진다
    Given 소유자 확인에서 "객체 소유자가 허용되지 않습니다 (Global\PurplexRpcRules)"로 실패하는 RPC 쓰기 창구
    And 그 실패를 한 번 겪은 에이전트의 상태 사유에 "RPC rules not applied by hook: 객체 소유자가 허용되지 않습니다 (Global\PurplexRpcRules)"가 있다
    When 창구가 정상으로 돌아온 뒤 에이전트가 b2-1 문서를 쓴다
    Then 쓰기는 성공한다
    And 상태 사유에 "RPC rules not applied by hook:"로 시작하는 사유가 없다
    And LDAP 공유 메모리의 일련번호는 바뀌지 않는다
```

## 3. 바인딩 문자열과 판정 입력

이 절은 `purplex-rpc/core`가 OS에서 받은 값으로 발신 주소와 판정 입력을 만드는지 확인합니다. 근거는 BR-15~21과 4.2절입니다. S-14는 `purplex-rules`의 실제 판정을 함께 부릅니다(`purplex-rules.dll`은 외부 시스템이 아님).

```gherkin
Feature: RPC 호출 정보를 판정 입력으로 바꾼다

  # 위치: purplex-rpc-tests / 등급: unit
  @RPC-001/S-11 @unit @native
  Scenario Outline: 바인딩 문자열을 4.2절의 표대로 나눈다
    Given 바인딩 문자열 <binding>
    When 바인딩 문자열을 나눈다
    Then 프로토콜 이름은 <protocol>, 바인딩 주소는 <address>, 끝점은 <endpoint>이다

    Examples:
      | binding                                                              | protocol     | address  | endpoint     |
      | ncacn_ip_tcp:10.0.0.5[49667]                                         | ncacn_ip_tcp | 10.0.0.5 | 49667        |
      | ncacn_ip_tcp:fe80::1[49667]                                          | ncacn_ip_tcp | fe80::1  | 49667        |
      | ncacn_np:WS01[\pipe\lsarpc]                                          | ncacn_np     | WS01     | \pipe\lsarpc |
      | ncacn_http:10.0.0.7[593,RpcProxy=gw]                                 | ncacn_http   | 10.0.0.7 | 593          |
      | 367abb81-9844-35f1-ad32-98f038001003@ncacn_ip_tcp:10.0.0.5[49667]    | ncacn_ip_tcp | 10.0.0.5 | 49667        |
      | ncalrpc:[LRPC-0a1b2c]                                                | ncalrpc      | (빈 글자) | LRPC-0a1b2c  |
      | NCACN_IP_TCP:10.0.0.5[135]                                           | NCACN_IP_TCP | 10.0.0.5 | 135          |
      | ncacn_ip_tcp:10.0.0.5                                                | ncacn_ip_tcp | 10.0.0.5 | (빈 글자)    |
      | ncacn_ip_tcp:10.0.0.5[49667                                          | ncacn_ip_tcp | 10.0.0.5 | (빈 글자)    |
      | ncacn_np:svc@host[\pipe\x]                                           | ncacn_np     | svc@host | \pipe\x      |
      | ncacn_ip_tcp                                                         | (빈 글자)    | (빈 글자) | (빈 글자)    |
      | (빈 글자)                                                            | (빈 글자)    | (빈 글자) | (빈 글자)    |

  # 위치: purplex-rpc-tests / 등급: unit
  @RPC-001/S-12 @unit @native
  Scenario Outline: 상대 주소를 글자로 만든다
    Given 주소 종류 <family>, 주소 <bytes>, 포트 <port>인 상대 주소
    When 상대 주소를 글자로 만든다
    Then 주소 글자는 <text>이고 포트 글자는 <port_text>이다

    Examples:
      | family | bytes                         | port  | text            | port_text |
      | IPv4   | 10.0.0.5                      | 50123 | 10.0.0.5        | 50123     |
      | IPv6   | 2001:db8::1                   | 445   | 2001:db8::1     | 445       |
      | IPv6   | 2001:0db8:0:0:0:0:0:1         | 445   | 2001:db8::1     | 445       |
      | IPv6   | 2001:db8:0:0:1:0:0:1          | 445   | 2001:db8::1:0:0:1 | 445     |
      | IPv6   | ::ffff:10.0.0.5               | 50123 | 10.0.0.5        | 50123     |
      | IPv6   | 2001:db8:0:1:1:1:1:1          | 0     | 2001:db8:0:1:1:1:1:1 | 0    |
      | IPv6   | ::1                           | 135   | ::1             | 135       |
      | IPv6   | ::                            | 135   | ::              | 135       |
      | 모름   | (없음)                        | 0     | 상대 주소 없음  | 상대 주소 없음 |

  # 위치: purplex-rpc-tests / 등급: unit
  @RPC-001/S-13 @unit @native
  Scenario Outline: 발신 주소는 상대 주소, 바인딩 주소, 빈 글자 순서로 고른다
    Given 바인딩 문자열 <binding>과 상대 주소 <remote>
    When 판정 입력을 채운다
    Then client_address는 <source>이고 이벤트의 SrcPort는 <port>이다

    Examples:
      | binding                       | remote          | source    | port      |
      | ncacn_ip_tcp:10.0.0.5[49667]  | 10.0.0.9:50123  | 10.0.0.9  | 50123     |
      | ncacn_ip_tcp:10.0.0.5[49667]  | 없음            | 10.0.0.5  | (빈 글자) |
      | ncacn_np:WS01[\pipe\lsarpc]   | 없음            | WS01      | (빈 글자) |
      | ncalrpc:[LRPC-0a1b2c]         | 없음            | (빈 글자) | (빈 글자) |

  # 위치: purplex-rpc-tests / 등급: unit
  @RPC-001/S-14 @unit @native
  Scenario Outline: 채운 판정 입력으로 부록 B.2.2 규칙을 판정한다
    Given b2-2 문서를 kind 2로 컴파일한 정책
    And 인터페이스 DRSUAPI, opnum 3, 바인딩 문자열 <binding>, 상대 주소 <remote>인 호출
    When 판정 입력을 채워 purplex_rules_evaluate_rpc를 부른다
    Then 판정은 <action>이고 대표 규칙 이름은 "<rule>"이다

    Examples:
      | binding                         | remote          | action | rule                 |
      | ncacn_ip_tcp:10.0.0.1[49667]    | 없음            | allow  | DRSUAPI 허용 - DC1   |
      | ncacn_ip_tcp:10.0.0.5[49667]    | 없음            | block  | DRSUAPI 차단 - 그 밖 |
      | ncacn_np:DC1[\pipe\lsass]       | 없음            | block  | DRSUAPI 차단 - 그 밖 |
      | ncacn_np:DC1[\pipe\lsass]       | 10.0.0.2:50000  | allow  | DRSUAPI 허용 - DC2   |
      | ncacn_ip_tcp:10.0.0.5[49667]    | ::ffff:10.0.0.1 | allow  | DRSUAPI 허용 - DC1   |

  # 위치: purplex-rpc-tests / 등급: unit
  @RPC-001/S-15 @unit @native
  Scenario: 인터페이스 UUID는 판정 입력에 바이트 그대로, 이벤트에 소문자 글자로 들어간다
    Given 메모리 배치가 35 42 51 e3 06 4b d1 11 ab 04 00 c0 4f c2 dc d2인 인터페이스 GUID
    When 판정 입력과 이벤트 줄을 만든다
    Then 판정 입력의 interface_uuid 16바이트는 주어진 바이트와 같다
    And 판정 입력의 reserved는 0이다
    And 이벤트의 UuidString은 "e3514235-4b06-11d1-ab04-00c04fc2dcd2"이다
```

## 4. RPC 이벤트 줄

이 절은 DLL이 만드는 RPC 이벤트 줄의 바이트와, 관리 줄 코드를 함께 쓰게 된 뒤의 LDAP 관리 줄을 확인합니다. 근거는 BR-22~27과 4.3·4.4절입니다.

```gherkin
Feature: DLL은 정해진 키 순서로 RPC 이벤트 한 줄을 만든다

  # 위치: purplex-rpc-tests, Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-16 @contract @native @csharp
  Scenario Outline: RPC 이벤트 예시 파일을 양쪽이 같게 만들고 읽는다
    Given contracts/rpc-event/<id>.fields.tsv와 <id>.jsonl
    When 네이티브가 그 필드로 줄을 만들고 C#이 예시 줄을 읽는다
    Then 네이티브가 만든 줄은 <id>.jsonl과 바이트까지 같다
    And C#이 읽은 값은 <id>.fields.tsv의 값과 같다

    Examples:
      | id                 |
      | call-blocked-tcp   |
      | call-allowed-np    |
      | call-ipv6          |
      | call-minimal       |
      | protection-added   |
      | protection-removed |
      | config-updated     |
      | config-rejected    |
      | escape             |

  # 위치: purplex-rpc-tests / 등급: unit
  @RPC-001/S-17 @unit @native
  Scenario Outline: 문자열 값의 특수 문자와 잘못된 UTF-8을 이스케이프한다
    Given ClientName이 <input>인 call 이벤트
    When 이벤트 줄을 만든다
    Then 줄의 ClientName 값은 <json>이다
    And 줄은 "\n" 하나로 끝나고 그 앞에 줄바꿈 바이트가 없다

    Examples:
      | input                    | json                  |
      | CORP\alice               | "CORP\\alice"         |
      | say "hi"                 | "say \"hi\""          |
      | 줄1(LF)줄2               | "줄1\n줄2"            |
      | 바이트 0x01              | "\u0001"              |
      | 바이트 0xC3 0x28         | "U+FFFD("(문자 그대로, 바이트 EF BF BD 28) |

  # 위치: purplex-rpc-tests / 등급: unit
  @RPC-001/S-18 @unit @native
  Scenario Outline: 줄 하나는 줄바꿈을 포함해 4194304바이트까지 만든다
    Given 줄 전체 길이가 <size>바이트가 되도록 ClientName을 채운 call 이벤트
    When 이벤트 줄을 만든다
    Then 결과는 <result>이다

    Examples:
      | size    | result             |
      | 4194304 | 줄을 만듦          |
      | 4194305 | 줄을 만들지 않음   |

  # 위치: purplex-ldap-tests / 등급: unit
  @RPC-001/S-19 @unit @native
  Scenario: 관리 줄 코드를 함께 써도 LDAP 관리 줄 바이트는 그대로이다
    Given contracts/ldap-event/의 protection-added, protection-removed, config-updated, config-rejected 예시
    When purplex-ldap/core가 함께 쓰는 관리 줄 코드로 같은 필드의 줄을 만든다
    Then 만든 줄은 각 예시의 .jsonl과 바이트까지 같다
    And 줄에 ProcessID와 ProcessName 키가 없다
```

## 5. 줄 읽기와 파이프 연결

이 절은 에이전트가 RPC 파이프에서 줄을 읽고 연결 PID로 확인하는 동작을 확인합니다. 근거는 BR-28~31입니다. 실제 파이프 대신 Fake 파이프 연결을 쓰므로 unit 등급입니다.

```gherkin
Feature: 에이전트는 RPC 파이프의 줄을 믿지 않고 확인한 뒤에만 받는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-20 @unit @csharp
  Scenario Outline: 읽지 못한 RPC 줄은 버리고 내용은 로그에 남기지 않는다
    Given 실패 수가 0인 RPC 줄 읽기
    And 값 어딘가에 글자 PRIVATE가 든 줄 <line>
    When 그 줄을 읽는다
    Then 줄은 버려지고 실패 수는 1이다
    And 경고 로그에는 줄의 바이트 길이가 있고 글자 PRIVATE는 없다

    Examples:
      | line                                                                  |
      | 끝 중괄호가 없는 JSON                                                 |
      | 잘못된 UTF-8 바이트 0xC3 0x28이 든 줄                                 |
      | Operation이 search인 줄                                               |
      | Operation 키가 없는 call 줄                                           |
      | ProcessID 키가 없는 call 줄                                           |
      | OpNum 키가 없는 call 줄                                               |
      | ConfigSequence 키가 없는 config_updated 줄                            |
      | ProcessID가 0인 call 줄                                               |
      | ProcessID가 4294967296인 call 줄                                      |
      | OpNum이 65536인 call 줄                                               |
      | AuthnLevel이 문자열 "6"인 call 줄                                     |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-21 @unit @csharp
  Scenario: 표에 없는 키는 무시하고 줄을 받는다
    Given contracts/rpc-event/call-blocked-tcp.jsonl의 줄 끝에 "FutureKey":"x"를 더한 줄
    When 그 줄을 읽는다
    Then 줄은 받아지고 실패 수는 0이다
    And 읽은 값은 call-blocked-tcp.fields.tsv의 값과 같다

  # 위치: Purplex.Agent.Communication.Tests / 등급: unit
  @RPC-001/S-22 @unit @csharp
  Scenario: 연결 PID와 다른 ProcessID의 줄은 버리고 연결마다 한 번만 경고한다
    Given 연결 PID가 5678인 Fake 파이프 연결
    When 그 연결로 ProcessID 1234인 call 줄 두 개와 ProcessID 5678인 call 줄 하나가 온다
    Then RPC 수신 버퍼에는 ProcessID 5678인 줄 하나만 들어간다
    And 실패 수는 2이다
    And 경고 로그 "RPC 이벤트의 ProcessID가 연결한 프로세스와 다릅니다 (줄 1234, 연결 5678)"가 한 번만 있다

  # 위치: Purplex.Agent.Communication.Tests / 등급: unit
  @RPC-001/S-23 @unit @csharp
  Scenario: 연결 PID를 얻지 못하면 연결을 끊고 다음 연결을 기다린다
    Given 연결 PID 묻기가 오류 코드 6으로 실패하는 Fake 파이프 연결
    When 클라이언트가 연결해 call 줄 하나를 보낸다
    Then 경고 로그 "RPC 이벤트 연결의 프로세스 번호를 얻지 못해 연결을 끊었습니다 (오류 6)"가 있다
    And 그 연결은 끊기고 줄은 RPC 수신 버퍼에 들어가지 않는다
    And 서버는 다음 연결을 기다린다

  # 위치: Purplex.Agent.Communication.Tests / 등급: unit
  @RPC-001/S-24 @unit @csharp
  Scenario: 두 연결이 번갈아 보낸 조각은 연결마다 따로 줄이 된다
    Given 연결 PID가 100인 연결 A와 200인 연결 B
    When A가 줄 a의 앞 절반, B가 줄 b 전체, A가 줄 a의 뒤 절반과 "\n"을 차례로 보낸다
    Then RPC 수신 버퍼에는 줄 b와 줄 a가 하나씩, 깨지지 않고 들어간다
    And 실패 수는 0이다

  # 위치: Purplex.Agent.Communication.Tests / 등급: unit
  @RPC-001/S-25 @unit @csharp
  Scenario Outline: RPC 파이프 서버는 설정 수만큼 만들고 LDAP 파이프는 하나이다
    Given RpcPipeMaxInstances가 <n>인 설정과 인스턴스 만들기를 기록하는 Fake 파이프 창구
    When RPC와 LDAP 이벤트 수신을 시작한다
    Then "\\.\pipe\PurplexRpcEvents" 인스턴스 만들기는 <n>번이고 모두 최대 인스턴스 수 <n>으로 요청된다
    And "\\.\pipe\PurplexLdapEvents" 인스턴스 만들기는 1번이다

    Examples:
      | n   |
      | 1   |
      | 32  |
      | 254 |

  # 위치: Purplex.Agent.Communication.Tests / 등급: unit
  @RPC-001/S-26 @unit @csharp
  Scenario: 한 서버의 만들기가 실패해도 다른 서버는 계속 받고 실패한 서버는 10초 뒤 다시 만든다
    Given RpcPipeMaxInstances가 3이고 두 번째 인스턴스 만들기만 처음에 실패하는 Fake 파이프 창구와 Fake 시계
    When 수신을 시작하고 첫 번째 서버로 call 줄 하나가 온다
    Then 그 줄은 RPC 수신 버퍼에 들어간다
    And Fake 시계를 10초 옮기면 두 번째 서버의 만들기를 다시 시도한다
```

## 6. RPC 이벤트 경로

이 절은 RPC 이벤트가 RPC 버퍼와 처리 단계를 지나 공용 메모리 큐까지 가는지 확인합니다. 근거는 BR-32~41과 4.5절입니다.

```gherkin
Feature: RPC 이벤트는 RPC 버퍼를 거쳐 LDAP과 같은 메모리 큐로 간다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-27 @unit @csharp
  Scenario: RPC 일반 이벤트가 정규화되어 전송 창구까지 간다
    Given AgentId가 "dc01"이고 Fake 전송 창구를 쓰는 에이전트
    When contracts/rpc-event/call-blocked-tcp.jsonl 줄이 RPC 파이프로 온다
    Then 전송 창구가 받은 이벤트는 번호 513, AgentId "dc01", Action "block"이다
    And 그 이벤트의 출처 표시는 RPC이다
    And 나머지 값은 call-blocked-tcp.fields.tsv와 같다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-28 @unit @csharp
  Scenario Outline: RPC Operation을 4.5절의 번호로 바꾼다
    Given RPC 정규화
    When Operation이 <operation>인 RPC 줄을 정규화한다
    Then 이벤트 번호는 <number>이다

    Examples:
      | operation          | number |
      | call               | 513    |
      | protection_added   | 514    |
      | protection_removed | 515    |
      | config_updated     | 516    |
      | config_rejected    | 517    |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-29 @unit @csharp
  Scenario: RPC 수신 버퍼는 LDAP과 따로 가득 차고 90% 아래에서 표시를 끈다
    Given RpcEventBufferCapacity 10, EventBufferCapacity 10이고 consumer가 멈춘 에이전트
    When RPC call 줄 11개가 온다
    Then RPC 수신 버퍼에는 10개가 있고 실패 수는 1이며 RPC "가득 참" 표시가 켜진다
    And LDAP "가득 참" 표시는 꺼져 있고 LDAP search 줄 하나는 LDAP 수신 버퍼에 들어간다
    And consumer가 RPC 이벤트 2개를 꺼내 적재량이 8이 되면 RPC "가득 참" 표시가 꺼진다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-30 @unit @csharp
  Scenario: RPC 관리 이벤트는 수신 버퍼와 처리량 제한을 거치지 않고 1024개 상한을 지킨다
    Given RPC 수신 버퍼가 가득 찼고 MaxEventsPerSecond가 1이며 consumer가 멈춘 에이전트
    When RPC config_updated 줄 1025개가 같은 1초 안에 온다
    Then RPC 관리 버퍼에는 1024개가 있다
    And 실패 수는 1이고 오류 로그가 하나 있다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-31 @unit @csharp
  Scenario: 처리량 제한은 LDAP과 RPC를 따로 센다
    Given MaxEventsPerSecond가 2이고 Fake 시계를 쓰는 에이전트
    When 같은 1초 안에 LDAP search 줄 3개와 RPC call 줄 3개가 온다
    Then 메모리 큐에 들어간 이벤트는 LDAP 2개와 RPC 2개이다
    And 실패 수는 2이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-32 @unit @csharp
  Scenario Outline: RPC 해시 확인은 최근 RPC 문서 해시만 본다
    Given 에이전트가 RPC 문서 R1, R2, R3, R4와 LDAP 문서 L1을 차례로 썼다
    When RulesetHash가 <hash>인 RPC call 줄이 온다
    Then 이벤트는 메모리 큐로 간다
    And 경고 로그 "RPC 이벤트의 규칙 묶음 해시가 최근 문서와 다릅니다 (<hash>)"는 <warn>

    Examples:
      | hash                  | warn |
      | h(R4)                 | 없다 |
      | h(R2)                 | 없다 |
      | h(R1)                 | 있다 |
      | L1의 규칙 묶음 해시   | 있다 |
      | (빈 글자)             | 없다 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-33 @unit @csharp
  Scenario: RPC 이벤트는 recent-events.jsonl에 쓰지 않는다
    Given 최근 이벤트 파일 기록을 지켜보는 Fake 파일 쓰기와 에이전트
    When RPC call 줄 하나와 LDAP search 줄 하나가 온다
    Then 최근 이벤트 파일에 쓴 줄은 LDAP 이벤트 하나뿐이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-34 @unit @csharp
  Scenario: RPC 보호 이벤트에는 RPC 상태만 첨부한다
    Given 현재 RPC 문서의 규칙 수가 2이고, 처리량 제한을 통과한 RPC call이 allow 3개, block 1개이고, LDAP search가 5개인 에이전트
    When RPC protection_added 줄이 온다
    Then 첨부된 규칙 수는 2, 처리 수는 4, 차단 수는 1이다
    And 가동 시간은 Fake 시계의 에이전트 시작 뒤 경과 초이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-35 @unit @csharp
  Scenario: 공용 메모리 큐가 가득 차면 종류와 상관없이 새로 들어온 이벤트를 버린다
    Given MaxQueueItems가 2이고 전송이 멈춘 에이전트
    When LDAP 이벤트 하나, RPC 이벤트 하나, RPC 이벤트 하나가 차례로 메모리 큐에 들어간다
    Then 메모리 큐에는 LDAP 이벤트와 첫 RPC 이벤트가 남는다
    And 버려진 이벤트는 마지막 RPC 이벤트이다
```

## 7. RPC 규칙 파일과 시작 때 고르기

이 절은 `rpc-rules.json`의 저장·감시와 시작 때의 규칙 고르기를 확인합니다. 근거는 BR-42~46입니다. 파일 시스템은 임시 폴더를 쓰고 감시 알림은 Fake로 냅니다.

```gherkin
Feature: 에이전트는 rpc-rules.json을 LDAP 규칙 파일과 같은 방식으로 다룬다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-36 @unit @csharp
  Scenario: 받은 RPC 규칙 파일을 그대로 저장하고 이전 파일을 .bak으로 남긴다
    Given 임시 폴더의 RpcRulesPath에 b2-1.json이 있다
    When 에이전트가 b2-2.json 바이트를 RPC 규칙 파일로 저장한다
    Then RpcRulesPath의 바이트는 b2-2.json과 같다
    And RpcRulesPath.bak의 바이트는 b2-1.json과 같다
    And LDAP 규칙 파일은 바뀌지 않는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-37 @unit @csharp
  Scenario Outline: 시작 때 RPC 규칙을 표대로 고른다
    Given RPC 규칙 파일이 <file>이고 .bak이 <bak>이다
    When 에이전트가 시작 때 RPC 규칙을 고른다
    Then 공유 메모리에 쓰는 문서는 <used>이다
    And 상태 사유는 <reason>이다

    Examples:
      | file                         | bak       | used          | reason                                              |
      | b2-1.json                    | b2-2.json | b2-1 문서     | 없음                                                |
      | 없음                         | b2-2.json | 빈 규칙       | 없음                                                |
      | JSON이 깨진 파일             | b2-2.json | b2-2 문서     | RPC rules file invalid: .bak 규칙으로 시작했습니다  |
      | JSON이 깨진 파일             | 없음      | 빈 규칙       | RPC rules file invalid: 빈 규칙으로 시작했습니다    |
      | rpc-alias-unresolved.json    | 깨진 파일 | 빈 규칙       | RPC rules file invalid: 빈 규칙으로 시작했습니다    |
      | 정규화 뒤 1048577바이트 파일 | b2-1.json | b2-1 문서     | RPC rules file invalid: .bak 규칙으로 시작했습니다  |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-38 @unit @csharp
  Scenario: 빈 RPC 규칙은 재시작해도 해시가 같고 파일로 만들지 않는다
    Given RPC 규칙 파일과 .bak이 없는 임시 폴더
    When 에이전트가 두 번 시작해 각각 빈 규칙을 고른다
    Then 두 번 쓴 문서 해시는 서로 같다
    And 쓴 문서는 BR-44의 빈 규칙이고 updatedAt은 "1970-01-01T00:00:00Z"이다
    And 임시 폴더에 RPC 규칙 파일이 생기지 않는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-39 @unit @csharp
  Scenario: 빈 규칙 문서를 만들지 못하면 쓰지 않고 not applied 사유를 켠다
    Given RPC 규칙 파일이 없고 규칙 정규화가 실패하는 Fake 규칙 해석기
    When 에이전트가 시작 때 RPC 규칙을 고른다
    Then RPC 공유 메모리에 쓰지 않는다
    And 상태 사유는 "RPC rules not applied by hook: 빈 규칙 문서를 만들지 못했습니다"이다
    And 상태 사유에 "RPC rules file invalid:"로 시작하는 사유가 없다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-40 @unit @csharp
  Scenario: 시작 때의 적용은 RPC 규칙 파일과 .bak을 다시 쓰지 않는다
    Given JSON이 깨진 RPC 규칙 파일과 b2-2.json인 .bak, 각 파일의 바이트와 수정 시각을 기록해 둔다
    When 에이전트가 시작 때 RPC 규칙을 고르고 공유 메모리에 쓴다
    Then 두 파일의 바이트와 수정 시각은 기록과 같다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-41 @unit @csharp
  Scenario Outline: RPC 규칙 파일 감시는 바뀐 내용만 다시 적용한다
    Given b2-1 문서가 일련번호 1로 올라가 있고 RPC 규칙 파일을 감시하는 에이전트
    When RPC 규칙 파일이 <change>되고 Fake 시계가 500ms 지난다
    Then RPC 공유 메모리의 일련번호는 <seq>이다
    And 로그는 <log>

    Examples:
      | change                       | seq | log                                  |
      | b2-2.json 바이트로 바뀌        | 2   | 경고가 없다                          |
      | 같은 b2-1.json 바이트로 다시 저장 | 1   | 경고가 없다                          |
      | 깨진 JSON으로 바뀌             | 1   | 이전 규칙을 유지한다는 경고가 있다    |
      | 삭제                         | 1   | 이전 규칙을 유지한다는 경고가 있다    |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-42 @unit @csharp
  Scenario: 깨진 파일이 고쳐지면 file invalid 사유가 사라진다
    Given 시작 때 "RPC rules file invalid: .bak 규칙으로 시작했습니다" 사유가 켜진 에이전트
    When RPC 규칙 파일이 b2-1.json 바이트로 바뀌고 Fake 시계가 500ms 지난다
    Then RPC 공유 메모리에 b2-1 문서가 올라간다
    And 상태 사유에 "RPC rules file invalid:"로 시작하는 사유가 없다
```

## 8. RPC 적용 보고 판단

이 절은 RPC DLL이 보낸 적용 보고로 적용·거부·불일치 집합과 상태 사유를 정하는지 확인합니다. 근거는 BR-47~60과 4.6절입니다. 판단은 Core의 순수 코드이므로 줄 대신 읽은 값으로 시험해도 됩니다. 아래에서 "현재 RPC 문서"는 일련번호 7, 해시 `00c1a2b3d4e5f607`, 규칙 수 2인 문서입니다.

```gherkin
Feature: RPC 적용 보고는 상태만 바꾸고 규칙을 되돌리지 않는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-43 @unit @csharp
  Scenario: 현재 문서와 같은 config_updated는 그 프로세스를 적용 집합에 넣는다
    Given 현재 RPC 문서와 빈 세 집합
    When P(lsass.exe, 712)의 config_updated가 일련번호 7, DocumentHash와 RulesetHash 00c1a2b3d4e5f607, RuleCount 2로 온다
    Then 적용 집합은 lsass.exe(712) 하나이다
    And 정보 로그 "RPC 규칙 문서를 적용했습니다 (일련번호 7, 프로세스 lsass.exe(712))"가 있다
    And RPC 상태 사유는 없다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-44 @unit @csharp
  Scenario Outline: config_rejected는 문서 출처와 상관없이 파일과 공유 메모리를 바꾸지 않는다
    Given 출처가 <origin>인 현재 RPC 문서와, 바이트를 기록해 둔 rpc-rules.json과 .bak
    When P(spoolsv.exe, 2048)의 config_rejected가 일련번호 7, Reason "문서 해시가 머리말과 다릅니다"로 온다
    Then RPC 공유 메모리에 새로 쓰지 않는다
    And rpc-rules.json과 .bak의 바이트는 기록과 같다
    And 경고 로그 "RPC 규칙 문서를 프로세스가 거부했습니다 (일련번호 7, 해시 00c1a2b3d4e5f607, 프로세스 spoolsv.exe(2048)): 문서 해시가 머리말과 다릅니다"가 있다
    And RPC 상태 사유는 "RPC rules not applied by hook: DLL이 거부함 (일련번호 7, 해시 00c1a2b3d4e5f607, 프로세스 spoolsv.exe(2048)): 문서 해시가 머리말과 다릅니다"이다

    Examples:
      | origin      |
      | 시작        |
      | 운영자 편집 |
      | 포털 배포   |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-45 @unit @csharp
  Scenario: 거부한 프로세스가 많으면 PID 순서로 5개까지 적고 이유는 가장 작은 PID의 것이다
    Given 현재 RPC 문서
    When PID 17, 11, 15, 13, 12, 16, 14인 프로세스 a.exe~g.exe가 차례로 일련번호 7의 config_rejected를 보내고, PID 11의 Reason은 "이유11", 나머지는 "이유X"이다
    Then RPC 상태 사유는 "RPC rules not applied by hook: DLL이 거부함 (일련번호 7, 해시 00c1a2b3d4e5f607, 프로세스 b.exe(11), e.exe(12), d.exe(13), g.exe(14), c.exe(15) (+2 more)): 이유11"이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-46 @unit @csharp
  Scenario Outline: 일련번호는 같은데 값이 다른 config_updated는 불일치로 기록하고 되돌리지 않는다
    Given 현재 RPC 문서
    When P(dns.exe, 3000)의 config_updated가 일련번호 7이고 <field>만 <value>로 온다
    Then 불일치 집합은 dns.exe(3000) 하나이고 적용 집합은 비어 있다
    And 경고 로그 "RPC 적용 보고의 해시가 다릅니다 (일련번호 7, 프로세스 dns.exe(3000))"가 있다
    And RPC 상태 사유는 "RPC rules not applied by hook: 해시 불일치 (일련번호 7, 프로세스 dns.exe(3000))"이다
    And RPC 공유 메모리와 규칙 파일은 바뀌지 않는다

    Examples:
      | field        | value            |
      | DocumentHash | 1111111111111111 |
      | RulesetHash  | 1111111111111111 |
      | RuleCount    | 3                |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-47 @unit @csharp
  Scenario Outline: 현재 문서가 아닌 적용 보고는 무시한다
    Given <state>
    When P(lsass.exe, 712)의 <operation>가 일련번호 <seq>로 온다
    Then 세 집합은 바뀌지 않는다
    And 로그는 <log>

    Examples:
      | state                         | operation       | seq | log                                                                                                       |
      | 쓰기에 성공한 적이 없는 에이전트 | config_updated  | 1   | 적용·거부 로그가 없다                                                                                     |
      | 현재 RPC 문서                 | config_rejected | 6   | 적용·거부 로그가 없다                                                                                     |
      | 현재 RPC 문서                 | config_updated  | 9   | 경고 "RPC 적용 보고의 일련번호가 현재 문서와 맞지 않습니다 (보고 9, 현재 7, 프로세스 lsass.exe(712))"가 있다 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-48 @unit @csharp
  Scenario: 새 문서를 쓰면 세 집합과 사유가 비워진다
    Given 현재 RPC 문서에 대해 적용 집합 lsass.exe(712), 거부 집합 spoolsv.exe(2048), 불일치 집합 dns.exe(3000)이 있고 거부 사유가 켜진 에이전트
    When 에이전트가 일련번호 8의 RPC 문서를 쓰는 데 성공한다
    Then 세 집합은 모두 비어 있다
    And RPC 상태 사유는 없다
    And 그 뒤 P(spoolsv.exe, 2048)가 일련번호 8의 config_rejected를 보내면 거부 사유가 다시 켜진다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-49 @unit @csharp
  Scenario: protection_removed는 그 프로세스를 세 집합에서 모두 뺀다
    Given 적용 집합 lsass.exe(712), 거부 집합 spoolsv.exe(2048)이고 거부 사유가 켜진 에이전트
    When P(spoolsv.exe, 2048)의 protection_removed가 온다
    Then 거부 집합은 비어 있고 적용 집합은 lsass.exe(712) 하나이다
    And RPC 상태 사유는 없다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-50 @unit @csharp
  Scenario Outline: 적용 보고 없음 판단은 세 집합 어디에도 없는 injected 프로세스를 돌려준다
    Given 적용 집합 lsass.exe(712), 거부 집합 spoolsv.exe(2048)
    When injected 목록 <injected>로 적용 보고 없음을 판단한다
    Then 결과는 <missing>이다

    Examples:
      | injected                                            | missing         |
      | lsass.exe(712), spoolsv.exe(2048), dns.exe(3000)    | dns.exe(3000)   |
      | LSASS.EXE(712)                                      | 비어 있음       |
      | lsass.exe(713)                                      | lsass.exe(713)  |
      | other.exe(712)                                      | other.exe(712)  |
      | 비어 있음                                           | 비어 있음       |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-51 @unit @csharp
  Scenario Outline: 여러 경우가 함께 있으면 표의 위 행 사유 하나만 보인다
    Given 현재 RPC 문서와 <cases>
    When RPC 적용 실패 사유를 정한다
    Then 사유는 <reason>이다

    Examples:
      | cases                                                                      | reason                                                                                                               |
      | 마지막 쓰기 실패 "객체 소유자가 허용되지 않습니다 (Global\PurplexRpcRules)", 거부 집합 a.exe(11) | RPC rules not applied by hook: 객체 소유자가 허용되지 않습니다 (Global\PurplexRpcRules)                            |
      | 거부 집합 a.exe(11) Reason "r", 불일치 집합 b.exe(12), 보고 없음 c.exe(13)  | RPC rules not applied by hook: DLL이 거부함 (일련번호 7, 해시 00c1a2b3d4e5f607, 프로세스 a.exe(11)): r              |
      | 불일치 집합 b.exe(12), 보고 없음 c.exe(13)                                  | RPC rules not applied by hook: 해시 불일치 (일련번호 7, 프로세스 b.exe(12))                                          |
      | 보고 없음 c.exe(13), 이름이 빈 글자인 PID 14                                | RPC rules not applied by hook: 적용 보고 없음 (일련번호 7, 프로세스 c.exe(13), ?(14))                                |
      | 적용 집합 a.exe(11)뿐                                                       | 없음                                                                                                                 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-52 @unit @csharp
  Scenario: LDAP과 RPC 사유는 정해진 순서로 이어지고 서로를 끄지 않는다
    Given LDAP rules file invalid 사유, LDAP rules not applied 사유, RPC rules file invalid 사유가 켜진 에이전트
    When RPC 거부 사유가 켜진다
    Then 상태 사유는 "LDAP rules file invalid:", "LDAP rules not applied by hook:", "RPC rules file invalid:", "RPC rules not applied by hook:"로 시작하는 사유가 이 순서로 하나씩 있다
    And 그 뒤 RPC 새 문서를 쓰는 데 성공해도 두 LDAP 사유는 그대로 있다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-53 @unit @csharp
  Scenario: RPC 적용 보고는 rule-apply-history.json에 쓰지 않는다
    Given 적용 이력 파일 쓰기를 기록하는 Fake 파일 쓰기와 현재 RPC 문서
    When P(lsass.exe, 712)의 config_updated와 P(spoolsv.exe, 2048)의 config_rejected가 일련번호 7로 온다
    Then 적용 이력 파일 쓰기는 한 번도 없다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-54 @unit @csharp
  Scenario: RPC 보고와 LDAP 보고는 서로의 적용 추적에 전달되지 않는다
    Given LDAP 대기 문서가 일련번호 7이고 RPC 현재 문서도 일련번호 7인 에이전트
    When RPC 파이프로 일련번호 7의 config_rejected가 온다
    Then LDAP 대기 문서는 그대로이고 LDAP 되돌리기는 일어나지 않는다
    And LDAP 상태 사유는 바뀌지 않는다
    And 그 뒤 LDAP 파이프로 일련번호 7의 config_updated가 와도 RPC 세 집합은 바뀌지 않는다
```

## 9. 설정 키와 배치

이 절은 새 설정 키 세 개와, 이 스펙의 구성 요소가 호스트 시작 경로에 들어가지 않는 것을 확인합니다. 근거는 BR-61, BR-62, BR-64입니다.

```gherkin
Feature: RPC 설정 키는 정해진 기본값과 허용 범위를 가진다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-55 @unit @csharp
  Scenario: 설정 파일에 키가 없으면 기본값을 쓴다
    Given Agent 절에 RPC 키가 없는 설정
    When 설정을 읽는다
    Then RpcEventBufferCapacity는 10000, RpcPipeMaxInstances는 32, RpcNativeEventQueueMaxLines는 8192이다
    And 설정 오류는 없다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-56 @unit @csharp
  Scenario Outline: 허용 범위 밖의 값은 정해진 문구로 거부한다
    Given Agent:<key>가 "<value>"인 설정
    When 설정을 읽는다
    Then 설정 오류는 "설정 오류: Agent:<key> 값 '<value>'이(가) 올바르지 않습니다 (허용: <allowed>)" 하나이다

    Examples:
      | key                         | value | allowed       |
      | RpcEventBufferCapacity      | 0     | 1 이상의 정수 |
      | RpcEventBufferCapacity      | abc   | 1 이상의 정수 |
      | RpcPipeMaxInstances         | 0     | 1~254         |
      | RpcPipeMaxInstances         | 255   | 1~254         |
      | RpcPipeMaxInstances         | abc   | 1~254         |
      | RpcNativeEventQueueMaxLines | 0     | 1 이상의 정수 |

  # 위치: Purplex.Agent.Service.Tests / 등급: unit
  @RPC-001/S-57 @unit @csharp
  Scenario: 서비스 모드가 아닌 호스트와 등록 함수는 RPC 통로 객체를 만들지 않는다
    Given 서비스 모드가 아닌 실행 환경에서 공유 메모리와 파이프 만들기를 기록하는 Fake 창구로 조립한 에이전트 호스트
    When 호스트를 시작하고 멈춘다
    Then 이름이 "Global\PurplexRpcRules", "Global\PurplexRpcRulesChanged", "\\.\pipe\PurplexRpcEvents"인 객체 만들기는 한 번도 없다
```

## 10. 실제 Windows 객체 (integration)

이 절은 실제 공유 메모리, 이벤트 객체, named pipe로 권한과 전달을 확인합니다. 근거는 BR-4~6, BR-9, BR-29~31입니다. 객체 이름은 spec.md BR-65의 시험 앞머리 뒤에 GUID와 `Rpc`를 붙입니다. 테스트는 SYSTEM이 아닌 현재 사용자로 돕니다.

```gherkin
Feature: 실제 RPC 객체가 정한 권한대로 열리고 줄과 문서를 전달한다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @RPC-001/S-58 @integration @csharp
  Scenario Outline: 운영 프로필 권한의 RPC 객체는 현재 사용자가 열 수 없다
    Given 현재 사용자가 Administrators 권한 없이 도는 테스트 프로세스
    And 에이전트 어댑터가 운영 프로필 권한으로 만든 <object>
    When 테스트가 같은 이름으로 <access>로 연다
    Then 접근 거부가 난다
    And 객체의 DACL은 NULL이 아니고 상속이 끊겨 있으며 ACE는 SYSTEM 전체 권한과 두 읽기 주체 <mask>뿐이다

    Examples:
      | object        | access              | mask       |
      | 공유 메모리   | FILE_MAP_READ       | 0x00020004 |
      | 변경 알림     | SYNCHRONIZE         | 0x00120000 |
      | 이벤트 파이프 | FILE_WRITE_DATA     | 0x00120082 |

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @RPC-001/S-59 @integration @csharp
  Scenario Outline: 시험 프로필의 읽기 주체는 읽기만 하고 파이프 인스턴스를 만들 수 없다
    Given 현재 사용자를 읽기 주체로 둔 시험 프로필로 에이전트 어댑터가 만든 <object>
    When 테스트가 같은 이름으로 <access>로 연다
    Then 결과는 <result>이다

    Examples:
      | object        | access                         | result    |
      | 공유 메모리   | FILE_MAP_READ                  | 성공      |
      | 공유 메모리   | FILE_MAP_WRITE                 | 접근 거부 |
      | 변경 알림     | SYNCHRONIZE                    | 성공      |
      | 변경 알림     | EVENT_MODIFY_STATE             | 접근 거부 |
      | 이벤트 파이프 | FILE_WRITE_DATA 클라이언트 연결 | 성공      |
      | 이벤트 파이프 | GENERIC_WRITE 클라이언트 연결   | 접근 거부 |
      | 이벤트 파이프 | 같은 이름의 서버 인스턴스 만들기 | 접근 거부 |

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @RPC-001/S-60 @integration @csharp
  Scenario: 읽기 ACE의 권한이 더 넓은 먼저 있던 객체에는 쓰지 않는다
    Given 테스트가 시험 프로필 이름으로 먼저 만든 공유 메모리, 소유자는 현재 사용자이고 읽기 주체의 ACE가 0x00020006을 허용한다
    When 에이전트 어댑터가 시험 프로필로 같은 이름에 b2-1 문서를 쓰려 한다
    Then 쓰기는 실패하고 오류 문구는 "객체 권한이 기대와 다릅니다 (<그 객체 이름>)"이다
    And 그 객체의 머리말 바이트는 쓰기 전과 같다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @RPC-001/S-61 @integration @csharp
  Scenario: RPC 파이프 서버 여러 개가 동시에 연결을 받고 연결 PID로 줄을 확인한다
    Given RpcPipeMaxInstances가 3이고 시험 프로필로 RPC 이벤트 수신을 시작한 에이전트 어댑터
    When 클라이언트 3개가 동시에 연결해 각자 ProcessID가 테스트 프로세스 PID인 call 줄 2개와 ProcessID가 다른 call 줄 1개를 보낸다
    Then RPC 수신 버퍼에는 6개의 줄이 깨지지 않고 들어간다
    And 실패 수는 3이다
    And 네 번째 클라이언트의 연결은 "파이프 사용 중"으로 거절된다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @RPC-001/S-62 @integration @csharp
  Scenario: 실제 RPC 공유 메모리로 문서가 1초 안에 전달된다
    Given 현재 사용자를 읽기 주체로 둔 시험 프로필의 RPC 공유 메모리와 변경 알림, 테스트가 FILE_MAP_READ와 SYNCHRONIZE로 연 두 객체
    When 에이전트 어댑터가 b2-1 문서를 쓴다
    Then 테스트는 1초 안에 변경 알림을 받는다
    And 테스트가 읽은 머리말의 일련번호는 1이고 문서 바이트는 b2-1 문서와 같다
```

## 11. RPC 입력의 로그 빈도와 글자 다듬기

이 절은 RPC 파이프에서 온 입력이 로그와 상태 사유를 채우지 못하는지 확인합니다. 근거는 BR-66, BR-67, BR-38과 4.6절입니다. 시간은 Fake 시계로 옮기고, "0초"는 Fake 시계의 시작 시각입니다. 아래에서 "현재 RPC 문서"는 8절과 같은 일련번호 7, 해시 `00c1a2b3d4e5f607`, 규칙 수 2인 문서입니다. `{"x":`는 끝 중괄호가 없어 읽지 못하는 5바이트 줄입니다.

```gherkin
Feature: RPC 파이프 입력이 만드는 로그는 종류마다 60초에 한 번이고 줄에서 온 글자는 다듬어 남긴다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-63 @unit @csharp
  Scenario: 읽지 못한 RPC 줄의 경고는 60초에 한 번만 남기고 남기지 않은 수를 다음 경고에 붙인다
    Given Fake 시계와, 실패 수가 0이고 경고를 남긴 적이 없는 RPC 줄 읽기
    When 0초, 10초, 20초, 61초에 RPC 파이프로 {"x": 줄이 하나씩 온다
    Then 20초의 줄을 읽은 뒤 실패 수는 3이고 61초의 줄을 읽은 뒤 실패 수는 4이다
    And 경고 로그는 두 줄이다
    And 첫 경고는 0초의 "읽지 못한 이벤트 줄을 버렸습니다 (5바이트)"이다
    And 둘째 경고는 61초의 "읽지 못한 이벤트 줄을 버렸습니다 (5바이트) (앞선 60초 동안 2건 더)"이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-64 @unit @csharp
  Scenario Outline: 60초가 지났는지는 마지막 로그 시각부터 재고 남기지 않은 수가 0이면 아무것도 붙이지 않는다
    Given Fake 시계와, 경고를 남긴 적이 없는 RPC 줄 읽기
    When <times>에 RPC 파이프로 {"x": 줄이 하나씩 온다
    Then 경고 로그는 <logs>이다

    Examples:
      | times            | logs                                                                                                                                   |
      | 0초, 59초        | 0초의 "읽지 못한 이벤트 줄을 버렸습니다 (5바이트)" 한 줄                                                                               |
      | 0초, 60초        | 0초와 60초의 "읽지 못한 이벤트 줄을 버렸습니다 (5바이트)" 두 줄이고 둘째 줄 끝에 붙은 글자가 없음                                        |
      | 0초, 30초, 200초 | 0초의 "읽지 못한 이벤트 줄을 버렸습니다 (5바이트)"와 200초의 "읽지 못한 이벤트 줄을 버렸습니다 (5바이트) (앞선 60초 동안 1건 더)" 두 줄 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-65 @unit @csharp
  Scenario Outline: 적용 보고 로그는 종류마다 60초에 한 번이지만 집합과 상태 사유는 모든 보고로 바뀐다
    Given Fake 시계와 현재 RPC 문서, 빈 세 집합
    When 같은 1초 안에 P(a.exe, 11), P(b.exe, 12), P(c.exe, 13)이 차례로 <report>를 보낸다
    Then <level> 로그는 <first> 한 줄뿐이다
    And <sets>
    And RPC 상태 사유는 <reason>이다

    Examples:
      | report                                                                              | level | first                                                                                                     | sets                         | reason                                                                                                                                |
      | 일련번호 7, DocumentHash와 RulesetHash 00c1a2b3d4e5f607, RuleCount 2인 config_updated | 정보  | "RPC 규칙 문서를 적용했습니다 (일련번호 7, 프로세스 a.exe(11))"                                           | 적용 집합은 세 프로세스이다  | 없음                                                                                                                                  |
      | 일련번호 7, DocumentHash와 RulesetHash 00c1a2b3d4e5f607, RuleCount 3인 config_updated | 경고  | "RPC 적용 보고의 해시가 다릅니다 (일련번호 7, 프로세스 a.exe(11))"                                        | 불일치 집합은 세 프로세스이다 | "RPC rules not applied by hook: 해시 불일치 (일련번호 7, 프로세스 a.exe(11), b.exe(12), c.exe(13))"                                  |
      | 일련번호 7, Reason "r"인 config_rejected                                            | 경고  | "RPC 규칙 문서를 프로세스가 거부했습니다 (일련번호 7, 해시 00c1a2b3d4e5f607, 프로세스 a.exe(11)): r"      | 거부 집합은 세 프로세스이다  | "RPC rules not applied by hook: DLL이 거부함 (일련번호 7, 해시 00c1a2b3d4e5f607, 프로세스 a.exe(11), b.exe(12), c.exe(13)): r"       |
      | 일련번호 9인 config_updated                                                         | 경고  | "RPC 적용 보고의 일련번호가 현재 문서와 맞지 않습니다 (보고 9, 현재 7, 프로세스 a.exe(11))"               | 세 집합은 비어 있다          | 없음                                                                                                                                  |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-66 @unit @csharp
  Scenario: 종류가 다른 로그는 따로 세어 각자 남는다
    Given Fake 시계와 현재 RPC 문서
    When 0초에 P(a.exe, 11)의 config_rejected가 일련번호 7, Reason "r"로 오고 1초에 P(b.exe, 12)의 config_updated가 일련번호 7, RuleCount 3으로 온다
    Then 경고 로그 "RPC 규칙 문서를 프로세스가 거부했습니다 (일련번호 7, 해시 00c1a2b3d4e5f607, 프로세스 a.exe(11)): r"가 있다
    And 경고 로그 "RPC 적용 보고의 해시가 다릅니다 (일련번호 7, 프로세스 b.exe(12))"가 있다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-67 @unit @csharp
  Scenario: LDAP 파이프의 경고는 빈도 제한을 받지 않는다
    Given Fake 시계와, RPC 줄 읽기가 0초에 읽지 못한 줄 경고를 막 남긴 에이전트
    When 같은 1초 안에 LDAP 파이프로 {"x": 줄 3개가 온다
    Then LDAP 줄 읽기의 실패 수는 3이다
    And LDAP 줄마다 경고 로그 "읽지 못한 이벤트 줄을 버렸습니다 (5바이트)"가 하나씩, 모두 세 줄 더 있고 끝에 붙은 글자가 없다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-68 @unit @csharp
  Scenario: 관리 버퍼가 넘칠 때의 오류 로그도 60초에 한 번만 남긴다
    Given Fake 시계와, RPC 관리 버퍼에 관리 이벤트 1024개가 차 있고 consumer가 멈춘 에이전트
    When 0초, 1초, 2초, 70초에 연결 PID와 같은 ProcessID의 RPC config_updated 줄이 하나씩 온다
    Then 실패 수는 4이다
    And 오류 로그는 두 줄이다
    And 첫 오류는 0초의 "RPC 관리 이벤트 버퍼가 가득 차 새 이벤트를 버렸습니다 (상한 1024개)"이다
    And 둘째 오류는 70초의 "RPC 관리 이벤트 버퍼가 가득 차 새 이벤트를 버렸습니다 (상한 1024개) (앞선 60초 동안 2건 더)"이다

  # 위치: Purplex.Agent.Communication.Tests / 등급: unit
  @RPC-001/S-69 @unit @csharp
  Scenario: ProcessID가 다른 줄의 경고는 연결마다 한 번이고 그 위에 60초 제한을 더한다
    Given Fake 시계와 RPC 파이프 수신
    When 0초에 연결 PID 100인 연결이 ProcessID 1과 2인 call 줄을, 1초에 연결 PID 200인 연결이 ProcessID 3인 call 줄을, 61초에 연결 PID 300인 연결이 ProcessID 4인 call 줄을 보낸다
    Then RPC 수신 버퍼에는 줄이 들어가지 않고 실패 수는 4이다
    And 경고 로그는 두 줄이다
    And 첫 경고는 0초의 "RPC 이벤트의 ProcessID가 연결한 프로세스와 다릅니다 (줄 1, 연결 100)"이다
    And 둘째 경고는 61초의 "RPC 이벤트의 ProcessID가 연결한 프로세스와 다릅니다 (줄 4, 연결 300) (앞선 60초 동안 1건 더)"이다

  # 위치: Purplex.Agent.Communication.Tests / 등급: unit
  @RPC-001/S-70 @unit @csharp
  Scenario: 연결 PID를 얻지 못한 경고는 60초에 한 번만 남기지만 연결은 매번 끊는다
    Given Fake 시계와, 연결 PID 묻기가 오류 코드 6으로 실패하는 Fake 파이프 연결을 차례로 받는 RPC 파이프 서버
    When 0초, 1초, 2초, 65초에 클라이언트가 하나씩 연결한다
    Then 네 연결은 모두 끊기고 서버는 다음 연결을 기다린다
    And 경고 로그는 두 줄이다
    And 첫 경고는 0초의 "RPC 이벤트 연결의 프로세스 번호를 얻지 못해 연결을 끊었습니다 (오류 6)"이다
    And 둘째 경고는 65초의 "RPC 이벤트 연결의 프로세스 번호를 얻지 못해 연결을 끊었습니다 (오류 6) (앞선 60초 동안 2건 더)"이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-71 @unit @csharp
  Scenario Outline: 줄에서 온 글자는 제어 문자를 바꾸고 256 코드 단위로 줄인다
    Given RPC 파이프 줄에서 온 글자 <input>
    When 로그와 상태 사유에 넣을 글자로 다듬는다
    Then 결과는 <output>이다

    Examples:
      | input                                   | output                                  |
      | (빈 글자)                               | (빈 글자)                               |
      | 정상 이유                               | 정상 이유                               |
      | 줄1(LF)2026-11-10 [INF] 가짜            | 줄1\u000A2026-11-10 [INF] 가짜          |
      | a(TAB)b                                 | a\u0009b                                |
      | a(U+0000)b                              | a\u0000b                                |
      | a(U+001F)b                              | a\u001Fb                                |
      | a(U+007F)b                              | a\u007Fb                                |
      | a(U+0080)b                              | a(U+0080)b, 그대로                      |
      | C:\temp                                 | C:\temp, 역슬래시 그대로                |
      | x×256                                   | x×256, … 없음                           |
      | x×257                                   | x×256…                                  |
      | x×300                                   | x×256…                                  |
      | x×255, (U+20000), z                     | x×255…                                  |
      | x×254, (U+20000), y                     | x×254, (U+20000), …                     |
      | x×252, (LF), y                          | x×252…                                  |
      | x×250, (LF), y×10                       | x×250\u000A…                            |
      | x×253, 받은 글자 그대로의 \u000Ay        | x×253\u0…                               |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-72 @unit @csharp
  Scenario: 줄바꿈이 든 거부 이유는 로그와 상태 사유에 \u000A로 들어간다
    Given 현재 RPC 문서
    When P(spoolsv.exe, 2048)의 config_rejected가 일련번호 7, Reason "줄1(LF)2026-11-10 [INF] RPC 규칙 문서를 적용했습니다"로 온다
    Then 경고 로그 "RPC 규칙 문서를 프로세스가 거부했습니다 (일련번호 7, 해시 00c1a2b3d4e5f607, 프로세스 spoolsv.exe(2048)): 줄1\u000A2026-11-10 [INF] RPC 규칙 문서를 적용했습니다"가 한 건 있고 그 글자에 줄바꿈이 없다
    And RPC 상태 사유는 "RPC rules not applied by hook: DLL이 거부함 (일련번호 7, 해시 00c1a2b3d4e5f607, 프로세스 spoolsv.exe(2048)): 줄1\u000A2026-11-10 [INF] RPC 규칙 문서를 적용했습니다"이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-73 @unit @csharp
  Scenario Outline: 긴 거부 이유는 256 코드 단위로 잘라 로그와 상태 사유에 넣는다
    Given 현재 RPC 문서
    When P(spoolsv.exe, 2048)의 config_rejected가 일련번호 7, Reason r×<n>으로 온다
    Then 경고 로그는 "RPC 규칙 문서를 프로세스가 거부했습니다 (일련번호 7, 해시 00c1a2b3d4e5f607, 프로세스 spoolsv.exe(2048)): " 뒤에 <tail>이 붙은 글자이다
    And RPC 상태 사유는 "RPC rules not applied by hook: DLL이 거부함 (일련번호 7, 해시 00c1a2b3d4e5f607, 프로세스 spoolsv.exe(2048)): " 뒤에 <tail>이 붙은 글자이다

    Examples:
      | n       | tail   |
      | 256     | r×256  |
      | 300     | r×256… |
      | 4000000 | r×256… |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-74 @unit @csharp
  Scenario Outline: 줄에서 온 프로세스 이름은 다듬어 로그와 프로세스 목록에 적는다
    Given 현재 RPC 문서
    When ProcessName이 <name>이고 ProcessID가 3000인 config_updated가 일련번호 7, DocumentHash와 RulesetHash 00c1a2b3d4e5f607, RuleCount 3으로 온다
    Then 경고 로그 "RPC 적용 보고의 해시가 다릅니다 (일련번호 7, 프로세스 <shown>(3000))"가 있다
    And RPC 상태 사유는 "RPC rules not applied by hook: 해시 불일치 (일련번호 7, 프로세스 <shown>(3000))"이다

    Examples:
      | name       | shown        |
      | a(LF)b.exe | a\u000Ab.exe |
      | n×300      | n×256…       |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-75 @unit @csharp
  Scenario Outline: 해시 확인 경고의 해시 글자도 다듬는다
    Given 에이전트가 RPC 문서 R1을 썼다
    When RulesetHash가 <hash>인 RPC call 줄이 온다
    Then 경고 로그 "RPC 이벤트의 규칙 묶음 해시가 최근 문서와 다릅니다 (<shown>)"가 있다

    Examples:
      | hash   | shown    |
      | x(LF)y | x\u000Ay |
      | h×300  | h×256…   |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-76 @unit @csharp
  Scenario: 해시 확인 경고는 해시가 달라도 종류 전체로 60초에 한 번만 남긴다
    Given Fake 시계와, RPC 문서 R1을 쓰고 해시 확인 경고를 남긴 적이 없는 에이전트
    When 0초에 RulesetHash 1111111111111111, 10초에 2222222222222222, 20초에 3333333333333333, 61초에 4444444444444444인 RPC call 줄이 하나씩 온다
    Then 네 이벤트는 모두 메모리 큐로 간다
    And 해시 확인 경고 로그는 두 줄이다
    And 첫 경고는 0초의 "RPC 이벤트의 규칙 묶음 해시가 최근 문서와 다릅니다 (1111111111111111)"이다
    And 둘째 경고는 61초의 "RPC 이벤트의 규칙 묶음 해시가 최근 문서와 다릅니다 (4444444444444444) (앞선 60초 동안 2건 더)"이다
```

## 12. 해시 확인 경고와 해시를 기억하는 표

이 절은 해시 확인이 BR-38의 두 문장을 지키는지 확인합니다. 하나는 "남기지 않은 건수에는 같은 해시와 다른 해시를 모두 셈"이고, 다른 하나는 "실제로 경고를 남긴 해시만 표에 넣어 60초 안에 많아야 1개"입니다. S-76은 서로 다른 해시의 로그 줄 수만 보므로, 같은 해시가 반복될 때와 표의 크기는 이 절이 봅니다. 근거는 BR-38, BR-66입니다. Fake 시계와 "0초"는 11절과 같습니다.

- "해시를 기억하는 표"는 해시 확인이 "이 해시의 경고를 언제 남겼는지" 적어 두는 곳입니다. 시험이 이 표에 든 해시 수를 어떻게 읽을지는 구현이 정합니다. 시나리오는 그 수만 봅니다.
- S-78의 해시 1,000개는 `0000000000000001`부터 `00000000000003e8`까지 1씩 커지는 해시 글자입니다. R1의 해시는 이 안에 없습니다.

```gherkin
Feature: 해시 확인 경고는 같은 해시의 반복도 세고 경고를 남긴 해시만 기억한다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-77 @unit @csharp
  Scenario: 같은 해시가 60초 안에 다시 오면 남기지 않은 건수에 세어 다음 경고 끝에 붙인다
    Given Fake 시계와, RPC 문서 R1을 쓰고 해시 확인 경고를 남긴 적이 없는 에이전트
    When 0초, 10초, 20초, 61초에 RulesetHash 1111111111111111인 RPC call 줄이 하나씩 온다
    Then 네 이벤트는 모두 메모리 큐로 간다
    And 해시 확인 경고 로그는 0초와 61초의 두 줄이다
    And 첫 경고는 "RPC 이벤트의 규칙 묶음 해시가 최근 문서와 다릅니다 (1111111111111111)"이다
    And 둘째 경고는 "RPC 이벤트의 규칙 묶음 해시가 최근 문서와 다릅니다 (1111111111111111) (앞선 60초 동안 2건 더)"이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-001/S-78 @unit @csharp
  Scenario: 60초 안에 서로 다른 해시가 많이 와도 경고는 한 줄이고 기억하는 해시는 많아야 1개이다
    Given Fake 시계와, RPC 문서 R1을 쓰고 해시 확인 경고를 남긴 적이 없는 에이전트
    When 0초와 59초 사이에 서로 다른 RulesetHash 1,000개가 하나씩 담긴 RPC call 줄 1,000개가 차례로 온다
    Then 1,000개 이벤트는 모두 메모리 큐로 간다
    And 해시 확인 경고 로그는 "RPC 이벤트의 규칙 묶음 해시가 최근 문서와 다릅니다 (0000000000000001)" 한 줄뿐이다
    And 해시를 기억하는 표에 든 해시 수는 1 이하이다
```

## 13. RPC 조립의 상태 분리와 하나의 빈도 제한

이 절은 운영 조립이 RPC 보호를 실제로 켜는지 확인합니다. 11절과 12절은 시험 코드가 객체를 직접 만들어 빈도 제한을 넘기므로, 조립 한 곳이 제한 없는 로그를 넘겨도 그 시나리오들은 통과합니다. 그래서 이 절은 BR-64의 DI 등록 함수로 만든 객체를 꺼내 봅니다. 근거는 BR-32, BR-37, BR-38, BR-42(LDAP와 RPC가 상태를 따로 가짐), BR-64(DI 등록 함수), BR-66(RPC 파이프 입력의 로그는 종류마다 하나의 상태를 RPC 파이프 서버 전체가 함께 씀)입니다.

- "상태 있는 객체"는 처리량 창(`EventThrottle`), 처리 수·차단 수(`RuntimeCounters`), 최근 문서 해시(`RulesetHashWatch`), 규칙 파일 저장(`RuleFileStore`), 시작 때의 파일 기준(`RuleFileBaseline`), 공유 메모리 쓰기(`LazySharedRuleWriter`), 규칙 변경 처리(`RuleChangeProcessor`) 일곱 가지입니다. 이 객체를 LDAP와 함께 쓰면 한쪽 이벤트나 파일이 다른 쪽 판단을 바꿉니다.
- "RPC 경로의 로그"는 줄 읽기(BR-28), 받기(BR-31·BR-33), 해시 감시(BR-38), 적용 판단(BR-49~BR-52), 연결 PID 묻기(BR-30)가 남기는 로그입니다.
- "같은 하나의 빈도 제한"인지는 시험이 객체를 직접 비교해도 되고, 경로마다 같은 종류의 로그를 60초 안에 두 번 일으켜 한 줄만 남는지 봐도 됩니다. 어느 방법을 쓸지는 구현이 정합니다.
- 이 시나리오는 호스트를 시작하지 않으므로 RPC 공유 메모리와 파이프 객체를 만들지 않습니다(BR-64, S-57).

```gherkin
Feature: RPC 조립은 LDAP와 상태를 나누고 RPC 경로의 로그를 하나의 빈도 제한에 모은다

  # 위치: Purplex.Agent.Service.Tests / 등급: unit
  @RPC-001/S-79 @unit @csharp
  Scenario: RPC 조립은 LDAP와 상태 있는 객체를 따로 쓰고 RPC 경로의 로그는 모두 같은 하나의 빈도 제한을 거친다
    Given LDAP 구성 요소와, BR-64의 DI 등록 함수로 등록한 RPC 구성 요소가 함께 있는 서비스 컨테이너
    When 컨테이너에서 LDAP 쪽과 RPC 쪽의 구성 요소를 꺼낸다
    Then RPC 쪽의 EventThrottle, RuntimeCounters, RulesetHashWatch, RuleFileStore, RuleFileBaseline, LazySharedRuleWriter, RuleChangeProcessor는 각각 LDAP 쪽의 같은 타입 객체와 다른 객체이다
    And RPC 줄 읽기, 받기, 해시 감시, 적용 판단, 연결 PID 묻기가 로그를 남길 때 거치는 빈도 제한은 모두 같은 하나의 객체이다
    And 그 빈도 제한은 LDAP 쪽 구성 요소가 거치는 로그에는 들어 있지 않다
```

## 변경 이력

| 날짜 | 변경 | 사유 |
| --- | --- | --- |
| 2026-11-10 | 초안 작성(draft), 시나리오 62개 | spec.md 초안과 함께 |
| 2026-11-10 | 11절 신설, S-63~S-76 추가(BR-66 로그 빈도 S-63~S-70, BR-67 글자 다듬기 S-71~S-75, BR-38 해시 확인 경고의 종류 단위 제한 S-76). 표기 약속에 `c×n`, `(LF)`·`(TAB)`·`(U+XXXX)`, `…` 추가. 수준별 표를 76개로 고침. 기존 시나리오는 바꾸지 않음 | spec.md 같은 날 변경(리뷰 Major 2, 사용자 위임으로 메인 세션이 결정). Q19 채택으로 S-76을 더함. 자르는 자리 결정에 따라 S-71의 `x×252, (LF), y` 기대값을 `x×252…`로 정하고(바꾼 `\uXXXX`의 `\` 앞에서 자름), 받은 글자에 원래 있던 `\u000A`는 보통 글자처럼 자른다는 예를 한 행 더함. S-20·S-22·S-23·S-30·S-32·S-44·S-47은 예마다 새로 시작해 첫 로그만 보므로 새 규칙과 맞음 |
| 2026-11-10 | 재확인 1회차 리뷰 Major(RulesetHashWatch RPC 모드가 BR-38과 다름 — 경고 전 해시를 표에 넣고 같은 해시 반복을 세지 않음)를 잡는 S-77·S-78, 조립 확인 S-79 추가, 미룬 항목 10절 기록. 사용자 위임으로 메인 세션 결정. 12절(S-77·S-78, Core.Tests)과 13절(S-79, Service.Tests) 신설, 수준별 표를 `@unit @csharp` 64개, 합계 79개로 고침. 기존 시나리오는 바꾸지 않음 | spec.md 같은 날 변경. 근거: `artifacts/final/review-report.md`의 Major와 Minor(조립 테스트 없음). S-76은 서로 다른 해시의 로그 줄 수만 봐서 표의 크기와 같은 해시의 반복을 잡지 못했음. S-79는 조립 한 곳이 제한 없는 로그를 넘겨도 다른 시나리오가 모두 통과하던 빈틈을 막음. 미룬 항목 기록은 spec.md 10절 |
| 2026-11-12 | S-57 문장을 서비스 모드가 아닌 호스트와 등록 함수로 좁힘 | RPC-004 승인 후속(10.2절) |
