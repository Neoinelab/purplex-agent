# RPC-005 시나리오

이 문서는 Windows 내장 RPC 필터의 동작을 테스트할 수 있는 예로 적습니다. 동작 규칙은 같은 폴더의 `spec.md`에 있고, 이 문서는 그 규칙의 입력과 기대 결과를 보여 줍니다.

규칙: 시나리오마다 첫 줄 태그에 ID 하나, 검증 수준 하나, 언어를 적습니다. When은 하나만 쓰고, Then에는 확인할 수 있는 결과만 씁니다. 각 시나리오 위의 `# 위치:` 주석은 테스트를 둘 곳과 등급입니다.

- `@unit`: Core의 순수 계산을 직접 부르는 단위 테스트입니다. unit 등급이며 빌드 단계에서 돕니다.
- `@contract`: C#과 C++가 같은 예시 파일(`contracts/`)을 읽는 시험입니다. 네이티브 쪽은 이미 있는 부록 B 정규화 시험에 시나리오 표시만 더합니다(spec.md 7절). unit 등급입니다.
- `@feature`: 실제 Core와 어댑터를 조립하고, Windows 필터 엔진과 감사 정책만 가짜로 바꾼 시험입니다. unit 등급입니다.
- `@integration`: 실제 Windows 필터 엔진을 **동적 세션으로만** 쓰는 시험입니다. 관리자 권한이 필요하고, 설정 값 `platformFilters.enabled`가 `true`일 때만 돕니다. `tools/run-integration-tests.ps1`로만 돌립니다. 영구 필터를 만들지 않습니다(spec.md BR-51).
- `@manual`: 사람이 설치 전 스냅샷이 있는 테스트 DC(WS2022·WS2016)에서 실행합니다. 같은 ID의 항목을 `docs/e2e-test-scenario.md`에 둡니다. 개발 PC에서는 실행하지 않습니다.
- functional 등급은 지금 구현하지 않으므로 `@functional`이 없습니다.

표기 약속입니다.

- `REG`는 원격 레지스트리 인터페이스 UUID `338cd001-2244-31f1-aaaa-900038001003`, `EFS`는 EFSRPC 인터페이스 UUID `df1941c5-fe89-4e79-bf10-463657acf44d`, `DRS`는 AD 복제 인터페이스 UUID `e3514235-4b06-11d1-ab04-00c04fc2dcd2`입니다.
- `b3.json`은 `contracts/rules/appendix-b/b3.json`(부록 B.3 예시)이고, `b3 문서`는 `b3.canonical.json`의 바이트를 끝 줄바꿈 없이 읽은 정규화 문서입니다. `h(x)`는 바이트 `x`의 해시 글자(FNV-1a 64비트, 16자리 소문자 16진수)입니다.
- 계획과 필터를 적을 때는 `filters` 명령의 줄 형식(spec.md 4.5절)을 씁니다. 예: `allow 3 uuid=REG ip=10.0.70.5 | 원격 레지스트리 허용 - 관리 서버`. 시나리오 안의 `REG`·`EFS`·`DRS`는 위 UUID 글자로 바꿔 읽습니다.
- "b3 필터 묶음"은 b3 문서를 적용했을 때 생기는 판정 필터 3개와 기록 필터 3개입니다(spec.md 4.5절의 예).
- "Fake 필터 엔진"은 메모리로 흉내 낸 Windows 필터 엔진입니다. 공급자, 하위 계층, 필터를 기억하고 트랜잭션을 흉내 냅니다. 지정한 단계에서 지정한 오류 코드로 실패하게 할 수 있고, opnum 판별 결과를 정할 수 있으며, 세션을 연 횟수와 커밋·취소한 트랜잭션을 기록합니다.
- "Fake 감사 정책"은 감사 정책 "RPC Events"의 성공·실패 값과 읽기 실패를 테스트가 정하는 가짜입니다. 읽기와 쓰기 호출을 셉니다.
- "Fake 시계"는 테스트가 시간을 직접 옮기는 `TimeProvider`입니다.
- "안전 잠금을 통과한 호스트"는 서비스로 실행되고 계정이 SYSTEM인 것으로 꾸민 에이전트 호스트입니다.
- "다른 공급자 필터 X"는 Fake 필터 엔진(또는 실제 엔진)에 미리 넣어 둔, 공급자 GUID가 우리 것이 아닌 필터입니다.
- "파일"은 임시 폴더에 둔 `RpcPlatformFiltersPath` 파일입니다.

시나리오를 검증 수준별로 나누면 아래와 같습니다.

| 수준 | 등급 | 수 | 시나리오 |
| --- | --- | --- | --- |
| `@contract @csharp @native` | unit | 1 | S-01 |
| `@unit @csharp` | unit | 12 | S-02~S-09, S-58~S-60, S-63 |
| `@feature @csharp` | unit | 33 | S-10~S-39, S-61, S-62, S-64 |
| `@integration @csharp` | integration | 7 | S-40~S-46 |
| `@manual @csharp` | 등급 밖(사람) | 11 | S-47~S-57 |
| 합계 | | 64 | |

## 1. 정규화 문서에서 필터 계획 만들기

이 절은 에이전트가 정규화 문서를 읽어 판정 필터와 기록 필터의 순서, 가중치, 조건, 이름을 정하는 순수 계산을 확인합니다. 근거는 BR-2~12입니다. Windows를 부르지 않습니다.

```gherkin
Feature: 에이전트는 운영자의 규칙을 허용 우선이 지켜지는 Windows 필터 계획으로 바꾼다

  # 위치: Purplex.Agent.Core.Tests + purplex-rules-tests(부록 B 정규화 시험에 표시) / 등급: unit
  @RPC-005/S-01 @contract @csharp @native
  Scenario: 부록 B.3의 정규화 문서로 판정 필터 3개와 기록 필터 3개를 계획한다
    Given purplex-rules가 b3.json을 정규화한 결과가 b3.canonical.json과 바이트까지 같다
    And Windows가 opnum 조건을 받는다
    When 에이전트가 b3 문서로 필터 계획을 만든다
    Then 판정 필터는 순서대로 "allow 3 uuid=REG ip=10.0.70.5 | 원격 레지스트리 허용 - 관리 서버", "block 2 uuid=EFS protocol=remote | EFSRPC 원격 호출 차단", "block 1 uuid=REG protocol=ncacn_ip_tcp | 원격 레지스트리 차단 - TCP"이다
    And 기록 필터는 순서대로 "audit 3 uuid=REG ip=10.0.70.5", "audit 2 uuid=EFS protocol=remote", "audit 1 uuid=REG protocol=ncacn_ip_tcp"이고 이름은 판정 필터와 같다
    And 만들지 않은 규칙은 없다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-005/S-02 @unit @csharp
  Scenario: allow 규칙을 파일 순서대로 먼저, block 규칙을 파일 순서대로 다음에 두고 가중치를 n부터 매긴다
    Given 규칙이 (0) block "A" uuid=EFS, (1) allow "B" uuid=REG ip=10.0.70.5, (2) block "C" uuid=REG, (3) allow "D" uuid=REG ip=10.0.70.6 순서인 정규화 문서
    When 에이전트가 필터 계획을 만든다
    Then 판정 필터의 이름과 가중치는 순서대로 B 4, D 3, A 2, C 1이다
    And B와 D의 동작은 allow, A와 C의 동작은 block이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-005/S-03 @unit @csharp
  Scenario Outline: 규칙 조건을 Windows 조건으로 옮긴다
    Given match가 <match>인 block 규칙 하나뿐인 정규화 문서
    And Windows가 opnum 조건을 받는다
    When 에이전트가 필터 계획을 만든다
    Then 판정 필터 하나의 Windows 조건은 <conditions>이다

    Examples:
      | match                                          | conditions                                                                        |
      | {"uuid":"REG"}                                 | 인터페이스 UUID 같음 REG                                                          |
      | {"uuid":"DRS","opnum":3}                       | 인터페이스 UUID 같음 DRS, 함수 번호 같음 3                                        |
      | {"uuid":"REG","ip":"10.0.70.5"}                | 인터페이스 UUID 같음 REG, 원격 IPv4 주소 같음 10.0.70.5                            |
      | {"uuid":"REG","ip":"10.0.0.0/24"}              | 인터페이스 UUID 같음 REG, 원격 IPv4 주소가 10.0.0.0 마스크 255.255.255.0 범위 안 |
      | {"uuid":"REG","ip":"2001:db8::1"}              | 인터페이스 UUID 같음 REG, 원격 IPv6 주소 같음 2001:db8::1                          |
      | {"uuid":"REG","ip":"2001:db8::/32"}            | 인터페이스 UUID 같음 REG, 원격 IPv6 주소가 2001:db8::/32 범위 안                  |
      | {"uuid":"REG","protocol":"ncacn_ip_tcp"}       | 인터페이스 UUID 같음 REG, 프로토콜 같음 TCP                                        |
      | {"uuid":"REG","protocol":"ncacn_np"}           | 인터페이스 UUID 같음 REG, 프로토콜 같음 named pipe                                 |
      | {"uuid":"REG","protocol":"ncacn_http"}         | 인터페이스 UUID 같음 REG, 프로토콜 같음 HTTP                                       |
      | {"uuid":"REG","protocol":"ncalrpc"}            | 인터페이스 UUID 같음 REG, 프로토콜 같음 로컬 RPC                                   |
      | {"uuid":"EFS","protocol":"remote"}             | 인터페이스 UUID 같음 EFS, 프로토콜 같지 않음 로컬 RPC                              |
      | {"uuid":"REG","sid":"S-1-5-32-544"}            | 인터페이스 UUID 같음 REG, 원격 사용자 토큰이 O:SYG:SYD:(A;;CC;;;S-1-5-32-544)의 권한 0x1을 얻음 |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-005/S-04 @unit @csharp
  Scenario: audit이 참인 규칙만 같은 조건과 가중치의 기록 필터를 감사 하위 계층에 둔다
    Given (0) allow "B" uuid=REG ip=10.0.70.5 audit false, (1) block "A" uuid=EFS protocol=remote audit true인 정규화 문서
    When 에이전트가 필터 계획을 만든다
    Then 판정 필터는 "allow 2 uuid=REG ip=10.0.70.5 | B", "block 1 uuid=EFS protocol=remote | A"이고 둘 다 우리 하위 계층에 있다
    And 기록 필터는 "audit 1 uuid=EFS protocol=remote | A" 하나이고 RPC 감사 하위 계층에 있으며 동작은 허용, raw context는 1이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-005/S-05 @unit @csharp
  Scenario: Windows가 opnum 조건을 받지 않으면 opnum 규칙만 빼고 가중치를 빈틈없이 다시 매긴다
    Given (0) allow "관리 허용" uuid=REG ip=10.0.70.5, (1) block "DCSync 차단" uuid=DRS opnum=3, (2) block "EFS 차단" uuid=EFS protocol=remote인 정규화 문서(모두 audit true)
    And Windows가 opnum 조건을 받지 않는다
    When 에이전트가 필터 계획을 만든다
    Then 판정 필터는 "allow 2 uuid=REG ip=10.0.70.5 | 관리 허용", "block 1 uuid=EFS protocol=remote | EFS 차단" 두 개이다
    And 기록 필터는 "관리 허용"과 "EFS 차단"의 두 개이고 "DCSync 차단"의 기록 필터는 없다
    And 만들지 않은 규칙은 "DCSync 차단"(rules[1], 이유 opnum) 하나이다
    And 어느 필터에도 opnum을 뗀 "uuid=DRS" 조건이 없다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-005/S-06 @unit @csharp
  Scenario: Windows가 opnum 조건을 받으면 opnum 규칙을 그대로 만든다
    Given S-05와 같은 정규화 문서
    And Windows가 opnum 조건을 받는다
    When 에이전트가 필터 계획을 만든다
    Then 판정 필터는 "allow 3 uuid=REG ip=10.0.70.5 | 관리 허용", "block 2 uuid=DRS opnum=3 | DCSync 차단", "block 1 uuid=EFS protocol=remote | EFS 차단"이다
    And 만들지 않은 규칙은 없다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-005/S-07 @unit @csharp
  Scenario: 조건 없는 block 규칙은 필터로 만들지 않는다
    Given (0) block "EFS 차단" uuid=EFS protocol=remote, (1) match가 없는 block "기본 차단"인 정규화 문서(모두 audit true)
    When 에이전트가 필터 계획을 만든다
    Then 판정 필터는 "block 1 uuid=EFS protocol=remote | EFS 차단" 하나이고 기록 필터도 "EFS 차단"의 하나뿐이다
    And 만들지 않은 규칙은 "기본 차단"(rules[1], 이유 조건 없음) 하나이다
    And 조건이 하나도 없는 필터는 계획에 없다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-005/S-08 @unit @csharp
  Scenario: 같은 문서와 같은 판별 결과로 만든 계획은 늘 같다
    Given b3 문서와 "opnum 조건을 받음"
    When 에이전트가 필터 계획을 두 번 만든다
    Then 두 계획의 판정 필터·기록 필터의 순서, 가중치, 동작, 조건, 이름, 규칙 위치가 모두 같다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-005/S-09 @unit @csharp
  Scenario: 필터의 표시 이름과 설명과 공급자가 정해진 대로다
    Given b3 문서
    When 에이전트가 필터 계획을 만든다
    Then "EFSRPC 원격 호출 차단"의 판정 필터 표시 이름은 "Purplex RPC rule: EFSRPC 원격 호출 차단", 기록 필터 표시 이름은 "Purplex RPC audit: EFSRPC 원격 호출 차단"이다
    And 두 필터의 설명은 "rules[0]"이다
    And 모든 필터의 공급자는 4.2절의 운영 공급자 GUID이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-005/S-58 @unit @csharp
  Scenario Outline: 정규화 문서의 모양이 기대와 다르면 계획을 만들지 않고 위치를 알린다
    Given b3 문서에서 <위치>의 값을 <값>으로 바꾼 바이트
    When 에이전트가 정규화 문서를 읽어 필터 계획을 만들려 한다
    Then 계획은 만들어지지 않는다
    And 오류는 "정규화 문서를 읽지 못했습니다 (<위치>)"이다

    Examples:
      | 위치                  | 값       |
      | rules[0].action       | "deny"   |
      | rules[1].audit        | "yes"    |
      | rules[2].match.opnum  | "3"      |

  # 위치: Purplex.Agent.Core.Tests (Infrastructure 조건 변환, Windows를 부르지 않음) / 등급: unit
  @RPC-005/S-59 @unit @csharp
  Scenario Outline: Windows 조건으로 옮긴 값을 거꾸로 읽으면 원래 조건이 나온다
    Given 조건 <조건>
    When 에이전트가 이 조건을 Windows 조건 값으로 옮긴 뒤 다시 읽는다
    Then 읽은 결과는 "<조건>"이다

    Examples:
      | 조건                                              |
      | uuid=df1941c5-fe89-4e79-bf10-463657acf44d         |
      | opnum=3                                           |
      | ip=10.0.70.5                                      |
      | ip=10.0.0.0/24                                    |
      | ip=2001:db8::1                                    |
      | ip=2001:db8::/32                                  |
      | protocol=ncacn_np                                 |
      | protocol=remote                                   |
      | sid=S-1-5-32-544                                  |

  # 위치: Purplex.Agent.Core.Tests (Infrastructure 구조체, Windows를 부르지 않음) / 등급: unit
  @RPC-005/S-60 @unit @csharp
  Scenario Outline: Windows 필터 엔진에 넘기는 구조체의 크기와 위치가 Windows SDK(x64)와 같다
    Given 64비트 프로세스
    When 테스트가 구조체 <구조체>의 크기와 필드 위치를 잰다
    Then 크기는 <크기>바이트이고 필드 위치는 <위치>이다

    Examples:
      | 구조체                    | 크기 | 위치                                           |
      | FWP_CONDITION_VALUE0      | 16   | type 0, 값 8                                    |
      | FWPM_FILTER_CONDITION0    | 40   | fieldKey 0, matchType 16, conditionValue 24     |
      | FWPM_FILTER0              | 200  | SDK 헤더의 필드 위치와 같음                     |
      | FWPM_FILTER_ENUM_TEMPLATE0 | 72  | SDK 헤더의 필드 위치와 같음(0/8/24/28/32/40/48/56/64) |
```

## 2. 파일 상태에 따른 결과

이 절은 파일이 정상, 없음, 빈 규칙, 읽기 실패, 검증 실패일 때와 Windows 처리가 실패할 때 에이전트가 무엇을 하고 어떤 로그와 상태 사유를 남기는지 확인합니다. 근거는 BR-15, BR-21, BR-22, BR-39~42입니다. 모두 보호 모드 `Both`, 안전 잠금을 통과한 호스트, Fake 필터 엔진으로 시험합니다.

```gherkin
Feature: 에이전트는 운영자의 뜻이 분명할 때만 Windows 필터를 바꾼다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @RPC-005/S-10 @feature @csharp
  Scenario: 정상 파일로 시작하면 계획을 한 트랜잭션으로 적용하고 사유를 끈다
    Given 우리 필터가 없고 다른 공급자 필터 X가 있는 Fake 필터 엔진
    And 내용이 b3.json인 파일
    When 에이전트 호스트가 시작한다
    Then Fake 필터 엔진에 커밋된 트랜잭션이 하나 있고 우리 필터는 b3 필터 묶음과 같다
    And 우리 공급자와 우리 하위 계층이 영구로 있고 다른 공급자 필터 X는 그대로다
    And 정보 로그 "Windows 내장 RPC 필터를 적용했습니다 (규칙 3개, 판정 필터 3개, 기록 필터 3개, 해시 h(b3 문서))"가 남는다
    And 내장 필터 상태 사유는 꺼져 있다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @RPC-005/S-11 @feature @csharp
  Scenario: 운영 중에 파일을 지우면 우리 필터만 지우고 공급자와 하위 계층은 남긴다
    Given b3 필터 묶음과 다른 공급자 필터 X가 있는 Fake 필터 엔진에서 돌고 있는 에이전트
    When 운영자가 파일을 지우고 Fake 시계로 마지막 알림에서 500ms가 지난다
    Then 우리 필터는 0개이고 우리 공급자와 우리 하위 계층은 남아 있다
    And 다른 공급자 필터 X는 그대로다
    And 정보 로그 "Windows 내장 RPC 필터를 모두 지웠습니다 (파일 없음, 판정 필터 3개, 기록 필터 3개)"가 남고 상태 사유는 꺼져 있다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @RPC-005/S-12 @feature @csharp
  Scenario: rules가 빈 목록인 파일로 시작하면 우리 필터를 지운다
    Given b3 필터 묶음이 있는 Fake 필터 엔진
    And 내용이 {"apiVersion":"purplex/v1","kind":"RpcPlatformFilterSet","rules":[]}인 파일
    When 에이전트 호스트가 시작한다
    Then 우리 필터는 0개이다
    And 정보 로그 "Windows 내장 RPC 필터를 모두 지웠습니다 (규칙 없음, 판정 필터 3개, 기록 필터 3개)"가 남고 상태 사유는 꺼져 있다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @RPC-005/S-13 @feature @csharp
  Scenario: 검증에 실패한 파일은 Windows를 건드리지 않고 이전 필터를 그대로 둔다
    Given b3 필터 묶음이 있는 Fake 필터 엔진에서 돌고 있는 에이전트
    When 운영자가 첫 규칙의 protocol을 "tcp"로 바꿔 저장하고 마지막 알림에서 500ms가 지난다
    Then Fake 필터 엔진의 세션은 열리지 않았고 우리 필터는 b3 필터 묶음 그대로다
    And 경고 로그 "Windows 내장 RPC 필터 파일이 올바르지 않아 이전 필터를 유지합니다: rules[0].match.protocol: ncacn_ip_tcp, ncacn_np, ncacn_http, ncalrpc, remote 중 하나여야 합니다 (tcp)"가 남는다
    And 상태 사유는 "RPC platform filters not applied: 파일이 올바르지 않아 이전 필터를 유지합니다 (rules[0].match.protocol: ncacn_ip_tcp, ncacn_np, ncacn_http, ncalrpc, remote 중 하나여야 합니다 (tcp))"이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @RPC-005/S-14 @feature @csharp
  Scenario: 읽을 수 없는 파일은 Windows를 건드리지 않고 이전 필터를 그대로 둔다
    Given b3 필터 묶음이 있는 Fake 필터 엔진
    And 다른 핸들이 공유 없이 열어 잠근 파일
    When 에이전트 호스트가 시작한다
    Then Fake 필터 엔진의 세션은 열리지 않았고 우리 필터는 b3 필터 묶음 그대로다
    And "Windows 내장 RPC 필터 파일을 읽지 못해 이전 필터를 유지합니다: "로 시작하는 경고 로그가 남는다
    And 상태 사유는 "RPC platform filters not applied: 파일을 읽지 못해 이전 필터를 유지합니다"이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @RPC-005/S-15 @feature @csharp
  Scenario: Windows가 필터 추가를 거부하면 트랜잭션을 취소해 이전 필터를 그대로 둔다
    Given b3 필터 묶음이 있고 "필터 추가" 단계의 두 번째 호출에서 오류 0x80320002로 실패하는 Fake 필터 엔진에서 돌고 있는 에이전트
    When 운영자가 EFSRPC 규칙 하나만 남긴 파일을 저장하고 마지막 알림에서 500ms가 지난다
    Then Fake 필터 엔진의 트랜잭션은 취소되었고 커밋된 것이 없으며 우리 필터는 b3 필터 묶음 그대로다
    And 오류 로그 "Windows 내장 RPC 필터를 적용하지 못해 이전 필터를 유지합니다 (필터 추가, 오류 0x80320002)"가 남는다
    And 상태 사유는 "RPC platform filters not applied: Windows 필터 등록에 실패해 이전 필터를 유지합니다 (오류 0x80320002)"이다
    And 에이전트 호스트는 계속 돌고 있다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @RPC-005/S-16 @feature @csharp
  Scenario: opnum 규칙을 빼고 적용하면 경고와 일부 적용 사유를 남긴다
    Given opnum 판별 결과가 "받지 않음"인 Fake 필터 엔진
    And S-05와 같은 규칙 세 개의 파일
    When 에이전트 호스트가 시작한다
    Then 우리 판정 필터는 2개, 기록 필터는 2개이다
    And 경고 로그 "Windows가 opnum 조건을 받지 않아 규칙을 만들지 않았습니다: DCSync 차단"이 남는다
    And 정보 로그 "Windows 내장 RPC 필터를 적용했습니다 (규칙 3개, 판정 필터 2개, 기록 필터 2개, 해시 <그 문서의 해시>)"가 남는다
    And 상태 사유는 "RPC platform filters partially applied: 규칙 1개를 만들지 않았습니다 (DCSync 차단)"이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @RPC-005/S-17 @feature @csharp
  Scenario: 깨진 파일을 고쳐 적용에 성공하면 상태 사유가 꺼진다
    Given 검증 실패로 "RPC platform filters not applied: 파일이 올바르지 않아 이전 필터를 유지합니다 (…)" 사유가 켜진 에이전트
    When 운영자가 내용을 b3.json으로 고쳐 저장하고 마지막 알림에서 500ms가 지난다
    Then 우리 필터는 b3 필터 묶음과 같다
    And 내장 필터 상태 사유는 꺼져 있다
    And LDAP·RPC 규칙의 상태 사유는 바뀌지 않았다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @RPC-005/S-18 @feature @csharp
  Scenario: 만들지 않은 규칙이 다섯 개를 넘으면 사유에는 다섯 개만 적고 나머지 수를 붙인다
    Given opnum 판별 결과가 "받지 않음"인 Fake 필터 엔진
    And 이름이 r1, r2, r3, r4, r5, r6이고 모두 opnum 조건이 있는 block 규칙 여섯 개와 EFSRPC 차단 규칙 하나가 있는 파일
    When 에이전트 호스트가 시작한다
    Then 상태 사유는 "RPC platform filters partially applied: 규칙 6개를 만들지 않았습니다 (r1, r2, r3, r4, r5 (+1 more))"이다
    And L2 경고 로그는 r1부터 r6까지 규칙마다 한 줄씩 여섯 줄이다
```

## 3. 언제 적용하는가와 보호 모드

이 절은 서비스 시작 때와 파일 변경 때의 처리, 같은 바이트 건너뛰기, 실패 뒤 다시 시도, 시작 처리와 변경 처리가 겹치지 않음, 보호 모드와 안전 잠금에 따른 동작을 확인합니다. 근거는 BR-23~34입니다.

```gherkin
Feature: 에이전트는 시작 때와 파일이 바뀔 때만 Windows 필터를 다시 맞춘다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @RPC-005/S-19 @feature @csharp
  Scenario: 같은 파일의 필터가 이미 있어도 서비스 시작 때 다시 적용한다
    Given b3 필터 묶음이 이미 있는 Fake 필터 엔진
    And 내용이 b3.json인 파일
    When 에이전트 호스트가 시작한다
    Then Fake 필터 엔진에 커밋된 트랜잭션이 하나 있고 그 안에서 이전 우리 필터 6개를 지우고 새 필터 6개를 더했다
    And 새 필터 6개의 필터 키는 이전 필터의 키와 모두 다르다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @RPC-005/S-20 @feature @csharp
  Scenario: 파일이 바뀌면 마지막 알림에서 500ms 뒤에 한 번만 다시 적용한다
    Given b3 필터 묶음으로 시작한 에이전트와 Fake 시계
    When 운영자가 EFSRPC 규칙 하나만 남긴 파일을 저장해 변경 알림이 100ms 간격으로 세 번 오고, 마지막 알림에서 500ms가 지난다
    Then 시작 뒤 커밋된 트랜잭션은 하나이다
    And 우리 판정 필터는 "block 1 uuid=EFS protocol=remote | EFSRPC 원격 호출 차단" 하나이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @RPC-005/S-21 @feature @csharp
  Scenario: 마지막으로 처리에 성공한 바이트와 같은 파일은 건너뛴다
    Given b3.json으로 적용에 성공한 에이전트
    When 운영자가 같은 바이트로 파일을 다시 저장하고 마지막 알림에서 500ms가 지난다
    Then 시작 뒤 Fake 필터 엔진의 세션은 열리지 않았다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @RPC-005/S-22 @feature @csharp
  Scenario: Windows 적용이 실패한 뒤 같은 내용을 다시 저장하면 다시 시도한다
    Given 파일 변경 적용이 "커밋" 단계에서 오류 0x80320002로 한 번 실패해 R3 사유가 켜진 에이전트
    And 그 뒤로는 실패하지 않는 Fake 필터 엔진
    When 운영자가 같은 바이트로 파일을 다시 저장하고 마지막 알림에서 500ms가 지난다
    Then Fake 필터 엔진에 새로 커밋된 트랜잭션이 하나 있고 우리 필터는 그 파일의 계획과 같다
    And 내장 필터 상태 사유는 꺼져 있다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @RPC-005/S-23 @feature @csharp
  Scenario: 파일 없음으로 지운 뒤 같은 내용의 파일을 다시 두면 다시 적용한다
    Given b3.json으로 적용한 뒤 파일이 지워져 우리 필터가 0개가 된 에이전트
    When 운영자가 b3.json과 같은 바이트의 파일을 다시 두고 마지막 알림에서 500ms가 지난다
    Then 우리 필터는 b3 필터 묶음과 같다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @RPC-005/S-24 @feature @csharp
  Scenario: 시작 때 처리 중에 파일이 바뀌면 시작 처리가 끝난 뒤 하나씩 처리한다
    Given 시작 때 트랜잭션을 테스트가 풀어 줄 때까지 커밋하지 않고 멈춰 있는 Fake 필터 엔진
    And 시작 때 처리가 멈춰 있는 동안 운영자가 EFSRPC 규칙 하나만 남긴 파일을 저장해 변경 알림이 오고 500ms가 지난 상태
    When 테스트가 시작 때 트랜잭션을 풀어 준다
    Then Fake 필터 엔진의 두 트랜잭션은 겹치지 않았고 두 번째 트랜잭션은 첫 번째가 커밋된 뒤에 시작되었다
    And 마지막 우리 판정 필터는 "block 1 uuid=EFS protocol=remote | EFSRPC 원격 호출 차단" 하나이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @RPC-005/S-25 @feature @csharp
  Scenario: Ldap 모드로 시작하면 우리 필터를 지우고 파일을 감시하지 않는다
    Given b3 필터 묶음이 있는 Fake 필터 엔진과 내용이 b3.json인 파일
    And 보호 모드 Ldap, 안전 잠금을 통과한 호스트
    When 에이전트 호스트가 시작하고 그 뒤 운영자가 파일을 바꿔 저장하고 500ms가 지난다
    Then 우리 필터는 0개이고 우리 공급자와 우리 하위 계층은 남아 있다
    And 정보 로그 "Windows 내장 RPC 필터를 모두 지웠습니다 (보호 모드 Ldap, 판정 필터 3개, 기록 필터 3개)"가 남는다
    And 시작 때 지우기 뒤로 Fake 필터 엔진의 세션은 열리지 않았다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @RPC-005/S-26 @feature @csharp
  Scenario Outline: 안전 잠금을 통과하지 못하면 Windows 필터 엔진을 열지 않는다
    Given b3 필터 묶음이 있는 Fake 필터 엔진과 내용이 b3.json인 파일
    And 보호 모드 <mode>, 서비스 실행 <service>, 계정 <account>인 호스트
    When 에이전트 호스트가 시작한다
    Then Fake 필터 엔진의 세션은 한 번도 열리지 않았고 우리 필터는 b3 필터 묶음 그대로다
    And Fake 감사 정책은 한 번도 읽히지 않았다

    Examples:
      | mode | service | account       |
      | Both | 아님    | SYSTEM        |
      | Both | 맞음    | Administrator |
      | Ldap | 아님    | SYSTEM        |
      | Ldap | 맞음    | Administrator |
      | Rpc  | 아님    | SYSTEM        |
      | Rpc  | 맞음    | Administrator |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  # 호스트 조립(AgentHostFactory)을 거쳐 시작해야 합니다. 호스트가 Rpc 모드에서 내장 필터를 조립하는지까지 보려는 것입니다.
  @RPC-005/S-27 @feature @csharp
  Scenario: Rpc 모드로 시작하면 RPC 안전 잠금을 통과한 뒤 적용하고 파일을 감시한다
    Given 우리 필터가 없는 Fake 필터 엔진과 내용이 b3.json인 파일
    And 보호 모드 Rpc, 서비스로 실행, 계정 SYSTEM인 호스트
    When 에이전트 호스트가 시작하고 시작 처리가 끝난 뒤 운영자가 EFSRPC 규칙 하나만 남긴 파일을 저장하고 500ms가 지난다
    Then 시작 처리 뒤 우리 필터는 b3 필터 묶음과 같았다
    And 마지막 우리 판정 필터는 "block 1 uuid=EFS protocol=remote | EFSRPC 원격 호출 차단" 하나이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @RPC-005/S-28 @feature @csharp
  Scenario: 서비스가 멈출 때 우리 필터를 지우지 않는다
    Given b3 필터 묶음으로 적용을 마친 에이전트 호스트
    When 에이전트 호스트가 정상 종료한다
    Then 종료 중에 Fake 필터 엔진의 세션은 열리지 않았고 우리 필터는 b3 필터 묶음 그대로다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  # 호스트 조립(AgentHostFactory)을 거쳐 시작한 호스트로 시험합니다. 멈추는 순서는 호스트가 서비스를 멈추는 순서로 정해지기 때문입니다.
  @RPC-005/S-64 @feature @csharp
  Scenario: 서비스가 멈출 때 보호 경로를 먼저 멈추고 내장 필터는 남은 시간만 기다린다
    Given 시작 처리의 트랜잭션을 테스트가 풀어 줄 때까지 커밋하지 않고 멈춰 있는 Fake 필터 엔진
    And 보호 모드 Both, 서비스로 실행, 계정 SYSTEM인 호스트가 시작해 내장 필터 시작 처리가 커밋에서 멈춘 상태
    When 호스트에 멈추라고 요청한다
    Then 내장 필터의 트랜잭션이 아직 풀리지 않은 동안 RPC·LDAP 파이프 서버, 주기 처리, 공용 consumer가 모두 멈춘다
    And 그 뒤 테스트가 트랜잭션을 풀면 호스트 멈춤이 예외 없이 끝나고 우리 필터는 지워지지 않았다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @RPC-005/S-29 @feature @csharp
  Scenario: 시작 때 Windows 적용이 실패해도 다른 시작 단계는 진행된다
    Given "엔진 열기" 단계에서 오류 0x000006D9로 실패하는 Fake 필터 엔진과 내용이 b3.json인 파일
    And 보호 모드 Both이고 LDAP 보호 시작 단계를 기록하는 Fake 포트를 쓴 호스트
    When 에이전트 호스트가 시작한다
    Then 오류 로그 "Windows 내장 RPC 필터를 적용하지 못해 이전 필터를 유지합니다 (엔진 열기, 오류 0x000006D9)"가 남는다
    And LDAP 보호 시작 단계가 불렸고 내장 필터 파일 감시도 시작되었다
    And 에이전트 호스트는 계속 돌고 있다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @RPC-005/S-61 @feature @csharp
  Scenario: opnum 판별이 "받지 않음"이 아닌 오류로 실패하면 이전 필터를 두고 다음에 다시 판별한다
    Given b3 필터 묶음이 적용된 Fake 필터 엔진과, opnum 판별이 오류 0x80070005로 실패하도록 정한 Fake 필터 엔진 설정
    And 내용이 b3.json과 다른 파일
    When 에이전트가 파일을 처리한다
    Then 우리 필터는 b3 필터 묶음 그대로다
    And 로그에 "Windows 내장 RPC 필터를 적용하지 못해 이전 필터를 유지합니다 (opnum 판별, 오류 0x80070005)"가 있고 상태 사유는 R3이다
    And 판별 실패를 풀고 파일을 다시 저장하면 에이전트는 opnum 판별을 다시 한다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @RPC-005/S-62 @feature @csharp
  Scenario: 시작 때 처리가 끝나지 않아도 서비스 시작은 끝난다
    Given 커밋에서 멈추도록 정한 Fake 필터 엔진과 내용이 b3.json인 파일을 둔, 안전 잠금을 통과한 Both 모드 호스트
    When 에이전트 호스트가 시작한다
    Then 호스트 시작은 커밋이 풀리기 전에 끝난다
    And 커밋을 풀면 우리 필터는 b3 필터 묶음과 같다
```

## 4. 감사 정책

이 절은 에이전트가 감사 정책을 바꾸지 않고, 기록 필터가 있을 때만 읽어 꺼져 있으면 경고하는지 확인합니다. 근거는 BR-35~38입니다.

```gherkin
Feature: 에이전트는 감사 정책을 읽기만 하고 꺼져 있으면 알려 준다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @RPC-005/S-30 @feature @csharp
  Scenario: 기록 필터가 있는데 RPC Events 감사가 꺼져 있으면 경고만 남긴다
    Given 성공·실패 감사가 모두 꺼진 Fake 감사 정책
    And 우리 필터가 없는 Fake 필터 엔진과 내용이 b3.json인 파일
    When 에이전트 호스트가 시작한다
    Then 경고 로그 "감사 정책 RPC Events가 꺼져 있어 Windows 내장 RPC 필터의 기록이 보안 로그에 남지 않습니다"가 한 줄 남는다
    And Fake 감사 정책의 읽기는 1회, 쓰기는 0회이다
    And 우리 필터는 b3 필터 묶음과 같고 내장 필터 상태 사유는 꺼져 있다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @RPC-005/S-31 @feature @csharp
  Scenario: 기록 필터가 없으면 감사 정책을 읽지 않는다
    Given 성공·실패 감사가 모두 꺼진 Fake 감사 정책
    And 규칙이 모두 audit false인 파일
    When 에이전트 호스트가 시작한다
    Then Fake 감사 정책의 읽기와 쓰기는 모두 0회이다
    And L9 경고 로그는 없다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @RPC-005/S-32 @feature @csharp
  Scenario: 감사 정책을 읽지 못해도 적용 결과는 그대로다
    Given 읽기가 오류 0x00000522로 실패하는 Fake 감사 정책
    And 우리 필터가 없는 Fake 필터 엔진과 내용이 b3.json인 파일
    When 에이전트 호스트가 시작한다
    Then 정보 로그 "감사 정책 RPC Events를 읽지 못했습니다 (오류 0x00000522)"가 남는다
    And 우리 필터는 b3 필터 묶음과 같고 내장 필터 상태 사유는 꺼져 있다
```

## 5. 운영 명령

이 절은 `filters`와 `filters remove`의 출력, 종료 코드, 권한 오류, 잘못된 인수, 도움말을 확인합니다. 근거는 BR-44~49와 4.5절입니다. 명령은 Fake 필터 엔진을 넣은 명령 실행기로 시험합니다.

```gherkin
Feature: 운영자는 명령으로 우리 필터를 보고 모두 지울 수 있다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @RPC-005/S-33 @feature @csharp
  Scenario: filters는 Windows에 있는 우리 필터만 정해진 형식으로 출력한다
    Given b3 필터 묶음과 다른 공급자 필터 X가 있는 Fake 필터 엔진
    And 설정 파일과 로그 폴더가 없는 실행 폴더
    When 운영자가 "purplex-agent filters"를 실행한다
    Then 표준 출력은 spec.md 4.5절 예의 일곱 줄과 같다
    And 다른 공급자 필터 X는 출력에 없다
    And 종료 코드는 0이고 설정 파일을 읽지 않았으며 로그 파일을 만들지 않았다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @RPC-005/S-34 @feature @csharp
  Scenario: 우리 객체가 하나도 없으면 머리줄만 출력한다
    Given 다른 공급자 필터 X만 있는 Fake 필터 엔진
    When 운영자가 "purplex-agent filters"를 실행한다
    Then 표준 출력은 "filters: provider=no sublayer=no decision=0 audit=0" 한 줄이다
    And 종료 코드는 0이다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @RPC-005/S-35 @feature @csharp
  Scenario Outline: 권한이 없으면 표준 오류에 관리자 권한 안내를 쓰고 종료 코드 4로 끝낸다
    Given "필터 읽기" 단계에서 오류 <code>로 실패하는 Fake 필터 엔진
    When 운영자가 "purplex-agent filters"를 실행한다
    Then 표준 오류는 "Windows 필터 엔진을 쓸 권한이 없습니다. 관리자 권한으로 실행하세요 (오류 <code>)"이다
    And 표준 출력은 비어 있고 종료 코드는 4이다

    Examples:
      | code       |
      | 0x00000005 |
      | 0x80070005 |

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @RPC-005/S-36 @feature @csharp
  Scenario: filters remove는 우리 필터와 하위 계층과 공급자를 한 트랜잭션으로 지운다
    Given b3 필터 묶음, 우리 하위 계층, 우리 공급자, 다른 공급자 필터 X가 있는 Fake 필터 엔진
    When 운영자가 "purplex-agent filters remove"를 실행한다
    Then 표준 출력은 "filters-removed: decision=3 audit=3 sublayer=yes provider=yes" 한 줄이고 종료 코드는 0이다
    And Fake 필터 엔진에 커밋된 트랜잭션은 하나이고, 우리 필터·하위 계층·공급자는 없고, 다른 공급자 필터 X는 그대로다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @RPC-005/S-37 @feature @csharp
  Scenario: filters remove가 실패하면 아무것도 지우지 않고 종료 코드 4로 끝낸다
    Given b3 필터 묶음이 있고 "커밋" 단계에서 오류 0x80320002로 실패하는 Fake 필터 엔진
    When 운영자가 "purplex-agent filters remove"를 실행한다
    Then 표준 오류는 "Windows 필터 엔진 오류: 커밋 (오류 0x80320002)"이고 표준 출력은 비어 있다
    And 종료 코드는 4이고 우리 필터는 b3 필터 묶음 그대로다

  # 위치: Purplex.Agent.Service.Tests/Features / 등급: unit
  @RPC-005/S-38 @feature @csharp
  Scenario Outline: filters 뒤의 인수가 잘못되면 도움말과 함께 종료 코드 2로 끝낸다
    Given b3 필터 묶음이 있는 Fake 필터 엔진
    When 운영자가 "<command>"를 실행한다
    Then 표준 오류에 도움말이 있고 종료 코드는 2이다
    And Fake 필터 엔진의 세션은 열리지 않았다

    Examples:
      | command                               |
      | purplex-agent filters clear           |
      | purplex-agent filters remove now      |
      | purplex-agent filters --all           |

  # 위치: Purplex.Agent.Service.Tests / 등급: unit
  @RPC-005/S-39 @feature @csharp
  Scenario: 도움말에 두 명령이 정해진 줄로 있다
    Given 에이전트 실행 파일
    When 운영자가 "purplex-agent --help"를 실행한다
    Then 표준 출력에 "        purplex-agent filters [remove]" 줄이 "        purplex-agent injection" 줄 바로 다음에 있다
    And "  filters         이 에이전트가 만든 Windows 내장 RPC 필터를 출력합니다 (성공 0, 필터 엔진 오류 4)"와 "  filters remove  이 에이전트가 만든 Windows 내장 RPC 필터를 모두 지웁니다 (성공 0, 필터 엔진 오류 4)" 줄이 injection 설명 줄 바로 다음에 차례로 있다
```

## 6. 실제 Windows 필터 엔진(동적 세션)

이 절은 Infrastructure 어댑터가 실제 Windows 필터 엔진에서 한 트랜잭션 적용, 다시 적용, 실패 되돌림, 우리 것만 지우기, opnum 판별, 되읽기를 맞게 하는지 확인합니다. 근거는 BR-14~20, BR-36, BR-51, BR-52입니다. 모든 시험은 동적 세션, 시험마다 새로 만든 공급자·하위 계층 GUID, 설정 값 `platformFilters.unusedInterfaceUuid`의 인터페이스 UUID(아래 `TEST`)만 씁니다. 시험이 끝나 세션을 닫으면 Windows가 객체를 모두 지웁니다.

```gherkin
Feature: 어댑터는 실제 Windows 필터 엔진에서 우리 객체만 한 번에 바꾼다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @RPC-005/S-40 @integration @csharp
  Scenario: 계획을 한 트랜잭션으로 적용하면 공급자·하위 계층·필터가 함께 생긴다
    Given 관리자 권한과 platformFilters.enabled = true
    And 판정 필터 "allow 2 uuid=TEST ip=10.0.70.5 | t-allow", "block 1 uuid=TEST protocol=remote | t-block"과 기록 필터 "audit 1 uuid=TEST protocol=remote | t-block"의 계획
    When 어댑터가 동적 방식으로 계획을 적용한다
    Then 같은 세션에서 시험 공급자 GUID로 열거한 필터는 판정 2개와 기록 1개이고 가중치, 동작, 조건, 표시 이름이 계획과 같다
    And 시험 공급자와 시험 하위 계층이 있고 어느 객체에도 영구 표시가 없다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @RPC-005/S-41 @integration @csharp
  Scenario: 다시 적용하면 이전 우리 필터는 모두 바뀌고 다른 공급자의 필터는 그대로다
    Given S-40의 계획을 적용한 세션
    And 같은 세션에서 두 번째 시험 공급자 GUID로 만든 다른 공급자 필터 X(uuid=TEST)
    When 어댑터가 판정 필터 "block 1 uuid=TEST protocol=ncacn_np | t-np" 하나인 계획을 적용한다
    Then 시험 공급자의 필터는 "block 1 uuid=TEST protocol=ncacn_np | t-np" 하나이다
    And 다른 공급자 필터 X는 키와 내용이 그대로다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @RPC-005/S-42 @integration @csharp
  Scenario: 트랜잭션 도중 Windows가 필터를 거부하면 이전 필터가 그대로 남는다
    Given S-40의 계획을 적용한 세션
    When 어댑터가 정상 필터 2개 뒤에 Windows가 받지 않는 시험 전용 필터 하나(존재하지 않는 하위 계층 GUID를 가리킴)를 섞은 묶음을 적용한다
    Then 어댑터는 "필터 추가" 단계와 0이 아닌 오류 코드로 실패를 돌려준다
    And 시험 공급자의 필터는 S-40의 3개 그대로이고 정상 필터 2개는 하나도 남지 않았다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @RPC-005/S-43 @integration @csharp
  Scenario: 모두 지우기는 시험 공급자의 객체만 지운다
    Given S-40의 계획을 적용하고 다른 공급자 필터 X를 더한 세션
    When 어댑터가 시험 공급자에 대해 모두 지우기를 한다
    Then 시험 공급자의 필터, 시험 하위 계층, 시험 공급자가 없다
    And 다른 공급자 필터 X와 그 공급자는 그대로다
    And 어댑터가 돌려준 지운 수는 판정 2, 기록 1, 하위 계층 있음, 공급자 있음이다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @RPC-005/S-44 @integration @csharp
  Scenario: opnum 판별은 Windows에 아무 객체도 남기지 않는다
    Given 관리자 권한과 platformFilters.enabled = true
    And 판별 전 Windows 전체 필터 키 목록
    When 어댑터가 opnum 판별을 한다
    Then 판별 결과는 "받음"이거나, Windows가 0x80320002로 거부한 "받지 않음"이다
    And 결과 보고에 판별 결과, Windows가 돌려준 오류 코드, Windows 버전이 함께 적힌다
    And 판별 뒤 Windows 전체 필터 키 목록은 판별 전과 같다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @RPC-005/S-45 @integration @csharp
  Scenario: 적용한 필터를 되읽으면 filters 출력이 계획과 같다
    Given 조건 다섯 가지(uuid, ip CIDR "10.0.0.0/24", ip IPv6 "2001:db8::1", protocol "remote", sid "S-1-5-32-544")를 나눠 담은 판정 필터 4개와 기록 필터 1개의 계획을 적용한 세션
    When 어댑터가 시험 공급자의 필터를 읽어 filters 출력 글자를 만든다
    Then 머리줄 뒤의 필터 줄은 계획을 4.5절 형식으로 적은 줄과 글자까지 같다
    And 어느 줄에도 "unknown"이 없다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @RPC-005/S-46 @integration @csharp
  Scenario: 감사 정책 RPC Events를 읽을 수 있다
    Given 관리자 권한과 platformFilters.enabled = true
    When 어댑터가 감사 정책 RPC Events를 읽는다
    Then 성공 감사와 실패 감사의 켜짐 여부 두 값을 오류 없이 돌려준다
    And 읽기 앞뒤의 auditpol /get /subcategory:"RPC Events" 출력이 같다
```

## 7. 테스트 DC 수동 시험

이 절은 실제 DC에서 Windows가 우리 필터대로 막고, 재부팅과 서비스 중지 뒤에도 필터가 남고, 다른 제품의 필터를 건드리지 않는지 사람이 확인합니다. 근거는 BR-6~11, BR-15~20, BR-33, BR-36, BR-44~45입니다. 원격 호출은 테스트 DC와 같은 도메인의 시험 PC 두 대(10.0.70.5와 그 밖의 주소)에서 합니다. 시험한 Windows 버전과 opnum 판별 결과를 `docs/e2e-test-scenario.md`에 적습니다.

```gherkin
Feature: 테스트 DC에서 Windows가 운영자의 규칙대로 RPC를 막는다

  @RPC-005/S-47 @manual @csharp
  Scenario: 부록 B.3 파일을 적용하면 EFSRPC 원격 호출이 막히고 같은 컴퓨터 안의 호출은 막히지 않는다
    Given 에이전트가 Both 모드로 돌고 rpc-platform-filters.json이 b3.json인 테스트 DC
    When 시험 PC에서 EFSRPC(df1941c5-fe89-4e79-bf10-463657acf44d)를 named pipe와 TCP로 각각 부른다
    Then 두 호출 모두 접근 거부로 끝난다
    And 테스트 DC 안에서 같은 인터페이스를 로컬 RPC로 부른 호출은 막히지 않는다
    And purplex-agent filters 출력이 spec.md 4.5절의 예와 같다

  @RPC-005/S-48 @manual @csharp
  Scenario: 같은 호출에 allow와 block이 함께 맞으면 allow가 이긴다
    Given S-47과 같은 테스트 DC
    When 10.0.70.5인 시험 PC와 그 밖의 주소인 시험 PC에서 원격 레지스트리를 TCP로 각각 부른다
    Then 10.0.70.5에서 부른 호출은 성공한다
    And 다른 주소에서 부른 호출은 접근 거부로 끝난다

  @RPC-005/S-49 @manual @csharp
  Scenario: ip 조건이 있는 block은 named pipe 호출을 막지 못한다
    Given 규칙이 block uuid=338cd001-2244-31f1-aaaa-900038001003 ip=<시험 PC 주소> 하나인 파일을 적용한 테스트 DC
    When 그 시험 PC에서 원격 레지스트리를 TCP와 named pipe로 각각 부른다
    Then TCP 호출은 접근 거부로 끝난다
    And named pipe 호출은 성공한다

  @RPC-005/S-50 @manual @csharp
  Scenario: 재부팅 뒤 에이전트가 시작하기 전에도 필터가 남아 막는다
    Given S-47처럼 적용한 뒤 에이전트 서비스의 시작 유형을 "사용 안 함"으로 바꾼 테스트 DC
    When 테스트 DC를 재부팅한다
    Then 관리자 명령 프롬프트에서 purplex-agent filters가 재부팅 전과 같은 줄을 출력한다
    And 시험 PC의 EFSRPC 원격 호출은 접근 거부로 끝난다

  @RPC-005/S-51 @manual @csharp
  Scenario: 서비스를 멈춰도 필터가 남아 막는다
    Given S-47처럼 적용한 테스트 DC
    When 관리자가 에이전트 서비스를 멈춘다
    Then purplex-agent filters가 멈추기 전과 같은 줄을 출력한다
    And 시험 PC의 EFSRPC 원격 호출은 접근 거부로 끝난다

  @RPC-005/S-52 @manual @csharp
  Scenario: 다른 제품이 만든 RPC 필터는 적용과 지우기 뒤에도 그대로다
    Given netsh rpc filter로 만든 다른 필터 하나(예: 원격 서비스 제어 인터페이스 차단)가 있는 테스트 DC
    When 운영자가 rpc-platform-filters.json을 b3.json으로 바꾸고, 다시 rules가 빈 목록인 파일로 바꾼다
    Then netsh rpc filter show filter 출력에서 그 필터의 키와 조건은 처음과 같다

  @RPC-005/S-53 @manual @csharp
  Scenario: filters remove는 우리 필터와 하위 계층과 공급자만 지운다
    Given S-47처럼 적용하고 S-52의 다른 필터가 있으며 에이전트 서비스를 멈춘 테스트 DC
    When 관리자가 purplex-agent filters remove를 실행한다
    Then 출력은 "filters-removed: decision=3 audit=3 sublayer=yes provider=yes"이고 종료 코드는 0이다
    And 다시 실행한 purplex-agent filters는 "filters: provider=no sublayer=no decision=0 audit=0"을 출력한다
    And S-52의 다른 필터는 그대로이고 시험 PC의 EFSRPC 원격 호출은 다시 성공한다

  @RPC-005/S-54 @manual @csharp
  Scenario: 감사 정책을 켜면 audit 규칙의 호출이 5712로 남고 기록 필터는 판정을 바꾸지 않는다
    Given auditpol로 RPC Events의 성공·실패 감사를 켜고 S-47처럼 적용한 테스트 DC
    When 10.0.70.5와 다른 주소의 시험 PC에서 원격 레지스트리를 TCP로 부르고, EFSRPC를 named pipe로 부른다
    Then 보안 로그에 세 호출 각각의 이벤트 5712가 남는다
    And 10.0.70.5의 원격 레지스트리 호출은 성공하고 나머지 두 호출은 접근 거부로 끝난다
    And 5712가 성공 감사와 실패 감사 중 어느 쪽으로 남았는지 e2e 기록에 적는다

  @RPC-005/S-55 @manual @csharp
  Scenario Outline: opnum 판별 결과에 따라 DCSync 차단 규칙을 만들거나 뺀다
    Given 규칙이 block "DCSync 차단" uuid=e3514235-4b06-11d1-ab04-00c04fc2dcd2 opnum=3과 block "EFS 차단" uuid=df1941c5-fe89-4e79-bf10-463657acf44d protocol=remote인 파일을 둔 <os> 테스트 DC
    When 에이전트 서비스를 시작한다
    Then opnum 판별 결과가 "받음"이면 purplex-agent filters에 "uuid=e3514235-4b06-11d1-ab04-00c04fc2dcd2 opnum=3" 줄이 있고, 시험 PC의 DsGetNCChanges 호출(DCSync)이 접근 거부로 끝난다
    And 판별 결과가 "받지 않음"이면 그 줄이 없고, 에이전트 로그에 "Windows가 opnum 조건을 받지 않아 규칙을 만들지 않았습니다: DCSync 차단"이 있으며, EFS 차단 필터는 있다
    And 어느 경우에도 opnum을 뗀 "uuid=e3514235-4b06-11d1-ab04-00c04fc2dcd2" 단독 조건의 필터는 없다

    Examples:
      | os     |
      | WS2016 |
      | WS2022 |

  @RPC-005/S-56 @manual @csharp
  Scenario: sid 조건은 그 SID를 가진 사용자의 호출에만 맞는다
    Given 규칙이 block uuid=338cd001-2244-31f1-aaaa-900038001003 sid=<시험 그룹 SID> 하나인 파일을 적용한 테스트 DC
    When 시험 그룹에 속한 사용자와 속하지 않은 사용자가 같은 시험 PC에서 원격 레지스트리를 TCP로 부른다
    Then 시험 그룹 사용자의 호출은 접근 거부로 끝난다
    And 다른 사용자의 호출은 성공한다

  @RPC-005/S-57 @manual @csharp
  Scenario: CIDR 조건은 범위 안의 주소에만 맞는다
    Given 규칙이 block uuid=338cd001-2244-31f1-aaaa-900038001003 ip=<시험 PC 주소를 포함하는 /24 범위> protocol=ncacn_ip_tcp 하나인 파일을 적용한 테스트 DC
    When 범위 안의 시험 PC와 범위 밖의 시험 PC에서 원격 레지스트리를 TCP로 각각 부른다
    Then 범위 안에서 부른 호출은 접근 거부로 끝난다
    And 범위 밖에서 부른 호출은 성공한다
```

## 8. 내장 필터가 할 일 정하기

이 절은 두 안전 잠금의 판정과 보호 모드로 내장 필터가 할 일을 정하는 순수 계산을 확인합니다. 호스트와 내장 필터가 같은 판정을 쓰게 하려는 것입니다. 근거는 BR-29~32입니다.

```gherkin
Feature: 에이전트는 두 안전 잠금 판정과 보호 모드로 내장 필터가 할 일을 한 곳에서 정한다

  # 위치: Purplex.Agent.Core.Tests/PlatformFilters / 등급: unit
  @RPC-005/S-63 @unit @csharp
  Scenario Outline: 두 잠금 판정과 보호 모드로 할 일을 정한다
    Given 보호 모드 <mode>, LDAP 잠금 <ldap>, RPC 잠금 <rpc>
    When 내장 필터가 할 일을 정한다
    Then 결과는 <action>이다

    Examples:
      | mode | ldap | rpc  | action      |
      | Both | 통과 | 통과 | 적용과 감시 |
      | Rpc  | 거절 | 통과 | 적용과 감시 |
      | Ldap | 통과 | 거절 | 지우기      |
      | Ldap | 거절 | 거절 | 하지 않음   |
      | Rpc  | 거절 | 거절 | 하지 않음   |
      | Both | 거절 | 거절 | 하지 않음   |
      | Both | 통과 | 거절 | 하지 않음   |
```
