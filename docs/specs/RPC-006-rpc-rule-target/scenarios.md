# RPC-006 시나리오

이 문서는 RPC 규칙 파일 하나와 규칙별 `target`의 동작을 테스트할 수 있는 예로 적습니다. 동작 규칙은 같은 폴더의 `spec.md`에 있습니다.

규칙: 시나리오마다 첫 줄 태그에 ID 하나, 검증 수준 하나, 언어를 적습니다. When은 하나이고, Then에는 확인할 수 있는 결과만 씁니다. `# 위치:` 주석은 테스트를 둘 곳과 등급입니다.

- `@unit`: 단위 하나를 대역과 함께 부르는 시험입니다. 네이티브는 `purplex-rules-tests`, C#은 `Purplex.Agent.Core.Tests`입니다.
- `@contract`: C#과 C++가 같은 `contracts/rules/` 예시를 읽는 시험입니다. 양쪽 테스트가 모두 있어야 합니다.
- `@feature`: `Purplex.Agent.Service.Tests`의 `Features/`에서 실제 Core와 어댑터를 조립하고 Windows 필터 엔진·공유 메모리·포털만 가짜로 바꾼 시험입니다. 기존 시험을 고쳐 씁니다. 게이트는 컴파일만 하고 실행은 사용자가 요청할 때 `tools/run-functional-tests.ps1`로 합니다.
- `@manual`: 사람이 테스트 DC에서 합니다. 같은 ID 항목을 `docs/e2e-test-scenario.md`에 둡니다.

표기 약속입니다.

- `REG`는 `338cd001-2244-31f1-aaaa-900038001003`, `EFS`는 `df1941c5-fe89-4e79-bf10-463657acf44d`, `DRS`는 `e3514235-4b06-11d1-ab04-00c04fc2dcd2`입니다. 시나리오 안에서는 이 글자로 바꿔 읽습니다.
- `RPC[<규칙들>]`은 `{"apiVersion":"purplex/v1","kind":"RpcRuleSet","rules":[<규칙들>]}`, `LDAP[…]`은 `"kind":"LdapRuleSet"`인 같은 모양입니다.
- `mixed`는 `contracts/rules/extra/rpc-target-mixed.json`(spec.md 4.3절), `mixed 문서`는 그 `.canonical.json` 바이트입니다. `b3`는 바뀐 `contracts/rules/appendix-b/b3.json`입니다. `P(x)`는 문서 `x`를 정규화해 `purplex_rules_policy_compile`(기대 kind 2)로 만든 정책입니다.
- 계획과 필터는 RPC-005 4.5절의 `filters` 줄 형식으로 적고, 괄호 안에 필터 설명(규칙 위치)을 붙입니다. "b3 필터 묶음"은 b3를 적용했을 때 생기는 판정 필터 3개와 기록 필터 3개입니다.
- "파일"은 임시 폴더의 `RpcRulesPath`(`rules\rpc-rules.json`)입니다. "옛 파일"은 같은 폴더의 `rpc-platform-filters.json`입니다.

| 수준 | 등급 | 수 | 시나리오 |
| --- | --- | --- | --- |
| `@unit @native` | unit | 7 | S-01~S-07 |
| `@contract @native @csharp` | unit | 2 | S-08, S-09 |
| `@unit @csharp` | unit | 6 | S-10~S-15 |
| `@feature @csharp` | functional(컴파일만) | 5 | S-16~S-20 |
| `@manual @csharp` | 사람 | 3 | S-21~S-23 |
| 합계 | | 23 | |

## 1. 문서 형식

이 절은 `purplex-rules`가 `target`을 받고, 틀린 값을 정해진 문구로 거부하고, 정규화 문서에 정해진 자리로 적는지 확인합니다. 근거는 BR-1~BR-9입니다.

```gherkin
Feature: purplex-rules는 RpcRuleSet 규칙의 target을 검증하고 정규화한다

  # 위치: purplex-rules-tests (ABI로 정규화) / 등급: unit
  @RPC-006/S-01 @unit @native
  Scenario Outline: target은 대소문자 없이 받고 dll이 아닐 때만 verbose 뒤에 적는다
    Given 입력 RPC[<규칙>]
    When purplex_rules_normalize로 정규화한다
    Then 정규화 문서의 rules[0]은 <결과>다
    Examples:
      | 규칙 | 결과 |
      | {"action":"block","match":{"uuid":"EFS"}} | {"action":"block","audit":true,"verbose":false,"match":{"uuid":"EFS"}} |
      | {"action":"block","target":"dll","match":{"uuid":"EFS"}} | {"action":"block","audit":true,"verbose":false,"match":{"uuid":"EFS"}} |
      | {"action":"block","target":"platform","match":{"uuid":"EFS"}} | {"action":"block","audit":true,"verbose":false,"target":"platform","match":{"uuid":"EFS"}} |
      | {"action":"block","target":"BOTH","match":{"uuid":"EFS"}} | {"action":"block","audit":true,"verbose":false,"target":"both","match":{"uuid":"EFS"}} |
      | {"match":{"uuid":"EFS"},"target":"Platform","verbose":true,"action":"block"} | {"action":"block","audit":true,"verbose":true,"target":"platform","match":{"uuid":"EFS"}} |

  # 위치: purplex-rules-tests (ABI로 검증) / 등급: unit
  @RPC-006/S-02 @unit @native
  Scenario Outline: 틀린 target과 LdapRuleSet의 target은 거부한다
    Given 입력 <문서>
    When purplex_rules_validate로 검증한다
    Then 결과는 거부이고 오류는 정확히 "<오류>" 한 줄이다
    Examples:
      | 문서 | 오류 |
      | RPC[{"action":"block","target":"web","match":{"uuid":"EFS"}}] | rules[0].target: dll, platform, both 중 하나여야 합니다 (web) |
      | RPC[{"action":"block","target":"","match":{"uuid":"EFS"}}] | rules[0].target: dll, platform, both 중 하나여야 합니다 () |
      | RPC[{"action":"block","target":1,"match":{"uuid":"EFS"}}] | rules[0].target: 타입이 맞지 않습니다 (기대 문자열, 실제 숫자) |
      | RPC[{"action":"block","target":null,"match":{"uuid":"EFS"}}] | rules[0].target: 타입이 맞지 않습니다 (기대 문자열, 실제 null) |
      | LDAP[{"action":"block","target":"dll","match":{"operations":["search"]}}] | rules[0].target: LdapRuleSet에서는 사용할 수 없는 키입니다 |

  # 위치: purplex-rules-tests (ABI로 정규화) / 등급: unit
  @RPC-006/S-03 @unit @native
  Scenario Outline: protocol 검증은 target을 따른다
    Given 입력 RPC[{"action":"block",<target>"match":{"uuid":"EFS","protocol":"<값>"}}]
    When purplex_rules_normalize로 정규화한다
    Then 결과는 <결과>다
    Examples:
      | target | 값 | 결과 |
      |  | ip_tcp | 통과, "protocol":"ip_tcp" |
      | "target":"dll", | remote | 통과, "protocol":"remote" |
      | "target":"platform", | REMOTE | 통과, "protocol":"remote" |
      | "target":"platform", | ip_tcp | 거부 "rules[0].match.protocol: ncacn_ip_tcp, ncacn_np, ncacn_http, ncalrpc, remote 중 하나여야 합니다 (ip_tcp)" |
      | "target":"both", | ncacn_np | 통과, "protocol":"ncacn_np" |
      | "target":"both", | tcp | 거부 "rules[0].match.protocol: ncacn_ip_tcp, ncacn_np, ncacn_http, ncalrpc, remote 중 하나여야 합니다 (tcp)" |
      | "target":"both", | remote | 거부 "rules[0].match.protocol: target이 both인 규칙에는 remote를 쓸 수 없습니다 (platform으로 쓰세요)" |
      | "target":"web", | tcp | 거부, 오류는 "rules[0].target: dll, platform, both 중 하나여야 합니다 (web)" 한 줄 |

  # 위치: purplex-rules-tests (ABI로) / 등급: unit
  @RPC-006/S-04 @unit @native
  Scenario Outline: 없어진 문서 종류와 기대 kind 3은 받지 않는다
    Given 입력 <문서>와 기대 kind <kind>
    When <함수>를 부른다
    Then <결과>
    Examples:
      | 문서 | kind | 함수 | 결과 |
      | {"apiVersion":"purplex/v1","kind":"RpcPlatformFilterSet","rules":[]} | 0 | purplex_rules_validate | 상태 0, 거부, 오류 "kind: 알 수 없는 문서 종류입니다 (RpcPlatformFilterSet)" |
      | {"apiVersion":"purplex/v1","kind":"RpcPlatformFilterSet","rules":[]} | 2 | purplex_rules_normalize | 상태 0, 거부, 오류 "kind: 알 수 없는 문서 종류입니다 (RpcPlatformFilterSet)" |
      | RPC[] | 3 | purplex_rules_validate | 상태 -1, *result는 NULL |
      | RPC[] | 3 | purplex_rules_normalize | 상태 -1, *result는 NULL |

  # 위치: purplex-rules-tests (부록 B 정규화 시험에 표시) / 등급: unit
  @RPC-006/S-05 @unit @native
  Scenario Outline: target이 없는 기존 RpcRuleSet 예시는 바이트와 해시가 그대로다
    Given 바꾸지 않은 예시 <id>.json
    When 표준 문맥으로 정규화한다
    Then 정규화 바이트는 저장소의 <id>.canonical.json과 같고 해시는 <id>.hash와 같다
    Examples:
      | id |
      | rpc-empty |
      | appendix-b/b2-1 |
      | appendix-b/b2-5 |
      | appendix-b/b2-9 |
```

## 2. DLL 층 판정

이 절은 정책 컴파일이 `platform` 규칙을 판정에서 빼되 규칙 번호는 그대로 두는지 확인합니다. 근거는 BR-10~BR-12입니다.

```gherkin
Feature: DLL 판정은 DLL 대상 규칙끼리만 한다

  # 위치: purplex-rules-tests (ABI로 컴파일·판정) / 등급: unit
  @RPC-006/S-06 @unit @native
  Scenario Outline: platform 규칙은 DLL 판정에서 맞지 않는다
    Given 정책 P(<문서>)
    When purplex_rules_evaluate_rpc로 <호출>을 판정한다
    Then 동작은 <동작>이고 대표 규칙은 <대표>다
    Examples:
      | 문서 | 호출 | 동작 | 대표 |
      | RPC[{"action":"allow","target":"platform","match":{"uuid":"REG","ip":"10.0.70.5"}},{"action":"block","match":{"uuid":"REG"}}] | REG, ncacn_ip_tcp, 10.0.70.5 | block | 1 |
      | RPC[{"action":"block","target":"platform","match":{"uuid":"EFS"}}] | EFS, ncacn_np, 10.0.70.6 | allow | -1 |
      | RPC[{"action":"block","target":"both","match":{"uuid":"EFS","protocol":"ncacn_np"}}] | EFS, ncacn_np, 10.0.70.6 | block | 0 |
      | RPC[{"action":"block","target":"both"}] | DRS opnum 3, ncacn_ip_tcp, 10.0.70.6 | block | 0 |

  # 위치: purplex-rules-tests (ABI로) / 등급: unit
  @RPC-006/S-07 @unit @native
  Scenario: 규칙 수와 이름은 파일 위치 그대로다
    Given 정책 P(mixed 문서)
    When 정책 조회 함수를 부른다
    Then purplex_rules_policy_rule_count는 4다
    And purplex_rules_policy_rule_name(1)은 "EFSRPC 원격 호출 차단", rule_name(3)은 "원격 레지스트리 차단 - TCP"다
```

## 3. 계약 예시

이 절은 C#과 C++가 같은 예시 파일로 같은 결과를 내는지 확인합니다. 근거는 BR-8, BR-10, BR-15와 4.3절입니다.

```gherkin
Feature: 두 층이 같은 rpc-rules.json을 각자의 규칙만 골라 쓴다

  # 위치: purplex-rules-tests + Purplex.Agent.Core.Tests / 등급: unit
  @RPC-006/S-08 @contract @native @csharp
  Scenario: 바뀐 b3는 RpcRuleSet으로 정규화되고 지금과 같은 Windows 필터 계획이 된다
    Given 표준 문맥과 Windows가 opnum 조건을 받는 상태
    When b3.json을 정규화하고 에이전트가 그 문서로 필터 계획을 만든다
    Then 정규화 바이트는 spec.md 4.3절의 b3.canonical.json과 같고 해시는 b3.hash와 같다
    And 판정 필터는 "allow 3 uuid=REG ip=10.0.70.5 | 원격 레지스트리 허용 - 관리 서버", "block 2 uuid=EFS protocol=remote | EFSRPC 원격 호출 차단", "block 1 uuid=REG protocol=ncacn_ip_tcp | 원격 레지스트리 차단 - TCP"이고 기록 필터도 같은 조건·가중치로 3개다

  # 위치: purplex-rules-tests + Purplex.Agent.Core.Tests / 등급: unit
  @RPC-006/S-09 @contract @native @csharp
  Scenario: 섞은 예시에서 DLL과 Windows가 각자의 규칙만 쓴다
    Given 표준 문맥과 Windows가 opnum 조건을 받는 상태
    When mixed.json을 정규화해 네이티브는 P(mixed 문서)로 판정하고 에이전트는 필터 계획을 만든다
    Then 정규화 바이트는 mixed.canonical.json과 같고 rules[0]에는 "target" 키가 없다
    And DLL 판정은 DRS opnum 3 → block 대표 0, EFS ncacn_ip_tcp 10.0.70.6 → allow 대표 -1, REG ncacn_ip_tcp 10.0.70.5 → allow 대표 2, REG ncacn_ip_tcp 10.0.70.6 → block 대표 3이다
    And 판정 필터는 "allow 3 uuid=REG ip=10.0.70.5 (rules[2])", "block 2 uuid=EFS protocol=remote (rules[1])", "block 1 uuid=REG protocol=ncacn_ip_tcp (rules[3])"이고 만들지 않은 규칙은 없다
```

## 4. 에이전트 Core

이 절은 에이전트가 정규화 문서에서 Windows 대상 규칙만 골라 계획하고, 그런 규칙이 없을 때 지우며, 옛 설정 키를 쓰지 않는지 확인합니다. 근거는 BR-14~BR-17, BR-19입니다.

```gherkin
Feature: 에이전트는 Windows 대상 규칙만 Windows 필터로 옮긴다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-006/S-10 @unit @csharp
  Scenario: dll 규칙은 계획에도 만들지 않은 규칙 목록에도 들지 않는다
    Given 규칙이 (0) target 없는 block uuid=DRS opnum=3, (1) platform block "E" uuid=EFS, (2) target 없는 allow uuid=REG protocol=ip_tcp ip=10.0.70.5인 정규화 문서
    And Windows가 opnum 조건을 받지 않는다
    When 에이전트가 필터 계획을 만든다
    Then 판정 필터는 "block 1 uuid=EFS | E"(설명 rules[1]) 하나다
    And 만들지 않은 규칙 목록은 비어 있다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-006/S-11 @unit @csharp
  Scenario: both의 조건 없는 block은 Windows 층에서만 빠진다
    Given 규칙이 (0) both block "모두 차단"(조건 없음), (1) platform allow "R" uuid=REG ip=10.0.70.5인 정규화 문서
    When 에이전트가 필터 계획을 만든다
    Then 판정 필터는 "allow 1 uuid=REG ip=10.0.70.5 | R"(설명 rules[1]) 하나다
    And 만들지 않은 규칙 목록은 "모두 차단", rules[0], 이유 "조건 없음" 하나다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-006/S-12 @unit @csharp
  Scenario Outline: 정규화 문서의 target을 읽는다
    Given rules[0]이 platform block uuid=EFS이고 rules[1]이 block uuid=REG에 target 자리가 <값>인 정규화 문서
    When 에이전트가 정규화 문서를 읽는다
    Then <결과>
    Examples:
      | 값 | 결과 |
      | 없음 | 읽기 성공, Windows 대상 규칙은 rules[0] 하나 |
      | "platform" | 읽기 성공, Windows 대상 규칙은 rules[0]과 rules[1] |
      | "both" | 읽기 성공, Windows 대상 규칙은 rules[0]과 rules[1] |
      | "web" | 읽기 실패, 위치 "rules[1].target" |
      | 1 | 읽기 실패, 위치 "rules[1].target" |

  # 위치: Purplex.Agent.Core.Tests (가짜 파일·가짜 필터 엔진) / 등급: unit
  @RPC-006/S-13 @unit @csharp
  Scenario: 정상 파일에 Windows 대상 규칙이 없으면 우리 필터를 지운다
    Given b3 필터 묶음이 적용되어 있고 파일은 b2-1.json(dll 규칙만)이다
    When 파일 변경을 처리한다
    Then 우리 필터는 0개이고 공급자와 하위 계층은 남는다
    And 정보 로그 "Windows 내장 RPC 필터를 모두 지웠습니다 (규칙 없음, 판정 필터 3개, 기록 필터 3개)"가 있고 상태 사유는 꺼져 있다

  # 위치: Purplex.Agent.Core.Tests (가짜 파일·가짜 필터 엔진) / 등급: unit
  @RPC-006/S-14 @unit @csharp
  Scenario: L1의 규칙 수는 Windows 대상 규칙 수다
    Given 파일은 mixed.json이고 Windows가 opnum 조건을 받는다
    When 파일 변경을 처리한다
    Then 정보 로그는 "Windows 내장 RPC 필터를 적용했습니다 (규칙 3개, 판정 필터 3개, 기록 필터 3개, 해시 <mixed.hash>)"다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-006/S-15 @unit @csharp
  Scenario: 옛 설정 키는 알 수 없는 키로 무시된다
    Given 설정 값 Agent:RpcPlatformFiltersPath = D:\pd\rules\rpc-platform-filters.json
    When 에이전트 설정을 만든다
    Then 설정 오류는 없고 알 수 없는 키 목록은 "Agent:RpcPlatformFiltersPath" 하나다
```

## 5. 서비스 조립과 포털

이 절은 실제 조립에서 두 처리가 같은 파일을 따로 읽고, 옛 파일을 쓰지 않으며, 포털 배포가 Windows 층을 바꾸는지 확인합니다. 근거는 BR-13, BR-18, BR-20~BR-22입니다.

```gherkin
Feature: 두 처리는 rpc-rules.json 하나를 따로 감시한다

  # 위치: Purplex.Agent.Service.Tests/Features (PlatformFilterRig) / 등급: functional
  @RPC-006/S-16 @feature @csharp
  Scenario: 서비스 시작 때 Windows 필터는 rpc-rules.json에서 오고 옛 파일은 쓰이지 않는다
    Given 안전 잠금을 통과한 Both 모드 호스트, 파일은 mixed.json, 옛 파일은 kind가 RpcPlatformFilterSet인 다른 규칙 문서다
    When 서비스를 시작한다
    Then Fake 필터 엔진의 우리 판정 필터는 S-09의 세 줄과 같다
    And 옛 파일의 바이트는 시작 전과 같다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: functional
  @RPC-006/S-17 @feature @csharp
  Scenario: dll 규칙만 바뀌어도 두 처리가 각자 다시 처리한다
    Given S-16처럼 시작한 호스트
    When 파일의 rules[0] opnum을 3에서 4로 바꿔 저장하고 500ms가 지난다
    Then RPC 공유 메모리에 새 정규화 문서가 새 일련번호로 쓰였다
    And Fake 필터 엔진에 커밋이 하나 더 있고 우리 판정 필터는 바뀌기 전과 같으며 내장 필터 상태 사유는 꺼져 있다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: functional
  @RPC-006/S-18 @feature @csharp
  Scenario: 검증에 실패한 파일은 두 층 모두 이전 상태를 둔다
    Given S-16처럼 시작한 호스트
    When 파일을 RPC[{"action":"block","target":"both","match":{"uuid":"EFS","protocol":"remote"}}]로 바꿔 저장하고 500ms가 지난다
    Then RPC 공유 메모리의 일련번호는 그대로이고 우리 판정 필터도 그대로다
    And 내장 필터 상태 사유는 "RPC platform filters not applied: 파일이 올바르지 않아 이전 필터를 유지합니다 (rules[0].match.protocol: target이 both인 규칙에는 remote를 쓸 수 없습니다 (platform으로 쓰세요))"다

  # 위치: Purplex.Agent.Service.Tests/Features (포털 배포, 실제 내장 필터 처리, Fake 필터 엔진) / 등급: functional
  @RPC-006/S-19 @feature @csharp
  Scenario: Windows 대상 규칙이 없는 포털 배포는 우리 필터를 지우고 성공으로 답한다
    Given b3 필터 묶음이 적용된 호스트
    When 포털이 b2-1.json으로 RPC 규칙을 배포한다
    Then 응답은 성공 "RPC rules updated successfully"다
    And 우리 필터는 0개이고 정보 로그 "Windows 내장 RPC 필터를 모두 지웠습니다 (규칙 없음, 판정 필터 3개, 기록 필터 3개)"가 있다

  # 위치: Purplex.Agent.Service.Tests/Features (포털 조회) / 등급: functional
  @RPC-006/S-20 @feature @csharp
  Scenario: 포털 조회는 target이 든 파일 글자를 그대로 돌려준다
    Given 포털이 mixed.json 글자로 RPC 규칙을 배포했다
    When 포털이 RPC 규칙을 조회한다
    Then 응답의 document는 배포한 글자와 같고 "target": "both"가 들어 있다
```

## 6. 테스트 DC

이 절은 실제 서버에서 두 층과 업그레이드, 포털 배포를 확인합니다. 근거는 BR-10, BR-15, BR-20, BR-21입니다. 사람이 하며, 승인 지점 D9·D10을 실제로 확인하는 시험입니다.

```gherkin
Feature: 테스트 DC에서 규칙 파일 하나로 두 층을 다룬다

  # 위치: docs/e2e-test-scenario.md / 등급: 사람(테스트 DC)
  @RPC-006/S-21 @manual @csharp
  Scenario: 섞은 파일에서 DCSync는 DLL이, EFSRPC 원격 호출은 Windows가 막는다
    Given RPC DLL이 주입된 테스트 DC, rpc-rules.json은 mixed.json이다
    When DC가 아닌 PC에서 DCSync(DRS opnum 3)와 EFSRPC 원격 호출을 시도한다
    Then DCSync는 막히고 RPC 이벤트의 규칙 이름은 "DCSync 차단"이다
    And EFSRPC 호출은 막히고 purplex-agent.exe filters에는 판정 필터 3개만 있으며 "DCSync 차단"은 없다

  # 위치: docs/e2e-test-scenario.md / 등급: 사람(테스트 DC)
  @RPC-006/S-22 @manual @csharp
  Scenario: 업그레이드 뒤 옛 파일은 읽지 않는다
    Given 이전 버전이 옛 b3 형식의 rpc-platform-filters.json으로 필터 3개를 만들었고 rpc-rules.json에는 Windows 대상 규칙이 없다
    When 새 MSI로 업그레이드하고 서비스가 시작한다
    Then purplex-agent.exe filters의 머리줄은 decision=0 audit=0이다
    And 옛 파일은 바이트가 그대로 남아 있고 에이전트 로그에 "규칙 없음"으로 지웠다는 L4 줄이 있다

  # 위치: docs/e2e-test-scenario.md / 등급: 사람(테스트 DC)
  @RPC-006/S-23 @manual @csharp
  Scenario: Windows 대상 규칙이 없는 포털 배포는 Windows 필터를 지운다
    Given b3 필터 묶음이 적용된 테스트 DC
    When 관리자가 포털에서 Windows 대상 규칙이 없는 RPC 규칙을 배포한다
    Then 포털은 성공 응답 "RPC rules updated successfully"를 보여 준다
    And purplex-agent.exe filters의 머리줄은 decision=0 audit=0이다
```
