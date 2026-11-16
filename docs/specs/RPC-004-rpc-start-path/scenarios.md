# RPC-004 시나리오

이 문서는 RPC 통로를 서비스 시작 경로에 잇는 동작을 테스트할 수 있는 예로 적습니다. 동작 규칙은 같은 폴더의 `spec.md`에 있고, 이 문서는 그 규칙의 입력과 기대 결과를 보여 줍니다.

규칙: 시나리오마다 첫 줄 태그에 ID 하나, 검증 수준 하나, 언어(`@csharp`)를 적습니다. When은 하나만 쓰고, Then에는 확인할 수 있는 결과만 씁니다. 각 시나리오 위의 `# 위치:` 주석은 테스트를 둘 곳과 등급입니다.

- `@unit`과 `@feature`는 unit 등급이고 빌드 단계에서 돕니다. `@feature` 테스트는 `Purplex.Agent.Service.Tests`의 `Features/` 폴더에 둡니다. `@manual`은 사람이 테스트 DC에서 실행하고, 같은 ID의 행을 `docs/e2e-test-scenario.md`에 둡니다(spec 10.3절).
- 자동 시험은 실제 `Global\PurplexRpcRules`, `Global\PurplexRpcRulesChanged`, `\\.\pipe\PurplexRpcEvents`를 만들지 않고, 어떤 프로세스에도 주입하지 않습니다(spec BR-29).
- C#·C++ 형식이 바뀌지 않으므로 `@contract`가 없습니다. 실제 Windows 객체 시험은 RPC-001 S-58~S-62가 이미 다루므로 `@integration`도 없습니다. functional 등급은 지금 구현하지 않으므로 `@functional`도 없습니다.

표기 약속입니다.

- "서비스 호스트"는 실제 조립 함수로 만든 에이전트 호스트에서 OS 경계만 아래 Fake로 바꾼 것입니다. 서비스 모드, `ProtectionMode`, 계정은 시나리오가 정합니다.
- "Fake RPC 통로"는 RPC 공유 메모리 쓰기와 RPC 파이프 포트를 대신합니다. 쓴 문서와 일련번호(첫 쓰기가 1), 파이프 서버를 시작한 횟수를 기록합니다. 쓰기를 정한 오류 문구로 실패시킬 수 있고, 시험이 연결 PID와 함께 줄을 보낼 수 있습니다.
- "Fake LDAP 포트"는 LDAP-002 시나리오의 Fake 포트 묶음(함수 위치, 심볼, 주입 포트, 주입 시도, 제거 신호, LDAP 파이프, 표시 파일, LDAP 공유 메모리 쓰기)입니다. 불린 횟수를 기록하고, 함수 위치 계산을 시험이 풀어 줄 때까지 멈춰 둘 수 있습니다.
- "Fake 감시"는 규칙 파일 감시 시작을 대신합니다. 감시를 시작한 파일 경로를 기록하고, 시험이 알림을 보낼 수 있습니다. 시작할 때 예외를 던지거나 풀어 줄 때까지 멈춰 둘 수 있습니다.
- "Fake 시계"는 테스트가 시간을 직접 옮기는 `TimeProvider`입니다. 주기 처리(100밀리초), 감시 뒤 대기(500밀리초), 멈춤 대기(10초)가 모두 이 시계를 씁니다.
- "Fake 전송 창구"는 받은 이벤트를 모읍니다.
- "호출 순서"는 Fake들이 불린 차례를 이름으로 적은 목록입니다. 이름은 `RPC 감시 시작`, `RPC 규칙 파일 읽기`, `RPC 거부 경고`, `RPC 문서 쓰기`, `RPC 파이프 시작`, `RPC 주기 처리 시작`, `consumer 시작`, 멈출 때의 `LDAP 파이프 멈춤`, `RPC 파이프 멈춤`, `LDAP 주기 처리 멈춤`, `RPC 주기 처리 멈춤`, `consumer 멈춤`입니다.
- "RPC 적용 실패 자리"는 상태 사유 중 `RPC rules not applied by hook: `로 시작하는 자리, "RPC 규칙 파일 자리"는 `RPC rules file invalid: `로 시작하는 자리, "주입 자리"는 `DLL not injected into LSASS`로 시작하는 자리입니다.
- "R"은 시험 임시 폴더의 `rules\rpc-rules.json`이고 "L"은 같은 폴더의 `rules\ldap-rules.json`입니다. 설정 `RpcRulesPath`와 `LdapRulesPath`가 이 경로를 가리킵니다.

시나리오를 검증 수준별로 나누면 아래와 같습니다.

| 수준 | 등급 | 수 | 시나리오 |
| --- | --- | --- | --- |
| `@unit @csharp` | unit | 7 | S-05, S-28, S-35~S-37, S-39, S-40 |
| `@feature @csharp` | unit | 27 | S-01~S-04, S-06~S-27, S-38 |
| `@manual @csharp` | 등급 밖(테스트 DC) | 6 | S-29~S-34 |
| 합계 | | 40 | |

## 1. 모드별 동작

이 절은 `ProtectionMode`의 세 값마다 spec BR-1 표의 부분만 켜지는지, `Ldap` 모드가 예전과 같은지, `Rpc` 모드가 LDAP을 건드리지 않는지 확인합니다. 근거는 BR-1~BR-4입니다.

```gherkin
Feature: 에이전트는 보호 모드가 켠 쪽만 시작한다

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-004/S-01 @feature @csharp
  Scenario Outline: 보호 모드마다 켜지는 시작 경로가 다르다
    Given 서비스 모드, SYSTEM 계정, ProtectionMode <mode>로 만든 서비스 호스트
    When 호스트를 시작하고 켜진 시작 경로가 모두 끝나기를 기다린다
    Then 함수 위치 계산은 <ldap>번, RPC 문서 쓰기는 <rpcwrite>번, RPC 파이프 시작은 <rpcpipe>번이다
    And Fake 감시가 감시를 시작한 파일은 <watched>이다
    And consumer 시작은 한 번이다

    Examples:
      | mode | ldap | rpcwrite | rpcpipe | watched |
      | Ldap | 1    | 0        | 0       | L       |
      | Rpc  | 0    | 1        | 1       | R       |
      | Both | 1    | 1        | 1       | L과 R   |

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-004/S-02 @feature @csharp
  Scenario Outline: Ldap 모드에는 RPC 로그도 사유도 객체도 없다
    Given 서비스 모드, ProtectionMode Ldap, 계정 <account>로 만든 서비스 호스트
    When 호스트를 시작하고 켜진 시작 경로가 끝나기를 기다린 뒤 멈춘다
    Then 메시지에 "RPC"가 들어간 로그 줄이 없다(단, "Windows 내장 RPC 필터"로 시작하는 줄은 RPC-005의 지우기 로그라 뺀다, spec.md BR-2)
    And RPC 적용 실패 자리와 RPC 규칙 파일 자리는 비어 있다
    And RPC 문서 쓰기와 RPC 파이프 시작은 모두 0번이다
    And 주입 자리의 사유는 "<ldapreason>"이다

    Examples:
      | account         | ldapreason                                            |
      | SYSTEM          | 없음                                                  |
      | NETWORK SERVICE | DLL not injected into LSASS: 실행 계정이 SYSTEM이 아닙니다 |

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-004/S-03 @feature @csharp
  Scenario: Rpc 모드는 LDAP 쪽을 하나도 건드리지 않는다
    Given 서비스 모드, SYSTEM 계정, ProtectionMode Rpc로 만든 서비스 호스트
    When 호스트를 시작하고 RPC 시작 경로가 끝나기를 기다린다
    Then 정보 로그 "보호 모드가 Rpc여서 LDAP 보호를 시작하지 않습니다"가 한 번 있다
    And Fake LDAP 전용 포트의 함수 위치, 심볼, 제거 신호, LDAP 파이프, LDAP 공유 메모리 쓰기 호출 수는 모두 0이다
    And 공용 주입 포트와 크래시 방지 표시는 RPC-002 규칙에 따라 사용할 수 있다
    And 서비스 목록에서 LDAP 적용 추적을 찾을 수 없다
    And 주입 자리는 비어 있다

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-004/S-04 @feature @csharp
  Scenario Outline: 보호 모드에 따라 주입 조사 작업을 조립한다
    Given 서비스 모드, SYSTEM 계정, ProtectionMode <mode>로 만든 호스트
    When 호스트의 서비스 목록에서 주입 조사 작업을 찾는다
    Then 조사 작업을 찾은 결과는 <found>이다

    Examples:
      | mode | found |
      | Ldap | false |
      | Rpc  | true  |
      | Both | true  |
```

## 2. RPC 안전 잠금

이 절은 RPC 안전 잠금이 모드, 서비스 모드, 계정 순서로 보고 표의 로그와 사유를 글자 그대로 돌려주는지 확인합니다. 근거는 BR-6·BR-7입니다. LDAP 안전 잠금의 판단은 LDAP-002/S-01이 그대로 확인합니다.

```gherkin
Feature: 에이전트는 허락된 환경에서만 RPC 보호를 시작한다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-004/S-05 @unit @csharp
  Scenario Outline: 보호 모드와 서비스 모드와 계정이 모두 맞을 때만 RPC 보호를 시작한다
    Given ProtectionMode <mode>, 서비스 모드 <service>, 계정 <account>
    When RPC 보호를 시작할지 판단한다
    Then 결과는 <result>이다
    And 정보 로그는 "<log>"이다
    And 상태 사유는 "<reason>"이다

    Examples:
      | mode | service | account         | result     | log                                                                    | reason                                                     |
      | Ldap | 예      | SYSTEM          | 시작 안 함 | 없음                                                                   | 없음                                                       |
      | Ldap | 아니요  | NETWORK SERVICE | 시작 안 함 | 없음                                                                   | 없음                                                       |
      | Rpc  | 예      | SYSTEM          | 시작       | 없음                                                                   | 없음                                                       |
      | Both | 예      | SYSTEM          | 시작       | 없음                                                                   | 없음                                                       |
      | Both | 예      | system          | 시작       | 없음                                                                   | 없음                                                       |
      | Rpc  | 아니요  | SYSTEM          | 시작 안 함 | 서비스로 실행되지 않아 RPC 보호를 시작하지 않습니다                    | 없음                                                       |
      | Both | 아니요  | NETWORK SERVICE | 시작 안 함 | 서비스로 실행되지 않아 RPC 보호를 시작하지 않습니다                    | 없음                                                       |
      | Rpc  | 예      | NETWORK SERVICE | 시작 안 함 | SYSTEM 계정이 아니어서 RPC 보호를 시작하지 않습니다 (계정 NETWORK SERVICE) | RPC rules not applied by hook: 실행 계정이 SYSTEM이 아닙니다 |
      | Both | 예      | LOCAL SERVICE   | 시작 안 함 | SYSTEM 계정이 아니어서 RPC 보호를 시작하지 않습니다 (계정 LOCAL SERVICE)   | RPC rules not applied by hook: 실행 계정이 SYSTEM이 아닙니다 |
```

## 3. 호스트 조립

이 절은 호스트를 만들 때 두 잠금의 거절 로그가 LDAP 먼저, RPC 다음 순서로 남는지, RPC가 거절되면 RPC 구성 요소를 조립하지 않는지, 서비스 모드가 아닌 호스트가 RPC 객체를 만들지 않는지 확인합니다. 근거는 BR-5, BR-8, BR-9, BR-21입니다.

```gherkin
Feature: 호스트는 안전 잠금이 허락한 보호만 조립한다

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-004/S-06 @feature @csharp
  Scenario Outline: 두 잠금의 거절 로그는 LDAP 먼저 RPC 다음이고 RPC가 거절되면 RPC 부품을 조립하지 않는다
    Given 서비스 모드 <service>, ProtectionMode <mode>, 계정 <account>인 실행 환경
    When 호스트를 만든다(시작하지 않는다)
    Then 정보 로그는 차례로 <logs>이다
    And 서비스 목록에서 RPC 적용 추적을 <rpc>
    And RPC 적용 실패 자리의 사유는 "<rpcreason>"이다
    And 주입 자리의 사유는 "<ldapreason>"이다
    And RPC 객체를 만든 횟수는 0이다

    Examples:
      | service | mode | account         | logs                                                                                                                                  | rpc            | rpcreason                                                  | ldapreason                                                 |
      | 예      | Both | SYSTEM          | 없음                                                                                                                                  | 찾을 수 있다   | 없음                                                       | 없음                                                       |
      | 예      | Rpc  | SYSTEM          | "보호 모드가 Rpc여서 LDAP 보호를 시작하지 않습니다"                                                                                   | 찾을 수 있다   | 없음                                                       | 없음                                                       |
      | 예      | Ldap | SYSTEM          | 없음                                                                                                                                  | 찾을 수 없다   | 없음                                                       | 없음                                                       |
      | 아니요  | Both | SYSTEM          | "서비스로 실행되지 않아 LDAP 보호를 시작하지 않습니다", "서비스로 실행되지 않아 RPC 보호를 시작하지 않습니다"                         | 찾을 수 없다   | 없음                                                       | 없음                                                       |
      | 예      | Rpc  | NETWORK SERVICE | "보호 모드가 Rpc여서 LDAP 보호를 시작하지 않습니다", "SYSTEM 계정이 아니어서 RPC 보호를 시작하지 않습니다 (계정 NETWORK SERVICE)"     | 찾을 수 없다   | RPC rules not applied by hook: 실행 계정이 SYSTEM이 아닙니다 | 없음                                                       |
      | 예      | Both | NETWORK SERVICE | "SYSTEM 계정이 아니어서 LDAP 보호를 시작하지 않습니다 (계정 NETWORK SERVICE)", "SYSTEM 계정이 아니어서 RPC 보호를 시작하지 않습니다 (계정 NETWORK SERVICE)" | 찾을 수 없다   | RPC rules not applied by hook: 실행 계정이 SYSTEM이 아닙니다 | DLL not injected into LSASS: 실행 계정이 SYSTEM이 아닙니다 |

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-004/S-07 @feature @csharp
  Scenario Outline: 서비스 모드가 아닌 호스트는 RPC 객체를 만들지 않는다
    Given 서비스 모드가 아니고 ProtectionMode가 <mode>인 실행 환경, Fake 없이 실제 조립으로 만든 호스트, 아직 없는 규칙 폴더
    When 호스트를 시작했다가 멈춘다
    Then 이름이 "Global\PurplexRpcRules", "Global\PurplexRpcRulesChanged"인 객체를 열 수 없다
    And "\\.\pipe\PurplexRpcEvents" 파이프가 없다
    And 규칙 폴더가 만들어지지 않았다

    Examples:
      | mode |
      | Rpc  |
      | Both |
```

## 4. 시작 순서

이 절은 RPC 시작 경로의 단계 순서, 서비스 시작 함수가 기다리지 않는 것, LDAP과 RPC 시작 경로가 서로를 기다리지 않는 것, 공용 consumer가 LDAP 진행과 상관없이 RPC 이벤트를 넘기는 것을 확인합니다. 근거는 BR-10, BR-11, BR-15입니다.

```gherkin
Feature: RPC 시작 경로는 정해진 순서로 돌고 LDAP을 기다리지 않는다

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-004/S-08 @feature @csharp
  Scenario: RPC 시작 경로는 감시, 고르기, 거부 경고, 문서 쓰기, 파이프, 주기 처리 순서로 돈다
    Given 서비스 모드, SYSTEM 계정, ProtectionMode Rpc로 만든 서비스 호스트
    And R은 JSON 문법 오류이고 R의 .bak은 정상 RpcRuleSet이다
    When 호스트를 시작하고 RPC 시작 경로가 끝나기를 기다린다
    Then 호출 순서는 "RPC 감시 시작", "RPC 규칙 파일 읽기", "RPC 거부 경고", "RPC 문서 쓰기", "RPC 파이프 시작", "RPC 주기 처리 시작", "consumer 시작"이다
    And Fake RPC 통로에 쓴 문서는 R의 .bak으로 만든 문서와 바이트가 같다

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-004/S-09 @feature @csharp
  Scenario: 서비스 시작 함수는 RPC 시작 경로를 기다리지 않는다
    Given 서비스 모드, SYSTEM 계정, ProtectionMode Rpc로 만든 서비스 호스트
    And 감시 시작을 풀어 줄 때까지 멈춰 두는 Fake 감시
    When 서비스 시작 함수를 부른다
    Then 시작 함수는 감시를 풀기 전에 돌아오고 시작 신호가 켜져 있다
    And 그때까지 RPC 문서 쓰기는 0번이다

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-004/S-10 @feature @csharp
  Scenario Outline: Both 모드에서 한 시작 경로가 멈춰 있어도 다른 시작 경로는 끝난다
    Given 서비스 모드, SYSTEM 계정, ProtectionMode Both로 만든 서비스 호스트
    And <blocked>를 풀어 줄 때까지 멈춰 두었다
    When 호스트를 시작하고 다른 쪽 시작 경로가 끝나기를 기다린다
    Then <done>
    And <blocked>는 아직 끝나지 않았다

    Examples:
      | blocked                     | done                                                      |
      | Fake LDAP 포트의 함수 위치 계산 | RPC 문서 쓰기는 1번, RPC 파이프 시작은 1번, RPC 주기 처리 시작은 1번이다 |
      | Fake 감시의 R 감시 시작        | 함수 위치 계산은 1번, LDAP 공유 메모리 쓰기는 1번, 주입 시도는 1번이다 |

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-004/S-11 @feature @csharp
  Scenario: LDAP 시작 경로가 멈춰 있어도 RPC 이벤트는 전송 창구에 도착한다
    Given 서비스 모드, SYSTEM 계정, ProtectionMode Both로 만든 서비스 호스트와 Fake 전송 창구
    And Fake LDAP 포트의 함수 위치 계산을 멈춰 두었고 RPC 시작 경로는 끝났다
    When Fake RPC 통로로 연결 PID 1234에서 ProcessID 1234인 call 줄 하나를 보내고 Fake 시계를 100밀리초 옮긴다
    Then Fake 전송 창구는 RPC 이벤트 번호 513인 이벤트 하나를 받는다
```

## 5. 단계별 실패

이 절은 RPC 시작 경로의 한 단계가 실패해도 정해진 로그와 사유만 남기고 다음 단계를 계속하는지, 시작 거부 로그에 `RPC ` 앞머리가 붙는지, 기준 바이트가 정해진 경우에만 생기는지 확인합니다. 근거는 BR-10, BR-12, BR-13입니다.

```gherkin
Feature: RPC 시작 경로는 한 단계가 실패해도 통로를 열어 둔다

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-004/S-12 @feature @csharp
  Scenario: 감시를 시작하지 못해도 경고만 남기고 나머지 단계를 한다
    Given 서비스 모드, SYSTEM 계정, ProtectionMode Rpc로 만든 서비스 호스트
    And 감시를 시작하면 메시지 "접근이 거부되었습니다"인 IOException을 던지는 Fake 감시
    When 호스트를 시작하고 RPC 시작 경로가 끝나기를 기다린다
    Then 경고 로그 "RPC 규칙 파일 감시를 시작하지 못했습니다: 접근이 거부되었습니다"가 한 번 있다
    And RPC 문서 쓰기, RPC 파이프 시작, RPC 주기 처리 시작은 각각 1번이다
    And "RPC 보호 시작 중 오류가 났습니다"로 시작하는 로그가 없다

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-004/S-13 @feature @csharp
  Scenario Outline: 시작 때 규칙 거부 경고는 RPC 앞머리를 단다
    Given 서비스 모드, SYSTEM 계정, ProtectionMode Rpc로 만든 서비스 호스트
    And R은 <file>이고 R의 .bak은 <bak>이다
    When 호스트를 시작하고 RPC 시작 경로가 끝나기를 기다린다
    Then 경고 로그 가운데 <warnings>
    And 메시지가 "시작 때 "로 시작하는 경고 로그는 없다
    And RPC 규칙 파일 자리의 사유는 "<reason>"이다

    Examples:
      | file                                     | bak       | warnings                                                                                                       | reason                                          |
      | JSON 문법 오류                           | 정상      | "RPC 시작 때 규칙 파일을 거부했습니다: "로 시작하는 줄이 하나 있다                                              | RPC rules file invalid: .bak 규칙으로 시작했습니다 |
      | 읽으면 메시지 "잠김"인 IOException이 남  | 없음      | "RPC 시작 때 규칙 파일을 읽지 못했습니다: 잠김"이 하나 있다                                                     | RPC rules file invalid: 빈 규칙으로 시작했습니다   |
      | JSON 문법 오류                           | JSON 문법 오류 | "RPC 시작 때 규칙 파일을 거부했습니다: "와 "RPC 시작 때 .bak 파일을 거부했습니다: "로 시작하는 줄이 하나씩 있다 | RPC rules file invalid: 빈 규칙으로 시작했습니다   |

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-004/S-14 @feature @csharp
  Scenario: 빈 규칙 문서를 만들지 못해도 파이프와 주기 처리는 시작한다
    Given 서비스 모드, SYSTEM 계정, ProtectionMode Rpc로 만든 서비스 호스트, R은 없다
    And 빈 규칙 문서를 오류 "규칙 라이브러리 없음"으로 만들지 못하는 규칙 처리 Fake
    When 호스트를 시작하고 RPC 시작 경로가 끝나기를 기다린다
    Then 오류 로그 "RPC 빈 규칙 문서를 만들지 못했습니다: 규칙 라이브러리 없음"이 한 번 있다
    And RPC 문서 쓰기는 0번이다
    And RPC 적용 실패 자리의 사유는 "RPC rules not applied by hook: 빈 규칙 문서를 만들지 못했습니다"이다
    And RPC 파이프 시작과 RPC 주기 처리 시작은 각각 1번이다

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-004/S-15 @feature @csharp
  Scenario: 첫 문서 쓰기에 실패해도 파이프와 주기 처리는 시작한다
    Given 서비스 모드, SYSTEM 계정, ProtectionMode Rpc로 만든 서비스 호스트, R은 정상 RpcRuleSet이다
    And 쓰기를 오류 "객체 소유자가 허용되지 않습니다 (Global\PurplexRpcRules)"로 실패시키는 Fake RPC 통로
    When 호스트를 시작하고 RPC 시작 경로가 끝나기를 기다린다
    Then RPC 적용 실패 자리의 사유는 "RPC rules not applied by hook: 객체 소유자가 허용되지 않습니다 (Global\PurplexRpcRules)"이다
    And RPC 파이프 시작과 RPC 주기 처리 시작은 각각 1번이다

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-004/S-16 @feature @csharp
  Scenario Outline: 기준 바이트는 규칙 파일로 시작해 쓰기에 성공했을 때만 정해진다
    Given 서비스 모드, SYSTEM 계정, ProtectionMode Rpc로 만든 서비스 호스트
    And 시작 때 <start>이고 첫 쓰기는 <write>했으며 RPC 시작 경로가 끝났다
    And 그 뒤 <change>
    When Fake 감시가 R의 변경 알림을 보내고 Fake 시계를 600밀리초 옮긴다
    Then <result>

    Examples:
      | start                                   | write | change                                   | result                                                                                   |
      | R이 정상 RpcRuleSet                     | 성공  | R의 바이트를 바꾸지 않았다               | RPC 문서 쓰기는 1번 그대로이다                                                            |
      | R이 정상 RpcRuleSet                     | 실패  | R의 바이트를 바꾸지 않았다               | RPC 문서 쓰기를 한 번 더 해 2번이다                                                       |
      | R이 JSON 문법 오류이고 .bak이 정상       | 성공  | .bak의 내용을 R에 그대로 복사했다         | RPC 문서 쓰기가 2번이고 두 번째 일련번호는 첫 번째보다 1 크며, RPC 규칙 파일 자리는 비어 있다 |
```

## 6. `rpc-rules.json` 감시

이 절은 서비스에서 `rpc-rules.json` 변경이 RPC 공유 메모리에 새 일련번호로 쓰이는지, LDAP 파일과 RPC 파일이 서로의 쓰기를 부르지 않는지 확인합니다. 근거는 BR-14, BR-17입니다.

```gherkin
Feature: 에이전트는 켠 보호의 규칙 파일만 감시한다

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-004/S-17 @feature @csharp
  Scenario: rpc-rules.json을 바꾸면 RPC 공유 메모리에 새 일련번호로 쓴다
    Given 서비스 모드, SYSTEM 계정, ProtectionMode Rpc로 만든 서비스 호스트, R은 정상 RpcRuleSet A이고 RPC 시작 경로가 끝났다
    And R을 규칙이 하나 더 있는 정상 RpcRuleSet B로 바꿨다
    When Fake 감시가 R의 변경 알림을 보내고 Fake 시계를 600밀리초 옮긴다
    Then RPC 문서 쓰기는 2번이다
    And 두 번째로 쓴 문서는 B로 만든 문서이고 일련번호는 첫 번째보다 1 크다

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-004/S-18 @feature @csharp
  Scenario Outline: LDAP 규칙 파일과 RPC 규칙 파일은 서로의 쓰기를 부르지 않는다
    Given 서비스 모드, SYSTEM 계정, ProtectionMode <mode>로 만든 서비스 호스트, L과 R은 정상 문서이고 켜진 시작 경로가 끝났다
    And <changed>의 내용을 다른 정상 문서로 바꿨다
    When <changed>의 변경 알림이 오고 Fake 시계를 600밀리초 옮긴다
    Then LDAP 공유 메모리 쓰기는 <ldap>번 늘고 RPC 문서 쓰기는 <rpc>번 는다

    Examples:
      | mode | changed | ldap | rpc |
      | Both | L       | 1    | 0   |
      | Both | R       | 0    | 1   |
      | Rpc  | L       | 0    | 0   |
      | Ldap | R       | 0    | 0   |
```

## 7. 이벤트 흐름

이 절은 서비스에서 RPC 파이프 줄이 실제로 처리되는지 확인합니다. 판단 자체는 RPC-001이 시험하므로, 여기서는 시작 경로가 주기 처리와 consumer를 잇는지만 봅니다. 근거는 BR-14~BR-16입니다.

```gherkin
Feature: 서비스로 시작한 에이전트는 RPC 파이프 줄을 처리한다

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-004/S-19 @feature @csharp
  Scenario: 현재 문서의 적용 보고가 오면 적용 로그가 남는다
    Given 서비스 모드, SYSTEM 계정, ProtectionMode Rpc로 만든 서비스 호스트, 시작 때 일련번호 1 문서를 썼다
    When Fake RPC 통로로 연결 PID 1234에서 ProcessID 1234, ProcessName "spoolsv.exe"이고 일련번호·해시·규칙 수가 그 문서와 같은 config_updated 줄을 보내고 Fake 시계를 100밀리초 옮긴다
    Then 정보 로그 "RPC 규칙 문서를 적용했습니다 (일련번호 1, 프로세스 spoolsv.exe(1234))"가 한 번 있다

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-004/S-20 @feature @csharp
  Scenario: RPC call 줄은 Rpc 모드에서도 전송 창구까지 가고 최근 이벤트 파일에는 쓰이지 않는다
    Given 서비스 모드, SYSTEM 계정, ProtectionMode Rpc로 만든 서비스 호스트와 Fake 전송 창구, RPC 시작 경로가 끝났다
    When Fake RPC 통로로 연결 PID 1234에서 ProcessID 1234, Action "Blocked"인 call 줄 하나를 보내고 Fake 시계를 100밀리초 옮긴다
    Then Fake 전송 창구는 RPC 이벤트 번호 513, 판정 block인 이벤트 하나를 받는다
    And 프로그램 데이터 폴더에 recent-events.jsonl이 없다
```

## 8. 실패 격리

이 절은 RPC 시작 경로의 예외가 서비스와 LDAP을 끝내지 않는지, LDAP 시작 경로의 예외가 RPC를 막지 않는지, 주기 처리 항목의 예외가 다른 항목을 막지 않는지 확인합니다. 근거는 BR-14, BR-18~BR-20입니다.

```gherkin
Feature: 한쪽 보호의 실패는 다른 쪽 보호와 서비스를 멈추지 않는다

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-004/S-21 @feature @csharp
  Scenario: RPC 시작 경로의 예외는 로그와 사유만 남기고 LDAP과 서비스는 계속 돈다
    Given 서비스 모드, SYSTEM 계정, ProtectionMode Both로 만든 서비스 호스트
    And RPC 파이프를 시작하면 메시지 "비밀-메시지"인 InvalidOperationException을 던지는 Fake RPC 통로
    When 호스트를 시작하고 두 시작 경로가 끝나기를 기다린다
    Then 오류 로그 "RPC 보호 시작 중 오류가 났습니다: InvalidOperationException"이 한 번 있다
    And RPC 적용 실패 자리의 사유는 "RPC rules not applied by hook: 시작 경로 오류 (InvalidOperationException)"이다
    And 어떤 로그와 사유에도 "비밀-메시지"가 없다
    And RPC 주기 처리 시작은 0번이다
    And LDAP 공유 메모리 쓰기와 주입 시도는 각각 1번이고 주입 자리는 비어 있다
    And 호스트는 멈추라는 요청 없이 계속 돌고 있다

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-004/S-22 @feature @csharp
  Scenario: LDAP 시작 경로의 예외는 RPC 시작 경로를 멈추지 않는다
    Given 서비스 모드, SYSTEM 계정, ProtectionMode Both로 만든 서비스 호스트
    And 함수 위치를 계산하면 InvalidOperationException을 던지는 Fake LDAP 포트
    When 호스트를 시작하고 두 시작 경로가 끝나기를 기다린다
    Then 오류 로그 "LDAP 보호 시작 중 오류가 났습니다: InvalidOperationException"이 한 번 있다
    And 주입 자리의 사유는 "DLL not injected into LSASS: 시작 경로 오류 (InvalidOperationException)"이다
    And RPC 문서 쓰기, RPC 파이프 시작, RPC 주기 처리 시작은 각각 1번이다
    And RPC 적용 실패 자리는 비어 있다

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-004/S-23 @feature @csharp
  Scenario: RPC 버퍼 처리의 예외는 RPC 규칙 변경 처리와 다음 주기를 막지 않는다
    Given 서비스 모드, SYSTEM 계정, ProtectionMode Rpc로 만든 서비스 호스트, RPC 시작 경로가 끝났다
    And RPC 버퍼 처리가 다음 한 번만 InvalidOperationException을 던지게 했다
    And R을 다른 정상 RpcRuleSet으로 바꾸고 변경 알림을 보낸 뒤 Fake 시계를 500밀리초 옮겼다
    When Fake 시계를 100밀리초 옮긴다
    Then 오류 로그 "주기 처리 중 오류가 났습니다 (RPC 버퍼 처리): InvalidOperationException"이 한 번 있다
    And RPC 문서 쓰기는 2번이다
    And 그 뒤 Fake RPC 통로로 보낸 call 줄은 다음 100밀리초 안에 Fake 전송 창구에 도착한다
```

## 9. 멈춤

이 절은 서비스가 멈출 때 두 시작 경로를 함께 기다리는지, 공용 consumer를 마지막에 멈추는지, RPC 객체와 규칙 파일을 바꾸지 않는지, 멈춤 요청 뒤에 RPC 시작 경로를 새로 띄우지 않는지 확인합니다. 근거는 BR-22~BR-24입니다. 두 시작 경로를 함께 기다리는 것은 BR-22가 정한 동시 동작입니다.

```gherkin
Feature: 서비스는 두 보호를 함께 정리하고 RPC DLL에는 손대지 않고 멈춘다

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-004/S-24 @feature @csharp
  Scenario: 공용 consumer는 두 경로의 파이프와 주기 처리를 멈춘 뒤에 멈춘다
    Given 서비스 모드, SYSTEM 계정, ProtectionMode Both로 만든 서비스 호스트, 두 시작 경로가 끝났다
    When 서비스를 멈춘다
    Then 호출 순서에서 "consumer 멈춤"은 "LDAP 파이프 멈춤", "RPC 파이프 멈춤", "LDAP 주기 처리 멈춤", "RPC 주기 처리 멈춤"보다 모두 뒤이다
    And "consumer 멈춤"은 한 번이다

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-004/S-25 @feature @csharp
  Scenario: 두 시작 경로가 모두 막혀 있어도 멈춤은 함께 10초만 기다린다
    Given 서비스 모드, SYSTEM 계정, ProtectionMode Both로 만든 서비스 호스트
    And Fake LDAP 포트의 함수 위치 계산과 Fake 감시의 R 감시 시작을 풀지 않고 멈춰 두었다
    When 서비스를 멈추고 멈춤이 끝날 때까지 Fake 시계를 1초씩 옮긴다
    Then 멈춤은 Fake 시계로 15초가 되기 전에 끝난다
    And 경고 로그 "RPC 보호 시작 경로가 10초 안에 끝나지 않아 기다리지 않고 멈춥니다"와 "LDAP 보호 시작 경로가 10초 안에 끝나지 않아 기다리지 않고 멈춥니다"가 한 번씩 있다

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-004/S-26 @feature @csharp
  Scenario: 멈출 때 RPC 공유 메모리와 규칙 파일을 바꾸지 않는다
    Given 서비스 모드, SYSTEM 계정, ProtectionMode Rpc로 만든 서비스 호스트, R은 정상 RpcRuleSet이고 RPC 시작 경로가 끝났다
    And 그때의 RPC 문서 쓰기 수, R과 R의 .bak의 바이트와 마지막 수정 시각을 기록했다
    When 서비스를 멈춘다
    Then RPC 문서 쓰기 수는 기록한 값과 같다
    And R과 R의 .bak의 바이트와 마지막 수정 시각은 기록한 값과 같다

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-004/S-27 @feature @csharp
  Scenario: 멈춤 요청 뒤에는 RPC 시작 경로를 새로 띄우지 않는다
    Given 서비스 모드, SYSTEM 계정, ProtectionMode Rpc로 만든 서비스 호스트에 먼저 멈춤을 요청했다
    When RPC 시작 경로를 시작하라는 요청이 온다
    Then RPC 감시 시작, RPC 문서 쓰기, RPC 파이프 시작은 모두 0번이다
```

## 10. 시작 경로를 잇기 전의 정리

이 절은 빈도 제한 없이 로그를 쓰는 RPC 수신 생성 방법이 없어졌는지 확인합니다. 근거는 BR-26입니다.

```gherkin
Feature: RPC 파이프 입력의 로그는 언제나 빈도 제한을 거친다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-004/S-28 @unit @csharp
  Scenario: RPC 수신 구성 요소에는 빈도 제한 없이 로그를 쓰는 생성 방법이 없다
    Given 에이전트 Core의 RPC 수신 구성 요소(RpcEventIntake)
    When 공개된 생성 방법의 인자 형식을 모두 본다
    Then 일반 로그(IAgentLog)를 받는 생성 방법이 없다
    And 모든 공개 생성 방법이 RPC 로그 빈도 제한(RpcLogGate)을 받는다
```

## 11. 테스트 DC 시험 (manual)

이 절은 실제 테스트 DC에서 서비스가 모드대로 RPC 객체를 만들고, 사람이 넣은 RPC DLL이 규칙을 받는지 확인합니다. 근거는 BR-1, BR-3, BR-17, BR-22, BR-23입니다. 설치 전 스냅샷이 있는 테스트 DC(WS2022·WS2016)에서 Release 빌드로 사람이 실행하고, 개발 PC에서는 하지 않습니다. DLL 주입은 RPC-002 3.7절의 승인된 시작 경로를 사용합니다. 절차와 기대 결과의 자세한 글자는 `docs/e2e-test-scenario.md`의 같은 ID 행입니다(spec 10.3절).

```gherkin
Feature: 테스트 DC에서 RPC 통로가 서비스와 함께 열리고 닫힌다

  # 위치: docs/e2e-test-scenario.md / 등급 밖(테스트 DC)
  @RPC-004/S-29 @manual @csharp
  Scenario: Both 모드 서비스는 RPC 객체 세 개를 만든다
    Given ProtectionMode Both로 설치한 테스트 DC
    When 서비스를 시작하고 30초 기다린다
    Then 객체 PurplexRpcRules와 PurplexRpcRulesChanged가 있고 소유자는 SYSTEM이다
    And 파이프 PurplexRpcEvents가 있다
    And 로그에 RPC 보호를 시작하지 않는다는 줄과 RPC 시작 경로 오류 줄이 없다

  # 위치: docs/e2e-test-scenario.md / 등급 밖(테스트 DC)
  @RPC-004/S-30 @manual @csharp
  Scenario: 서비스 시작 뒤 넣은 RPC DLL은 규칙을 받아 적용을 보고한다
    Given S-29 상태의 테스트 DC
    When 시험용 RPC 서비스 프로세스(예: spoolsv.exe) 하나에 purplex-rpc.dll을 넣고 1분 기다린다
    Then 에이전트 로그에 "RPC 규칙 문서를 적용했습니다 (일련번호 <n>, 프로세스 spoolsv.exe(<PID>))"가 있다
    And 그 프로세스의 모듈 목록에 purplex-rpc.dll이 남아 있고 25초 시간 초과의 protection_removed가 없다

  # 위치: docs/e2e-test-scenario.md / 등급 밖(테스트 DC)
  @RPC-004/S-31 @manual @csharp
  Scenario: rpc-rules.json을 바꾸면 들어 있는 DLL이 새 규칙으로 막는다
    Given S-30 상태의 테스트 DC
    When rpc-rules.json을 PRD B.2.2 규칙으로 바꾸고 DC가 아닌 컴퓨터에서 DCSync 도구를 실행한다
    Then 몇 초 안에 일련번호가 하나 큰 적용 로그가 남는다
    And DCSync는 접근 거부(5)로 실패한다

  # 위치: docs/e2e-test-scenario.md / 등급 밖(테스트 DC)
  @RPC-004/S-32 @manual @csharp
  Scenario: Rpc 모드 서비스는 LDAP을 건드리지 않고 RPC 객체만 만든다
    Given 재부팅한 테스트 DC에서 ProtectionMode를 Rpc로 두었다
    When 서비스를 시작한다
    Then 로그에 "보호 모드가 Rpc여서 LDAP 보호를 시작하지 않습니다"가 있다
    And lsass.exe에 purplex-ldap.dll이 없고 ldap-start-marker.json이 생기지 않는다
    And RPC 객체 세 개는 S-29처럼 있다

  # 위치: docs/e2e-test-scenario.md / 등급 밖(테스트 DC)
  @RPC-004/S-33 @manual @csharp
  Scenario: Ldap 모드 서비스는 RPC 객체를 만들지 않는다
    Given 재부팅한 테스트 DC에서 ProtectionMode를 Ldap으로 두었다
    When 서비스를 시작한 뒤 시험용 RPC 서비스에 purplex-rpc.dll을 넣고 1분 기다린다
    Then 객체 PurplexRpcRules, PurplexRpcRulesChanged와 파이프 PurplexRpcEvents가 없다
    And 로그 메시지가 RPC로 시작하는 줄이 없다
    And 넣은 DLL은 25초 뒤 그 프로세스의 모듈 목록에서 사라지고 프로세스는 계속 돈다

  # 위치: docs/e2e-test-scenario.md / 등급 밖(테스트 DC)
  @RPC-004/S-34 @manual @csharp
  Scenario: 서비스를 멈춰도 들어 있는 RPC DLL은 마지막 규칙으로 계속 막는다
    Given S-31 상태의 테스트 DC
    When 서비스를 멈추고 10분 뒤 DCSync 도구를 다시 실행한다
    Then 서비스는 20초 안에 STOPPED가 되고 로그에 "에이전트를 멈춥니다"가 있다
    And spoolsv.exe와 lsass.exe의 모듈 목록에 purplex-rpc.dll이 남아 있다
    And DCSync는 접근 거부(5)로 실패한다
```

## 12. 리뷰 후속: 파이프 묶음, 늦은 재개, 공용 consumer

이 절은 코드 리뷰(2026-11-12)가 찾은 빈틈을 확인합니다. Service 시험은 RPC 파이프 묶음을 통째로 Fake로 바꾸므로, 실제 묶음은 파이프 포트만 Fake로 바꿔 따로 시험합니다(BR-29). S-08에서 확인하던 "서버 32개"도 S-35가 봅니다. 근거는 BR-10 6단계, BR-15, BR-18, BR-22~BR-24입니다.

```gherkin
Feature: RPC 파이프 묶음과 공용 consumer는 멈춘 뒤에 되살아나지 않는다

  # 위치: Purplex.Agent.Communication.Tests / 등급: unit
  @RPC-004/S-35 @unit @csharp
  Scenario: RPC 파이프 묶음은 설정한 수만큼 서버를 열고, 닫으면 연결을 기다리던 서버도 모두 끝난다
    Given 서버 만들기를 기록하는 Fake 파이프 포트로 만든 실제 RPC 파이프 묶음(최대 인스턴스 32)
    When 묶음을 열고, 서버가 모두 연결을 기다리면 묶음을 닫는다
    Then 만든 서버는 32개이다
    And 닫기는 5초 안에 끝나고 연결을 기다리던 서버도 모두 끝난다

  # 위치: Purplex.Agent.Communication.Tests / 등급: unit
  @RPC-004/S-36 @unit @csharp
  Scenario: 닫은 RPC 파이프 묶음은 다시 열어도 서버를 만들지 않는다
    Given 서버 만들기를 기록하는 Fake 파이프 포트로 만든 실제 RPC 파이프 묶음
    When 묶음을 닫은 뒤 다시 연다
    Then 만든 서버는 0개이다

  # 위치: Purplex.Agent.Communication.Tests / 등급: unit
  @RPC-004/S-37 @unit @csharp
  Scenario: RPC 파이프 묶음을 두 번 열어도 서버 묶음은 하나다
    Given 서버 만들기를 기록하는 Fake 파이프 포트로 만든 실제 RPC 파이프 묶음(최대 인스턴스 32)
    When 묶음을 두 번 연다
    Then 만든 서버는 32개 그대로이다

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-004/S-38 @feature @csharp
  Scenario: 멈춘 뒤에 풀린 RPC 시작 경로는 공유 메모리와 파이프를 만들지 않고 오류도 남기지 않는다
    Given 서비스 모드, SYSTEM 계정, ProtectionMode Rpc로 만든 서비스 호스트이고 RPC 감시 시작이 막혀 있다
    When 호스트를 시작하고, 멈춤을 요청한 뒤 RPC 감시 시작을 푼다
    Then Fake RPC 통로에 쓴 문서는 0개이고 RPC 파이프 열기는 0번이다
    And 오류 로그 "RPC 보호 시작 중 오류가 났습니다"로 시작하는 줄이 없다
    And RPC 적용 실패 자리는 비어 있다

  # 위치: Purplex.Agent.Service.Tests / 등급: unit
  @RPC-004/S-39 @unit @csharp
  Scenario: 공용 consumer는 시작을 여러 번 불러도 하나만 돈다
    Given 첫 전송을 멈춰 둔 Fake 전송 창구로 만든 실제 공용 consumer에 이벤트 둘을 넣었다
    When 시작을 두 번 부른다
    Then 첫 전송이 멈춰 있는 동안 Fake 전송 창구가 받은 이벤트는 하나다

  # 위치: Purplex.Agent.Service.Tests / 등급: unit
  @RPC-004/S-40 @unit @csharp
  Scenario: 멈춘 공용 consumer는 다시 시작하지 않는다
    Given 한 번도 시작하지 않은 실제 공용 consumer를 멈췄다
    When 시작을 부르고 이벤트를 넣는다
    Then 전송 창구에 이벤트가 가지 않는다
```

## 변경 이력

| 날짜 | 변경 | 사유 |
| --- | --- | --- |
| 2026-11-12 | S-11의 "consumer 시작은 한 번" Then을 뺌(같은 Then이 S-01에 있고 그 확인 시험을 S-01로 옮김). S-39의 Given·When·Then과 S-40의 Given을 시험이 실제로 하는 일과 보는 결과로 고침 | code-reviewer 재확인 1회차 Minor 4. S-40은 "시작하지 않고 멈춤"이어야 멈춤 표시를 지운 결함을 잡음 |
| 2026-11-12 | 12절 신설, S-35~S-40 추가(`@unit` 5, `@feature` 1). S-08의 "서버 수는 32" Then을 S-35로 옮김(파이프 시작 인자가 없어짐). 수준별 표 갱신(합계 40) | code-reviewer Major(실제 RPC 파이프 묶음을 도는 시험 없음)·Minor(늦은 재개, consumer 이중 방어, 서버 수 인자) |
| 2026-11-12 | 초안 작성(draft), 시나리오 34개(`@unit` 2, `@feature` 26, `@manual` 6) | spec.md 초안과 함께 |
| 2026-11-13 | S-03에서 RPC 전용 모드의 미사용 범위를 LDAP 전용 포트로 명확히 함. 공용 주입·표시는 RPC-002로 시험함 | 사용자 명시 승인: RPC-002 주입 초안의 권장안 전체 채택 |

| 2026-11-16 | S-04의 조사 작업 등록 기대값을 RPC-002 BR-37에 맞춰 Ldap 없음, Rpc·Both 있음으로 변경함 | 2026-11-13 승인된 RPC 주입 권장안의 안전 요구를 구현 경계에 맞춰 구체화함. 새 허용·차단 방향 변경 없음 |
