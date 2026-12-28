# RPC-008 시나리오

이 문서는 RPC 규칙의 `opnum`에 함수 번호를 여러 개 적었을 때의 동작을 테스트할 수 있는 예로 적습니다. 동작 규칙은 같은 폴더의 `spec.md`에 있습니다.

규칙: 시나리오마다 첫 줄 태그에 ID 하나, 검증 수준 하나, 언어를 적습니다. `# 위치:` 주석은 테스트를 둘 곳입니다. 수준의 뜻은 RPC-007 `scenarios.md`와 같습니다.

표기 약속입니다.

- `SCM`은 `367abb81-9844-35f1-ad32-98f038001003`(서비스 제어), `REG`는 `338cd001-2244-31f1-aaaa-900038001003`(원격 레지스트리), `EFS`는 `df1941c5-fe89-4e79-bf10-463657acf44d`입니다. 시나리오 안에서는 이 글자로 바꿔 읽습니다.
- `RPC[<규칙들>]`은 `{"apiVersion":"purplex/v1","kind":"RpcRuleSet","rules":[<규칙들>]}`입니다. `R(<값>)`은 규칙 `{"action":"block","match":{"uuid":"SCM","opnum":<값>}}`입니다.
- "정규화 모양"은 `rpc-empty.canonical.json`의 `rules`에 `{"action":"block","audit":true,"match":{"opnum":<값>}}` 하나를 넣은 바이트입니다.
- "표준 문맥"은 `contracts/rules/normalize-context.tsv`의 기본 시각과 SID 표입니다.
- `opnum-list`는 `contracts/rules/extra/rpc-opnum-list.json`(spec.md 4.3절)입니다.
- "세 규칙 문서"는 아래 규칙이 순서대로 든 정규화 문서입니다. 모두 `block`입니다.
  - (0) `platform` "A": `uuid=EFS`, `protocol=remote`, `audit` 켜짐
  - (1) `both` "B": `uuid=SCM`, `opnum=[19,12,24]`, `audit` 켜짐
  - (2) `platform` "C": `uuid=REG`, `audit` 꺼짐
- 판정 결과의 "대표"는 결과를 정한 규칙의 번호입니다. 맞는 규칙이 없으면 -1입니다.

| 수준 | 수 | 시나리오 |
| --- | --- | --- |
| `@unit @native` | 7 | S-01~S-07 |
| `@contract @native @csharp` | 2 | S-08, S-09 |
| `@unit @csharp` | 4 | S-10~S-13 |
| `@manual` | 3 | S-14~S-16 |
| 합계 | 16 | |

## 1. 검증과 정규화

이 절은 `purplex-rules`가 `opnum` 목록을 받고, 틀린 목록을 정해진 문구로 거부하고, 한 가지 모양으로 정규화하는지 확인합니다. 근거는 BR-1~BR-9입니다.

```gherkin
Feature: purplex-rules는 opnum 목록을 검증하고 정규화한다

  # 위치: purplex-rules-tests (ABI로 정규화)
  @RPC-008/S-01 @unit @native
  Scenario Outline: opnum은 정수와 배열을 받고 중복을 없앤 결과가 하나면 정수로 적는다
    Given 입력 RPC[R(<입력>)]과 표준 문맥
    When 문서를 정규화한다
    Then 정규화 문서의 rules[0].match는 <결과>다
    Examples:
      | 입력 | 결과 |
      | 3 | {"uuid":"SCM","opnum":3} |
      | [3] | {"uuid":"SCM","opnum":3} |
      | [12, 3, 4] | {"uuid":"SCM","opnum":[12,3,4]} |
      | [12, 3, 12, 3] | {"uuid":"SCM","opnum":[12,3]} |
      | [3, 3] | {"uuid":"SCM","opnum":3} |
      | [-0, 65535, 0] | {"uuid":"SCM","opnum":[0,65535]} |
      | null | {"uuid":"SCM"} |

  # 위치: purplex-rules-tests (ABI로 검증)
  @RPC-008/S-02 @unit @native
  Scenario Outline: 틀린 opnum 모양과 틀린 항목은 위치와 함께 거부한다
    Given 입력 RPC[R(<입력>)]
    When 문서를 검증한다
    Then 결과는 거부이고 오류는 정확히 "<오류>" 한 줄이다
    Examples:
      | 입력 | 오류 |
      | [] | rules[0].match.opnum: 빈 배열은 사용할 수 없습니다 (조건이 없으면 키를 빼세요) |
      | "3,4" | rules[0].match.opnum: 타입이 맞지 않습니다 (기대 정수 또는 배열, 실제 문자열) |
      | true | rules[0].match.opnum: 타입이 맞지 않습니다 (기대 정수 또는 배열, 실제 불리언) |
      | {} | rules[0].match.opnum: 타입이 맞지 않습니다 (기대 정수 또는 배열, 실제 객체) |
      | [3, null] | rules[0].match.opnum[1]: 타입이 맞지 않습니다 (기대 정수, 실제 null) |
      | [3, 1e2] | rules[0].match.opnum[1]: 정수가 아닙니다 (1e2) |
      | [65536, 3] | rules[0].match.opnum[0]: 0~65535 범위를 벗어났습니다 (65536) |
      | 70000 | rules[0].match.opnum: 0~65535 범위를 벗어났습니다 (70000) |

  # 위치: purplex-rules-tests (ABI로 검증)
  @RPC-008/S-03 @unit @native
  Scenario Outline: Windows로 옮기는 규칙의 opnum은 적힌 항목 256개까지다
    Given target이 <target>이고 opnum에 <항목>을 배열로 적은 block uuid=SCM 규칙 하나인 문서
    When 문서를 검증한다
    Then 결과는 <결과>다
    Examples:
      | target | 항목 | 결과 |
      | platform | 0부터 255까지 256개 | 통과 |
      | both | 0부터 255까지 256개 | 통과 |
      | platform | 0부터 256까지 257개 | 거부 "rules[0].match.opnum: Windows 필터로 옮기는 규칙에는 opnum을 256개까지 쓸 수 있습니다 (257개)" |
      | both | 3만 257개 | 거부 "rules[0].match.opnum: Windows 필터로 옮기는 규칙에는 opnum을 256개까지 쓸 수 있습니다 (257개)" |
      | (없음) | 0부터 256까지 257개 | 통과 |

  # 위치: purplex-rules-tests (ABI로 정규화)
  @RPC-008/S-04 @unit @native
  Scenario: opnum 목록의 정규화 문서를 다시 정규화해도 바이트와 해시가 그대로다
    Given opnum-list를 표준 문맥으로 정규화한 바이트
    When 그 바이트를 빈 SID 표와 기본 시각 0으로 다시 정규화한다
    Then 바이트와 해시가 처음 결과와 같다

  # 위치: purplex-rules-tests (재읽기)
  @RPC-008/S-05 @unit @native
  Scenario Outline: 재읽기는 정규화되지 않은 opnum 배열을 거부한다
    Given opnum이 <값>인 정규화 모양
    When 기대 kind 2로 문서를 다시 읽는다
    Then <결과>
    Examples:
      | 값 | 결과 |
      | [4,3] | 적용 가능 |
      | [3] | 적용 불가 "문서: 정규화 문서가 아닙니다 (offset <n>에서 다름)", n은 opnum 값의 "[" 위치 |
      | [3,4,3] | 적용 불가 "문서: 정규화 문서가 아닙니다 (offset <n>에서 다름)", n은 배열의 두 번째 쉼표 위치 |
      | [3,"4"] | 적용 불가 "rules[0].match.opnum[1]: 타입이 맞지 않습니다 (기대 정수, 실제 문자열)" |

  # 위치: purplex-rules-tests (기존 예시 시험에 표시)
  @RPC-008/S-06 @unit @native
  Scenario Outline: opnum을 정수로 쓴 기존 예시는 바이트와 해시가 그대로다
    Given 바꾸지 않은 예시 <id>.json
    When 표준 문맥으로 정규화한다
    Then 정규화 바이트는 저장소의 <id>.canonical.json과 같고 해시는 <id>.hash와 같다
    Examples:
      | id |
      | appendix-b/b2-1 |
      | appendix-b/b2-4 |
      | appendix-b/b2-7 |
```

## 2. DLL 판정

이 절은 목록 안에서는 하나만 맞으면 되고 다른 조건과는 모두 맞아야 하는지 확인합니다. 근거는 BR-10, BR-11입니다. 65539는 아래 16비트만 보면 3과 같은 값입니다.

```gherkin
Feature: DLL은 호출의 opnum이 목록 중 하나와 같으면 opnum 조건을 맞은 것으로 본다

  # 위치: purplex-rules-tests (ABI로 컴파일·판정)
  @RPC-008/S-07 @unit @native
  Scenario Outline: 목록의 opnum 하나와 같고 다른 조건도 맞으면 막는다
    Given 규칙이 {"action":"block","match":{"uuid":"SCM","opnum":[3,12],"ip":"10.0.20.0/24"}} 하나인 정규화 문서로 만든 정책
    When <주소>에서 <인터페이스>의 함수 <opnum>을 부른 호출을 판정한다
    Then 동작은 <동작>이고 대표 규칙은 <대표>다
    Examples:
      | 주소 | 인터페이스 | opnum | 동작 | 대표 |
      | 10.0.20.5 | SCM | 3 | block | 0 |
      | 10.0.20.5 | SCM | 12 | block | 0 |
      | 10.0.20.5 | SCM | 4 | allow | -1 |
      | 10.0.20.5 | SCM | 65539 | allow | -1 |
      | 10.0.30.5 | SCM | 12 | allow | -1 |
      | 10.0.20.5 | REG | 12 | allow | -1 |
      | (알 수 없음) | SCM | 12 | block | 0 |
```

## 3. 계약 예시

이 절은 C#과 C++가 같은 예시 파일로 같은 결과를 내는지 확인합니다. 근거는 spec.md 4.3절입니다.

```gherkin
Feature: 두 언어가 같은 opnum 목록 예시를 같게 읽는다

  # 위치: purplex-rules-tests + Purplex.Agent.Core.Tests
  @RPC-008/S-08 @contract @native @csharp
  Scenario: opnum 목록 예시는 기록된 바이트와 해시와 필터 계획을 낸다
    Given opnum-list와 표준 문맥
    When 문서를 정규화한다
    Then 바이트는 rpc-opnum-list.canonical.json, 해시는 rpc-opnum-list.hash와 같고 조회 목록은 비어 있다
    And opnum을 받는 Windows에서 에이전트가 그 바이트로 만든 계획의 필터 줄은 spec.md 4.3절의 아홉 줄과 순서까지 같다

  # 위치: purplex-rules-tests + Purplex.Agent.Core.Tests
  @RPC-008/S-09 @contract @native @csharp
  Scenario: 틀린 opnum 목록 예시는 기록된 오류를 모두 순서대로 낸다
    Given rpc-opnum-list-rejected.json
    When 문서를 검증한다
    Then 결과는 거부이고 오류는 rpc-opnum-list-rejected.errors.txt의 여덟 줄과 순서까지 같다
```

## 4. Windows 필터

이 절은 에이전트가 목록 규칙을 opnum마다 필터 하나로 옮기고, 가중치와 알림은 규칙 단위로 두는지 확인합니다. Windows 필터 엔진은 부르지 않습니다. 근거는 BR-12~BR-18입니다.

```gherkin
Feature: 에이전트는 opnum마다 필터를 하나씩 만든다

  # 위치: Purplex.Agent.Core.Tests
  @RPC-008/S-10 @unit @csharp
  Scenario: 목록 규칙은 가중치가 같은 필터 여러 개가 되고 다른 규칙의 가중치는 그대로다
    Given 세 규칙 문서와 opnum 조건을 받는 Windows
    When 에이전트가 필터 계획을 만든다
    Then 판정 필터 줄은 순서대로 "block 3 uuid=EFS protocol=remote | A", "block 2 uuid=SCM opnum=19 | B", "block 2 uuid=SCM opnum=12 | B", "block 2 uuid=SCM opnum=24 | B", "block 1 uuid=REG | C"다
    And 기록 필터 줄은 순서대로 "audit 3 uuid=EFS protocol=remote | A", "audit 2 uuid=SCM opnum=19 | B", "audit 2 uuid=SCM opnum=12 | B", "audit 2 uuid=SCM opnum=24 | B"다
    And B의 필터마다 Windows 조건은 인터페이스 UUID 하나와 opnum 하나, 모두 두 개다
    And B의 판정 필터 표시 이름은 모두 "Purplex RPC rule: B", 기록 필터 표시 이름은 모두 "Purplex RPC audit: B"이고 설명은 모두 "rules[1]"이다

  # 위치: Purplex.Agent.Core.Tests
  @RPC-008/S-11 @unit @csharp
  Scenario: opnum을 받지 않는 Windows에서는 목록 규칙을 통째로 한 번만 뺀다
    Given 세 규칙 문서와 opnum 조건을 받지 않는 Windows
    When 에이전트가 필터 계획을 만든다
    Then 판정 필터 줄은 "block 2 uuid=EFS protocol=remote | A", "block 1 uuid=REG | C"다
    And 기록 필터 줄은 "audit 2 uuid=EFS protocol=remote | A" 하나다
    And 만들지 않은 규칙은 이름 "B", 위치 "rules[1]", 이유 opnum인 항목 하나다

  # 위치: Purplex.Agent.Core.Tests (로그와 상태 사유 글자)
  @RPC-008/S-12 @unit @csharp
  Scenario Outline: 적용 로그는 규칙 수와 필터 수를 따로 적고 뺀 규칙은 한 번만 알린다
    Given 세 규칙 문서로 만든 계획이고 Windows는 opnum 조건을 <지원>
    When 해시 "0123456789abcdef"로 적용에 성공했다고 알린다
    Then 정보 로그는 "<정보>" 하나다
    And 경고 로그는 <경고>다
    And 상태 사유는 <사유>다
    Examples:
      | 지원 | 정보 | 경고 | 사유 |
      | 받는다 | Windows 내장 RPC 필터를 적용했습니다 (규칙 3개, 판정 필터 5개, 기록 필터 4개, 해시 0123456789abcdef) | 없음 | 없음 |
      | 받지 않는다 | Windows 내장 RPC 필터를 적용했습니다 (규칙 3개, 판정 필터 2개, 기록 필터 1개, 해시 0123456789abcdef) | "Windows가 opnum 조건을 받지 않아 규칙을 만들지 않았습니다: B" 다음에 "상태 사유: RPC platform filters partially applied: 규칙 1개를 만들지 않았습니다 (B)" 두 줄 | "RPC platform filters partially applied: 규칙 1개를 만들지 않았습니다 (B)" |

  # 위치: Purplex.Agent.Core.Tests
  @RPC-008/S-13 @unit @csharp
  Scenario Outline: 정규화 문서의 opnum 모양이 기대와 다르면 위치를 알린다
    Given rules[0]이 platform block uuid=SCM이고 opnum 자리가 <값>인 정규화 문서
    When 에이전트가 정규화 문서를 읽는다
    Then <결과>
    Examples:
      | 값 | 결과 |
      | 3 | 읽기 성공, opnum은 3 하나 |
      | [12,3] | 읽기 성공, opnum은 12, 3 순서 |
      | [] | 읽기 실패, 위치 "rules[0].match.opnum" |
      | [3] | 읽기 실패, 위치 "rules[0].match.opnum" |
      | "3" | 읽기 실패, 위치 "rules[0].match.opnum" |
      | [3,"4"] | 읽기 실패, 위치 "rules[0].match.opnum[1]" |
      | [3,null] | 읽기 실패, 위치 "rules[0].match.opnum[1]" |
      | [3.5,4] | 읽기 실패, 위치 "rules[0].match.opnum[0]" |
```

## 5. 테스트 DC

이 절은 실제 서버에서 두 층이 목록의 함수만 막는지, 옛 DLL이 이전 규칙을 지키는지, Windows가 필터 256개를 받는지 확인합니다. 근거는 BR-5, BR-10, BR-13과 spec.md 5절입니다. 사람이 설치 전 스냅샷이 있는 테스트 DC에서 합니다.

서비스 제어 인터페이스의 opnum 12는 서비스 만들기, 2는 서비스 지우기입니다. S-14의 규칙은 DC 안에서 하는 서비스 만들기와 지우기도 막을 수 있으므로, 시험이 끝나면 빈 규칙 문서로 바꿉니다.

```gherkin
Feature: 테스트 DC에서 opnum 목록으로 여러 함수를 막는다

  # 위치: docs/e2e-test-scenario.md
  @RPC-008/S-14 @manual @native @csharp
  Scenario Outline: 목록에 있는 함수만 막힌다
    Given RPC DLL이 주입됐고 Windows가 opnum 조건을 받는 테스트 DC에, 시험용 서비스 purplextest1을 미리 만들어 두었다
    And block uuid=SCM opnum=[12, 2], target이 <target>인 규칙 하나를 적용했다
    When 관리자가 시험 PC에서 sc.exe로 DC에 서비스 purplextest2 만들기, purplextest1 지우기, 서비스 목록 보기를 차례로 한다
    Then 만들기와 지우기는 접근 거부이고 목록 보기는 성공한다
    And purplex-agent.exe filters의 머리줄은 "<머리줄>"로 끝나고, 필터가 있으면 opnum=12 줄과 opnum=2 줄의 가중치가 모두 1이다
    Examples:
      | target | 머리줄 |
      | dll | decision=0 audit=0 |
      | platform | decision=2 audit=2 |
      | both | decision=2 audit=2 |

  # 위치: docs/e2e-test-scenario.md
  @RPC-008/S-15 @manual @native @csharp
  Scenario: 옛 DLL은 opnum 배열을 거부하고 재부팅하면 새 규칙이 적용된다
    Given 이 기능이 없는 버전에서 업그레이드했고 아직 재부팅하지 않아 옛 purplex-rpc.dll이 남은 테스트 DC
    When block uuid=SCM opnum=[12, 2]인 dll 규칙 문서를 적용한다
    Then 에이전트 상태는 warn이고 옛 DLL은 이전 규칙으로 계속 막는다
    And 서버를 재부팅한 뒤에는 상태가 running이고 원격 서비스 만들기와 지우기가 막힌다

  # 위치: docs/e2e-test-scenario.md
  @RPC-008/S-16 @manual @csharp
  Scenario: Windows는 한 규칙에서 나온 필터 512개를 받는다
    Given Windows가 opnum 조건을 받는 테스트 DC와, opnum에 1000부터 1254까지 255개와 12를 적은 platform block uuid=SCM protocol=remote 규칙 문서
    When 그 문서를 적용한다
    Then 에이전트 로그에 "Windows 내장 RPC 필터를 적용했습니다 (규칙 1개, 판정 필터 256개, 기록 필터 256개"로 시작하는 줄이 있다
    And 시험 PC에서 하는 원격 서비스 만들기는 접근 거부이고 서비스 목록 보기는 성공한다
```
