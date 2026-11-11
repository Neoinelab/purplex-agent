# RPC-002 시나리오

이 문서는 RPC 주입 가시성의 동작을 테스트할 수 있는 예로 적습니다. 동작 규칙은 같은 폴더의 `spec.md`에 있습니다.

규칙: 시나리오마다 첫 줄 태그에 ID 하나, 검증 수준 하나, 언어(`@csharp`)를 적습니다. When은 하나만 쓰고, Then에는 확인할 수 있는 결과만 씁니다. 각 시나리오 위의 `# 위치:` 주석은 테스트를 둘 곳과 등급입니다.

- `@unit`과 `@feature`는 unit 등급이고 빌드 단계에서 돕니다. `@integration`은 `tools/run-integration-tests.ps1`로만 돕니다. `@manual`은 사람이 테스트 DC에서 실행합니다.
- 자동 시험은 어떤 프로세스에도 주입하지 않습니다. 조사는 Fake 프로세스 정보 포트로만 흐름을 시험합니다.
- 출력 형식은 C#만 쓰므로 `@contract`가 아니라 fixture를 읽는 `@unit`입니다.
- 3.7절(주입 대상·시도)의 시나리오는 사람이 S-60부터 씁니다.

표기 약속입니다.

- "Fake 정보 포트"는 프로세스마다 BR-1의 정보를 시험이 정해 돌려줍니다. 목록 읽기를 오류 코드로 실패시키거나 예외를 던질 수 있습니다.
- "Fake 시계"는 테스트가 시간을 직접 옮기는 `TimeProvider`입니다.
- 프로세스 표의 `모듈`에서 `R`은 `rpcrt4.dll`, `P`는 `purplex-rpc.dll`, `X`는 읽지 못함입니다.
- "자기"는 조사하는 프로세스(PID 500, 경로 `C:\Program Files\PurpleXAgent\purplex-agent.exe`)입니다.

| 수준 | 등급 | 수 | 시나리오 |
| --- | --- | --- | --- |
| `@unit @csharp` | unit | 38 | S-01~S-11, S-14, S-15, S-17~S-28, S-30~S-42 |
| `@feature @csharp` | unit | 4 | S-12, S-13, S-16, S-29 |
| `@integration @csharp` | integration | 4 | S-43~S-46 |
| `@manual @csharp` | 등급 밖 | 4 | S-47~S-50 |
| 합계 | | 50 | |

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
  Scenario: 우리 DLL 이름은 RpcHookDllPath의 파일 이름을 따른다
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

이 절은 조사 작업이 언제 돌고 언제 돌지 않는지, 겹치지 않는지, 끝날 때 캐시를 어떻게 다루는지 확인합니다. 근거는 BR-8~13입니다.

```gherkin
Feature: 조사 작업은 정해진 모드와 주기로만 돈다

  # 위치: Purplex.Agent.Service.Tests / 등급: unit
  @RPC-002/S-12 @feature @csharp
  Scenario Outline: 보호 모드와 주기에 따라 조사 작업을 돌린다
    Given ProtectionMode <mode>, RpcInjectionProbeIntervalSec <sec>로 시작한 서비스 호스트와 Fake 시계
    When Fake 시계를 120초 옮긴다
    Then 조사 횟수는 <count>이다

    Examples:
      | mode | sec | count |
      | Both | 60  | 2     |
      | Rpc  | 60  | 2     |
      | Ldap | 60  | 0     |
      | Both | 0   | 0     |
      | Both | -5  | 0     |

  # 위치: Purplex.Agent.Service.Tests / 등급: unit
  @RPC-002/S-13 @feature @csharp
  Scenario: 첫 조사는 시작하고 한 주기 뒤에 한다
    Given 주기 60초로 시작한 조사 작업과 Fake 시계
    When Fake 시계를 59초 옮긴다
    Then 조사 횟수는 0이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-14 @unit @csharp
  Scenario: 조사가 주기보다 길어도 겹치지 않는다
    Given 주기 60초이고 조사 한 번에 90초가 걸리는 Fake 정보 포트
    When Fake 시계를 300초 옮긴다
    Then 동시에 진행된 조사는 언제나 1개 이하이다
    And 두 번째 조사는 첫 조사가 끝나고 60초 뒤에 시작한다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-15 @unit @csharp
  Scenario: 조사가 끝나면 캐시를 통째로 바꾼다
    Given 이전 캐시(missing 2)와 새 조사 결과(missing 0)
    When 조사가 끝난다
    Then 캐시는 새 결과와 조사를 마친 시각을 가진다

  # 위치: Purplex.Agent.Service.Tests / 등급: unit
  @RPC-002/S-16 @feature @csharp
  Scenario: 서비스가 끝나면 진행 중인 조사를 취소하고 캐시를 바꾸지 않는다
    Given 조사가 진행 중인 서비스 호스트와 이전 캐시
    When 호스트를 멈춘다
    Then 조사 작업은 끝나고 캐시는 이전 값이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-17 @unit @csharp
  Scenario: 조사 작업의 예외는 다음 주기를 막지 않는다
    Given 첫 조사에서 예외를 던지고 두 번째부터 정상인 Fake 정보 포트
    When 두 주기가 지난다
    Then 첫 결과는 조사 실패이고 두 번째 결과는 성공이다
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

이 절은 사유 문구가 PRD와 글자까지 같은지, 언제 켜지고 꺼지는지 확인합니다. 근거는 BR-17~22입니다.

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
    Then 사유는 "RPC injection status unknown: 프로세스 목록을 읽지 못했습니다 (오류 5)" 하나이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-25 @unit @csharp
  Scenario: 조사를 끄거나 첫 조사 전이면 두 사유가 모두 꺼져 있다
    Given 조사를 끈 설정, 또는 아직 조사하지 않은 캐시
    When 사유를 계산한다
    Then "RPC protection not injected"와 "RPC injection status unknown" 사유는 없다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-26 @unit @csharp
  Scenario: protected, wow64, unreadable은 사유를 켜지 않는다
    Given protected 3, wow64 2, unreadable 4, missing 0인 두 번 연속 조사 결과
    When 사유를 계산한다
    Then 주입 관련 사유는 없다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-27 @unit @csharp
  Scenario: 공백이 사라지면 사유가 저절로 꺼진다
    Given 확정 공백 사유가 켜진 상태
    When missing이 비어 있는 조사 결과를 넣는다
    Then 공백 사유는 없다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-28 @unit @csharp
  Scenario Outline: 상태 정보의 주입 수
    Given 캐시 <cache>
    When 상태 정보의 RPC 주입 수를 읽는다
    Then 주입된 수는 <inj>이고 빠진 수는 <miss>이다

    Examples:
      | cache                          | inj  | miss |
      | 성공(injected 41, missing 2)   | 41   | 2    |
      | 실패                           | null | null |
      | 아직 없음                      | null | null |
```

## 6. 캐시만 읽는 상태 계산

이 절은 상태 계산이 프로세스를 새로 띄우거나 직접 조사하지 않는지 확인합니다. 근거는 BR-11, FR-RPC-11입니다.

```gherkin
Feature: 상태 계산은 조사 캐시만 읽는다

  # 위치: Purplex.Agent.Service.Tests / 등급: unit
  @RPC-002/S-29 @feature @csharp
  Scenario: 상태를 여러 번 계산해도 조사와 프로세스 실행이 늘지 않는다
    Given 조사 캐시가 채워진 서비스 호스트와 호출을 세는 Fake 정보 포트·Fake 프로세스 실행기
    When 상태를 10번 계산한다
    Then Fake 정보 포트의 호출 수와 Fake 프로세스 실행기의 호출 수는 변하지 않는다
```

## 7. 적용 보고와 injected 비교

이 절은 RPC-001의 적용 보고 집합과 조사 결과를 비교해 상태에만 표시하는지 확인합니다. 근거는 BR-23~27, D-36·D-37입니다.

```gherkin
Feature: 적용을 보고하지 않은 injected 프로세스를 상태로 표시한다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-30 @unit @csharp
  Scenario: 두 번 연속 injected인데 보고가 없으면 사유를 켠다
    Given 현재 문서(일련번호 7)가 마지막 조사보다 먼저 쓰였고 적용 보고 집합이 {(2210, svchost.exe)}이다
    And 직전 조사와 이번 조사 모두 injected가 {(1234, spoolsv.exe), (2210, svchost.exe)}이다
    When 비교한다
    Then 판단에 넘긴 목록은 (1234, spoolsv.exe), (2210, svchost.exe)이다
    And 사유는 "RPC rules not applied by hook: 적용 보고 없음 (일련번호 7, 프로세스 spoolsv.exe(1234))"이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-31 @unit @csharp
  Scenario: 이번에 처음 injected인 프로세스는 한 번 봐준다
    Given 적용 보고 집합이 비어 있고 직전 injected가 비어 있다
    When 이번 injected {(1234, spoolsv.exe)}로 비교한다
    Then 적용 보고 없음 사유는 없다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-32 @unit @csharp
  Scenario: 새 문서가 마지막 조사보다 늦게 쓰였으면 비교하지 않는다
    Given 마지막 조사 10:00:00, 새 문서 10:00:30, 적용 보고 집합이 비어 있다
    When 10:01:00 조사 결과로 비교한다
    Then 적용 보고 없음 판단을 부르지 않고 사유는 이전 값 그대로이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-33 @unit @csharp
  Scenario: 비교는 규칙 파일과 공유 메모리를 건드리지 않는다
    Given 호출을 기록하는 Fake 규칙 파일·Fake 공유 메모리와 보고 없는 injected 프로세스
    When 비교한다
    Then 두 Fake의 쓰기 호출 수는 0이다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-34 @unit @csharp
  Scenario: 모두 보고하면 사유가 꺼진다
    Given 적용 보고 없음 사유가 켜진 상태
    When 비교 대상 전부가 적용 보고 집합에 있는 결과로 비교한다
    Then 적용 보고 없음 사유는 없다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-35 @unit @csharp
  Scenario: RPC 문서가 없거나 조사를 끄면 비교하지 않고 사유를 끈다
    Given 적용 보고 없음 사유가 켜진 상태
    When RPC 문서가 없는 상태로 비교한다
    Then 판단 결과로 빈 목록을 넘기고 적용 보고 없음 사유는 없다
```

## 8. `injection` 하위 명령

이 절은 명령의 출력이 fixture와 바이트까지 같은지, 종료 코드가 언제나 0인지 확인합니다. 근거는 BR-28~31, 4.2절입니다.

```gherkin
Feature: injection 명령은 정해진 형식으로 현황을 출력한다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-36 @unit @csharp
  Scenario: 성공 조사의 출력이 fixture와 같다
    Given contracts/rpc-injection/sample-scan.input의 조사 결과
    When 출력 글자를 만든다
    Then 결과는 contracts/rpc-injection/sample-scan.txt와 바이트까지 같다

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
    Then 결과는 "injection-error: 프로세스 목록을 읽지 못했습니다 (오류 5)\n"이다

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
    When 명령을 해석한다
    Then 종료 코드는 2이고 도움말이 표준 오류에 나온다

  # 위치: Purplex.Agent.Service.Tests / 등급: unit
  @RPC-002/S-41 @unit @csharp
  Scenario: 도움말에 injection 줄이 있다
    Given 명령줄 "--help"
    When 명령을 실행한다
    Then 출력에 "  injection         RPC 프로세스의 DLL 주입 현황을 출력합니다 (언제나 0)" 줄이 있다
```

## 9. 설정 키

이 절은 `RpcInjectionProbeIntervalSec`의 기본값과 오류 문구를 확인합니다. 근거는 BR-32입니다.

```gherkin
Feature: 주입 조사 주기 설정을 읽는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @RPC-002/S-42 @unit @csharp
  Scenario Outline: 주기 값 읽기
    Given Agent:RpcInjectionProbeIntervalSec 값 <value>
    When 설정을 읽는다
    Then 결과는 <result>이다

    Examples:
      | value  | result                                                                                                   |
      | (없음) | 60                                                                                                       |
      | 0      | 0                                                                                                        |
      | -1     | -1                                                                                                       |
      | 120    | 120                                                                                                      |
      | abc    | 오류 "설정 오류: Agent:RpcInjectionProbeIntervalSec 값 'abc'이(가) 올바르지 않습니다 (허용: 정수, 0 이하면 끔)" |
```

## 10. 실제 Windows에서 읽기 (integration)

이 절은 어댑터가 실제 Windows에서 프로세스 정보를 읽는지 확인합니다. 어떤 프로세스에도 주입하지 않습니다. 근거는 BR-1, BR-34입니다.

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

## 11. 실제 DC 확인 (manual)

이 절은 실제 RPC 프로세스가 많은 테스트 DC에서 사람이 확인합니다. RPC-003의 DC 시험과 같은 환경에서 하고 `docs/e2e-test-scenario.md`에 같은 ID로 둡니다.

```gherkin
Feature: 테스트 DC에서 주입 가시성이 실제와 맞는다

  # 위치: docs/e2e-test-scenario.md / 등급: manual
  @RPC-002/S-47 @manual @csharp
  Scenario: injection 명령의 수가 실제 프로세스와 맞다
    Given 에이전트가 RPC 보호 중인 테스트 DC(WS2022)
    When 관리자 콘솔에서 purplex-agent.exe injection을 실행한다
    Then 첫 줄이 "injection: "으로 시작하고 missing이 0이며 종료 코드는 0이다
    And Process Explorer로 본 purplex-rpc.dll이 든 프로세스 수가 injected 수와 같다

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
    Given ProtectionMode Ldap인 테스트 DC
    When 서비스를 시작하고 3분을 기다린다
    Then 로그에 주입 조사 기록이 없고 상태 정보의 RPC 주입 수는 null이다
```

## 12. 주입 대상 선정과 시도 (사람 작성 자리)

S-60~S-79는 spec 3.7절과 함께 사람이 씁니다.
