# RULE-001 시나리오

이 문서는 RULE-001 스펙의 동작을 Given(준비), When(행동), Then(결과)으로 적은 시나리오 모음입니다. 테스트는 이 시나리오를 그대로 코드로 옮기므로, Gherkin 블록 안의 문장과 표가 곧 기대값입니다.

시나리오는 다음 규칙으로 적습니다.

- 시나리오마다 첫 줄 태그는 ID 하나, 검증 수준 하나(`@unit` / `@functional` / `@contract` / `@manual`), 언어(`@csharp` / `@native`)로 이루어집니다.
- When은 하나만 쓰고, Then에는 확인할 수 있는 결과만 씁니다.
- 각 시나리오 위의 `# 위치:` 주석은 테스트를 둘 곳을 가리킵니다(`docs/harness-guide.md` 6장, `.claude/skills/tdd/references/`).

테스트는 다음 위치에 둡니다.

- 네이티브: `purplex-rules-tests`(`purplex-rules/tests/`)에 둡니다. 표기는 `PURPLEX_TEST` / `check_that`이고, 함수 바로 위에 `// Scenario: RULE-001/S-NN`을 적습니다. "ABI로"는 `purplex_rules_*` 내보내기를 부르는 것이고, "코어로"는 테스트 exe가 직접 링크한 순수 코어 함수를 부르는 것입니다.
- C#: `Purplex.Agent.Core.Tests`(래퍼·fixture)와 `Purplex.Agent.Service.Tests`(`validate` 명령)에 둡니다. 표시는 `[Trait("Scenario", "RULE-001/S-NN")]`입니다.
- `@contract`: 같은 `contracts/rules/` 파일을 양쪽 테스트가 읽습니다(spec 4.5절).
- 이 스펙에는 `@manual`이 없습니다. LSASS, hook, 설치가 필요 없기 때문입니다.

Examples 표 안의 표기는 다음과 같이 읽습니다.

- `LDAP[<규칙들>]`은 바이트 `{"apiVersion":"purplex/v1","kind":"LdapRuleSet","rules":[<규칙들>]}`를 줄여 적은 것입니다. `RPC[…]`은 `"kind":"RpcRuleSet"`, `FILTER[…]`은 `"kind":"RpcPlatformFilterSet"`인 같은 모양입니다.
- "문맥"은 `contracts/rules/normalize-context.tsv`입니다(기본 시각 1793750400 = `2026-11-04T00:00:00Z`, SID 표 5줄). `<SID-512>`는 `S-1-5-21-1111111111-2222222222-3333333333-512`처럼 그 표의 끝 번호로 줄여 적은 것입니다.
- 표 칸의 `\|`는 글자 `|`입니다(Gherkin 이스케이프). `(없음)`은 오류·경고가 0개라는 뜻입니다. 칸 안의 ` / `는 목록 원소 사이의 구분이며, 그 순서까지 기대값입니다.
- 입력 칸의 `\n`·`\"`·`\\`·`\u…`는 따로 적은 경우를 빼면 JSON 이스케이프 글자 그대로입니다.
- "구분" 칸은 원본(참고한 기존 제품과 오픈소스)과의 관계를 말합니다. `유지`는 원본과 같은 동작, `변경(D-xx/FR-xx)`은 PRD가 일부러 바꾼 동작(원본 기대값이 바뀜), `신규`는 원본에 없던 검사입니다.

시나리오 수는 검증 수준별로 다음과 같습니다.

| 수준 | 수 | 시나리오 |
| --- | --- | --- |
| `@unit @native` | 40 | S-01~S-37, S-40, S-49, S-50 |
| `@functional @native` | 2 | S-38, S-39 |
| `@contract` (C#·C++ 양쪽) | 3 | S-44, S-45, S-46 |
| `@functional @csharp` | 4 | S-41, S-42, S-43, S-47 |
| `@unit @csharp` | 1 | S-48 |
| 합계 | 50 | |

## 1. 문법 (1단계)

이 절은 규칙 문서를 읽는 첫 단계인 문법 검사를 확인합니다. 표준 JSON(RFC 8259) 밖의 표기, 인코딩 문제, 깊이·규칙 수·크기의 상한에서 정해진 위치(`offset`)와 문구가 나오는지 봅니다.

`"[" 32개 + "]" 32개`처럼 쓴 칸은 그 글자를 그 수만큼 이어 붙인 입력입니다. 16진수를 나열한 칸은 입력 바이트 값이고, BOM은 파일 맨 앞에서 인코딩을 알리는 바이트입니다. 기대 kind는 호출하는 쪽이 넘기는 문서 종류 번호로, 0은 세 종류를 모두 받습니다.

```gherkin
Feature: 규칙 해석 DLL은 표준 JSON만 받고 문법 오류를 바이트 위치와 함께 알린다

  # 위치: purplex-rules-tests (ABI로, 기대 kind 0)
  @RULE-001/S-01 @unit @native
  Scenario Outline: RFC 8259 밖의 표기는 위치와 이유 하나로 거부된다
    Given 입력 바이트 "<input>"
    When purplex_rules_validate로 검증한다
    Then 상태는 0, 판정은 거부이고 오류는 "<error>" 하나다
    Examples:
      | input              | error                                                                     |
      | {"a":1,}           | offset 6: 후행 쉼표는 사용할 수 없습니다                                  |
      | ["search",]        | offset 9: 후행 쉼표는 사용할 수 없습니다                                  |
      | {} // x            | offset 3: 주석은 사용할 수 없습니다                                       |
      | # x(LF){}          | offset 0: 주석은 사용할 수 없습니다                                       |
      | {} /* x */         | offset 3: 주석은 사용할 수 없습니다                                       |
      | {'a':1}            | offset 1: 문자열은 큰따옴표로 감싸야 합니다                               |
      | ["CORP\alice"]     | offset 6: 잘못된 이스케이프입니다 (\a)                                    |
      | ["\ud800"]         | offset 2: 짝이 없는 서로게이트 이스케이프입니다                           |
      | ["\u0000"]         | offset 2: 문자열 안에 U+0000을 쓸 수 없습니다                             |
      | ["a(TAB)b"]        | offset 3: 문자열 안에 제어 문자를 그대로 쓸 수 없습니다                   |
      | [010]              | offset 1: 숫자 앞자리에 0을 쓸 수 없습니다                                |
      | [NaN]              | offset 1: NaN·Infinity는 사용할 수 없습니다                               |
      | [-Infinity]        | offset 1: NaN·Infinity는 사용할 수 없습니다                               |
      | [1.]               | offset 1: 잘못된 숫자 표기입니다                                          |
      | [tru]              | offset 1: 잘못된 리터럴입니다 (true, false, null만 쓸 수 있습니다)        |
      | [True]             | offset 1: 잘못된 리터럴입니다 (true, false, null만 쓸 수 있습니다)        |
      | [1 2]              | offset 3: 예상하지 못한 문자입니다 (2)                                    |
      | {}{}               | offset 2: 문서 뒤에 다른 내용이 있습니다                                  |
      | {"a":              | offset 5: 문서가 중간에 끝났습니다                                        |
      | (공백 3바이트)     | offset 3: 문서가 중간에 끝났습니다                                        |
    # (LF)는 줄바꿈 바이트 0A 하나, (TAB)은 날 탭 바이트 09 하나다. 이 표의 \는 입력 바이트 그대로다.

  # 위치: purplex-rules-tests (ABI로)
  @RULE-001/S-02 @unit @native
  Scenario Outline: UTF-8 BOM은 받고, 그 밖의 인코딩 문제는 위치와 함께 거부된다
    Given 입력 바이트 <bytes>
    When purplex_rules_validate로 검증한다
    Then 결과는 "<result>"다
    Examples:
      | bytes                                       | result                                          |
      | EF BB BF + contracts/rules/ldap-empty.json  | 통과, 오류 0개                                  |
      | EF BB BF + {"a":1,}                         | 거부 "offset 9: 후행 쉼표는 사용할 수 없습니다" |
      | FF FE 7B 00 7D 00                           | 거부 "offset 0: UTF-8 문서가 아닙니다 (UTF-16 BOM)" |
      | FE FF 00 7B 00 7D                           | 거부 "offset 0: UTF-8 문서가 아닙니다 (UTF-16 BOM)" |
      | 5B 22 C3 28 22 5D                           | 거부 "offset 2: 잘못된 UTF-8 바이트입니다"      |
      | 5B 22 C0 AF 22 5D                           | 거부 "offset 2: 잘못된 UTF-8 바이트입니다"      |
      | 5B 22 ED A0 80 22 5D                        | 거부 "offset 2: 잘못된 UTF-8 바이트입니다"      |
      | 5B 22 F4 90 80 80 22 5D                     | 거부 "offset 2: 잘못된 UTF-8 바이트입니다"      |
      | 5B 22 E2 82                                 | 거부 "offset 2: 잘못된 UTF-8 바이트입니다"      |
      | 7B 7D FF                                    | 거부 "offset 2: 잘못된 UTF-8 바이트입니다"      |

  # 위치: purplex-rules-tests (ABI로)
  @RULE-001/S-03 @unit @native
  Scenario Outline: 깊이·규칙 수 상한의 경계
    Given 입력 "<input>"
    When purplex_rules_validate로 검증한다
    Then 결과는 "<result>"다
    Examples:
      | input                                                     | result                                                                 |
      | "[" 32개 + "]" 32개                                       | 깊이 오류 없음. 오류는 "문서: 최상위는 JSON 객체여야 합니다 (배열)" 하나 |
      | "[" 33개 + "]" 33개                                       | 거부 "offset 32: 중첩 깊이가 상한 32를 넘었습니다" 하나                |
      | "[" 1,048,576개                                           | 거부 "offset 32: 중첩 깊이가 상한 32를 넘었습니다" 하나                |
      | LDAP[{"action":"block"} 8,192개]                          | 통과, 요약 규칙 수 8192                                                |
      | LDAP[{"action":"block"} 8,193개]                          | 거부 "rules: 규칙 수가 상한 8192개를 넘었습니다 (8193개)" 하나         |
      | metadata.description을 늘려 정확히 1,048,576바이트가 된 ldap-empty | 통과                                                          |
```

## 2. 문서 머리 (2단계)

이 절은 문서 머리, 곧 최상위 값과 `apiVersion`·`kind`·`rules`를 확인합니다. 머리가 틀리면 규칙 내용을 보기 전에 거부하는지 봅니다.

`expected` 칸은 기대 kind입니다. 1은 `LdapRuleSet`, 2는 `RpcRuleSet`, 3은 `RpcPlatformFilterSet`만 받습니다.

```gherkin
Feature: 문서 머리가 틀리면 규칙을 보기 전에 거부된다

  # 위치: purplex-rules-tests (ABI로)
  @RULE-001/S-04 @unit @native
  Scenario Outline: 최상위·apiVersion·kind·rules 검사와 기대 kind
    Given 입력 "<input>"와 기대 kind <expected>
    When purplex_rules_validate로 검증한다
    Then 오류 목록은 정확히 "<errors>"다
    Examples:
      | input                                                                              | expected | errors |
      | []                                                                                 | 0 | 문서: 최상위는 JSON 객체여야 합니다 (배열) |
      | "x"                                                                                | 0 | 문서: 최상위는 JSON 객체여야 합니다 (문자열) |
      | {}                                                                                 | 0 | apiVersion: 필수 키가 없습니다 / kind: 필수 키가 없습니다 / rules: 필수 키가 없습니다 |
      | {"apiVersion":"purplex/v2","kind":"LdapRuleSet","rules":[]}                        | 0 | apiVersion: 알 수 없는 형식 버전입니다 (purplex/v2) |
      | {"apiVersion":"Purplex/V1","kind":"LdapRuleSet","rules":[]}                        | 0 | apiVersion: 알 수 없는 형식 버전입니다 (Purplex/V1) |
      | {"apiVersion":1,"kind":"LdapRuleSet","rules":[]}                                   | 0 | apiVersion: 타입이 맞지 않습니다 (기대 문자열, 실제 숫자) |
      | {"apiVersion":"purplex/v1","kind":"LdapRules","rules":[]}                          | 0 | kind: 알 수 없는 문서 종류입니다 (LdapRules) |
      | {"apiVersion":"purplex/v1","kind":"ldapruleset","rules":[]}                        | 0 | kind: 알 수 없는 문서 종류입니다 (ldapruleset) |
      | {"apiVersion":"purplex/v1","kind":"LdapRuleSet","kind":"RpcRuleSet","rules":[]}    | 0 | kind: 같은 객체 안에 키가 두 번 있습니다 |
      | {"apiVersion":"purplex/v1","kind":"LdapRuleSet","rules":{}}                        | 0 | rules: 타입이 맞지 않습니다 (기대 배열, 실제 객체) |
      | {"apiVersion":"purplex/v1","kind":"LdapRuleSet","rules":null}                      | 0 | rules: 타입이 맞지 않습니다 (기대 배열, 실제 null) |
      | {"apiVersion":"purplex/v1","kind":"RpcRuleSet","rules":[]}                         | 1 | kind: LDAP 규칙 배포에는 LdapRuleSet 문서가 필요합니다 (RpcRuleSet) |
      | {"apiVersion":"purplex/v1","kind":"LdapRuleSet","rules":[]}                        | 2 | kind: RPC 규칙 배포에는 RpcRuleSet 문서가 필요합니다 (LdapRuleSet) |
      | {"apiVersion":"purplex/v1","kind":"RpcRuleSet","rules":[]}                         | 3 | kind: Windows 내장 RPC 필터 파일에는 RpcPlatformFilterSet 문서가 필요합니다 (RpcRuleSet) |
      | LDAP[]                                                                             | 0 | (없음) |
      | RPC[]                                                                              | 0 | (없음) |
      | FILTER[]                                                                           | 3 | (없음) |
```

## 3. 구조와 값 (3단계)

이 절은 규칙 안의 키와 값을 확인합니다. 잘못된 곳을 경로와 함께 모두 알리는지, 통과한 값이 정규화 문서에 어떤 표기로 적히는지 봅니다. 정규화 문서는 표기만 다른 문서가 언제나 같은 바이트가 되도록 표기를 하나로 맞춘 문서입니다.

"조건 없음"은 조건을 쓰지 않은 것과 같은 표기입니다(`null`, `[]`, `["*"]` 등). `(생략)`은 그 키를 쓰지 않은 입력입니다.

```gherkin
Feature: 모르는 키·중복 키·타입·값 오류는 경로와 함께 모두 알려 준다

  # 위치: purplex-rules-tests (ABI로)
  @RULE-001/S-05 @unit @native
  Scenario Outline: 모르는 키와 다른 종류의 키
    Given 입력 "<input>"
    When purplex_rules_validate로 검증한다
    Then 오류 목록은 정확히 "<errors>"다
    Examples:
      | 구분 | input | errors |
      | 변경(D-14) | LDAP[{"action":"block","match":{"operations":["search"],"atributes":["unicodePwd"]}}] | rules[0].match.atributes: 알 수 없는 키입니다 |
      | 신규 | RPC[{"action":"block","match":{"uuid":"e3514235-4b06-11d1-ab04-00c04fc2dcd2"},"except":{"users":[""]}}] | rules[0].except: RpcRuleSet에서는 사용할 수 없는 키입니다 |
      | 신규 | LDAP[{"action":"block","verbose":true}] | rules[0].verbose: LdapRuleSet에서는 사용할 수 없는 키입니다 |
      | 신규 | FILTER[{"action":"block","verbose":true}] | rules[0].verbose: RpcPlatformFilterSet에서는 사용할 수 없는 키입니다 |
      | 신규 | {"apiVersion":"purplex/v1","kind":"RpcRuleSet","settings":{"debug":true},"rules":[]} | settings.debug: RpcRuleSet에서는 사용할 수 없는 키입니다 |
      | 신규 | RPC[{"action":"block","match":{"users":["CORP\\alice"]}}] | rules[0].match.users: RpcRuleSet에서는 사용할 수 없는 키입니다 |
      | 신규 | LDAP[{"action":"block","match":{"opnum":3}}] | rules[0].match.opnum: LdapRuleSet에서는 사용할 수 없는 키입니다 |
      | 변경(D-14) | {"apiVersion":"purplex/v1","kind":"LdapRuleSet","metdata":{},"rules":[]} | metdata: 알 수 없는 키입니다 |
      | 변경(D-14) | {"apiVersion":"purplex/v1","kind":"LdapRuleSet","metadata":{"owner":"x"},"rules":[]} | metadata.owner: 알 수 없는 키입니다 |
      | 변경(D-14) | LDAP[{"action":"block","except":{"dn":"DC=corp,DC=local"}}] | rules[0].except.dn: 알 수 없는 키입니다 |
      | 변경(D-14) | {"apiVersion":"purplex/v1","kind":"LdapRuleSet","settings":{"Debug":false},"rules":[]} | settings.Debug: 알 수 없는 키입니다 |
      | 신규 | LDAP[{"action":"block","bad\nkey":1}] | rules[0].bad\u000akey: 알 수 없는 키입니다 |
    # 둘째 행: 쓸 수 없는 키의 값(빈 문자열)은 더 검사하지 않는다(BR-17). 마지막 행의 입력 \n은 JSON 이스케이프, 출력 \u000a는 글자 6개(BR-4).

  # 위치: purplex-rules-tests (ABI로)
  @RULE-001/S-06 @unit @native
  Scenario Outline: 같은 객체 안의 중복 키
    Given 입력 "<input>"
    When purplex_rules_validate로 검증한다
    Then 오류 목록은 정확히 "<errors>"다
    Examples:
      | input | errors |
      | LDAP[{"action":"block","action":"allow"}] | rules[0].action: 같은 객체 안에 키가 두 번 있습니다 |
      | LDAP[{"action":"block","match":{"ips":["10.0.0.1"],"ips":["10.0.0.2"],"ips":["10.0.0.3"]}}] | rules[0].match.ips: 같은 객체 안에 키가 두 번 있습니다 / rules[0].match.ips: 같은 객체 안에 키가 두 번 있습니다 |
      | LDAP[{"action":"block","match":{"ips":["10.0.0.1"],"ips":["10.0.0.01"]}}] | rules[0].match.ips: 같은 객체 안에 키가 두 번 있습니다 |
      | LDAP[{"action":"block","Action":"allow"}] | rules[0].Action: 알 수 없는 키입니다 |
    # 셋째 행: 두 번째 ips의 값(앞자리 0)은 더 검사하지 않는다(BR-18).

  # 위치: purplex-rules-tests (ABI로)
  @RULE-001/S-07 @unit @native
  Scenario Outline: 타입이 다르면 기대·실제 타입을 알린다
    Given 입력 "<input>"
    When purplex_rules_validate로 검증한다
    Then 결과는 "<result>"다
    Examples:
      | input | result |
      | RPC[{"action":"block","match":{"opnum":"3"}}] | rules[0].match.opnum: 타입이 맞지 않습니다 (기대 정수, 실제 문자열) |
      | RPC[{"action":"block","match":{"opnum":3.5}}] | rules[0].match.opnum: 정수가 아닙니다 (3.5) |
      | RPC[{"action":"block","match":{"opnum":1e2}}] | rules[0].match.opnum: 정수가 아닙니다 (1e2) |
      | {"apiVersion":"purplex/v1","kind":"LdapRuleSet","metadata":{"version":1.10},"rules":[]} | metadata.version: 타입이 맞지 않습니다 (기대 문자열, 실제 숫자) |
      | LDAP[{"action":"block","match":{"users":"CORP\\alice"}}] | rules[0].match.users: 타입이 맞지 않습니다 (기대 배열, 실제 문자열) |
      | LDAP[{"action":"block","match":{"users":"*"}}] | rules[0].match.users: 타입이 맞지 않습니다 (기대 배열, 실제 문자열) |
      | LDAP[{"action":"block","match":{"users":[1]}}] | rules[0].match.users[0]: 타입이 맞지 않습니다 (기대 문자열, 실제 숫자) |
      | LDAP[{"action":"block","match":{"dn":["DC=corp,DC=local"]}}] | rules[0].match.dn: 타입이 맞지 않습니다 (기대 문자열, 실제 배열) |
      | LDAP[{"action":"block","match":[]}] | rules[0].match: 타입이 맞지 않습니다 (기대 객체, 실제 배열) |
      | LDAP["x"] | rules[0]: 타입이 맞지 않습니다 (기대 객체, 실제 문자열) |
      | {"apiVersion":"purplex/v1","kind":"LdapRuleSet","settings":{"debug":"off"},"rules":[]} | settings.debug: 타입이 맞지 않습니다 (기대 불리언, 실제 문자열) |
      | RPC[{"action":"block","verbose":"true"}] | rules[0].verbose: 타입이 맞지 않습니다 (기대 불리언, 실제 문자열) |
      | LDAP[{"name":5,"action":"block"}] | rules[0].name: 타입이 맞지 않습니다 (기대 문자열, 실제 숫자) |
      | LDAP[{"name":null,"action":"block"}] | rules[0].name: 타입이 맞지 않습니다 (기대 문자열, 실제 null) |
      | {"apiVersion":"purplex/v1","kind":"LdapRuleSet","metadata":null,"settings":null,"rules":[{"action":"block","match":null,"except":null}]} | 통과 (null = 키 생략) |

  # 위치: purplex-rules-tests (ABI로 정규화, 문맥)
  @RULE-001/S-08 @unit @native
  Scenario Outline: action·audit의 받는 값과 정규화 값
    Given 입력 LDAP[{"action":<action>,"audit":<audit>,"match":{"operations":["delete"],"ips":["10.0.0.1"]}}] (값이 "(생략)"이면 그 키를 쓰지 않음)
    When purplex_rules_normalize로 정규화한다
    Then 결과는 "<result>"다
    Examples:
      | 구분 | action | audit | result |
      | 유지 | "allow" | true | 통과, "action":"allow","audit":true, 경고 없음 |
      | 변경(FR-RULE-14) | "ALLOW" | (생략) | 통과, "action":"allow","audit":true |
      | 변경(FR-RULE-14) | "Block" | false | 통과, "action":"block","audit":false |
      | 변경(FR-RULE-14) | "deny" | "on" | 통과, "action":"block","audit":true, 경고 "rules[0].action: deny를 block으로 바꿔 적용합니다" |
      | 변경(FR-RULE-14) | "DENY" | "off" | 통과, "action":"block","audit":false, 같은 경고 |
      | 유지 | (생략) | (생략) | 통과, "action":"allow","audit":true |
      | 변경(FR-RULE-14) | "permit" | true | 거부 "rules[0].action: allow 또는 block이어야 합니다 (permit)" |
      | 신규 | null | true | 거부 "rules[0].action: 타입이 맞지 않습니다 (기대 문자열, 실제 null)" |
      | 신규 | "block" | "true" | 거부 "rules[0].audit: true, false, "on", "off" 중 하나여야 합니다 (true)" |
      | 신규 | "block" | "ON" | 거부 "rules[0].audit: true, false, "on", "off" 중 하나여야 합니다 (ON)" |
      | 변경(FR-RULE-14) | "block" | "log" | 거부 "rules[0].audit: true, false, "on", "off" 중 하나여야 합니다 (log)" |
      | 신규 | "block" | 1 | 거부 "rules[0].audit: true, false, "on", "off" 중 하나여야 합니다 (1)" |
      | 신규 | "block" | null | 거부 "rules[0].audit: true, false, "on", "off" 중 하나여야 합니다 (null)" |
    # RPC 기본값: RPC[{"action":"block","match":{"opnum":3}}]의 정규화 규칙은 {"action":"block","audit":true,"verbose":false,"match":{"opnum":3}}이다(변경: 원본 RPC 텍스트 형식은 audit 기본 false). 이 행은 같은 테스트 함수에서 확인한다.

  # 위치: purplex-rules-tests (ABI로 정규화, 문맥)
  @RULE-001/S-09 @unit @native
  Scenario Outline: LDAP operations·scope 값
    Given 입력 LDAP[{"action":"block","match":{"operations":<ops>,"scope":<scope>}}]
    When purplex_rules_normalize로 정규화한다
    Then 결과는 "<result>"다
    Examples:
      | 구분 | ops | scope | result |
      | 유지 | ["search"] | "subtree" | "match":{"operations":["search"],"scope":"subtree"} |
      | 신규 | ["SEARCH","ModifyDN"] | "ONE" | "match":{"operations":["search","modifydn"],"scope":"one"} |
      | 유지 | ["add","delete","modify","modifydn","search","compare","extended"] | "base" | 같은 목록과 "scope":"base" |
      | 유지 | ["search"] | "*" | "match":{"operations":["search"]} |
      | 변경(PRD 5.3.7 모르는 키·값) | ["search","bind"] | "subtree" | 거부 "rules[0].match.operations[1]: 알 수 없는 작업입니다 (bind)" |
      | 변경(PRD 5.3.7 모르는 키·값) | ["bogus"] | "subtree" | 거부 "rules[0].match.operations[0]: 알 수 없는 작업입니다 (bogus)" |
      | 변경(5.3.3 scope) | ["search"] | "one level" | 거부 "rules[0].match.scope: base, one, subtree 중 하나여야 합니다 (one level)" |
      | 변경(5.3.3 scope) | ["search"] | "Base Level" | 거부 "rules[0].match.scope: base, one, subtree 중 하나여야 합니다 (Base Level)" |
    # 원본: 모르는 작업은 조용히 버리고, 전부 모르면 "조건 없음"(→ 모든 요청에 맞는 block)이 됐다. scope는 "one level" 등도 받았다.

  # 위치: purplex-rules-tests (ABI로 정규화, 문맥)
  @RULE-001/S-10 @unit @native
  Scenario Outline: "조건 없음" 표기는 정규화 문서에서 키째 빠진다
    Given 입력 <doc>
    When purplex_rules_normalize로 정규화한다
    Then 정규화 문서의 rules[0]은 <rule>이다
    Examples:
      | 구분 | doc | rule |
      | 유지 | LDAP[{"action":"block","match":{"operations":["search"],"users":null}}] | {"action":"block","audit":true,"match":{"operations":["search"]}} |
      | 유지 | LDAP[{"action":"block","match":{"operations":["search"],"users":[]}}] | {"action":"block","audit":true,"match":{"operations":["search"]}} |
      | 유지 | LDAP[{"action":"block","match":{"operations":["search"],"users":["*"]}}] | {"action":"block","audit":true,"match":{"operations":["search"]}} |
      | 유지 | LDAP[{"action":"block","match":{"operations":["search"],"dn":"*","filter":"*","scope":null}}] | {"action":"block","audit":true,"match":{"operations":["search"]}} |
      | 유지 | LDAP[{"action":"block","match":{}}] | {"action":"block","audit":true} |
      | 유지 | LDAP[{"action":"block","match":null}] | {"action":"block","audit":true} |
      | 유지 | LDAP[{"action":"block","match":{"users":["*"],"ips":["*"]}}] | {"action":"block","audit":true} |
      | 유지 | LDAP[{"action":"block","except":{"users":["*"]}}] | {"action":"block","audit":true} |
      | 유지 | LDAP[{"action":"block","except":{"users":[],"groups":null,"ips":["*"]}}] | {"action":"block","audit":true} |
      | 유지 | LDAP[{"action":"block","except":{}}] | {"action":"block","audit":true} |
      | 유지 | RPC[{"action":"block","match":{"opnum":3,"ip":null}}] | {"action":"block","audit":true,"verbose":false,"match":{"opnum":3}} |
    # except의 "*"만은 "아무도 면제하지 않음"이며 "모두 면제"가 아니다(A.4.2). 판정 쪽 확인은 RULE-002.

  # 위치: purplex-rules-tests (ABI로)
  @RULE-001/S-11 @unit @native
  Scenario Outline: "*"를 실제 값과 섞거나 RPC 조건에 쓰면 거부된다
    Given 입력 "<input>"
    When purplex_rules_validate로 검증한다
    Then 오류 목록은 정확히 "<errors>"다
    Examples:
      | 구분 | input | errors |
      | 변경(D-22) | LDAP[{"action":"block","match":{"users":["CORP\\alice","*"]}}] | rules[0].match.users: "*"는 다른 값과 함께 쓸 수 없습니다 ("*"만 쓰거나 키를 빼세요) |
      | 신규 | LDAP[{"action":"block","match":{"users":["*","*"]}}] | rules[0].match.users: "*"는 다른 값과 함께 쓸 수 없습니다 ("*"만 쓰거나 키를 빼세요) |
      | 변경(D-22) | LDAP[{"action":"block","except":{"groups":["*","CORP\\Domain Admins"]}}] | rules[0].except.groups: "*"는 다른 값과 함께 쓸 수 없습니다 ("*"만 쓰거나 키를 빼세요) |
      | 신규 | RPC[{"action":"block","match":{"uuid":"*"}}] | rules[0].match.uuid: RPC 조건에는 "*"를 쓸 수 없습니다 (조건이 없으면 키를 빼세요) |
      | 신규 | RPC[{"action":"block","match":{"protocol":"*"}}] | rules[0].match.protocol: RPC 조건에는 "*"를 쓸 수 없습니다 (조건이 없으면 키를 빼세요) |
      | 신규 | RPC[{"action":"block","match":{"ip":"*"}}] | rules[0].match.ip: RPC 조건에는 "*"를 쓸 수 없습니다 (조건이 없으면 키를 빼세요) |
    # 원본: 섞인 목록은 "모든 값"이 되고 검증기는 실제 값이 있다고 보아 조건 없는 allow가 통과했다.

  # 위치: purplex-rules-tests (ABI로)
  @RULE-001/S-12 @unit @native
  Scenario Outline: 빈 문자열은 어디서든 거부된다
    Given 입력 "<input>"
    When purplex_rules_validate로 검증한다
    Then 결과는 "<result>"다
    Examples:
      | 구분 | input | result |
      | 유지 | LDAP[{"action":"block","match":{"users":[""]}}] | rules[0].match.users[0]: 빈 문자열은 사용할 수 없습니다 |
      | 변경(D-22) | LDAP[{"action":"block","match":{"dn":""}}] | rules[0].match.dn: 빈 문자열은 사용할 수 없습니다 (조건이 없으면 키를 빼세요) |
      | 변경(D-22) | LDAP[{"action":"block","match":{"oid":""}}] | rules[0].match.oid: 빈 문자열은 사용할 수 없습니다 (조건이 없으면 키를 빼세요) |
      | 변경(D-22) | LDAP[{"action":"block","match":{"scope":""}}] | rules[0].match.scope: 빈 문자열은 사용할 수 없습니다 (조건이 없으면 키를 빼세요) |
      | 변경(D-22) | LDAP[{"action":"block","match":{"filter":""}}] | rules[0].match.filter: 빈 문자열은 사용할 수 없습니다 (조건이 없으면 키를 빼세요) |
      | 유지 | LDAP[{"action":"block","except":{"ips":[""]}}] | rules[0].except.ips[0]: 빈 문자열은 사용할 수 없습니다 |
      | 신규 | RPC[{"action":"block","match":{"protocol":""}}] | rules[0].match.protocol: 빈 문자열은 사용할 수 없습니다 (조건이 없으면 키를 빼세요) |
      | 신규 | LDAP[{"name":"","action":"block"}] | rules[0].name: 빈 문자열은 사용할 수 없습니다 |
      | 신규 | {"apiVersion":"purplex/v1","kind":"LdapRuleSet","metadata":{"version":""},"rules":[]} | metadata.version: 빈 문자열은 사용할 수 없습니다 |
      | 유지 | LDAP[{"description":"","action":"block"}] | 통과, 정규화 rules[0]은 {"description":"","action":"block","audit":true} |

  # 위치: purplex-rules-tests (ABI로 정규화, 문맥)
  @RULE-001/S-13 @unit @native
  Scenario Outline: IP·CIDR 값의 형식과 표준 표기
    Given 입력 LDAP[{"action":"block","match":{"ips":["<value>"]}}]
    When purplex_rules_normalize로 정규화한다
    Then 결과는 "<result>"다
    Examples:
      | value | result |
      | 10.0.0.1 | "ips":["10.0.0.1"] |
      | 10.0.0.01 | 거부 "rules[0].match.ips[0]: IPv4 주소에 앞자리 0을 쓸 수 없습니다 (10.0.0.01)" |
      | 10.0.0.256 | 거부 "rules[0].match.ips[0]: IP 주소나 CIDR 형식이 아닙니다 (10.0.0.256)" |
      | 10.0.0 | 거부 "rules[0].match.ips[0]: IP 주소나 CIDR 형식이 아닙니다 (10.0.0)" |
      | dc01.corp.local | 거부 "rules[0].match.ips[0]: IP 주소나 CIDR 형식이 아닙니다 (dc01.corp.local)" |
      | 10.0.0.1(끝에 공백 하나) | 거부 "rules[0].match.ips[0]: IP 주소나 CIDR 형식이 아닙니다 (10.0.0.1 )" |
      | 10.0.0.0/24 | "ips":["10.0.0.0/24"] |
      | 10.0.0.5/24 | "ips":["10.0.0.0/24"] |
      | 10.0.0.0/33 | 거부 "rules[0].match.ips[0]: CIDR 접두 길이가 범위를 벗어났습니다 (10.0.0.0/33)" |
      | 10.0.0.0/08 | 거부 "rules[0].match.ips[0]: IP 주소나 CIDR 형식이 아닙니다 (10.0.0.0/08)" |
      | 2001:DB8:0:0:0:0:0:1 | "ips":["2001:db8::1"] |
      | 2001:0db8::0001 | "ips":["2001:db8::1"] |
      | 2001:db8:0:0:1:0:0:1 | "ips":["2001:db8::1:0:0:1"] |
      | 2001:db8:0:1:1:1:1:1 | "ips":["2001:db8:0:1:1:1:1:1"] |
      | 0:0:0:0:0:0:0:1 | "ips":["::1"] |
      | :: | "ips":["::"] |
      | 2001:db8::1/32 | "ips":["2001:db8::/32"] |
      | 2001:db8::/129 | 거부 "rules[0].match.ips[0]: CIDR 접두 길이가 범위를 벗어났습니다 (2001:db8::/129)" |
      | fe80::1%3 | 거부 "rules[0].match.ips[0]: IPv6 존(%) 표기는 쓸 수 없습니다 (fe80::1%3)" |
      | ::ffff:10.0.0.5 | 거부 "rules[0].match.ips[0]: IPv4 대응 IPv6 주소는 IPv4로 쓰세요 (::ffff:10.0.0.5)" |
      | 1:2:3:4:5:6:7:8:9 | 거부 "rules[0].match.ips[0]: IP 주소나 CIDR 형식이 아닙니다 (1:2:3:4:5:6:7:8:9)" |
      | 12345::1 | 거부 "rules[0].match.ips[0]: IP 주소나 CIDR 형식이 아닙니다 (12345::1)" |

  # 위치: purplex-rules-tests (ABI로 정규화, 문맥)
  @RULE-001/S-14 @unit @native
  Scenario Outline: RPC·내장 필터 값(uuid·opnum·protocol·sid·ip)
    Given 입력 <kind>[{"action":"block","match":{"<key>":<value>}}]
    When purplex_rules_normalize로 정규화한다
    Then 결과는 "<result>"다
    Examples:
      | kind | key | value | result |
      | RPC | uuid | "{E3514235-4B06-11D1-AB04-00C04FC2DCD2}" | "uuid":"e3514235-4b06-11d1-ab04-00c04fc2dcd2" |
      | RPC | uuid | "E3514235-4B06-11D1-AB04-00C04FC2DCD2" | "uuid":"e3514235-4b06-11d1-ab04-00c04fc2dcd2" |
      | RPC | uuid | "e3514235-4b06-11d1" | 거부 "rules[0].match.uuid: UUID 형식이 아닙니다" |
      | RPC | uuid | "{e3514235-4b06-11d1-ab04-00c04fc2dcd2" | 거부 "rules[0].match.uuid: UUID 형식이 아닙니다" |
      | RPC | opnum | 0 | "opnum":0 |
      | RPC | opnum | 65535 | "opnum":65535 |
      | RPC | opnum | 70000 | 거부 "rules[0].match.opnum: 0~65535 범위를 벗어났습니다 (70000)" |
      | RPC | opnum | -1 | 거부 "rules[0].match.opnum: 0~65535 범위를 벗어났습니다 (-1)" |
      | RPC | protocol | "ip_tcp" | "protocol":"ip_tcp" |
      | RPC | protocol | "NCACN_NP" | "protocol":"ncacn_np" |
      | RPC | protocol | "ncacn np" | 거부 "rules[0].match.protocol: 값 안에 공백을 쓸 수 없습니다 (ncacn np)" |
      | RPC | ip | "10.0.0.1 " | 거부 "rules[0].match.ip: 값 안에 공백을 쓸 수 없습니다 (10.0.0.1 )" |
      | RPC | ip | "10.0.70.0/28" | "ip":"10.0.70.0/28" |
      | RPC | sid | "S-1-5-32-544" | "sid":"S-1-5-32-544", 조회 목록 비어 있음 |
      | RPC | sid | "s-1-5-32-544" | "sid":"S-1-5-32-544" |
      | RPC | sid | "S-1-5-032-544" | 거부 "rules[0].match.sid: SID 문자열이나 알려진 SDDL 별칭이 아닙니다 (S-1-5-032-544)" |
      | RPC | sid | "S-1-5" | 거부 "rules[0].match.sid: SID 문자열이나 알려진 SDDL 별칭이 아닙니다 (S-1-5)" |
      | RPC | sid | "S-2-5-32" | 거부 "rules[0].match.sid: SID 문자열이나 알려진 SDDL 별칭이 아닙니다 (S-2-5-32)" |
      | RPC | sid | "XX" | 거부 "rules[0].match.sid: SID 문자열이나 알려진 SDDL 별칭이 아닙니다 (XX)" |
      | RPC | sid | "da" | 거부 "rules[0].match.sid: SID 문자열이나 알려진 SDDL 별칭이 아닙니다 (da)" |
      | RPC | sid | "DA" | "sid":"<SID-512>", 조회 목록 [(2, DA)] |
      | FILTER | protocol | "remote" | "protocol":"remote" |
      | FILTER | protocol | "NCALRPC" | "protocol":"ncalrpc" |
      | FILTER | protocol | "ip_tcp" | 거부 "rules[0].match.protocol: ncacn_ip_tcp, ncacn_np, ncacn_http, ncalrpc, remote 중 하나여야 합니다 (ip_tcp)" |

  # 위치: purplex-rules-tests (ABI로)
  @RULE-001/S-15 @unit @native
  Scenario Outline: 규칙 이름은 한 줄이고, 겹치면 경고만 남는다
    Given 입력 "<input>"
    When purplex_rules_validate로 검증한다
    Then 결과는 "<result>"다
    Examples:
      | input | result |
      | LDAP[{"name":"a\nb","action":"block"}] | 거부 "rules[0].name: 이름에 줄바꿈을 쓸 수 없습니다" |
      | LDAP[{"name":"a\rb","action":"block"}] | 거부 "rules[0].name: 이름에 줄바꿈을 쓸 수 없습니다" |
      | LDAP[{"name":"x","action":"block"},{"name":"LAPS 차단","action":"block"},{"name":"y","action":"block"},{"name":"LAPS 차단","action":"block"}] | 통과, 경고 "rules[3].name: 'LAPS 차단' 이름이 rules[1]과 겹칩니다" 하나 |
      | LDAP[{"name":"n","action":"block"},{"name":"n","action":"block"},{"name":"n","action":"block"}] | 통과, 경고 "rules[1].name: 'n' 이름이 rules[0]과 겹칩니다" / "rules[2].name: 'n' 이름이 rules[0]과 겹칩니다" |
      | LDAP[{"name":"LAPS 차단","action":"block"},{"name":"laps 차단","action":"block"}] | 통과, 경고 없음 |

  # 위치: purplex-rules-tests (ABI로 정규화, 기본 시각 1793750400)
  @RULE-001/S-16 @unit @native
  Scenario Outline: metadata.updatedAt·version의 정규화
    Given 입력 {"apiVersion":"purplex/v1","kind":"RpcRuleSet",<metadata>"rules":[]} (<metadata>가 "(생략)"이면 그 부분 없음)
    When purplex_rules_normalize로 정규화한다
    Then 결과는 "<result>"다
    Examples:
      | metadata | result |
      | "metadata":{"updatedAt":"2026-11-02T09:00:00Z"}, | "metadata":{"version":null,"updatedAt":"2026-11-02T09:00:00Z"} |
      | "metadata":{"updatedAt":"2026-11-02T18:00:00+09:00"}, | "metadata":{"version":null,"updatedAt":"2026-11-02T09:00:00Z"} |
      | "metadata":{"updatedAt":"2026-11-02T09:00:00.789Z"}, | "metadata":{"version":null,"updatedAt":"2026-11-02T09:00:00Z"} |
      | "metadata":{"updatedAt":"2026-01-01T03:00:00+09:00"}, | "metadata":{"version":null,"updatedAt":"2025-12-31T18:00:00Z"} |
      | (생략) | "metadata":{"version":null,"updatedAt":"2026-11-04T00:00:00Z"} |
      | "metadata":{"version":"3"}, | "metadata":{"version":"3","updatedAt":"2026-11-04T00:00:00Z"} |
      | "metadata":{"description":"x","version":"7"}, | "metadata":{"version":"7","updatedAt":"2026-11-04T00:00:00Z","description":"x"} |
      | "metadata":{"updatedAt":"2026-11-02 09:00:00"}, | 거부 "metadata.updatedAt: ISO 8601 시각 형식이 아닙니다 (2026-11-02 09:00:00)" |
      | "metadata":{"updatedAt":"2026-11-02T09:00:00"}, | 거부 "metadata.updatedAt: ISO 8601 시각 형식이 아닙니다 (2026-11-02T09:00:00)" |
      | "metadata":{"updatedAt":"2026-02-30T00:00:00Z"}, | 거부 "metadata.updatedAt: ISO 8601 시각 형식이 아닙니다 (2026-02-30T00:00:00Z)" |
      | "metadata":{"updatedAt":"2026-11-02T09:00:60Z"}, | 거부 "metadata.updatedAt: ISO 8601 시각 형식이 아닙니다 (2026-11-02T09:00:60Z)" |
      | "metadata":{"updatedAt":"2026-11-02t09:00:00z"}, | 거부 "metadata.updatedAt: ISO 8601 시각 형식이 아닙니다 (2026-11-02t09:00:00z)" |
      | "metadata":{"updatedAt":"0001-01-01T00:00:00+09:00"}, | 거부 "metadata.updatedAt: ISO 8601 시각 형식이 아닙니다 (0001-01-01T00:00:00+09:00)" |
```

## 4. 의미(정책)·단계·상한·경고 (4·5단계)

이 절은 정책 검사(4단계)와 경고(5단계), 그리고 단계 사이의 순서를 확인합니다. 조건 없는 allow를 거부하는지, 앞 단계에서 실패하면 뒤 단계를 보지 않는지, 오류·경고 100개 상한과 경고 목록이 맞는지 봅니다.

`<x 70개>`처럼 쓴 칸은 그 글자를 그 수만큼 이어 붙인 값입니다. `<call>` 칸의 validate는 검증만 하고, normalize는 정규화까지 합니다.

```gherkin
Feature: 조건 없는 allow는 문서 전체를 거부하고, 오류는 정해진 단계와 순서로 나온다

  # 위치: purplex-rules-tests (ABI로)
  @RULE-001/S-17 @unit @native
  Scenario Outline: 조건 없는 allow와 대상 없는 LDAP allow
    Given 입력 "<input>"
    When purplex_rules_validate로 검증한다
    Then 결과는 "<result>"다
    Examples:
      | 구분 | input | result |
      | 유지 | LDAP[{"name":"나머지 모두 허용","action":"allow"}] | 거부 "rules[0]: 조건 없는 allow 규칙은 모든 block을 무력화하므로 허용하지 않습니다" |
      | 유지 | LDAP[{"name":"이름만"}] | 거부 "rules[0]: 조건 없는 allow 규칙은 모든 block을 무력화하므로 허용하지 않습니다" |
      | 유지 | RPC[{"action":"allow","match":{}}] | 거부 "rules[0]: 조건 없는 allow 규칙은 모든 block을 무력화하므로 허용하지 않습니다" |
      | 유지 | FILTER[{"action":"allow"}] | 거부 "rules[0]: 조건 없는 allow 규칙은 모든 block을 무력화하므로 허용하지 않습니다" |
      | 유지 | LDAP[{"action":"allow","match":{"users":["*"],"ips":null}}] | 거부 "rules[0]: 조건 없는 allow 규칙은 모든 block을 무력화하므로 허용하지 않습니다" |
      | 유지 | LDAP[{"action":"allow","match":{"operations":["search"]},"except":{"users":["CORP\\alice"]}}] | 거부 "rules[0]: LDAP allow 규칙에는 users·groups·ips 중 하나 이상이 필요합니다" |
      | 유지 | LDAP[{"action":"allow","match":{"operations":["search"],"users":["*"]}}] | 거부 "rules[0]: LDAP allow 규칙에는 users·groups·ips 중 하나 이상이 필요합니다" |
      | 유지 | LDAP[{"action":"allow","match":{"groups":["CORP\\Ghost Group"]}}] | 통과 |
      | 유지 | RPC[{"action":"allow","match":{"protocol":"ncalrpc"}}] | 통과 |
      | 유지 | LDAP[{"name":"기본 차단","action":"block"}] | 통과 |
      | 유지 | LDAP[{"action":"allow"},{"action":"block"},{"action":"allow","match":{"dn":"DC=corp,DC=local"}}] | 거부 "rules[0]: 조건 없는 allow 규칙은 모든 block을 무력화하므로 허용하지 않습니다" / "rules[2]: LDAP allow 규칙에는 users·groups·ips 중 하나 이상이 필요합니다" |
    # 원본 검증기는 ["CORP\\alice","*"]를 실제 값으로 셌다. 이 제품은 그 표기를 3단계에서 거부한다(S-11).

  # 위치: purplex-rules-tests (ABI로)
  @RULE-001/S-49 @unit @native
  Scenario Outline: except는 block 규칙에서만 쓴다
    Given 입력 "<input>"
    When purplex_rules_validate로 검증한다
    Then 결과는 <result>이다
    Examples:
      | input | result |
      | LDAP[{"action":"allow","match":{"users":["CORP\\alice"]},"except":{"ips":["10.0.0.5"]}}] | 거부 "rules[0].except: except는 block 규칙에서만 사용할 수 있습니다" |
      | LDAP[{"match":{"users":["CORP\\alice"]},"except":{"ips":["10.0.0.5"]}}] | 거부 "rules[0].except: except는 block 규칙에서만 사용할 수 있습니다" |
      | LDAP[{"action":"block"},{"action":"allow","match":{"groups":["S-1-5-32-544"]},"except":{"users":["CORP\\alice"]}}] | 거부 "rules[1].except: except는 block 규칙에서만 사용할 수 있습니다" |
      | LDAP[{"action":"allow","match":{"users":["CORP\\alice"]},"except":{"groups":["S-1-5-32-544"]}}] | 거부 "rules[0].except: except는 block 규칙에서만 사용할 수 있습니다" |
      | LDAP[{"action":"allow","match":{"users":["CORP\\alice"]},"except":{"users":["*"],"ips":["10.0.0.5"]}}] | 거부 "rules[0].except: except는 block 규칙에서만 사용할 수 있습니다" |
      | LDAP[{"action":"ALLOW","match":{"users":["CORP\\alice"]},"except":{"ips":["10.0.0.5"]}}] | 거부 "rules[0].except: except는 block 규칙에서만 사용할 수 있습니다" |
      | LDAP[{"action":"allow","match":{"users":["CORP\\alice"]},"except":{}}] | 통과 |
      | LDAP[{"action":"allow","match":{"users":["CORP\\alice"]},"except":null}] | 통과 |
      | LDAP[{"action":"allow","match":{"users":["CORP\\alice"]},"except":{"users":["*"]}}] | 통과 |
      | LDAP[{"action":"allow","match":{"users":["CORP\\alice"]},"except":{"users":["*"],"groups":[],"ips":null}}] | 통과 |
      | LDAP[{"action":"block","match":{"operations":["delete"]},"except":{"users":["CORP\\alice"]}}] | 통과 |
      | LDAP[{"action":"BLOCK","match":{"operations":["delete"]},"except":{"users":["CORP\\alice"]}}] | 통과 |
      | LDAP[{"action":"DENY","match":{"operations":["delete"]},"except":{"users":["CORP\\alice"]}}] | 통과 |
    # 대상이 없는 allow는 기존 오류 하나만 나온다(S-17의 except 행). deny는 block으로 적용된다(BR-21).

  # 위치: purplex-rules-tests (코어 직접)
  @RULE-001/S-50 @unit @native
  Scenario: 재읽기는 allow 규칙에 except가 있는 문서를 적용하지 않는다
    Given 정규화 형식으로 쓴, allow 규칙에 except의 남은 항목이 있는 LDAP 문서
    When 재읽기를 한다
    Then 결과는 적용 불가이고 이유는 "rules[0].except: except는 block 규칙에서만 사용할 수 있습니다"다

  # 위치: purplex-rules-tests (ABI로)
  @RULE-001/S-18 @unit @native
  Scenario Outline: 앞 단계가 실패하면 뒤 단계는 보지 않고, 같은 단계 안의 오류는 문서 순서다
    Given 입력 "<input>"
    When purplex_rules_validate로 검증한다
    Then 오류 목록은 정확히 "<errors>"이고 경고는 0개다
    Examples:
      | input | errors |
      | {"apiVersion":"purplex/v2","rules":[1],} | offset 38: 후행 쉼표는 사용할 수 없습니다 |
      | {"apiVersion":"purplex/v2","kind":"LdapRuleSet","rules":[{"atributes":1}]} | apiVersion: 알 수 없는 형식 버전입니다 (purplex/v2) |
      | LDAP[{"action":"allow"},{"action":"block","match":{"atributes":["x"]}}] | rules[1].match.atributes: 알 수 없는 키입니다 |
      | LDAP[{"match":{"users":[""],"ips":["10.0.0.01"]},"action":"blok"}] | rules[0].match.users[0]: 빈 문자열은 사용할 수 없습니다 / rules[0].match.ips[0]: IPv4 주소에 앞자리 0을 쓸 수 없습니다 (10.0.0.01) / rules[0].action: allow 또는 block이어야 합니다 (blok) |
      | LDAP[{"action":"deny"},{"action":"allow"}] | rules[1]: 조건 없는 allow 규칙은 모든 block을 무력화하므로 허용하지 않습니다 |
    # 마지막 행: 거부된 문서에는 deny 경고가 없다(BR-1).

  # 위치: purplex-rules-tests (ABI로)
  @RULE-001/S-19 @unit @native
  Scenario Outline: 오류·경고 100개 상한, 값 표시 길이, 제어 문자 이스케이프
    Given 입력 <input>
    When purplex_rules_validate로 검증한다
    Then 결과는 "<result>"다
    Examples:
      | input | result |
      | LDAP[{"action":"block","match":{"ips":["x0","x1",…,"x149"]}}] (값 150개) | 오류 101개: rules[0].match.ips[0]~[99]의 "IP 주소나 CIDR 형식이 아닙니다 (x<j>)" 100개 뒤에 "문서: 오류가 100개를 넘어 나머지를 생략했습니다 (모두 150개)" |
      | 같은 모양, 값 100개("x0"~"x99") | 오류 100개, 생략 줄 없음 |
      | LDAP[{"name":"n","action":"block"} 151개] | 통과, 경고 101개: 이름 중복 경고 100개 뒤에 "문서: 경고가 100개를 넘어 나머지를 생략했습니다 (모두 150개)" |
      | LDAP[{"action":"block","match":{"ips":["<x 70개>"]}}] | 오류 "rules[0].match.ips[0]: IP 주소나 CIDR 형식이 아닙니다 (<x 64개>…)" |
      | LDAP[{"action":"block","match":{"ips":["a\nb"]}}] | 오류 "rules[0].match.ips[0]: IP 주소나 CIDR 형식이 아닙니다 (a\u000ab)" (줄바꿈 바이트 없음) |

  # 위치: purplex-rules-tests (ABI로, validate와 normalize(문맥) 둘 다)
  @RULE-001/S-20 @unit @native
  Scenario Outline: 경고 목록
    Given 입력 "<input>"
    When <call>로 처리한다
    Then 판정은 통과이고 경고 목록은 정확히 "<warnings>"다
    Examples:
      | input | call | warnings |
      | LDAP[{"action":"block","match":{"filter":"(servicePrincipalName=*"}}] | validate | rules[0].match.filter: 검색 조건식을 해석하지 못해 글자 포함 비교로 대신합니다 |
      | LDAP[{"action":"block","match":{"groups":["CORP\\Ghost Group"]}}] | validate | (없음) |
      | LDAP[{"action":"block","match":{"groups":["CORP\\Ghost Group"]}}] | normalize | rules[0].match.groups[0]: 그룹 이름을 SID로 바꾸지 못해 아무에게도 맞지 않습니다 (CORP\Ghost Group) |
      | LDAP[{"action":"block","except":{"groups":["CORP\\Ghost Group"]}}] | normalize | rules[0].except.groups[0]: 그룹 이름을 SID로 바꾸지 못해 아무에게도 맞지 않습니다 (CORP\Ghost Group) |
      | LDAP[{"action":"deny","match":{"filter":"(cn=a"}},{"name":"x","action":"block"},{"name":"x","action":"block"}] | validate | rules[0].action: deny를 block으로 바꿔 적용합니다 / rules[0].match.filter: 검색 조건식을 해석하지 못해 글자 포함 비교로 대신합니다 / rules[2].name: 'x' 이름이 rules[1]과 겹칩니다 |
      | LDAP[{"action":"deny","match":{"groups":["CORP\\Ghost Group"]}},{"name":"x","action":"block"},{"name":"x","action":"block"}] | normalize | rules[0].action: deny를 block으로 바꿔 적용합니다 / rules[0].match.groups[0]: 그룹 이름을 SID로 바꾸지 못해 아무에게도 맞지 않습니다 (CORP\Ghost Group) / rules[2].name: 'x' 이름이 rules[1]과 겹칩니다 |
    # 정규화 문서에는 SID로 못 바꾼 그룹 이름과 해석 못 한 filter가 쓴 그대로 남는다("groups":["CORP\\Ghost Group"]). 마지막 행은 BR-2(5·6단계 경고를 문서 순서로 합침).
```

## 5. 요약·조회 목록·SID 표

이 절은 검증 결과의 요약과 조회 목록, 그리고 정규화에 넘기는 SID 표를 확인합니다. 조회 목록은 에이전트가 OS로 SID를 알아내야 하는 값의 목록이고, SID 표는 그 답을 (이름, SID) 쌍으로 모은 것입니다.

조회 목록의 `(1, CORP\A)`에서 앞 숫자는 값의 종류입니다. 1은 계정 이름, 2는 SDDL 별칭(잘 알려진 계정이나 그룹을 줄인 두 글자)입니다. `(빈 표)`는 SID 표에 줄이 없는 호출입니다.

```gherkin
Feature: 에이전트는 검증 결과에서 요약과 OS로 풀어야 할 이름 목록을 받고, 푼 표를 정규화에 넘긴다

  # 위치: purplex-rules-tests (ABI로 validate, contracts/rules/appendix-b 입력)
  @RULE-001/S-21 @unit @native
  Scenario Outline: 요약(kind·version·규칙 수)
    Given fixture "<fixture>"와 기대 kind 0
    When purplex_rules_validate로 검증한다
    Then purplex_rules_result_kind는 <kind>, _version은 <version>, _rule_count는 <count>다
    Examples:
      | fixture | kind | version | count |
      | appendix-b/b1-1.json | 1 | "2026.11.02-1" | 2 |
      | appendix-b/b2-1.json | 2 | "2026.11.02-1" | 2 |
      | appendix-b/b3.json | 3 | NULL | 3 |
      | ldap-empty.json | 1 | NULL | 0 |
      | appendix-b/b4-3.json (거부) | 0 | NULL | 0 |

  # 위치: purplex-rules-tests (ABI로 validate)
  @RULE-001/S-22 @unit @native
  Scenario Outline: 조회 목록은 문서 순서, 같은 값은 한 번
    Given 입력 "<input>"
    When purplex_rules_validate로 검증한다
    Then 조회 목록(종류, 값)은 정확히 <lookups>다
    Examples:
      | input | lookups |
      | LDAP[{"action":"block","match":{"groups":["CORP\\A","S-1-5-32-544","CORP\\A","corp\\a"]},"except":{"groups":["CORP\\B"]}},{"action":"block","match":{"groups":["CORP\\B","BA"]}}] | [(1, CORP\A), (1, corp\a), (1, CORP\B), (1, BA)] |
      | RPC[{"action":"block","match":{"sid":"DA"}},{"action":"block","match":{"sid":"S-1-5-18"}},{"action":"block","match":{"sid":"DD"}},{"action":"block","match":{"sid":"DA"}}] | [(2, DA), (2, DD)] |
      | fixture appendix-b/b1-1.json | [(1, CORP\LAPS Readers)] |
      | LDAP[{"action":"allow","match":{"groups":["CORP\\A"]}},{"action":"allow"}] (거부) | [] |

  # 위치: purplex-rules-tests (ABI로 normalize)
  @RULE-001/S-23 @unit @native
  Scenario Outline: SID 표 반영
    Given 입력 "<input>"과 SID 표 <table>
    When purplex_rules_normalize로 정규화한다
    Then 결과는 "<result>"다
    Examples:
      | input | table | result |
      | LDAP[{"action":"block","match":{"groups":["CORP\\Domain Admins"]}}] | 문맥 | "groups":["<SID-512>"], 경고 없음 |
      | LDAP[{"action":"block","match":{"groups":["corp\\domain admins"]}}] | 문맥 | "groups":["corp\\domain admins"], 경고 "rules[0].match.groups[0]: 그룹 이름을 SID로 바꾸지 못해 아무에게도 맞지 않습니다 (corp\domain admins)" |
      | LDAP[{"action":"block","match":{"groups":["s-1-5-32-544"]}}] | (빈 표) | "groups":["S-1-5-32-544"], 경고 없음 |
      | RPC[{"action":"block","match":{"sid":"DD"}}] | 문맥 | "sid":"<SID-516>" |
      | RPC[{"action":"block","match":{"sid":"CA"}}] | 문맥 | 거부 "rules[0].match.sid: SID로 바꾸지 못했습니다 (CA)" |
      | LDAP[{"action":"block","match":{"groups":["CORP\\Domain Admins"]}}] | 문맥 + (CORP\Unused, S-1-5-21-1-2-3-9) | 문맥만 쓴 결과와 바이트가 같음 |
```

## 6. 정규화 바이트와 해시

이 절은 정규화 결과가 바이트까지 일정한지 확인합니다. 표기만 다른 입력이 같은 바이트와 같은 해시가 되는지, 문자열 이스케이프가 정해진 대로인지, 크기 상한과 FNV-1a 해시 값이 맞는지 봅니다.

S-27의 `고정점`은 정규화한 바이트를 다시 정규화해도 바이트가 그대로라는 뜻입니다. S-26의 입력 칸과 출력 칸은 JSON 토큰의 바이트이고, 괄호 안 16진수는 그 글자의 UTF-8 바이트입니다.

```gherkin
Feature: 같은 뜻의 문서는 언제나 같은 정규화 바이트와 같은 해시가 된다

  # 위치: purplex-rules-tests (ABI로 normalize, 문맥)
  @RULE-001/S-24 @unit @native
  Scenario Outline: 고정 예시의 정규화 바이트
    Given fixture "<fixture>"
    When purplex_rules_normalize로 정규화한다
    Then 정규화 바이트는 spec 4.3절의 "<example>" 예시와 바이트까지 같다
    Examples:
      | fixture | example |
      | ldap-empty.json | ldap-empty |
      | rpc-empty.json | rpc-empty |
      | appendix-b/b1-1.json | 부록 B.1.1 |
      | appendix-b/b2-1.json | 부록 B.2.1 |

  # 위치: purplex-rules-tests (ABI로 normalize, 문맥)
  @RULE-001/S-25 @unit @native
  Scenario Outline: 표기만 다른 입력은 같은 바이트·같은 해시
    Given 기준 문서 {"apiVersion":"purplex/v1","kind":"LdapRuleSet","rules":[{"name":"속성 차단","action":"block","match":{"operations":["search"],"attributes":["unicodePwd"]}}]}의 변형 "<variant>"
    When 기준과 변형을 각각 purplex_rules_normalize로 정규화한다
    Then 두 정규화 바이트와 해시가 같고, 바이트는 {"apiVersion":"purplex/v1","kind":"LdapRuleSet","metadata":{"version":null,"updatedAt":"2026-11-04T00:00:00Z"},"settings":{"debug":false},"rules":[{"name":"속성 차단","action":"block","audit":true,"match":{"operations":["search"],"attributes":["unicodePwd"]}}]}이다
    Examples:
      | variant |
      | 두 칸 들여쓰기와 줄바꿈(LF)으로 보기 좋게 쓴 같은 문서 |
      | 같은 문서를 CRLF 줄 끝 + UTF-8 BOM으로 |
      | 모든 객체의 키 순서를 거꾸로 |
      | "action":"BLOCK","audit":"on" |
      | match에 "users":["*"],"ips":null,"dn":"*","groups":[] 추가, 규칙에 "except":{"users":["*"]} 추가 |
      | "name":"속성 차단" (이스케이프로 쓴 이름) |
      | "operations":["SEARCH"] |
      | "settings":{"debug":false},"metadata":{"updatedAt":"2026-11-04T09:00:00+09:00"} 추가 |

  # 위치: purplex-rules-tests (ABI로 normalize)
  @RULE-001/S-26 @unit @native
  Scenario Outline: 문자열 이스케이프 정규화
    Given 입력 LDAP[{"description":<input>,"action":"block"}]
    When purplex_rules_normalize로 정규화한다
    Then 정규화 문서의 description 토큰 바이트는 <output>이다
    Examples:
      | input | output |
      | "a\"b" | "a\"b" |
      | "a\\b" | "a\\b" |
      | "a\/b" | "a/b" |
      | "\u0009" | "\t" |
      | "\b\f\n\r" | "\b\f\n\r" |
      | "\u0001" | "\u0001" |
      | "\u001F" | "\u001f" |
      | "é" | "é" (C3 A9) |
      | "😀" | "😀" (F0 9F 98 80) |
      | " " | E2 80 A8 그대로 |
      | "\u007f" | 7F 그대로 |
      | "é" (C3 A9로 씀) | "é" (C3 A9) |

  # 위치: purplex-rules-tests (ABI로 normalize, appendix-b·extra의 모든 통과 fixture)
  @RULE-001/S-27 @unit @native
  Scenario: 정규화는 고정점이다
    Given 통과하는 fixture마다 문맥으로 정규화한 바이트 C, 해시 H, 경고 목록 W
    When C를 같은 SID 표와 기본 시각 0으로 다시 정규화한다
    Then 결과 바이트는 C와 같고 해시는 H다
    And 경고 목록은 W에서 "deny를 block으로 바꿔 적용합니다" 경고를 뺀 것과 같다

  # 위치: purplex-rules-tests (ABI로 normalize)
  @RULE-001/S-28 @unit @native
  Scenario: 정규화 결과가 1MB를 넘으면 거부된다
    Given 입력 1,048,576바이트 이하인 LDAP[{"action":"block","match":{"groups":["G1",…,"G30000"]}}]와 각 이름 G<n>을 S-1-5-21-1111111111-2222222222-3333333333-<1000000+n>으로 푸는 SID 표
    When purplex_rules_normalize로 정규화한다
    Then 판정은 거부이고 오류는 "정규화 문서: 크기가 상한 1048576바이트를 넘었습니다 (<n>바이트)" 하나다
    And <n>은 SID로 바꾼 정규화 바이트의 실제 길이이며 1048576보다 크다

  # 위치: purplex-rules-tests (코어의 해시 함수 직접)
  @RULE-001/S-29 @unit @native
  Scenario Outline: FNV-1a 64비트 기준 벡터
    Given 바이트 "<bytes>"
    When 코어의 문서 해시 함수로 계산한다
    Then 값은 0x<hash>다
    Examples:
      | bytes | hash |
      | (빈 입력) | cbf29ce484222325 |
      | a | af63dc4c8601ec8c |
      | foobar | 85944171f73967e8 |

  # 위치: purplex-rules-tests (ABI로 normalize)
  @RULE-001/S-30 @unit @native
  Scenario: 결과 해시는 정규화 바이트 전체의 FNV-1a이고 16자리 소문자로 적는다
    Given contracts/rules/ldap-empty.json과 문맥
    When purplex_rules_normalize로 정규화한다
    Then purplex_rules_result_hash는 정규화 바이트(149바이트)를 테스트가 따로 FNV-1a로 계산한 값과 같다
    And 그 값을 앞 0을 채운 16자리 소문자 16진수로 적으면 contracts/rules/ldap-empty.hash의 내용과 같다
```

## 7. ABI 호출 규칙과 검색 조건식 문법

이 절은 `purplex-rules.dll`이 새로 내보내는 함수의 호출 규칙을 확인합니다. 잘못된 인수는 상태 -1로 돌려주고, NULL과 범위 밖 번호에는 안전한 값을 돌려주는지 봅니다.

S-33은 LDAP 검색 조건식(`filter`)의 문법 해석을 확인합니다. 해석하지 못해도 문서는 통과하고 경고만 남으므로, `warning` 칸의 `있다`와 `없다`는 그 경고가 나오는지를 뜻합니다.

```gherkin
Feature: 새 내보내기 함수는 잘못된 인수와 NULL에 안전하다

  # 위치: purplex-rules-tests (ABI로)
  @RULE-001/S-31 @unit @native
  Scenario Outline: purplex_rules_normalize의 호출 인수 오류
    Given ldap-empty.json 바이트로 만든 정상 입력에서 "<change>"만 바꾼 호출
    When purplex_rules_normalize를 부른다
    Then 상태는 <status>이고 <then>
    Examples:
      | change | status | then |
      | input이 NULL | -1 | *result는 NULL |
      | result가 NULL | -1 | 프로세스가 죽지 않음 |
      | document.bytes가 NULL, length가 5 | -1 | *result는 NULL |
      | document.expected_kind가 4 | -1 | *result는 NULL |
      | sid_entry_count가 1, sid_entries가 NULL | -1 | *result는 NULL |
      | 원소 name이 NULL | -1 | *result는 NULL |
      | 원소 sid가 NULL | -1 | *result는 NULL |
      | 원소 sid가 "not-a-sid" | -1 | *result는 NULL |
      | name이 둘 다 "CORP\A"인 원소 두 개 | -1 | *result는 NULL |
      | default_updated_at이 -62135596801 | -1 | *result는 NULL |
      | default_updated_at이 253402300800 | -1 | *result는 NULL |
      | default_updated_at이 -62135596800 | 0 | 정규화 문서의 updatedAt은 "0001-01-01T00:00:00Z" |
      | default_updated_at이 253402300799 | 0 | 정규화 문서의 updatedAt은 "9999-12-31T23:59:59Z" |

  # 위치: purplex-rules-tests (ABI로)
  @RULE-001/S-32 @unit @native
  Scenario: 새 조회 함수는 NULL·범위 밖·검증 결과에 안전한 값을 돌려준다
    Given NULL 결과 개체, LDAP[{"action":"deny","match":{"groups":["CORP\\A"]}}]의 검증 결과 R(경고 1개, 조회 1개), ldap-empty의 검증 결과 V
    When 새 조회 함수 11개를 NULL과 R(번호 = 개수인 1)과 V에 부른다
    Then NULL에는 경고 수 0, 경고 NULL, kind 0, version NULL, 규칙 수 0, 조회 수 0, 조회 이름 NULL, 조회 종류 0, 정규화 바이트 NULL, 길이 0, 해시 0이다
    And R의 범위 밖 번호에는 경고 NULL, 조회 이름 NULL, 조회 종류 0이다
    And V(검증 결과)의 정규화 바이트는 NULL, 길이 0, 해시 0이다

  # 위치: purplex-rules-tests (ABI로 validate)
  @RULE-001/S-33 @unit @native
  Scenario Outline: 검색 조건식(RFC 4515) 문법 해석과 상한
    Given 입력 LDAP[{"action":"block","match":{"filter":"<filter>"}}]
    When purplex_rules_validate로 검증한다
    Then 판정은 통과이고 filter 경고는 <warning>
    Examples:
      | filter | warning |
      | (servicePrincipalName=*) | 없다 |
      | (&(objectClass=user)(servicePrincipalName=*)) | 없다 |
      | (\|(a=1)(b=2)) | 없다 |
      | (!(cn=krbtgt)) | 없다 |
      | (cn=ad*min*s) | 없다 |
      | (badPwdCount>=3) | 없다 |
      | (cn~=smith) | 없다 |
      | (cn:caseExactMatch:=Fred) | 없다 |
      | (userAccountControl:1.2.840.113556.1.4.803:=2) | 없다 |
      | (cn=a\2ab) | 없다 |
      | (cn;lang-en=x) | 없다 |
      | "(!" 31번 + "(cn=a)" + ")" 31번 (깊이 32) | 없다 |
      | "(&" + "(a=1)" 511번 + ")" (항목 512) | 없다 |
      | (servicePrincipalName=* | 있다 |
      | servicePrincipalName=* | 있다 |
      | (&) | 있다 |
      | (cn=a\zz) | 있다 |
      | (cn=a)(cn=b) | 있다 |
      | ( cn=a) | 있다 |
      | "(!" 32번 + "(cn=a)" + ")" 32번 (깊이 33) | 있다 |
      | "(&" + "(a=1)" 512번 + ")" (항목 513) | 있다 |
    # filter 칸의 \2a·\zz는 JSON 해석 뒤 글자다(입력 JSON에는 \\2a·\\zz로 씀).
```

## 8. 재읽기 (후킹 DLL용)

이 절은 재읽기를 확인합니다. 재읽기는 후킹 DLL(다른 프로세스 안에서 요청을 가로채는 DLL)이 받은 정규화 문서를 그대로 믿지 않고 다시 확인하는 일입니다.

"적용 가능"은 DLL이 이 문서를 써도 된다는 뜻입니다. 다시 정규화한 바이트가 입력과 다르면 적용 불가입니다. 정규화 문서에 남은 LDAP 그룹 이름은 받지만, RPC의 별칭은 거부합니다.

```gherkin
Feature: 후킹 DLL은 에이전트가 정규화한 바로 그 바이트만 적용 가능한 문서로 받는다

  # 위치: purplex-rules-tests (코어의 재읽기 함수)
  @RULE-001/S-34 @unit @native
  Scenario: 정규화 결과는 재읽기를 통과한다
    Given appendix-b·extra의 통과 fixture 중 LdapRuleSet·RpcRuleSet마다 문맥으로 만든 정규화 바이트와 그 kind
    When 재읽기한다
    Then 모두 적용 가능이고 이유는 0개다

  # 위치: purplex-rules-tests (코어의 재읽기 함수, 기대 kind 1)
  @RULE-001/S-35 @unit @native
  Scenario Outline: 정규화 문서가 아니면 적용하지 않는다
    Given 입력 "<input>"
    When 재읽기한다
    Then 적용 불가이고 이유는 정확히 "<reason>"이다
    Examples:
      | input | reason |
      | appendix-b/b1-1.json 원문(보기 좋게 쓴 문서) | 문서: 정규화 문서가 아닙니다 (offset 1에서 다름) |
      | ldap-empty의 정규화 바이트(149바이트) + LF | 문서: 정규화 문서가 아닙니다 (offset 149에서 다름) |
      | ldap-empty 정규화 바이트에서 "kind" 쌍을 "apiVersion" 쌍 앞으로 옮긴 것 | 문서: 정규화 문서가 아닙니다 (offset 2에서 다름) |
      | ldap-empty 정규화 바이트의 "rules":[] 자리에 [{"action":"block","audit":true,"match":{"users":["*"]}}] | 문서: 정규화 문서가 아닙니다 (offset 177에서 다름) |
      | 같은 자리에 [{"action":"BLOCK","audit":true}] | 문서: 정규화 문서가 아닙니다 (offset 158에서 다름) |
      | 같은 자리에 [{"action":"allow","audit":true}] | rules[0]: 조건 없는 allow 규칙은 모든 block을 무력화하므로 허용하지 않습니다 |

  # 위치: purplex-rules-tests (코어의 재읽기 함수)
  @RULE-001/S-36 @unit @native
  Scenario Outline: 재읽기의 SID 경계 (LDAP 그룹 이름은 받고, RPC 별칭은 거부)
    Given 정규화 형식의 문서 "<input>"와 기대 kind <expected>
    When 재읽기한다
    Then 결과는 "<result>"다
    Examples:
      | input | expected | result |
      | extra/ldap-unresolved-group.canonical.json ("groups":["CORP\\Ghost Group"]) | 1 | 적용 가능 |
      | ldap-empty 정규화 모양에 규칙 {"action":"block","audit":true,"match":{"groups":["S-1-5-21-1111111111-2222222222-3333333333-1105"]}} | 1 | 적용 가능 |
      | rpc-empty 정규화 모양에 규칙 {"action":"block","audit":true,"verbose":false,"match":{"sid":"DD"}} | 2 | 적용 불가 "rules[0].match.sid: SID로 바꾸지 못했습니다 (DD)" |
      | rpc-empty 정규화 모양에 규칙 {"action":"block","audit":true,"verbose":false,"match":{"sid":"S-1-5-21-1111111111-2222222222-3333333333-516"}} | 2 | 적용 가능 |

  # 위치: purplex-rules-tests (코어의 재읽기 함수)
  @RULE-001/S-37 @unit @native
  Scenario Outline: 재읽기도 같은 상한과 kind를 지킨다
    Given 입력 "<input>"와 기대 kind <expected>
    When 재읽기한다
    Then 적용 불가이고 이유는 "<reason>"이다
    Examples:
      | input | expected | reason |
      | 공백 1,048,577바이트 | 1 | offset 1048576: 문서 크기가 상한 1048576바이트를 넘었습니다 (1048577바이트) |
      | "[" 33개 + "]" 33개 | 1 | offset 32: 중첩 깊이가 상한 32를 넘었습니다 |
      | 규칙 {"action":"block","audit":true} 8,193개인 정규화 모양 LDAP 문서 | 1 | rules: 규칙 수가 상한 8192개를 넘었습니다 (8193개) |
      | 5B 22 C3 28 22 5D | 1 | offset 2: 잘못된 UTF-8 바이트입니다 |
      | rpc-empty의 정규화 바이트 | 1 | kind: LDAP 규칙 배포에는 LdapRuleSet 문서가 필요합니다 (RpcRuleSet) |
```

## 9. 퍼징·최악 입력·Phase 0 대체

이 절은 어떤 입력에도 DLL이 멈추거나 죽지 않는지 확인합니다. 이 코드는 LSASS(로그인을 처리하는 프로세스) 안에서도 돌기 때문입니다. 또 크기만 보고 통과시키던 Phase 0 임시 규칙이 없어졌는지 봅니다.

퍼징은 이상한 입력을 대량으로 넣어 보는 시험입니다. 고정 시드는 난수의 시작값을 고정해 매번 같은 입력을 만든다는 뜻입니다.

```gherkin
Feature: 규칙 해석 DLL은 어떤 입력에도 멈추거나 죽지 않는다 (LSASS 안 안전)

  # 위치: purplex-rules-tests (고정 시드 변형 퍼저, Release 게이트에서 60초 안)
  @RULE-001/S-38 @functional @native
  Scenario: 고정 시드 퍼징
    Given 시드 20261104로 contracts/rules/의 모든 .json fixture를 뒤집기·삭제·복제·삽입·자르기로 변형하고 무작위 바이트를 섞은 입력 50,000개(각 0~1,048,700바이트)
    When 입력마다 validate(기대 kind 0~3을 차례로), normalize(문맥), 재읽기(기대 kind 1, 2)를 한다
    Then 모든 validate·normalize 호출은 상태 0과 결과 개체를 돌려주고 판정은 0 또는 1이다
    And 거부된 결과마다 오류가 1개 이상이고, 모든 오류·경고는 비어 있지 않은 유효한 UTF-8이며 0A·0D 바이트가 없고 ": "를 담는다
    And 통과한 normalize 결과마다 다시 정규화한 바이트가 같고(고정점) 재읽기가 적용 가능이다
    And 테스트 프로세스가 비정상 종료하지 않고 입력 하나가 1초를 넘지 않는다

  # 위치: purplex-rules-tests (Release에서 시간 측정)
  @RULE-001/S-39 @functional @native
  Scenario Outline: 최악 입력도 1초 안에 끝난다
    Given 입력 "<input>"
    When validate, normalize(문맥), 재읽기를 각각 한 번 한다
    Then 각 호출은 1초 안에 상태 0(재읽기는 결과)을 돌려준다
    Examples:
      | input |
      | "[" 1,048,576개 |
      | metadata.description이 "a" 반복으로 1,048,576바이트를 채운 ldap-empty |
      | metadata.description이 "é" 반복으로 1,048,576바이트를 채운 ldap-empty |
      | 공백 1,048,575바이트 + "{" |
      | 규칙 8,192개, 규칙마다 attributes 10개(합계 1MB 이하) |
      | 규칙 8,192개, 규칙마다 ips에 IPv6 CIDR 4개(합계 1MB 이하) |
      | 깊이 32·항목 512인 filter를 가진 규칙으로 1MB를 채운 문서 |

  # 위치: purplex-rules-tests (ABI로)
  @RULE-001/S-40 @unit @native
  Scenario Outline: Phase 0 임시 규칙(크기만 보고 통과)이 없어졌다
    Given 입력 "<input>"
    When purplex_rules_validate로 기대 kind 0으로 검증한다
    Then 결과는 "<result>"다
    Examples:
      | input | result |
      | hello | 거부 "offset 0: 잘못된 리터럴입니다 (true, false, null만 쓸 수 있습니다)" |
      | {} | 거부 "apiVersion: 필수 키가 없습니다" / "kind: 필수 키가 없습니다" / "rules: 필수 키가 없습니다" |
      | 공백 1,048,576바이트 | 거부 "offset 1048576: 문서가 중간에 끝났습니다" (크기 오류 없음 → AGT-001 S-05 그대로 성립) |
      | (길이 0) | 거부 "offset 0: 문서가 비어 있습니다" (AGT-001 S-03 그대로) |
      | contracts/rules/ldap-empty.json | 통과, 오류 0개 (AGT-001 S-02 그대로) |
```

## 10. 에이전트(C#) 래퍼와 validate 명령

이 절은 C# 에이전트 쪽을 확인합니다. 래퍼가 P/Invoke(C#에서 네이티브 DLL 함수를 부르는 .NET 기능)로 받은 결과를 바꾸지 않고 옮기는지, `validate` 명령이 경고 줄을 더하고 종료 코드는 그대로 두는지 봅니다.

`<rules.json 경로>`는 테스트가 만든 임시 파일의 경로이고, `stdout` 칸의 `<경로>`는 그 값입니다.

```gherkin
Feature: 에이전트는 P/Invoke로 같은 검증·정규화 결과를 바이트 그대로 받는다

  # 위치: Purplex.Agent.Core.Tests Features/ (실제 purplex-rules.dll + Infrastructure 래퍼)
  @RULE-001/S-41 @functional @csharp
  Scenario Outline: 검증 결과에 경고·요약·조회 목록이 실린다
    Given fixture "<fixture>"의 바이트와 기대 kind <kind>
    When 래퍼로 검증한다
    Then 결과는 "<result>"다
    Examples:
      | fixture | kind | result |
      | appendix-b/b1-1.json | LdapRuleSet | 통과, 오류 0개, 경고 0개, 요약(LdapRuleSet, "2026.11.02-1", 2), 조회 목록 [(계정 이름, "CORP\LAPS Readers")] |
      | appendix-b/b4-5.json | Any | 거부, 오류는 b4-5.errors.txt의 세 줄과 순서·글자까지 같음 |
      | extra/ldap-warnings.json | Any | 통과, 경고는 extra/ldap-warnings.warnings.txt의 줄들과 같음 |

  # 위치: Purplex.Agent.Core.Tests Features/
  @RULE-001/S-42 @functional @csharp
  Scenario Outline: 정규화 결과의 바이트·해시와 기본 시각
    Given fixture "<fixture>", 문맥의 SID 표, 기본 시각 <default>
    When 래퍼로 정규화한다
    Then 결과는 "<result>"다
    Examples:
      | fixture | default | result |
      | appendix-b/b1-1.json | 2026-11-04T00:00:00Z | 정규화 바이트는 b1-1.canonical.json과 같고 해시(ulong)는 b1-1.hash를 16진수로 읽은 값 |
      | rpc-empty.json | 2026-11-04T09:00:00.999+09:00 | 정규화 바이트는 rpc-empty.canonical.json과 같음(updatedAt "2026-11-04T00:00:00Z") |

  # 위치: Purplex.Agent.Core.Tests Features/
  @RULE-001/S-43 @functional @csharp
  Scenario: DLL이 돌려준 호출 실패 상태는 문서 거부가 아니라 오류다
    Given ldap-empty.json 바이트와 ("CORP\A" → "not-a-sid") 한 줄인 SID 표
    When 래퍼로 정규화한다
    Then RulesLibraryException이 나고 메시지는 "규칙 해석 DLL 호출에 실패했습니다 (상태 -1)"이다

  # 위치: Purplex.Agent.Core.Tests (Core의 기본 시각 변환, 순수)
  @RULE-001/S-48 @unit @csharp
  Scenario Outline: 기본 시각은 UTC Unix 초(내림)로 넘긴다
    Given 시각 <time>
    When 정규화 입력의 기본 시각 값으로 바꾼다
    Then 값은 <seconds>다
    Examples:
      | time | seconds |
      | 2026-11-04T09:00:00.999+09:00 | 1793750400 |
      | 1970-01-01T00:00:00Z | 0 |
      | 1969-12-31T23:59:59.5Z | -1 |
      | 0001-01-01T00:00:00Z | -62135596800 |
      | 9999-12-31T23:59:59.9999999Z | 253402300799 |

  # 위치: Purplex.Agent.Service.Tests Features/ValidateCommandFeature.cs (명령 진입점을 프로세스 안에서 호출)
  @RULE-001/S-47 @functional @csharp
  Scenario Outline: validate 명령은 경고 줄을 더하고 종료 코드는 그대로다
    Given 임시 폴더에 내용이 "<content>"인 파일 rules.json
    When "validate <rules.json 경로>"로 실행한다
    Then 종료 코드는 <code>이고 표준 출력 줄은 정확히 <stdout>이다
    Examples:
      | content | code | stdout |
      | appendix-b/b1-1.json | 0 | "통과: <경로>" |
      | LDAP[{"action":"deny","match":{"operations":["delete"]}}] | 0 | "통과: <경로>" / "  경고: rules[0].action: deny를 block으로 바꿔 적용합니다" |
      | appendix-b/b4-3.json | 1 | "거부: <경로>" / "  - rules[0].match.atributes: 알 수 없는 키입니다" |
      | appendix-b/b3.json | 0 | "통과: <경로>" |
      | LDAP[{"action":"block","match":{"groups":["CORP\\Ghost Group"]}}] | 0 | "통과: <경로>" (validate는 SID 조회를 하지 않음) |
```

## 11. 계약 (C#·C++ 양쪽이 같은 fixture)

이 절은 C#과 C++가 같은 문서를 똑같이 다루는지 확인합니다. 양쪽 테스트가 `contracts/rules/`의 같은 fixture(테스트가 읽는 예시 파일)를 읽어 같은 결과를 내야 합니다.

`<id>`는 fixture 이름입니다. `appendix-b/manifest.tsv`는 각 fixture의 기대 kind와 통과·거부를 적은 목록입니다.

```gherkin
Feature: 같은 문서는 에이전트와 네이티브에서 같은 규칙·같은 정규화·같은 해시·같은 오류가 된다 (FR-RULE-31)

  # 위치: purplex-rules-tests(ABI로) + Purplex.Agent.Core.Tests(래퍼로). appendix-b/manifest.tsv의 accepted 행을 모두 돈다
  @RULE-001/S-44 @contract @native @csharp
  Scenario Outline: 부록 B의 통과 예시
    Given fixture appendix-b/<id>.json, manifest의 기대 kind, normalize-context.tsv
    When 네이티브 테스트는 ABI로, C# 테스트는 래퍼로 검증과 정규화를 한다
    Then 양쪽 모두 통과, 오류 0개이고 경고는 <id>.warnings.txt(빈 파일)와 같다
    And 정규화 바이트는 <id>.canonical.json과, 해시의 16자리 소문자 표기는 <id>.hash와 같다
    And 요약은 <id>.summary.txt와, 조회 목록은 <id>.lookups.txt와 같다
    Examples:
      | id |
      | b1-1 |
      | b1-2 |
      | b1-3 |
      | b1-4 |
      | b1-5 |
      | b1-6 |
      | b1-7 |
      | b1-8 |
      | b1-9 |
      | b1-10 |
      | b2-1 |
      | b2-2 |
      | b2-3 |
      | b2-4 |
      | b2-5 |
      | b2-6 |
      | b2-7 |
      | b2-8 |
      | b2-9 |
      | b3 |

  # 위치: purplex-rules-tests(ABI로) + Purplex.Agent.Core.Tests(래퍼로). manifest의 rejected 행
  @RULE-001/S-45 @contract @native @csharp
  Scenario Outline: 부록 B.4의 거부 예시
    Given fixture appendix-b/<id>.json과 manifest의 기대 kind
    When 네이티브 테스트는 ABI로, C# 테스트는 래퍼로 검증한다
    Then 양쪽 모두 거부이고 오류 목록은 <id>.errors.txt의 줄들과 순서·글자까지 같다
    And 그 줄들은 "<errors>"다
    Examples:
      | id | errors |
      | b4-1 | rules[0]: 조건 없는 allow 규칙은 모든 block을 무력화하므로 허용하지 않습니다 |
      | b4-2 | rules[0]: LDAP allow 규칙에는 users·groups·ips 중 하나 이상이 필요합니다 |
      | b4-2a | rules[0].except: except는 block 규칙에서만 사용할 수 있습니다 |
      | b4-3 | rules[0].match.atributes: 알 수 없는 키입니다 |
      | b4-4 | rules[0].match.users[0]: 빈 문자열은 사용할 수 없습니다 / rules[0].match.ips[0]: IPv4 주소에 앞자리 0을 쓸 수 없습니다 (10.0.0.01) |
      | b4-4a | rules[0].match.users: "*"는 다른 값과 함께 쓸 수 없습니다 ("*"만 쓰거나 키를 빼세요) / rules[0].match.dn: 빈 문자열은 사용할 수 없습니다 (조건이 없으면 키를 빼세요) |
      | b4-5 | rules[0].match.uuid: UUID 형식이 아닙니다 / rules[0].match.opnum: 0~65535 범위를 벗어났습니다 (70000) / rules[0].except: RpcRuleSet에서는 사용할 수 없는 키입니다 |
      | b4-6 | offset 60: 후행 쉼표는 사용할 수 없습니다 |
      | b4-7 | kind: LDAP 규칙 배포에는 LdapRuleSet 문서가 필요합니다 (RpcRuleSet) |
    # b4-6은 PRD에 적힌 한 줄 그대로이며 쉼표의 위치는 offset 60이다. b4-1의 문구는 A.8의 긴 문구(spec Q11).

  # 위치: purplex-rules-tests(ABI로) + Purplex.Agent.Core.Tests(래퍼로)
  @RULE-001/S-46 @contract @native @csharp
  Scenario Outline: 추가 예시(표기 변형·경고·정규화 거부)
    Given fixture extra/<id>.json과 normalize-context.tsv
    When 네이티브 테스트는 ABI로, C# 테스트는 래퍼로 정규화한다
    Then 양쪽 결과는 "<result>"로 같다
    Examples:
      | id | result |
      | ldap-variant-a | 정규화 바이트·해시가 extra/ldap-variant.canonical.json·.hash와 같음 |
      | ldap-variant-b | ldap-variant-a와 바이트·해시가 같음 (공백·키 순서·"*"·action 대소문자·"on"·이스케이프만 다름) |
      | ldap-unresolved-group | 통과, 경고는 .warnings.txt와 같고 정규화 바이트는 .canonical.json과 같음 |
      | ldap-warnings | 통과, 경고(deny, 이름 중복)는 .warnings.txt와 같음 |
      | rpc-alias-unresolved | 거부, 오류는 .errors.txt의 "rules[0].match.sid: SID로 바꾸지 못했습니다 (CA)" 한 줄 |
```
