# RPC-007 시나리오

이 문서는 RPC 규칙의 `sid`에 SID를 여러 개 적었을 때의 동작을 테스트할 수 있는 예로 적습니다. 동작 규칙은 같은 폴더의 `spec.md`에 있습니다.

규칙: 시나리오마다 첫 줄 태그에 ID 하나, 검증 수준 하나, 언어를 적습니다. When은 하나이고, Then에는 확인할 수 있는 결과만 씁니다. `# 위치:` 주석은 테스트를 둘 곳입니다.

- `@unit`: 단위 하나를 부르는 시험입니다. 네이티브는 `purplex-rules-tests`, C#은 `Purplex.Agent.Core.Tests`입니다.
- `@contract`: C#과 C++가 같은 `contracts/rules/extra/` 예시를 읽는 시험입니다. 양쪽 테스트가 모두 있어야 합니다.
- `@manual`: 사람이 테스트 DC에서 합니다. 같은 ID 항목을 `docs/e2e-test-scenario.md`에 둡니다.

표기 약속입니다.

- `REG`는 `338cd001-2244-31f1-aaaa-900038001003`, `DRS`는 `e3514235-4b06-11d1-ab04-00c04fc2dcd2`입니다. `<SID-n>`은 `S-1-5-21-1111111111-2222222222-3333333333-n`입니다. 시나리오 안에서는 이 글자로 바꿔 읽습니다.
- `RPC[<규칙들>]`은 `{"apiVersion":"purplex/v1","kind":"RpcRuleSet","rules":[<규칙들>]}`입니다. `R(<값>)`은 규칙 `{"action":"block","match":{"uuid":"REG","sid":<값>}}`입니다.
- "정규화 모양"은 `rpc-empty.canonical.json`의 `rules`에 `{"action":"block","audit":true,"match":{"sid":<값>}}` 하나를 넣은 바이트입니다.
- "표준 문맥"은 `contracts/rules/normalize-context.tsv`의 기본 시각과 SID 표입니다. 이 표에서 `DA`는 `<SID-512>`, `DD`는 `<SID-516>`이고 `CA`는 없습니다.
- `sid-list`는 `contracts/rules/extra/rpc-sid-list.json`(spec.md 4.3절)입니다.
- 판정 결과의 "대표"는 결과를 정한 규칙의 번호입니다. 맞는 규칙이 없으면 -1입니다.

| 수준 | 수 | 시나리오 |
| --- | --- | --- |
| `@unit @native` | 10 | S-01~S-10 |
| `@unit @csharp` | 4 | S-11, S-14~S-16 |
| `@contract @native @csharp` | 2 | S-12, S-13 |
| `@manual` | 3 | S-17~S-19 |
| 합계 | 19 | |

## 1. 검증과 정규화

이 절은 `purplex-rules`가 `sid` 목록을 받고, 틀린 목록을 정해진 문구로 거부하고, 한 가지 모양으로 정규화하는지 확인합니다. 근거는 BR-1~BR-11입니다.

```gherkin
Feature: purplex-rules는 sid 목록을 검증하고 정규화한다

  # 위치: purplex-rules-tests (ABI로 정규화)
  @RPC-007/S-01 @unit @native
  Scenario Outline: sid는 문자열과 배열을 받고 중복을 없앤 결과가 하나면 문자열로 적는다
    Given 입력 RPC[R(<입력>)]과 표준 문맥
    When 문서를 정규화한다
    Then 정규화 문서의 rules[0].match는 <결과>다
    Examples:
      | 입력 | 결과 |
      | "S-1-5-18" | {"uuid":"REG","sid":"S-1-5-18"} |
      | ["S-1-5-18"] | {"uuid":"REG","sid":"S-1-5-18"} |
      | ["S-1-5-19","s-1-5-18"] | {"uuid":"REG","sid":["S-1-5-19","S-1-5-18"]} |
      | ["S-1-5-18","S-1-5-19","s-1-5-18"] | {"uuid":"REG","sid":["S-1-5-18","S-1-5-19"]} |
      | ["DD","S-1-5-18","DA"] | {"uuid":"REG","sid":["<SID-516>","S-1-5-18","<SID-512>"]} |
      | ["DA","<SID-512>"] | {"uuid":"REG","sid":"<SID-512>"} |
      | null | {"uuid":"REG"} |

  # 위치: purplex-rules-tests (ABI로 검증)
  @RPC-007/S-02 @unit @native
  Scenario Outline: 틀린 sid 모양과 틀린 항목은 위치와 함께 거부한다
    Given 입력 RPC[R(<입력>)]
    When 문서를 검증한다
    Then 결과는 거부이고 오류는 정확히 "<오류>" 한 줄이다
    Examples:
      | 입력 | 오류 |
      | [] | rules[0].match.sid: 빈 배열은 사용할 수 없습니다 (조건이 없으면 키를 빼세요) |
      | true | rules[0].match.sid: 타입이 맞지 않습니다 (기대 문자열 또는 배열, 실제 불리언) |
      | {} | rules[0].match.sid: 타입이 맞지 않습니다 (기대 문자열 또는 배열, 실제 객체) |
      | ["*"] | rules[0].match.sid[0]: RPC 조건에는 "*"를 쓸 수 없습니다 (조건이 없으면 키를 빼세요) |
      | ["S-1-5-18",["S-1-5-19"]] | rules[0].match.sid[1]: 타입이 맞지 않습니다 (기대 문자열, 실제 배열) |
      | ["S-1-5-18","da"] | rules[0].match.sid[1]: SID 문자열이나 알려진 SDDL 별칭이 아닙니다 (da) |
      | "" | rules[0].match.sid: 빈 문자열은 사용할 수 없습니다 (조건이 없으면 키를 빼세요) |

  # 위치: purplex-rules-tests (ABI로 정규화)
  @RPC-007/S-03 @unit @native
  Scenario: SID로 바꾸지 못한 별칭은 적힌 자리와 함께 문서를 거부한다
    Given 입력 RPC[R(["S-1-5-18","S-1-5-18","CA","DA","CA"])]과 표준 문맥
    When 문서를 정규화한다
    Then 결과는 거부이고 정규화 바이트는 없다
    And 오류는 "rules[0].match.sid[2]: SID로 바꾸지 못했습니다 (CA)", "rules[0].match.sid[4]: SID로 바꾸지 못했습니다 (CA)" 두 줄이다

  # 위치: purplex-rules-tests (ABI로 검증)
  @RPC-007/S-04 @unit @native
  Scenario: 조회 목록은 배열의 별칭을 적힌 순서로 한 번씩 담는다
    Given 입력 RPC[R(["DD","S-1-5-18","DA","DD"]),R("DA"),R(["BA"])]
    When 문서를 검증한다
    Then 조회 목록은 [(2, DD), (2, DA), (2, BA)]다

  # 위치: purplex-rules-tests (ABI로 검증)
  @RPC-007/S-05 @unit @native
  Scenario Outline: Windows로 옮기는 규칙의 sid는 800개까지다
    Given target이 <target>이고 서로 다른 SID <수>개를 배열로 적은 block 규칙 하나인 문서
    When 문서를 검증한다
    Then 결과는 <결과>다
    Examples:
      | target | 수 | 결과 |
      | platform | 800 | 통과 |
      | both | 800 | 통과 |
      | platform | 801 | 거부 "rules[0].match.sid: Windows 필터로 옮기는 규칙에는 SID를 800개까지 쓸 수 있습니다 (801개)" |
      | both | 801 | 거부 "rules[0].match.sid: Windows 필터로 옮기는 규칙에는 SID를 800개까지 쓸 수 있습니다 (801개)" |
      | (없음) | 801 | 통과 |

  # 위치: purplex-rules-tests (ABI로 정규화)
  @RPC-007/S-06 @unit @native
  Scenario: 정규화 문서를 다시 정규화해도 바이트와 해시가 그대로다
    Given sid-list를 표준 문맥으로 정규화한 바이트
    When 그 바이트를 빈 SID 표와 기본 시각 0으로 다시 정규화한다
    Then 바이트와 해시가 처음 결과와 같다

  # 위치: purplex-rules-tests (재읽기)
  @RPC-007/S-07 @unit @native
  Scenario Outline: 재읽기는 정규화되지 않은 sid 배열을 거부한다
    Given sid가 <값>인 정규화 모양
    When 기대 kind 2로 문서를 다시 읽는다
    Then <결과>
    Examples:
      | 값 | 결과 |
      | ["S-1-5-18","S-1-5-19"] | 적용 가능 |
      | ["S-1-5-18"] | 적용 불가 "문서: 정규화 문서가 아닙니다 (offset <n>에서 다름)", n은 sid 값의 "[" 위치 |
      | ["S-1-5-18","S-1-5-19","S-1-5-18"] | 적용 불가 "문서: 정규화 문서가 아닙니다 (offset <n>에서 다름)", n은 배열의 두 번째 쉼표 위치 |
      | ["S-1-5-18","DD"] | 적용 불가 "rules[0].match.sid[1]: SID로 바꾸지 못했습니다 (DD)" |

  # 위치: purplex-rules-tests (기존 예시 시험에 표시)
  @RPC-007/S-08 @unit @native
  Scenario Outline: sid를 문자열로 쓴 기존 예시는 바이트와 해시가 그대로다
    Given 바꾸지 않은 예시 <id>.json
    When 표준 문맥으로 정규화한다
    Then 정규화 바이트는 저장소의 <id>.canonical.json과 같고 해시는 <id>.hash와 같다
    Examples:
      | id |
      | appendix-b/b2-1 |
      | appendix-b/b2-6 |
      | appendix-b/b2-9 |
```

## 2. DLL 판정

이 절은 목록 안에서는 하나만 맞으면 되고 다른 조건과는 모두 맞아야 하는지, 토큰을 한 번만 읽는지 확인합니다. 근거는 BR-12, BR-13입니다.

```gherkin
Feature: DLL은 요청자의 SID가 목록 중 하나와 같으면 sid 조건을 맞은 것으로 본다

  # 위치: purplex-rules-tests (ABI로 컴파일·판정)
  @RPC-007/S-09 @unit @native
  Scenario Outline: 목록의 SID 하나와 같고 다른 조건도 맞으면 막는다
    Given 규칙이 {"action":"block","match":{"uuid":"REG","ip":"10.0.20.0/24","sid":["<SID-1105>","<SID-512>"]}} 하나인 정규화 문서로 만든 정책
    When <요청자>가 <주소>에서 <인터페이스>를 부른 호출을 판정한다
    Then 동작은 <동작>이고 대표 규칙은 <대표>다
    Examples:
      | 요청자 | 주소 | 인터페이스 | 동작 | 대표 |
      | 사용자 SID <SID-1105> | 10.0.20.5 | REG | block | 0 |
      | 켜진 그룹 <SID-512> | 10.0.20.5 | REG | block | 0 |
      | 차단 전용 그룹 <SID-512> | 10.0.20.5 | REG | allow | -1 |
      | 사용자 SID <SID-1106> | 10.0.20.5 | REG | allow | -1 |
      | 사용자 SID <SID-1105> | 10.0.30.5 | REG | allow | -1 |
      | 사용자 SID <SID-1105> | 10.0.20.5 | DRS | allow | -1 |
      | 사용자 SID <SID-1105> | (알 수 없음) | REG | block | 0 |
      | 토큰을 읽지 못한 요청자 | 10.0.20.5 | REG | allow | -1 |

  # 위치: purplex-rules-tests (SID 제공 콜백 호출 수)
  @RPC-007/S-10 @unit @native
  Scenario: 목록이 길어도 요청자 SID는 한 번만 묻는다
    Given sid에 서로 다른 SID 1000개를 적은 dll block 규칙 두 개로 만든 정책과, 목록에 없는 SID를 가진 요청자
    When 두 규칙의 다른 조건이 모두 맞는 호출을 판정한다
    Then 동작은 allow이고 SID 제공 콜백 함수는 한 번 불렸다
```

## 3. 계약 예시

이 절은 C#과 C++가 같은 예시 파일로 같은 결과를 내는지 확인합니다. 근거는 BR-2~BR-4, BR-7, BR-8, BR-10과 spec.md 4.3절입니다.

```gherkin
Feature: 두 언어가 같은 sid 목록 예시를 같게 읽는다

  # 위치: purplex-rules-tests + Purplex.Agent.Core.Tests
  @RPC-007/S-12 @contract @native @csharp
  Scenario: sid 목록 예시는 기록된 바이트와 해시와 조회 목록을 낸다
    Given sid-list와 표준 문맥
    When 문서를 정규화한다
    Then 바이트는 rpc-sid-list.canonical.json, 해시는 rpc-sid-list.hash, 조회 목록은 rpc-sid-list.lookups.txt와 같다
    And 에이전트가 그 바이트로 만든 계획은 판정 필터 2개(rules[1] 가중치 2, rules[2] 가중치 1)와 기록 필터 2개다

  # 위치: purplex-rules-tests + Purplex.Agent.Core.Tests
  @RPC-007/S-13 @contract @native @csharp
  Scenario: 틀린 sid 목록 예시는 기록된 오류를 모두 순서대로 낸다
    Given rpc-sid-list-rejected.json
    When 문서를 검증한다
    Then 결과는 거부이고 오류는 rpc-sid-list-rejected.errors.txt의 여덟 줄과 순서까지 같다
```

## 4. Windows 필터

이 절은 에이전트가 목록을 Windows 조건 하나로 옮기고, 되읽은 값을 같은 목록으로 보여 주는지 확인합니다. Windows 필터 엔진은 부르지 않습니다. 근거는 BR-14~BR-17입니다.

```gherkin
Feature: 에이전트는 sid 목록을 필터 하나로 옮긴다

  # 위치: Purplex.Agent.Core.Tests
  @RPC-007/S-11 @unit @csharp
  Scenario: SID 여러 개는 허용 ACE 여러 개인 조건 하나가 된다
    Given platform block "R" uuid=REG, sid가 ["S-1-5-18","S-1-5-32-544"]이고 audit이 켜진 규칙 하나인 정규화 문서
    When 에이전트가 필터 계획을 만든다
    Then 판정 필터와 기록 필터는 하나씩이고 가중치는 둘 다 1이다
    And 두 필터의 조건은 인터페이스 UUID REG와 원격 사용자 토큰 "O:SYG:SYD:(A;;CC;;;S-1-5-18)(A;;CC;;;S-1-5-32-544)" 두 개다
    And 판정 필터 줄은 "block 1 uuid=REG sid=S-1-5-18,S-1-5-32-544 | R"이다

  # 위치: Purplex.Agent.Core.Tests
  @RPC-007/S-14 @unit @csharp
  Scenario Outline: 정규화 문서의 sid 모양이 기대와 다르면 위치를 알린다
    Given rules[0]이 platform block uuid=REG이고 sid 자리가 <값>인 정규화 문서
    When 에이전트가 정규화 문서를 읽는다
    Then <결과>
    Examples:
      | 값 | 결과 |
      | "S-1-5-18" | 읽기 성공, SID는 S-1-5-18 하나 |
      | ["S-1-5-18","S-1-5-19"] | 읽기 성공, SID는 S-1-5-18, S-1-5-19 순서 |
      | [] | 읽기 실패, 위치 "rules[0].match.sid" |
      | ["S-1-5-18"] | 읽기 실패, 위치 "rules[0].match.sid" |
      | 5 | 읽기 실패, 위치 "rules[0].match.sid" |
      | ["S-1-5-18",5] | 읽기 실패, 위치 "rules[0].match.sid[1]" |

  # 위치: Purplex.Agent.Core.Tests (Windows 조건 값 왕복)
  @RPC-007/S-15 @unit @csharp
  Scenario Outline: Windows 조건으로 옮긴 sid 목록을 거꾸로 읽으면 같은 목록이 나온다
    Given SID가 <목록>인 조건을 Windows 조건 값으로 옮긴 결과
    When 그 값을 되읽어 filters 줄의 조건 글자로 적는다
    Then 글자는 <글자>다
    Examples:
      | 목록 | 글자 |
      | S-1-5-32-544 | sid=S-1-5-32-544 |
      | S-1-5-32-544, S-1-5-18 | sid=S-1-5-32-544,S-1-5-18 |
      | 하위 권한이 15개인 서로 다른 SID 800개 | "sid=" 뒤에 800개를 같은 순서로 쉼표로 이은 글자 |

  # 위치: Purplex.Agent.Core.Tests (보안 설명자를 직접 만들어 되읽기)
  @RPC-007/S-16 @unit @csharp
  Scenario Outline: 우리가 만들지 않는 보안 설명자는 unknown으로 적는다
    Given 원격 사용자 토큰 조건의 보안 설명자가 <설명자>다
    When 그 값을 되읽어 filters 줄의 조건 글자로 적는다
    Then 글자는 "unknown"이다
    Examples:
      | 설명자 |
      | O:BAG:SYD:(A;;CC;;;S-1-5-18)(A;;CC;;;S-1-5-19) |
      | O:SYG:BAD:(A;;CC;;;S-1-5-18)(A;;CC;;;S-1-5-19) |
      | O:SYG:SYD:(A;;CC;;;S-1-5-18)(D;;CC;;;S-1-5-19) |
      | O:SYG:SYD:(A;;CC;;;S-1-5-18)(A;;CCDC;;;S-1-5-19) |
      | O:SYG:SYD:(A;;CC;;;S-1-5-18)(A;IO;CC;;;S-1-5-19) |
      | O:SYG:SYD:(A;IO;CC;;;S-1-5-18) |
      | O:SYG:SYD:(A;;CC;;;S-1-5-18)(A;;CC;;;S-1-5-18) |
      | O:SYG:SYD: |
```

## 5. 테스트 DC

이 절은 실제 서버에서 두 층이 목록대로 막는지, Windows가 가장 긴 목록을 받는지, 옛 DLL이 이전 규칙을 지키는지 확인합니다. 근거는 BR-5, BR-12, BR-15와 spec.md 5절입니다. 사람이 합니다.

```gherkin
Feature: 테스트 DC에서 sid 목록으로 여러 계정을 막는다

  # 위치: docs/e2e-test-scenario.md
  @RPC-007/S-17 @manual @native @csharp
  Scenario Outline: 목록에 있는 계정과 그룹만 막힌다
    Given RPC DLL이 주입된 테스트 DC에 block uuid=REG protocol=ncacn_ip_tcp, sid가 [<시험 계정 A의 SID>, <시험 그룹 G의 SID>], target이 <target>인 규칙 하나를 적용했다
    When 계정 A, 그룹 G의 구성원 B, 둘 다 아닌 관리자 C가 같은 시험 PC에서 원격 레지스트리를 TCP로 부른다
    Then A와 B의 호출은 접근 거부이고 C의 호출은 성공한다
    And purplex-agent.exe filters의 판정 필터 수는 <판정 필터>이고, 1이면 그 줄에 "sid=<A의 SID>,<G의 SID>"가 있다
    Examples:
      | target | 판정 필터 |
      | dll | 0 |
      | platform | 1 |
      | both | 1 |

  # 위치: docs/e2e-test-scenario.md
  @RPC-007/S-18 @manual @native @csharp
  Scenario: 옛 DLL은 sid 배열을 거부하고 재부팅하면 새 규칙이 적용된다
    Given 이 기능이 없는 버전에서 업그레이드했고 아직 재부팅하지 않아 옛 purplex-rpc.dll이 남은 테스트 DC
    When 서로 다른 SID 둘을 적은 dll block 규칙 문서를 적용한다
    Then 에이전트 상태는 warn이고 옛 DLL은 이전 규칙으로 계속 막는다
    And 서버를 재부팅한 뒤에는 상태가 running이고 새 규칙의 두 계정이 막힌다

  # 위치: docs/e2e-test-scenario.md
  @RPC-007/S-19 @manual @csharp
  Scenario: Windows는 SID 800개인 필터를 받는다
    Given 테스트 DC와, 하위 권한이 15개인 SID 799개 뒤에 시험 계정 A의 SID를 적은 platform block uuid=REG 규칙 문서
    When 그 문서를 적용한다
    Then 에이전트 로그에 "Windows 내장 RPC 필터를 적용했습니다 (규칙 1개, 판정 필터 1개"로 시작하는 줄이 있다
    And 계정 A의 원격 레지스트리 호출은 접근 거부다
```
