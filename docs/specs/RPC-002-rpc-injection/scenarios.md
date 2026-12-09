# RPC-002 시나리오

이 문서는 RPC 주입 가시성의 동작을 테스트할 수 있는 예로 적습니다. 동작 규칙은 같은 폴더의 `spec.md`에 있습니다.

규칙: 시나리오마다 첫 줄 태그에 ID 하나, 검증 수준 하나, 언어(`@csharp`)를 적습니다. When은 하나만 쓰고, Then에는 확인할 수 있는 결과만 씁니다. 각 시나리오 위의 `# 위치:` 주석은 테스트를 둘 곳과 등급입니다.

- `@unit`과 `@feature`는 unit 등급이고 빌드 단계에서 돕니다. `@feature` 테스트는 그 프로젝트의 `Features/` 폴더에 둡니다. `@integration`은 `tools/run-integration-tests.ps1`로만 돕니다. `@manual`은 사람이 테스트 DC에서 실행합니다.
- 자동 시험은 어떤 프로세스에도 주입하지 않습니다. 조사는 Fake 프로세스 정보 포트로만 흐름을 시험합니다.
- 출력 형식은 C#만 쓰므로 `@contract`가 아니라 예시 파일을 읽는 `@unit`입니다.
- 조사 작업은 RPC 통로 준비 뒤 서비스 시작 경로에서 시작합니다(spec BR-37·BR-54). 단위 등급의 feature 시험은 실제 Core와 조립을 사용하고 Windows 경계만 Fake로 바꿉니다.
- 3.7절의 주입 대상·시도는 S-60~S-79로 확인합니다. 실제 주입은 S-79의 테스트 DC 수동 시험에서만 실행합니다.

표기 약속입니다.

- "Fake 정보 포트"는 프로세스마다 spec BR-1의 정보를 시험이 정해 돌려줍니다. 목록 읽기를 오류 코드로 실패시키거나 예외를 던질 수 있고, 목록을 읽은 횟수와 시각을 셉니다.
- "Fake 시계"는 테스트가 시간을 직접 옮기는 `TimeProvider`입니다.
- 프로세스 표의 `모듈`에서 `R`은 `rpcrt4.dll`, `P`는 `purplex-rpc.dll`, `X`는 읽지 못함입니다.
- "자기"는 조사하는 프로세스(PID 500, 경로 `C:\Program Files\PurpleXAgent\purplex-agent.exe`)입니다.
- "RPC 적용 추적기"는 RPC-001이 만든 Core의 실제 추적기입니다. "일련번호 n 문서를 썼다"는 그 추적기에 쓰기 성공을 알렸다는 뜻입니다. "적용 집합에 (pid, 이름)이 있다"는 그 프로세스의 같은 일련번호 `config_updated`를 추적기에 넣었다는 뜻입니다.
- "RPC 적용 실패 사유"는 상태 사유 중 `RPC rules not applied by hook: `로 시작하는 자리입니다.

| 수준 | 등급 | 수 | 시나리오 |
| --- | --- | --- | --- |
| `@unit @csharp` | unit | 49 | S-01~S-11, S-14, S-15, S-17~S-28, S-30~S-42, S-53~S-57, S-62~S-64, S-68, S-69, S-73 |
| `@feature @csharp` | unit | 18 | S-12, S-13, S-16, S-29, S-51, S-52, S-60, S-61, S-65~S-67, S-70~S-72, S-74~S-77 |
| `@integration @csharp` | integration | 5 | S-43~S-46, S-78 |
| `@manual @csharp` | 등급 밖 | 5 | S-47~S-50, S-79 |
| 합계 | | 77 | |

## 1. 분류

이 절은 프로세스 하나가 BR-3 표의 순서대로 한 분류에만 들어가는지, 제외 대상을 세지 않는지 확인합니다. 근거는 BR-1~5입니다.

```gherkin
Feature: 주입 조사는 프로세스를 다섯 분류 중 하나로 나눈다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-01 @unit @csharp
  Scenario Outline: 표의 위에서부터 처음 맞는 줄로 나눈다
    Given Fake 정보 포트의 프로세스 하나: 보호 <ppl>, WOW64 <wow>, 모듈 <modules>
    When 분류한다
    Then 분류는 <class>이다

    Examples:
      | ppl    | wow    | modules | class      |
      | 아니요 | 아니요 | R, P    | injected   |
      | 예     | 아니요 | X       | protected  |
      | 예     | 아니요 | R, P    | injected   |
      | 아니요 | 예     | R       | wow64      |
      | 아니요 | 예     | X       | unreadable |
      | 아니요 | 아니요 | X       | unreadable |
      | 아니요 | 아니요 | R       | missing    |
      | 아니요 | 아니요 | (없음)  | 세지 않음  |
      | 모름   | 모름   | R       | missing    |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-02 @unit @csharp
  Scenario: 모듈 이름은 대소문자를 무시하고 비교한다
    Given 모듈 목록이 "RPCRT4.DLL", "Purplex-Rpc.dll"인 프로세스
    When 분류한다
    Then 분류는 injected이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-03 @unit @csharp
  Scenario: 조사 작업의 우리 DLL 이름은 RpcHookDllPath의 파일 이름을 따른다
    Given RpcHookDllPath가 "D:\pk\custom-rpc.dll"이고 모듈이 rpcrt4.dll, custom-rpc.dll인 프로세스
    When 분류한다
    Then 분류는 injected이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-04 @unit @csharp
  Scenario: PID 0과 4는 세지 않는다
    Given PID 0과 PID 4가 모듈 X로 나오는 Fake 정보 포트
    When 조사한다
    Then 다섯 분류의 수는 모두 0이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-05 @unit @csharp
  Scenario: 조사하는 프로세스 자신은 세지 않는다
    Given 자기(PID 500)가 모듈 R로 나오는 Fake 정보 포트
    When 조사한다
    Then missing 수는 0이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-06 @unit @csharp
  Scenario: 자기와 이미지 경로가 같은 다른 프로세스도 세지 않는다
    Given 경로가 "c:\program files\purplexagent\PURPLEX-AGENT.EXE"인 PID 900 프로세스가 모듈 R로 나온다
    When 조사한다
    Then missing 수는 0이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-07 @unit @csharp
  Scenario: 조사 중 끝난 프로세스는 세지 않는다
    Given 정보를 읽을 때 "프로세스가 없음"을 돌려주는 PID 1300
    When 조사한다
    Then unreadable 수는 0이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-08 @unit @csharp
  Scenario: 결과 목록은 PID 오름차순이다
    Given 모듈 R인 PID 2210 svchost.exe, 1234 spoolsv.exe, 3000 dllhost.exe
    When 조사한다
    Then missing 목록은 (1234, spoolsv.exe), (2210, svchost.exe), (3000, dllhost.exe) 순서이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-09 @unit @csharp
  Scenario: 분류별 수와 목록 길이가 같다
    Given injected 3개, missing 2개, protected 1개, wow64 1개, unreadable 2개, RPC가 아닌 프로세스 5개
    When 조사한다
    Then 수는 injected=3 missing=2 protected=1 wow64=1 unreadable=2이다
    And 각 분류 목록의 길이는 그 수와 같다
```

## 2. 조사 실패

이 절은 프로세스 목록을 얻지 못한 경우를 개별 프로세스의 실패와 구분하는지 확인합니다. 근거는 BR-6·7입니다.

```gherkin
Feature: 조사 자체의 실패는 원인 글자로 따로 알린다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-10 @unit @csharp
  Scenario Outline: 목록 실패와 예외의 원인 글자
    Given Fake 정보 포트가 목록 읽기에서 <fault>
    When 조사한다
    Then 결과는 실패이고 원인은 "<reason>"이다

    Examples:
      | fault                                | reason                                      |
      | 오류 코드 5로 실패한다               | 프로세스 목록을 읽지 못했습니다 (오류 5)    |
      | InvalidOperationException을 던진다   | 조사 중 예외 (InvalidOperationException)    |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-11 @unit @csharp
  Scenario: 예외 메시지는 원인 글자에 넣지 않는다
    Given 메시지가 "C:\Users\alice\secret"인 예외를 던지는 Fake 정보 포트
    When 조사한다
    Then 원인 글자에 "alice"가 없다
```

## 3. 주입 조사 작업

이 절은 조사 작업이 언제 돌고 언제 돌지 않는지, 겹치지 않는지, 멈출 때와 예외 뒤에 캐시를 어떻게 다루는지 확인합니다. 근거는 BR-8~13, BR-37입니다.

```gherkin
Feature: 조사 작업은 정해진 모드와 주기로만 돈다

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-002/S-12 @feature @csharp
  Scenario Outline: 보호 모드와 주기에 따라 조사하거나 조사하지 않는다
    Given ProtectionMode <mode>, RpcInjectionProbeIntervalSec <sec>인 설정과 Fake 정보 포트, Fake 시계로 등록 함수가 조립한 조사 작업
    And 조사 작업을 시작했다
    When Fake 시계를 60초씩 두 번 옮긴다
    Then Fake 정보 포트가 프로세스 목록을 읽은 횟수는 <count>이다

    Examples:
      | mode | sec | count |
      | Both | 60  | 2     |
      | Rpc  | 60  | 2     |
      | Ldap | 60  | 0     |
      | Both | 0   | 0     |
      | Both | -5  | 0     |

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-002/S-13 @feature @csharp
  Scenario: 첫 조사는 시작하고 한 주기 뒤에 한다
    Given 주기 60초로 등록 함수가 조립하고 시작한 조사 작업과 Fake 시계
    When Fake 시계를 59초 옮긴다
    Then Fake 정보 포트가 프로세스 목록을 읽은 횟수는 0이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-14 @unit @csharp
  Scenario: 조사가 주기보다 길어도 겹치지 않는다
    Given 주기 60초로 시작한 조사 작업과, 목록을 읽을 때마다 Fake 시계를 90초 옮기는 Fake 정보 포트
    When Fake 시계가 300초에 이를 때까지 옮긴다
    Then 목록 읽기가 시작된 시각은 60초와 210초이다
    And 동시에 진행된 조사는 언제나 1개 이하이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-15 @unit @csharp
  Scenario: 조사가 끝나면 캐시를 통째로 바꾼다
    Given 이전 캐시(missing 2)와 새 조사 결과(missing 0)
    When 조사가 끝난다
    Then 캐시는 새 결과와 조사를 마친 시각을 가진다

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-002/S-16 @feature @csharp
  Scenario: 조사 작업을 멈추면 진행 중인 조사를 취소하고 캐시를 바꾸지 않는다
    Given 첫 조사(60초)는 missing 2로 끝나고 두 번째 조사(120초)는 취소될 때까지 기다리는 Fake 정보 포트
    And 등록 함수가 조립하고 시작한 조사 작업에서 Fake 시계를 120초 옮겨 두 번째 조사가 진행 중이다
    When 조사 작업을 멈춘다
    Then 조사 작업은 끝나고 캐시는 missing 2인 첫 조사 결과이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-17 @unit @csharp
  Scenario: 조사 작업의 예외는 다음 주기를 막지 않는다
    Given 첫 목록 읽기에서 InvalidOperationException을 던지고 두 번째부터 정상인 Fake 정보 포트와 주기 60초로 시작한 조사 작업
    When Fake 시계를 60초씩 두 번 옮긴다
    Then 목록 읽기 횟수는 2이고 캐시는 성공 결과이다
```

## 4. 확정 공백

이 절은 두 번 연속 빠진 같은 프로세스만 확정 공백이 되는지 확인합니다. 근거는 BR-14~16입니다.

```gherkin
Feature: 같은 프로세스가 두 번 연속 빠질 때만 확정 공백이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-18 @unit @csharp
  Scenario: 한 번 빠진 프로세스는 확정 공백이 아니다
    Given 직전 조사의 missing이 비어 있다
    When missing {(1234, spoolsv.exe)}인 조사 결과를 넣는다
    Then 확정 공백은 비어 있다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-19 @unit @csharp
  Scenario: 두 번 연속 빠진 프로세스만 확정 공백이다
    Given 직전 조사의 missing이 {(1234, spoolsv.exe)}이다
    When missing {(1234, spoolsv.exe), (2210, svchost.exe)}인 조사 결과를 넣는다
    Then 확정 공백은 {(1234, spoolsv.exe)}이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-20 @unit @csharp
  Scenario: PID가 같아도 이름이 다르면 다른 프로세스다
    Given 직전 조사의 missing이 {(1234, spoolsv.exe)}이다
    When missing {(1234, dllhost.exe)}인 조사 결과를 넣는다
    Then 확정 공백은 비어 있다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-21 @unit @csharp
  Scenario: 조사가 실패하면 다시 두 번 연속이 필요하다
    Given 직전 조사의 missing이 {(1234, spoolsv.exe)}이다
    When 실패한 조사, missing {(1234, spoolsv.exe)}인 조사를 차례로 넣는다
    Then 확정 공백은 비어 있다
```

## 5. 상태 사유

이 절은 사유 문구가 PRD·RPC-001과 글자까지 같은지, 언제 켜지고 꺼지는지, 어느 자리에 놓이는지 확인합니다. 근거는 BR-17~22, BR-36입니다.

```gherkin
Feature: 주입 조사 결과는 정해진 문구의 상태 사유가 된다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-22 @unit @csharp
  Scenario: 확정 공백 2개의 사유
    Given 확정 공백 (2210, svchost.exe), (1234, spoolsv.exe)
    When 사유를 만든다
    Then 사유는 "RPC protection not injected: spoolsv.exe(1234), svchost.exe(2210)"이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-23 @unit @csharp
  Scenario Outline: 5개를 넘으면 나머지 수를 붙인다
    Given PID 101부터 <n>개의 확정 공백(이름 p<pid>.exe)
    When 사유를 만든다
    Then 사유는 "<reason>"이다

    Examples:
      | n | reason                                                                                                   |
      | 5 | RPC protection not injected: p101.exe(101), p102.exe(102), p103.exe(103), p104.exe(104), p105.exe(105) |
      | 7 | RPC protection not injected: p101.exe(101), p102.exe(102), p103.exe(103), p104.exe(104), p105.exe(105) (+2 more) |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-24 @unit @csharp
  Scenario: 조사 실패는 모름 사유를 켜고 공백 사유를 끈다
    Given 공백 사유가 켜진 상태
    When "프로세스 목록을 읽지 못했습니다 (오류 5)" 원인의 실패 결과를 넣는다
    Then 주입 조사 사유는 "RPC injection status unknown: 프로세스 목록을 읽지 못했습니다 (오류 5)" 하나이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-25 @unit @csharp
  Scenario Outline: 조사를 끄거나 첫 조사 전이면 두 사유가 모두 꺼져 있다
    Given <state>
    When 상태 사유 목록을 읽는다
    Then "RPC protection not injected: "나 "RPC injection status unknown: "으로 시작하는 사유가 없다

    Examples:
      | state                                                   |
      | 주기 0으로 시작하고 Fake 시계를 120초 옮긴 조사 작업    |
      | 주기 60으로 시작하고 Fake 시계를 59초 옮긴 조사 작업    |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-26 @unit @csharp
  Scenario: protected, wow64, unreadable은 사유를 켜지 않는다
    Given protected 3, wow64 2, unreadable 4, missing 0인 조사 결과 두 개
    When 두 결과를 차례로 넣는다
    Then 주입 조사 사유는 없다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-27 @unit @csharp
  Scenario: 공백이 사라지면 사유가 저절로 꺼진다
    Given 확정 공백 사유가 켜진 상태
    When missing이 비어 있는 조사 결과를 넣는다
    Then 공백 사유는 없다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-28 @unit @csharp
  Scenario Outline: 캐시가 내놓는 주입 수
    Given 조사 캐시 <cache>
    When 캐시에서 주입된 수와 빠진 수를 읽는다
    Then 주입된 수는 <inj>이고 빠진 수는 <miss>이다

    Examples:
      | cache                          | inj  | miss |
      | 성공(injected 41, missing 2)   | 41   | 2    |
      | 실패                           | null | null |
      | 아직 없음                      | null | null |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-55 @unit @csharp
  Scenario: 이름이 빈 확정 공백은 물음표로 적는다
    Given 확정 공백 (1234, 빈 이름)
    When 사유를 만든다
    Then 사유는 "RPC protection not injected: ?(1234)"이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-57 @unit @csharp
  Scenario: 확정 공백 사유는 RPC 적용 실패 사유 뒤에 놓인다
    Given RPC 적용 실패 사유 "RPC rules not applied by hook: 해시 불일치 (일련번호 7, 프로세스 spoolsv.exe(1234))"와 확정 공백 사유 "RPC protection not injected: spoolsv.exe(1234)"가 켜져 있다
    When 상태 사유 목록을 읽는다
    Then 목록에서 RPC 적용 실패 사유가 확정 공백 사유보다 앞에 있다
```

## 6. 캐시만 읽는 상태

이 절은 상태 사유와 캐시를 읽는 일이 조사를 일으키지 않는지 확인합니다. 근거는 BR-11, FR-RPC-11입니다.

```gherkin
Feature: 상태를 읽어도 조사가 일어나지 않는다

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-002/S-29 @feature @csharp
  Scenario: 상태를 여러 번 읽어도 프로세스 정보 포트 호출이 늘지 않는다
    Given 등록 함수가 조립하고 시작해 한 번 조사를 마친 조사 작업과 호출을 세는 Fake 정보 포트
    When 상태 사유 목록과 캐시의 주입 수를 10번 읽는다
    Then Fake 정보 포트의 호출 수는 읽기 전과 같다
```

## 7. 적용 보고와 injected 비교

이 절은 RPC-001의 적용 보고 집합과 조사 결과를 언제 비교하는지, 상태에만 표시하는지 확인합니다. 시험은 Core의 실제 RPC 적용 추적기와 상태 사유 모음을 씁니다. 근거는 BR-23~27, BR-35, D-36·D-37입니다.

```gherkin
Feature: 적용을 보고하지 않은 injected 프로세스를 상태로 표시한다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-30 @unit @csharp
  Scenario: 두 번 연속 injected인데 보고가 없으면 사유를 켠다
    Given 일련번호 7 문서를 썼고 직전 조사 때도 현재 문서는 일련번호 7이었다
    And 적용 집합에 (2210, svchost.exe)가 있다
    And 직전 조사의 injected가 {(1234, spoolsv.exe), (2210, svchost.exe)}이다
    When injected {(1234, spoolsv.exe), (2210, svchost.exe)}인 조사 결과로 비교한다
    Then RPC 적용 실패 사유는 "RPC rules not applied by hook: 적용 보고 없음 (일련번호 7, 프로세스 spoolsv.exe(1234))"이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-31 @unit @csharp
  Scenario: 이번에 처음 injected인 프로세스는 한 번 봐준다
    Given 일련번호 7 문서를 썼고 직전 조사 때도 일련번호 7이었으며 적용 집합과 직전 injected가 비어 있다
    When 이번 injected {(1234, spoolsv.exe)}로 비교한다
    Then RPC 적용 실패 사유는 없다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-32 @unit @csharp
  Scenario: 직전 조사 뒤 새 문서를 썼으면 이번에는 비교하지 않는다
    Given 직전 조사 때 현재 문서가 일련번호 7이었고 그 뒤 일련번호 8 문서를 썼다
    And 직전 조사의 injected가 {(1234, spoolsv.exe)}이고 적용 집합은 비어 있다
    When injected {(1234, spoolsv.exe)}인 조사 결과로 비교한다
    Then RPC 적용 실패 사유는 없다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-54 @unit @csharp
  Scenario: 새 문서 때문에 건너뛴 다음 조사에서는 비교한다
    Given S-32의 비교를 마쳐 일련번호 8을 기억했고 적용 집합은 비어 있다
    When 다음 조사 결과(injected {(1234, spoolsv.exe)})로 비교한다
    Then RPC 적용 실패 사유는 "RPC rules not applied by hook: 적용 보고 없음 (일련번호 8, 프로세스 spoolsv.exe(1234))"이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-33 @unit @csharp
  Scenario: 비교는 현재 문서와 세 집합을 바꾸지 않는다
    Given 일련번호 7 문서를 썼고 보고 없는 (1234, spoolsv.exe)가 두 번 연속 injected이다
    When 비교한다
    Then 현재 RPC 문서의 일련번호·해시와 적용·거부·불일치 집합은 비교 전과 같다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-34 @unit @csharp
  Scenario: 모두 보고하면 사유가 꺼진다
    Given "적용 보고 없음 (일련번호 7, 프로세스 spoolsv.exe(1234))" 사유가 켜진 뒤 적용 집합에 (1234, spoolsv.exe)가 들어갔다
    When 같은 injected {(1234, spoolsv.exe)}인 조사 결과로 다시 비교한다
    Then RPC 적용 실패 사유는 없다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-35 @unit @csharp
  Scenario: RPC 문서가 없으면 비교하지 않는다
    Given 쓰기에 성공한 RPC 문서가 없고 직전 조사의 injected가 {(1234, spoolsv.exe)}이다
    When injected {(1234, spoolsv.exe)}인 조사 결과로 비교한다
    Then RPC 적용 실패 사유는 없다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-53 @unit @csharp
  Scenario: 조사가 실패한 뒤 첫 성공 조사에서는 사유를 그대로 둔다
    Given 일련번호 7에서 "RPC rules not applied by hook: 적용 보고 없음 (일련번호 7, 프로세스 spoolsv.exe(1234))" 사유가 켜져 있다
    When 실패한 조사, injected {(1234, spoolsv.exe), (2210, svchost.exe)}인 조사를 차례로 넣는다 (2210은 적용 보고가 없는 프로세스)
    Then RPC 적용 실패 사유는 "RPC rules not applied by hook: 적용 보고 없음 (일련번호 7, 프로세스 spoolsv.exe(1234))" 그대로이다
```

## 8. `injection` 하위 명령

이 절은 명령의 출력이 예시 파일과 바이트까지 같은지, 종료 코드가 언제나 0인지, 명령 해석과 도움말이 맞는지 확인합니다. 근거는 BR-28~31, BR-38, 4.2·4.3절입니다.

```gherkin
Feature: injection 명령은 정해진 형식으로 현황을 출력한다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-36 @unit @csharp
  Scenario: 성공 조사의 출력이 예시 파일과 같다
    Given contracts/rpc-injection/scan-success.tsv의 조사 결과
    When 출력 글자를 만든다
    Then 결과는 contracts/rpc-injection/scan-success.txt와 바이트까지 같다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-37 @unit @csharp
  Scenario: 분류가 0개이면 그 줄은 없다
    Given injected 5개만 있는 조사 결과
    When 출력 글자를 만든다
    Then 결과는 "injection: injected=5 missing=0 protected=0 wow64=0 unreadable=0\n" 한 줄이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-38 @unit @csharp
  Scenario: 실패 조사의 출력은 한 줄이다
    Given 원인 "프로세스 목록을 읽지 못했습니다 (오류 5)"의 실패 결과
    When 출력 글자를 만든다
    Then 결과는 contracts/rpc-injection/scan-failure.txt와 바이트까지 같다("injection-error: 프로세스 목록을 읽지 못했습니다 (오류 5)\n")

  # 위치: Purplex.Agent.Service.Tests / 등급: unit
  @RPC-002/S-39 @unit @csharp
  Scenario Outline: 종료 코드는 언제나 0이다
    Given <result>를 돌려주는 Fake 정보 포트
    When "injection" 인수로 명령을 실행한다
    Then 종료 코드는 0이다

    Examples:
      | result     |
      | 성공 조사  |
      | 실패 조사  |

  # 위치: Purplex.Agent.Service.Tests / 등급: unit
  @RPC-002/S-40 @unit @csharp
  Scenario: 인수가 더 있으면 잘못된 사용이다
    Given 명령줄 "injection extra"
    When 명령을 실행한다
    Then 종료 코드는 2이고 도움말이 표준 오류에 나온다

  # 위치: Purplex.Agent.Service.Tests / 등급: unit
  @RPC-002/S-41 @unit @csharp
  Scenario: 도움말에 injection 줄이 있다
    Given 명령줄 "--help"
    When 명령을 실행한다
    Then 출력에 "        purplex-agent injection" 줄과 "  injection       RPC 프로세스의 DLL 주입 현황을 출력합니다 (언제나 0)" 줄이 있다

  # 위치: Purplex.Agent.Service.Tests / 등급: unit
  @RPC-002/S-56 @unit @csharp
  Scenario: injection 명령은 우리 DLL을 purplex-rpc.dll로 본다
    Given 모듈이 rpcrt4.dll, purplex-rpc.dll인 PID 1234 spoolsv.exe와 모듈이 rpcrt4.dll, custom-rpc.dll인 PID 2210 svchost.exe를 돌려주는 Fake 정보 포트
    When "injection" 인수로 명령을 실행한다
    Then 표준 출력의 첫 줄은 "injection: injected=1 missing=1 protected=0 wow64=0 unreadable=0"이다
```

## 9. 설정 키

이 절은 `RpcInjectionProbeIntervalSec`의 기본값, 상한, 오류 문구를 확인합니다. 근거는 BR-32입니다.

```gherkin
Feature: 주입 조사 주기 설정을 읽는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-42 @unit @csharp
  Scenario Outline: 주기 값 읽기
    Given Agent:RpcInjectionProbeIntervalSec 값 <value>
    When 설정을 읽는다
    Then 결과는 <result>이다

    Examples:
      | value  | result                                                                                                                   |
      | (없음) | 60                                                                                                                       |
      | 0      | 0                                                                                                                        |
      | -1     | -1                                                                                                                       |
      | 120    | 120                                                                                                                      |
      | 86400  | 86400                                                                                                                    |
      | 86401  | 오류 "설정 오류: Agent:RpcInjectionProbeIntervalSec 값 '86401'이(가) 올바르지 않습니다 (허용: 86400 이하의 정수, 0 이하면 끔)" |
      | abc    | 오류 "설정 오류: Agent:RpcInjectionProbeIntervalSec 값 'abc'이(가) 올바르지 않습니다 (허용: 86400 이하의 정수, 0 이하면 끔)"   |
      | 1.5    | 오류 "설정 오류: Agent:RpcInjectionProbeIntervalSec 값 '1.5'이(가) 올바르지 않습니다 (허용: 86400 이하의 정수, 0 이하면 끔)"   |
```

## 10. 조사 작업의 조립

이 절은 조사 작업이 RPC 보호를 허락한 호스트에 등록되고, RPC 통로와 같은 적용 추적기·상태 사유 모음을 쓰는지 확인합니다. 근거는 BR-37입니다.

```gherkin
Feature: 조사 작업은 기본 호스트에 등록되고 RPC 통로와 같은 상태를 쓴다

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-002/S-51 @feature @csharp
  Scenario: 기본 호스트 조립에는 조사 작업이 있다
    Given 서비스 모드, ProtectionMode Both, SYSTEM 계정으로 조립한 호스트
    When 호스트의 서비스 목록에서 주입 조사 작업을 찾는다
    Then 찾을 수 있다

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-002/S-52 @feature @csharp
  Scenario: 조사 작업은 RPC 통로의 적용 추적기와 상태 사유 모음을 함께 쓴다
    Given RPC 통로 등록 함수와 조사 작업 등록 함수로 조립한 서비스 목록, 두 조사 모두 injected {(1234, spoolsv.exe)}를 돌려주는 Fake 정보 포트, Fake 시계
    And 서비스 목록의 RPC 적용 추적기에 일련번호 7 문서를 썼다고 알린 뒤 조사 작업을 시작했다
    When Fake 시계를 60초씩 두 번 옮긴다
    Then 서비스 목록의 상태 사유 모음에 "RPC rules not applied by hook: 적용 보고 없음 (일련번호 7, 프로세스 spoolsv.exe(1234))"가 있다
```

## 11. 실제 Windows에서 읽기 (integration)

이 절은 어댑터가 실제 Windows에서 프로세스 정보를 읽는지 확인합니다. 외부 시스템은 실제 Windows의 프로세스 목록과 프로세스 정보이고, 설정 값은 필요 없습니다. 어떤 프로세스에도 주입하지 않고 다른 프로세스의 메모리를 쓰지 않습니다. 시험이 띄운 32비트 프로세스는 읽기만 하고 시험이 끝나면 끕니다. 근거는 BR-1, BR-4, BR-34입니다.

```gherkin
Feature: 실제 Windows에서 프로세스 정보를 읽는다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @RPC-002/S-43 @integration @csharp
  Scenario: 프로세스 목록에 시험 자신이 있다
    Given 실제 프로세스 정보 어댑터
    When 프로세스 목록을 읽는다
    Then 시험 프로세스의 PID와 이미지 이름이 목록에 있다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @RPC-002/S-44 @integration @csharp
  Scenario: 시험 자신의 모듈 목록에 rpcrt4.dll이 있다
    Given 실제 프로세스 정보 어댑터
    When 시험 프로세스의 모듈 목록을 읽는다
    Then 목록에 "rpcrt4.dll"이 대소문자 무시로 있다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @RPC-002/S-45 @integration @csharp
  Scenario: 32비트 시험 프로세스는 WOW64로 나온다
    Given 시험이 띄운 32비트 프로세스("%SystemRoot%\SysWOW64\cmd.exe /k")
    When 그 프로세스의 WOW64 여부를 읽는다
    Then 값은 예이다
    And 시험이 끝나면 그 프로세스를 끝낸다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @RPC-002/S-46 @integration @csharp
  Scenario: 끝난 프로세스는 "프로세스가 없음"으로 나온다
    Given 시험이 띄웠다가 끝낸 프로세스의 PID
    When 그 PID의 정보를 읽는다
    Then 결과는 "프로세스가 없음"이다
```

## 12. 실제 DC 확인 (manual)

이 절은 실제 RPC 프로세스가 많은 테스트 DC에서 사람이 확인합니다. RPC-003의 DC 시험과 같은 환경에서 하고 `docs/e2e-test-scenario.md`에 같은 ID로 둡니다. 서비스 상태 단계는 통로·주입·조사가 연결된 서비스로 실행합니다. `injection` 명령은 독립적인 읽기 전용 조사로 실행합니다.

```gherkin
Feature: 테스트 DC에서 주입 가시성이 실제와 맞는다

  # 위치: docs/e2e-test-scenario.md / 등급: manual
  @RPC-002/S-47 @manual @csharp
  Scenario: injection 명령의 수가 실제 프로세스와 맞다
    Given 에이전트가 RPC 보호 중인 테스트 DC(WS2022)
    When 관리자 콘솔에서 purplex-agent.exe injection을 실행한다
    Then 첫 줄이 "injection: "으로 시작하고 missing이 0이며 종료 코드는 0이다
    And Process Explorer로 본 purplex-rpc.dll이 든 프로세스 수가 injected 수와 같다
    And 보안 제품(EDR)이 LSASS 읽기 경고를 남겼는지 기록한다

  # 위치: docs/e2e-test-scenario.md / 등급: manual
  @RPC-002/S-48 @manual @csharp
  Scenario: 빠진 프로세스가 두 번째 조사에서 상태 fail이 된다
    Given RpcInjectionProbeIntervalSec 60, 주입을 막아 둔 시험용 RPC 서비스 하나
    When 그 서비스를 시작하고 3분을 기다린다
    Then 상태 사유에 "RPC protection not injected: <그 서비스 이름>(<PID>)"이 있다
    And 그 서비스를 멈추면 다음 두 조사 안에 사유가 사라진다

  # 위치: docs/e2e-test-scenario.md / 등급: manual
  @RPC-002/S-49 @manual @csharp
  Scenario: RunAsPPL이 켜진 DC에서 LSASS는 protected로 나오고 fail이 아니다
    Given RunAsPPL이 켜진 테스트 DC
    When injection 명령을 실행한다
    Then "protected: <PID> lsass.exe" 줄이 있다
    And 상태 사유에 lsass.exe가 없다

  # 위치: docs/e2e-test-scenario.md / 등급: manual
  @RPC-002/S-50 @manual @csharp
  Scenario: LDAP 전용 모드에서는 조사하지 않는다
    Given ProtectionMode Ldap인 테스트 DC와 주입을 막아 둔 시험용 RPC 서비스 하나
    When 서비스를 시작하고 3분을 기다린다
    Then 상태 사유에 "RPC protection not injected: "나 "RPC injection status unknown: "으로 시작하는 사유가 없다
```

## 13. 주입 대상 선정과 시도

이 절은 승인된 BR-40~BR-59의 대상·통로 준비·한 번 시도·LSASS 공용 표시·알림 복구·종료를 확인합니다. 실제 Windows의 WMI와 프로세스 정보 읽기는 integration이며, 실제 주입은 manual에서만 실행합니다.

```gherkin
Feature: RPC 프로세스에 한 번 주입하고 상태를 확인한다

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-002/S-60 @feature @csharp
  Scenario: 통로 준비 뒤 주입과 지연 조사를 시작한다
    Given 서비스·SYSTEM·Rpc 모드와 Fake OS 포트
    When 시작 경로 실행
    Then 문서 쓰기와 첫 파이프 만들기 성공 뒤 알림 등록, 전체 조회, 주입 작업, 지연 조사 시작이 순서대로 진행됨
```

```gherkin
Feature: RPC 프로세스에 한 번 주입하고 상태를 확인한다

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-002/S-61 @feature @csharp
  Scenario: 안전 잠금이 거절하면 주입과 알림을 시작하지 않는다
    Given 콘솔·비SYSTEM·Ldap 모드를 각각 준비
    When 호스트 실행
    Then RPC 주입과 WMI 포트를 한 번도 부르지 않음
```

```gherkin
Feature: RPC 프로세스에 한 번 주입하고 상태를 확인한다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-62 @unit @csharp
  Scenario: RPC 주입 후보를 같은 기준으로 고른다
    Given 미주입·64비트·일반 서비스·유효한 생성 시각
    When 후보 판정
    Then 대상이 됨. 보호·WOW64·자기·같은 이미지·PID 0·4·종료는 제외됨
```

```gherkin
Feature: RPC 프로세스에 한 번 주입하고 상태를 확인한다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-63 @unit @csharp
  Scenario: 서비스 토큰 기준이 주입과 조사에 함께 적용된다
    Given SYSTEM 사용자, 켜진 서비스 그룹, 일반 사용자, 토큰 모름
    When 대상과 조사 판정
    Then 앞의 둘은 대상, 일반 사용자는 제외, 모름은 unreadable이며 주입하지 않음. 이미 DLL이 보이면 injected
```

```gherkin
Feature: RPC 프로세스에 한 번 주입하고 상태를 확인한다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-64 @unit @csharp
  Scenario: 모르는 대상 정보가 있으면 주입하지 않는다
    Given 생성 시각·이미지 전체 경로·비트 수·보호 여부 중 하나를 모름
    When 후보 처리
    Then 주입하지 않고 생성 시각이나 전체 경로를 나중에 읽을 수 있으면 첫 시도가 가능하다
    And 경로를 모르는 것만으로 조사 대상에서 제외하지 않는다
```

```gherkin
Feature: RPC 프로세스에 한 번 주입하고 상태를 확인한다

  # 위치: Purplex.Agent.Core.Tests (Features) / 등급: unit
  @RPC-002/S-65 @feature @csharp
  Scenario: 등록 중 생성과 전체 조회가 겹쳐도 한 번만 시도한다
    Given 알림 등록 중 생긴 프로세스와 겹치는 전체 조회
    When 두 경로의 후보 처리
    Then 같은 프로세스를 놓치지 않고 한 번만 시도함
```

```gherkin
Feature: RPC 프로세스에 한 번 주입하고 상태를 확인한다

  # 위치: Purplex.Agent.Core.Tests (Features) / 등급: unit
  @RPC-002/S-66 @feature @csharp
  Scenario: 늦게 RPC 모듈을 불러온 프로세스에 첫 주입을 한다
    Given 처음에는 RPC 모듈이 없고 다음 조사에서 missing인 서비스
    When 조사 결과 처리
    Then 아직 시도하지 않았으므로 첫 주입을 함
```

```gherkin
Feature: RPC 프로세스에 한 번 주입하고 상태를 확인한다

  # 위치: Purplex.Agent.Core.Tests (Features) / 등급: unit
  @RPC-002/S-67 @feature @csharp
  Scenario: 실패한 프로세스는 알림으로는 다시 시도하지 않고 확실한 실패만 정기 조사가 다시 시도한다
    Given 주입 실패(대상 열기)·시간 초과·예외를 각각 돌려주는 Fake
    When 중복 알림을 전달한 뒤 정기 조사가 그 프로세스를 missing으로 보냄
    Then 알림으로는 한 번만 시도함. 정기 조사 뒤에는 대상 열기 실패만 두 번째 시도를 하고 시간 초과와 예외는 그대로 한 번
```

```gherkin
Feature: RPC 프로세스에 한 번 주입하고 상태를 확인한다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-68 @unit @csharp
  Scenario: PID 재사용은 생성 시각으로 구분한다
    Given 같은 PID와 이름이지만 생성 시각이 바뀐 프로세스
    When 후보 처리
    Then 새 프로세스는 첫 시도가 가능함. 대상 핸들의 생성 시각이 다르면 메모리를 바꾸지 않음
```

```gherkin
Feature: RPC 프로세스에 한 번 주입하고 상태를 확인한다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-69 @unit @csharp
  Scenario: RPC 시도는 공용 주입 순서와 자원 정리를 따른다
    Given 기존 주입 포트의 성공·단계별 실패·대기 시간 초과
    When RPC 시도 한 번 실행
    Then LDAP-002의 호출 순서·모듈 확인·정리 규칙을 지키고 재시도하지 않음
```

```gherkin
Feature: RPC 프로세스에 한 번 주입하고 상태를 확인한다

  # 위치: Purplex.Agent.Service.Tests, Purplex.Agent.Communication.Tests (Features) / 등급: unit
  @RPC-002/S-70 @feature @csharp
  Scenario: 통로 실패 뒤 복구되면 미시도 대상을 확인한다
    Given 문서 쓰기 실패 또는 첫 파이프 만들기 실패
    When 시작 후 통로 재시도 성공
    Then 실패 중에는 주입하지 않으며 10초 재시도 성공 뒤 미시도 대상을 다시 확인한다
    And 현재 문서가 이미 생겼으면 시작 문서를 다시 쓰지 않으며 파이프 연결 도착은 필요 없다
```

```gherkin
Feature: RPC 프로세스에 한 번 주입하고 상태를 확인한다

  # 위치: Purplex.Agent.Core.Tests (Features) / 등급: unit
  @RPC-002/S-71 @feature @csharp
  Scenario: RPC 전용 모드도 LSASS 크래시 방지 표시를 따른다
    Given Rpc 모드 LSASS와 차단·손상된 크래시 방지 표시
    When LSASS와 다른 서비스 후보 처리
    Then LSASS만 건너뛰고 다른 서비스에는 시도함
```

```gherkin
Feature: RPC 프로세스에 한 번 주입하고 상태를 확인한다

  # 위치: Purplex.Agent.Core.Tests (Features) / 등급: unit
  @RPC-002/S-72 @feature @csharp
  Scenario: 두 보호의 LSASS 주입이 표시와 잠금을 함께 쓴다
    Given Both 모드에서 두 보호가 동시에 LSASS를 요청
    When 두 경로 실행
    Then 주입은 겹치지 않고 활성 위험 구간마다 표시 값은 한 번 증가한다
    And 한 성공 또는 불확실 결과가 있으면 되돌리지 않는다
```

```gherkin
Feature: RPC 프로세스에 한 번 주입하고 상태를 확인한다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-73 @unit @csharp
  Scenario: 재연결과 보호 보고에 따라 공용 표시를 정리한다
    Given LSASS의 기존 DLL과 공용 표시, 제어 가능한 시계
    When 재연결과 보호 시작·해제 보고
    Then 중복 주입·표시 증가가 없고 신규 보호의 시작 보고와 기존 DLL의 재연결 성공 뒤 10분에 맞춰 표시를 정리한다
    And 비참여로 확정된 보호는 기다리지 않으며 참여 보호의 해제 보고는 시간 재기를 멈춘다
    And 기존 RPC DLL은 현재 LSASS에 연결한 대상의 확인된 config_updated 또는 config_rejected를 재연결 증거로 인정하며 신규 주입은 protection_added가 필요하다
    And config_rejected의 규칙 적용 실패 상태는 별도로 남는다
    And 이전 표시를 지운 뒤 비참여 보호가 늦게 처음 주입에 참여하면 새 위험 구간의 표시를 만든다
```

```gherkin
Feature: RPC 프로세스에 한 번 주입하고 상태를 확인한다

  # 위치: Purplex.Agent.Core.Tests (Features) / 등급: unit
  @RPC-002/S-74 @feature @csharp
  Scenario: 대기열 한도와 중복 제거가 첫 시도 기회를 보존한다
    Given 중복 후보와 1024개가 찬 대기열
    When 추가 알림과 다음 조사 전달
    Then 주입이 겹치지 않으며 버린 후보는 미시도로 남음. 경고는 60초에 한 번이고 다음 조사로 보완됨
```

```gherkin
Feature: RPC 프로세스에 한 번 주입하고 상태를 확인한다

  # 위치: Purplex.Agent.Injection.Tests (Features), Core.Tests / 등급: unit
  @RPC-002/S-75 @feature @csharp
  Scenario: 잘못된 알림을 버리고 WMI 구독을 복구한다
    Given WMI 등록 실패·구독 중단·잘못된 PID, Fake 시계
    When 10초씩 시간 진행
    Then 잘못된 알림을 버리고 구독을 다시 시도함. 전체 조회·정기 조사는 유지됨
```

```gherkin
Feature: RPC 프로세스에 한 번 주입하고 상태를 확인한다

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-002/S-76 @feature @csharp
  Scenario: 중지 뒤 다음 주입을 시작하지 않는다
    Given 진행 중인 시도와 대기 후보, 제어 가능한 중지 요청
    And 대기열 초과 경고, 취소 콜백 또는 제한 시간 경고의 로그 창구가 장벽에서 기다릴 수 있다
    When 서비스 중지
    Then 구독과 후보 수신에 중지를 요청하고 새 주입을 시작하지 않는다
    And 취소 콜백 완료와 주입·조사 종료의 대기는 모두 같은 10초 안에 있다
    And 10초 뒤에도 호출이 남으면 경고 전달을 한 번 요청한 뒤 로그 창구의 호출 완료를 기다리지 않고 반환한다
    And 경고 요청과 전달 완료 또는 실패를 구분해 확인할 수 있으며 로그 장벽을 풀면 요청한 경고가 전달된다
    And 진행 중인 호출의 핸들과 취소 상태는 먼저 해제하지 않으며 호출이 끝난 뒤 정리한다
```

```gherkin
Feature: RPC 프로세스에 한 번 주입하고 상태를 확인한다

  # 위치: Purplex.Agent.Service.Tests (Features) / 등급: unit
  @RPC-002/S-77 @feature @csharp
  Scenario: 조사를 꺼도 전체 조회와 새 프로세스 알림은 동작한다
    Given 조사 주기 0과 새 서비스 알림
    When 시작 후 알림 전달
    Then 전체 조회·알림 주입은 동작하고 정기 조사와 조사에 의한 후보 보완은 없음
```

```gherkin
Feature: RPC 프로세스에 한 번 주입하고 상태를 확인한다

  # 위치: Purplex.Agent.Integration.Tests / 등급: integration
  @RPC-002/S-78 @integration @csharp
  Scenario: 실제 Windows의 생성 알림과 프로세스 정보를 읽는다
    Given 실제 Windows의 읽기 포트와 WMI 구독
    When 시험이 일반 프로세스를 만들고 종료
    Then 생성 알림과 생성 시각을 읽고 구독을 정리함. 어떤 프로세스에도 주입하지 않음
```

```gherkin
Feature: RPC 프로세스에 한 번 주입하고 상태를 확인한다

  # 위치: docs/e2e-test-scenario.md / 등급: manual
  @RPC-002/S-79 @manual @csharp
  Scenario: 테스트 DC에서 RPC 주입과 공용 크래시 방지를 확인한다
    Given WS2022·WS2016, Rpc·Both, PPL 켬·끔, 서비스 계정별 시험
    When 서비스 시작·새 RPC 서비스 시작·재시작
    Then 실제 보호와 적용 보고, 사용자 프로세스 제외, 늦은 RPC 시작, LSASS 크래시 방지와 종료를 확인하고 결과를 기록함
```

## 변경 이력

| 날짜 | 내용 | 근거 |
| --- | --- | --- |
| 2026-11-16 | S-64 전체 경로 확인, S-72·S-73 활성 위험 구간과 재연결 증거·늦은 첫 참여를 명확히 함. S-70 위치를 Service·Communication 기능 시험으로 보완함 | 승인된 안전 요구와 실제 시험 경계를 맞춤. 새 허용·차단 방향 변경 없음 |
| 2026-11-16 | S-76에 대기열 로그·취소 콜백·제한 시간 경고 지연을 추가하고 경고 요청과 로그 창구의 호출 완료·실패를 구분함. 기존 주입·조회 장벽 시험은 유지함 | 사용자 승인된 종료 상한을 구체화함. 경고 필수성이나 허용·차단 방향을 바꾸지 않음 |
