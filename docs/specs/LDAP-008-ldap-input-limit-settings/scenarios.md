# LDAP-008 시나리오

이 문서는 스펙(`spec.md`)의 동작을 테스트할 수 있는 예로 적습니다. 처음 보는 개발자도 읽을 수 있게 씁니다(`docs/dev/writing-guide.md` 5.2절).

- 시나리오마다 첫 줄 태그에 ID 하나, 검증 수준 하나, 언어를 적습니다. 수준은 `@unit`(코드 한 덩어리), `@contract`(C#과 C++가 같은 예시 파일을 읽음), `@manual`(사람이 테스트 DC에서 시험)입니다. 언어는 `@native`(C++)와 `@csharp`(C#)입니다.
- `@unit`과 `@contract`는 unit 등급이라 빌드 단계에서 돕니다. `@manual`은 `docs/e2e-test-scenario.md`에 같은 ID의 행을 둡니다.
- 각 시나리오 위의 `# 위치:` 주석은 테스트를 둘 곳입니다.
- When은 하나만 쓰고, Then에는 확인할 수 있는 결과만 씁니다.

Examples 표 안의 표기는 다음과 같이 읽습니다.

- `LDAP{<settings>}`는 바이트 `{"apiVersion":"purplex/v1","kind":"LdapRuleSet","settings":<settings>,"rules":[]}`를 줄여 적은 것입니다. `<settings>`가 "(생략)"이면 `settings` 키를 쓰지 않은 문서입니다.
- `IL{...}`은 `{"inputLimits":{...}}`를 줄여 적은 것입니다. 예: `IL{"maxFilterDepth":16}`은 `{"inputLimits":{"maxFilterDepth":16}}`입니다.
- "문맥"은 `contracts/rules/normalize-context.tsv`입니다(기본 시각 1793750400 = `2026-11-04T00:00:00Z`).
- "앞부분"은 정규화 바이트의 `{"apiVersion":"purplex/v1","kind":"LdapRuleSet","metadata":{"version":null,"updatedAt":"2026-11-04T00:00:00Z"},`입니다. 시나리오에서는 그 뒤의 `"settings":...` 부분만 적습니다.
- "기본 여섯"은 `"maxFieldBytes":1048576,"maxFilterDepth":32,"maxFilterItems":65536,"maxFilterBytes":1048576,"maxAttributeCount":65536,"maxAttributeBytes":4194304`입니다.
- 유효 상한 여섯 값은 `(필드, 깊이, 항목, 조건 글자, 속성 수, 속성 바이트)` 순서로 적습니다. 예: 기본값은 `(1048576, 32, 65536, 1048576, 65536, 4194304)`입니다.

| 수준·언어 | 등급 | 수 | 시나리오 |
| --- | --- | --- | --- |
| `@unit @native` | unit | 13 | S-01~S-08, S-12~S-16 |
| `@contract @native @csharp` | unit | 3 | S-09~S-11 |
| `@unit @csharp` | unit | 1 | S-17 |
| `@manual @native` | 등급 밖 | 4 | S-18~S-21 |
| 합계 | | 21 | |

기존 시나리오 INS-002/S-10(LDAP 행의 fixture 이름)과 RULE-001/S-44(`b1-1.json` 입력)는 ID를 그대로 두고 입력·기대 파일만 바뀝니다(스펙 10절).

## 1. 문서 읽기와 정규화 (`purplex-rules`)

이 절은 규칙 해석 DLL이 `settings.inputLimits`를 받고, 기존 문서의 정규화 바이트를 바꾸지 않으며, 잘못된 값을 정해진 문구로 거부하는지 확인합니다(BR-1~BR-14).

```gherkin
Feature: 관리자가 LDAP 규칙 문서에 입력 상한을 적으면 규칙 해석 DLL이 검증하고 표기를 하나로 맞춘다

  # 위치: purplex-rules-tests(코어 또는 ABI로 정규화)
  @LDAP-008/S-01 @unit @native
  Scenario Outline: 기본값과 다른 항목만 정해진 순서로 정규화 문서에 남는다
    Given 입력 <doc>와 문맥
    When 정규화한다
    Then 통과하고 정규화 바이트는 앞부분 뒤에 <settings>,"rules":[]}가 붙은 바이트다
    Examples:
      | doc | settings |
      | LDAP{(생략)} | "settings":{"debug":false} |
      | LDAP{{"debug":false}} | "settings":{"debug":false} |
      | LDAP{{"inputLimits":null}} | "settings":{"debug":false} |
      | LDAP{IL{}} | "settings":{"debug":false} |
      | LDAP{IL{기본 여섯}} | "settings":{"debug":false} |
      | LDAP{IL{"maxFilterDepth":16}} | "settings":{"debug":false,"inputLimits":{"maxFilterDepth":16}} |
      | LDAP{IL{"maxAttributeBytes":8388608,"maxFilterDepth":16,"maxFilterItems":65536}} | "settings":{"debug":false,"inputLimits":{"maxFilterDepth":16,"maxAttributeBytes":8388608}} |
      | LDAP{{"inputLimits":{"maxFieldBytes":65536},"debug":true}} | "settings":{"debug":true,"inputLimits":{"maxFieldBytes":65536}} |
      | LDAP{IL{"maxAttributeBytes":65536,"maxAttributeCount":1024,"maxFilterBytes":65536,"maxFilterItems":512,"maxFilterDepth":8,"maxFieldBytes":65536}} | "settings":{"debug":false,"inputLimits":{"maxFieldBytes":65536,"maxFilterDepth":8,"maxFilterItems":512,"maxFilterBytes":65536,"maxAttributeCount":1024,"maxAttributeBytes":65536}} |

  # 위치: purplex-rules-tests(코어로)
  @LDAP-008/S-02 @unit @native
  Scenario Outline: 여섯 키 모두 허용 범위의 양 끝 값을 받는다
    Given 입력 LDAP{IL{"<key>":<value>}}
    When 검증한다
    Then 통과이고 오류는 0개다
    Examples:
      | key | value |
      | maxFieldBytes | 65536 |
      | maxFieldBytes | 4194304 |
      | maxFilterDepth | 8 |
      | maxFilterDepth | 32 |
      | maxFilterItems | 512 |
      | maxFilterItems | 262144 |
      | maxFilterBytes | 65536 |
      | maxFilterBytes | 4194304 |
      | maxAttributeCount | 1024 |
      | maxAttributeCount | 262144 |
      | maxAttributeBytes | 65536 |
      | maxAttributeBytes | 16777216 |

  # 위치: purplex-rules-tests(코어로)
  @LDAP-008/S-03 @unit @native
  Scenario Outline: 허용 범위를 한 칸이라도 벗어나면 범위 오류로 거부한다
    Given 입력 LDAP{IL{"<key>":<token>}}
    When 검증한다
    Then 거부이고 오류는 "settings.inputLimits.<key>: <range> 범위를 벗어났습니다 (<token>)" 한 줄이다
    Examples:
      | key | token | range |
      | maxFieldBytes | 65535 | 65536~4194304 |
      | maxFieldBytes | 4194305 | 65536~4194304 |
      | maxFilterDepth | 7 | 8~32 |
      | maxFilterDepth | 33 | 8~32 |
      | maxFilterItems | 511 | 512~262144 |
      | maxFilterItems | 262145 | 512~262144 |
      | maxFilterBytes | 65535 | 65536~4194304 |
      | maxFilterBytes | 4194305 | 65536~4194304 |
      | maxAttributeCount | 1023 | 1024~262144 |
      | maxAttributeCount | 262145 | 1024~262144 |
      | maxAttributeBytes | 65535 | 65536~16777216 |
      | maxAttributeBytes | 16777217 | 65536~16777216 |
      | maxFilterDepth | 0 | 8~32 |
      | maxFilterDepth | -0 | 8~32 |
      | maxFilterDepth | -1 | 8~32 |
      | maxFilterItems | 99999999999999999999 | 512~262144 |

  # 위치: purplex-rules-tests(코어로)
  @LDAP-008/S-04 @unit @native
  Scenario Outline: 정수가 아니거나 타입이 다르면 기존 문구로 거부한다
    Given 입력 <doc>
    When 검증한다
    Then 거부이고 오류는 "<error>" 한 줄이다
    Examples:
      | doc | error |
      | LDAP{IL{"maxFilterBytes":1048576.0}} | settings.inputLimits.maxFilterBytes: 정수가 아닙니다 (1048576.0) |
      | LDAP{IL{"maxFilterDepth":3.2e1}} | settings.inputLimits.maxFilterDepth: 정수가 아닙니다 (3.2e1) |
      | LDAP{IL{"maxFilterItems":"512"}} | settings.inputLimits.maxFilterItems: 타입이 맞지 않습니다 (기대 정수, 실제 문자열) |
      | LDAP{IL{"maxFieldBytes":null}} | settings.inputLimits.maxFieldBytes: 타입이 맞지 않습니다 (기대 정수, 실제 null) |
      | LDAP{IL{"maxAttributeCount":true}} | settings.inputLimits.maxAttributeCount: 타입이 맞지 않습니다 (기대 정수, 실제 불리언) |
      | LDAP{{"inputLimits":[]}} | settings.inputLimits: 타입이 맞지 않습니다 (기대 객체, 실제 배열) |
      | LDAP{{"inputLimits":32}} | settings.inputLimits: 타입이 맞지 않습니다 (기대 객체, 실제 숫자) |

  # 위치: purplex-rules-tests(코어로)
  @LDAP-008/S-05 @unit @native
  Scenario Outline: 모르는 키와 같은 키 두 번은 거부한다
    Given 입력 <doc>
    When 검증한다
    Then 거부이고 오류는 "<error>" 한 줄이다
    Examples:
      | doc | error |
      | LDAP{IL{"maxSpeed":1}} | settings.inputLimits.maxSpeed: 알 수 없는 키입니다 |
      | LDAP{IL{"MaxFilterDepth":16}} | settings.inputLimits.MaxFilterDepth: 알 수 없는 키입니다 |
      | LDAP{IL{"maxFilterDepth":16,"maxFilterDepth":20}} | settings.inputLimits.maxFilterDepth: 같은 객체 안에 키가 두 번 있습니다 |

  # 위치: purplex-rules-tests(코어로)
  @LDAP-008/S-06 @unit @native
  Scenario Outline: RPC 규칙과 내장 필터 문서에는 inputLimits를 쓸 수 없다
    Given 입력 {"apiVersion":"purplex/v1","kind":"<kind>","settings":{"inputLimits":{"maxFilterDepth":99}},"rules":[]}
    When 검증한다
    Then 거부이고 오류는 "settings.inputLimits: <kind>에서는 사용할 수 없는 키입니다" 한 줄이다
    Examples:
      | kind |
      | RpcRuleSet |
      | RpcPlatformFilterSet |

  # 위치: purplex-rules-tests(코어로, 재읽기는 RULE-001 3.9절의 순수 함수)
  @LDAP-008/S-07 @unit @native
  Scenario: inputLimits가 든 정규화 문서는 다시 정규화해도 같고 DLL 재읽기가 받는다
    Given contracts/rules/extra/ldap-input-limits.canonical.json의 바이트
    When 그 바이트를 빈 SID 표와 기본 시각 0으로 다시 정규화한다
    Then 통과하고 정규화 바이트와 해시가 입력 바이트·ldap-input-limits.hash와 같다
    And 재읽기 결과는 "적용 가능"이다

  # 위치: purplex-rules-tests(ABI로)
  @LDAP-008/S-08 @unit @native
  Scenario Outline: 정책에서 유효 상한을 읽는 함수
    Given <policy>
    When purplex_rules_policy_ldap_input_limits를 부른다
    Then 상태는 <status>이고 출력은 <limits>이다
    Examples:
      | policy | status | limits |
      | contracts/rules/ldap-empty.canonical.json으로 컴파일한 LDAP 정책 | 0 | (1048576, 32, 65536, 1048576, 65536, 4194304) |
      | contracts/rules/extra/ldap-input-limits.canonical.json으로 컴파일한 LDAP 정책 | 0 | (1048576, 16, 65536, 1048576, 65536, 8388608) |
      | contracts/rules/rpc-empty.canonical.json으로 컴파일한 RPC 정책 | -1 | 부르기 전 값 그대로 |
      | NULL 정책 | -1 | 부르기 전 값 그대로 |
      | LDAP 정책과 NULL 출력 자리 | -1 | (출력 없음) |
```

## 2. 예시 파일로 양쪽 확인 (`contracts/`)

이 절은 네이티브와 C#이 같은 fixture에서 같은 결과를 얻는지 확인합니다(스펙 4.3절, AC-7). 기존 fixture의 정규화 바이트·해시가 그대로인지도 여기서 봅니다.

```gherkin
Feature: 규칙 해석 DLL을 쓰는 네이티브와 에이전트가 상한 설정을 같게 다룬다

  # 위치: purplex-rules-tests(ABI로) + Purplex.Agent.Core.Tests(래퍼로)
  @LDAP-008/S-09 @contract @native @csharp
  Scenario Outline: 통과하는 상한 예시의 정규화 바이트와 해시
    Given fixture <input>와 normalize-context.tsv
    When 네이티브 테스트는 ABI로, C# 테스트는 래퍼로 기대 kind 1(LdapRuleSet)로 정규화한다
    Then 양쪽 모두 통과이고 오류는 0개다
    And 정규화 바이트는 <canonical>과, 해시의 16자리 소문자 표기는 <hash>와 같다
    Examples:
      | input | canonical | hash |
      | rules/ldap-install-default.json | rules/ldap-empty.canonical.json | rules/ldap-empty.hash |
      | rules/extra/ldap-input-limits.json | rules/extra/ldap-input-limits.canonical.json | rules/extra/ldap-input-limits.hash |
      | rules/appendix-b/b1-1.json | rules/appendix-b/b1-1.canonical.json | rules/appendix-b/b1-1.hash |

  # 위치: purplex-rules-tests(ABI로) + Purplex.Agent.Core.Tests(래퍼로)
  @LDAP-008/S-10 @contract @native @csharp
  Scenario Outline: 거부되는 상한 예시의 오류 목록
    Given fixture rules/extra/<id>.json
    When 네이티브 테스트는 ABI로, C# 테스트는 래퍼로 기대 kind 0으로 검증한다
    Then 양쪽 모두 거부이고 오류 목록은 rules/extra/<id>.errors.txt의 줄들과 순서·글자까지 같다
    And 정규화 바이트와 해시는 없다
    Examples:
      | id |
      | ldap-input-limits-rejected |
      | rpc-input-limits |
      | platform-input-limits |

  # 위치: purplex-rules-tests(ABI로 만들기) + Purplex.Agent.Core.Tests(P/Invoke로 만들기)
  @LDAP-008/S-11 @contract @native @csharp
  Scenario: 상한이 든 정규화 문서로 만든 후킹 설정 문서가 양쪽에서 같다
    Given hook-config/offsets.tsv, hook-config/log-path.txt, rules/extra/ldap-input-limits.canonical.json
    When 네이티브 테스트는 ABI로, C# 테스트는 P/Invoke로 후킹 설정 문서를 만든다
    Then 양쪽 바이트는 hook-config/ldap-input-limits.hook-config.json과 같다
    And 해시의 16자리 소문자 표기는 hook-config/ldap-input-limits.hook-config.hash와 같다
```

## 3. LDAP DLL의 적용 (`purplex-ldap/core`)

이 절은 LDAP DLL이 규칙과 함께 받은 상한으로 요청을 읽고, 요청 하나가 정책 하나만 쓰는지 확인합니다(BR-19~BR-24). 요청 메모리는 테스트가 만든 가짜 메모리입니다(LDAP-004 시나리오와 같은 방법).

```gherkin
Feature: DC의 LDAP DLL이 배포된 입력 상한으로 요청을 읽고 넘으면 막는다

  # 위치: purplex-ldap-tests(정책 문서 읽기)
  @LDAP-008/S-12 @unit @native
  Scenario Outline: 후킹 설정 문서를 정책으로 읽으면 유효 상한이 함께 담긴다
    Given 후킹 설정 문서 contracts/hook-config/<doc>
    When LDAP DLL의 정책 문서 읽기로 읽는다
    Then 읽기는 성공이고 정책 문서의 유효 상한은 <limits>이다
    Examples:
      | doc | limits |
      | ldap-empty.hook-config.json | (1048576, 32, 65536, 1048576, 65536, 4194304) |
      | b1-1.hook-config.json | (1048576, 32, 65536, 1048576, 65536, 4194304) |
      | ldap-input-limits.hook-config.json | (1048576, 16, 65536, 1048576, 65536, 8388608) |

  # 위치: purplex-ldap-tests(요청 읽기)
  @LDAP-008/S-13 @unit @native
  Scenario Outline: 낮춘 상한까지는 읽고 한 칸 넘으면 그 상한으로 막힌다
    Given 유효 상한에서 <key>만 <limit>이고 나머지는 기본값이다
    And <request>
    When 요청을 읽는다
    Then 넘은 상한은 "<result>"이다
    Examples:
      | key | limit | request | result |
      | maxFieldBytes | 65536 | DN이 65,536바이트인 삭제 요청 | (없음) |
      | maxFieldBytes | 65536 | DN이 65,537바이트인 삭제 요청 | string_bytes |
      | maxFilterDepth | 8 | 깊이 8인 조건의 검색 | (없음) |
      | maxFilterDepth | 8 | 깊이 9인 조건의 검색 | filter_depth |
      | maxFilterItems | 512 | 항목 512개인 조건의 검색 | (없음) |
      | maxFilterItems | 512 | 항목 513개인 조건의 검색 | filter_items |
      | maxFilterBytes | 65536 | 글자로 만든 길이가 65,536바이트인 조건의 검색 | (없음) |
      | maxFilterBytes | 65536 | 글자로 만든 길이가 65,537바이트인 조건의 검색 | filter_bytes |
      | maxAttributeCount | 1024 | 속성 1,024개인 추가 요청 | (없음) |
      | maxAttributeCount | 1024 | 속성 1,025개인 추가 요청 | attribute_count |
      | maxAttributeBytes | 65536 | 속성 이름 길이의 합이 65,536바이트인 수정 요청 | (없음) |
      | maxAttributeBytes | 65536 | 속성 이름 길이의 합이 65,537바이트인 수정 요청 | attribute_bytes |

  # 위치: purplex-ldap-tests(요청 읽기)
  @LDAP-008/S-14 @unit @native
  Scenario Outline: 올린 상한에서는 지금 기본값을 넘는 요청도 읽는다
    Given 유효 상한에서 <key>만 <limit>이고 나머지는 기본값이다
    And <request>
    When 요청을 읽는다
    Then 넘은 상한은 "<result>"이다
    Examples:
      | key | limit | request | result |
      | maxFieldBytes | 4194304 | DN이 1,048,577바이트인 삭제 요청 | (없음) |
      | maxFieldBytes | 4194304 | DN이 4,194,305바이트인 삭제 요청 | string_bytes |
      | maxAttributeCount | 262144 | 속성 65,537개인 추가 요청 | (없음) |

  # 위치: purplex-ldap-tests(요청 흐름, 실제 정책은 ldap-empty.hook-config.json)
  @LDAP-008/S-15 @unit @native
  Scenario Outline: 상한을 적지 않은 규칙에서는 지금 기본값으로 막는다
    Given contracts/hook-config/ldap-empty.hook-config.json으로 읽은 정책
    And <request>
    When 요청 흐름으로 처리한다
    Then 판정 함수는 불리지 않고, 요청은 막히며, 이벤트의 InputLimit은 "<result>"이다
    Examples:
      | request | result |
      | DN이 1,048,577바이트인 삭제 요청 | string_bytes |
      | 깊이 33인 조건의 검색 | filter_depth |

  # 위치: purplex-ldap-tests(요청 흐름. 정책 하나를 요청 시작 때 잡아 끝까지 쓰는 순수 코드)
  @LDAP-008/S-16 @unit @native
  Scenario: 처리 중에 정책이 바뀌어도 요청은 시작 때 잡은 정책의 상한과 해시를 쓴다
    Given DLL의 지금 정책이 P1(maxFilterDepth 8, 해시 h1)이다
    And 깊이 9인 조건의 검색이 P1을 잡고 처리를 시작했다
    And 요청을 읽는 사이 DLL의 지금 정책이 P2(maxFilterDepth 32, 해시 h2)로 바뀐다
    When 그 검색의 처리가 끝난다
    Then 그 검색은 막히고 이벤트의 InputLimit은 "filter_depth", RulesetHash는 h1이다
```

## 4. 설치 때 만드는 규칙 파일 (`Purplex.Agent.Core`)

이 절은 `setup`이 새로 만드는 `ldap-rules.json`에 기본값이 적히는지 확인합니다(BR-27).

```gherkin
Feature: 새로 설치한 서버의 LDAP 규칙 파일에 입력 상한 기본값이 보인다

  # 위치: Purplex.Agent.Core.Tests/InstallSetup(INS-002/S-10과 같은 테스트에 표시를 함께 붙여도 됨)
  @LDAP-008/S-17 @unit @csharp
  Scenario Outline: setup이 만드는 빈 규칙 파일의 바이트
    Given 예시 파일 contracts/rules/<fixture>
    When 설치 때 만들 <file>의 내용을 얻는다
    Then 그 바이트는 예시 파일과 같다
    Examples:
      | file | fixture |
      | ldap-rules.json | ldap-install-default.json |
      | rpc-rules.json | rpc-empty.json |
```

## 5. 실제 서버 시험 (사람)

이 절은 LSASS 안의 DLL이 배포된 상한을 실제로 쓰는지, 거부되는 경우에 이전 보호가 남는지 테스트 DC에서 확인합니다. 실행은 사람이 하고 절차는 `docs/e2e-test-scenario.md`의 같은 ID 행에 둡니다.

```gherkin
Feature: DC 운영자가 포털로 입력 상한을 바꾸면 LDAP 보호에 바로 반영된다

  @LDAP-008/S-18 @manual @native
  Scenario: 낮춘 깊이 상한이 배포 뒤 바로 적용된다
    Given LDAP 보호가 돌고 있는 테스트 DC에 IL{"maxFilterDepth":8}이 든 규칙 문서를 배포했다
    And config_updated의 해시가 그 문서의 정규화 해시와 같다
    When 깊이 8인 조건과 깊이 9인 조건으로 검색을 한 번씩 보낸다
    Then 깊이 8 검색은 평소대로 결과를 받고, 깊이 9 검색은 결과가 0건이다
    And 에이전트가 받은 이벤트에 InputLimit "filter_depth"와 새 해시의 Blocked 이벤트가 하나 있다
    And 깊이 상한을 생략한 문서를 다시 배포하면 깊이 9 검색이 평소대로 결과를 받는다

  @LDAP-008/S-19 @manual @native
  Scenario: 범위 밖 상한 문서는 배포에서 거부되고 이전 보호가 남는다
    Given S-18의 문서(maxFilterDepth 8)가 적용된 테스트 DC다
    When IL{"maxFilterDepth":33}이 든 문서를 포털로 배포한다
    Then 포털은 검증 실패 응답을 받고 오류에 "settings.inputLimits.maxFilterDepth: 8~32 범위를 벗어났습니다 (33)"가 있다
    And ldap-rules.json과 DLL의 해시는 바뀌지 않고 깊이 9 검색은 여전히 결과가 0건이다

  @LDAP-008/S-20 @manual @native
  Scenario: 업그레이드 뒤 재부팅 전의 옛 DLL은 상한 문서를 거부하고 이전 규칙으로 보호한다
    Given 이 스펙 이전 버전으로 LDAP 보호 중인 테스트 VM을 재부팅 없이 새 버전으로 업그레이드했다
    When IL{"maxFilterDepth":8}이 든 문서를 배포한다
    Then 에이전트는 config_rejected(사유 "settings.inputLimits: 알 수 없는 키입니다")를 받고 상태는 warn이다
    And 이전 규칙의 block은 계속 동작한다
    And 상한을 적지 않은 문서(또는 기본값만 적은 문서)를 배포하면 config_updated가 온다
    And 재부팅한 뒤 같은 상한 문서를 배포하면 config_updated가 온다

  @LDAP-008/S-21 @manual @native
  Scenario: 새 설치는 기본값이 적힌 규칙 파일로 보호를 시작한다
    Given 규칙 폴더가 없는 테스트 VM이다
    When MSI로 새로 설치한다
    Then C:\ProgramData\PurpleXAgent\rules\ldap-rules.json의 바이트는 contracts/rules/ldap-install-default.json과 같다
    And LDAP DLL의 첫 config_updated 해시는 contracts/rules/ldap-empty.hash와 같다
    And C:\ProgramData\PurpleXAgent\rules\samples\b1-1.json에 inputLimits 기본값 여섯 개가 있다
```
