# LDAP-005 시나리오

이 문서는 LDAP-005 스펙의 동작 규칙을 테스트할 수 있는 예로 적습니다. 규칙은 같은 폴더의 `spec.md`에 있고, 이 문서는 입력과 기대 결과를 보여 줍니다.

표기 약속은 다음과 같습니다.

- 시나리오마다 첫 줄 태그에 ID 하나, 검증 수준 하나, 언어를 적습니다. 수준은 `@unit`(코드 한 덩어리), `@contract`(C#과 C++가 같은 예시 파일을 읽음), `@manual`(사람이 테스트 DC에서 시험)입니다. 언어는 `@native`(C++)와 `@csharp`(C#)입니다.
- `@unit`과 `@contract`는 unit 등급이라 빌드 단계에서 돕니다. `@manual`은 `docs/e2e-test-scenario.md`에 같은 ID의 행을 둡니다.
- 각 시나리오 위의 `# 위치:` 주석은 테스트를 둘 곳입니다.
- When은 하나만 쓰고, Then에는 확인할 수 있는 결과만 씁니다.
- 시간은 가짜 시계의 밀리초로 적습니다. "0밀리초"는 `protection_added`를 보낸 시각입니다.
- "보고 주기"는 DLL이 누적 수 보고(`dll_counters`)를 보낼 때인지 확인하는 간격입니다. "머리말 +24"는 공유 메모리 머리말의 위치 24부터 4바이트(little-endian)입니다.
- 누적 수 다섯 개는 `ConnectionsDropped`, `EventsLost`, `OtherLost`, `DiagnosticsLost`, `FaultsCaught` 순서로 `(a, b, c, d, e)`처럼 적습니다.

| 수준·언어 | 등급 | 수 | 시나리오 |
| --- | --- | --- | --- |
| `@unit @csharp` | unit | 5 | S-01~S-05 |
| `@contract @native @csharp` | unit | 3 | S-06~S-08 |
| `@unit @native` | unit | 8 | S-09~S-15, S-18 |
| `@manual @native` | 등급 밖 | 2 | S-16, S-17 |
| 합계 | | 18 | |

기존 스펙의 시나리오 LDAP-004/S-21, RPC-003/S-50·S-61, LDAP-001/S-01, RPC-001/S-05는 ID를 그대로 두고 기대값만 바뀝니다(스펙 10절). 이 문서에는 다시 적지 않습니다.

## 1. 설정 키 읽기

이 절은 에이전트가 `DllCounterReportIntervalSec`을 읽어 기본값, 허용 범위, 잘못된 값을 기존 키와 같은 방식으로 다루는지 확인합니다. 근거는 BR-1~BR-4입니다.

```gherkin
Feature: 운영자는 설정 파일로 DLL의 누적 수 보고 주기를 정한다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-005/S-01 @unit @csharp
  Scenario: 설정 키가 없으면 보고 주기는 30초이다
    Given Agent 구역에 DllCounterReportIntervalSec 키가 없는 설정 값
    When 에이전트가 설정을 읽는다
    Then 설정 결과는 성공이고 보고 주기는 30이다
    And 오류 목록은 비어 있다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-005/S-02 @unit @csharp
  Scenario Outline: 1부터 3600까지의 정수는 그대로 보고 주기가 된다
    Given Agent:DllCounterReportIntervalSec 값이 "<value>"인 설정 값
    When 에이전트가 설정을 읽는다
    Then 설정 결과는 성공이고 보고 주기는 <seconds>이다

    Examples:
      | value | seconds |
      | 1     | 1       |
      | 10    | 10      |
      | 30    | 30      |
      | 3600  | 3600    |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-005/S-03 @unit @csharp
  Scenario Outline: 범위 밖이거나 정수가 아닌 값은 기존 키와 같은 설정 오류가 된다
    Given Agent:DllCounterReportIntervalSec 값이 "<value>"인 설정 값
    When 에이전트가 설정을 읽는다
    Then 설정 결과는 실패이다
    And 오류 목록은 "설정 오류: Agent:DllCounterReportIntervalSec 값 '<value>'이(가) 올바르지 않습니다 (허용: 1~3600)" 한 줄이다

    Examples:
      | value |
      | 0     |
      | 3601  |
      | -5    |
      | abc   |
      | 10.5  |
```

## 2. 에이전트가 머리말에 값을 쓰기

이 절은 에이전트가 문서를 쓸 때마다 머리말 +24에 보고 주기를 쓰고, LDAP과 RPC 공유 메모리에 같은 값이 넘어가는지 확인합니다. 근거는 BR-5~BR-9입니다. 공유 메모리는 테스트용 바이트 배열로 흉내 냅니다.

```gherkin
Feature: 에이전트는 설정한 보고 주기를 규칙 문서와 함께 DLL에 넘긴다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-005/S-04 @unit @csharp
  Scenario: 문서를 쓸 때마다 머리말 +24에 보고 주기를 쓰고 +28은 0으로 둔다
    Given 보고 주기 10으로 만든 공유 메모리 쓰기와 처음 만든(모두 0인) 메모리
    When 에이전트가 문서 두 개를 차례로 쓴다
    Then 두 번 모두 쓰기 결과는 성공이다
    And 각 쓰기 뒤 머리말 위치 24부터 4바이트는 "0a000000"이다
    And 각 쓰기 뒤 머리말 위치 28부터 4바이트는 "00000000"이다
    And 머리말의 식별자, 형식 버전 1, 칸 크기는 보고 주기가 없을 때와 같다

  # 위치: Purplex.Agent.Service.Tests / 등급: unit
  @LDAP-005/S-05 @unit @csharp
  Scenario: 설정 값 하나가 LDAP과 RPC 공유 메모리 쓰기에 함께 넘어간다
    Given Agent:DllCounterReportIntervalSec이 10인 설정으로 조립한 에이전트
    When 조립에서 LDAP용과 RPC용 공유 메모리 쓰기 설정을 꺼낸다
    Then 두 쓰기 설정의 보고 주기는 모두 10이다
    And LDAP의 줄 상한은 NativeEventQueueMaxLines, RPC의 줄 상한은 RpcNativeEventQueueMaxLines 그대로이다
```

## 3. C#과 C++가 같은 예시를 쓰고 읽기

이 절은 C#이 쓴 머리말 바이트가 `contracts/shared-rule-memory/`의 예시와 같고, 네이티브가 같은 예시에서 같은 보고 주기를 읽는지 확인합니다. 근거는 BR-6, BR-10, 스펙 4.2절입니다.

```gherkin
Feature: 머리말의 보고 주기 자리는 에이전트와 DLL이 같은 뜻으로 읽는다

  # 위치: Purplex.Agent.Core.Tests, purplex-hostkit-tests / 등급: unit
  @LDAP-005/S-06 @contract @native @csharp
  Scenario Outline: LDAP 예시는 기본 보고 주기 30을 담고 양쪽이 같게 쓰고 읽는다
    Given 확인 주기 1, 줄 상한 65536, 보고 주기 30인 쓰기 설정과 contracts/shared-rule-memory/<sample>.hex·.doc
    When C#이 예시 순서대로 문서를 쓰고, 네이티브가 예시 머리말과 문서로 채운 메모리를 읽는다
    Then C#이 쓴 머리말 128바이트는 <sample>.hex와 같다
    And 네이티브가 읽은 결과는 문서이고 보고 주기는 30이다

    Examples:
      | sample      |
      | sample-seq1 |
      | sample-seq2 |

  # 위치: Purplex.Agent.Core.Tests, purplex-rpc-tests / 등급: unit
  @LDAP-005/S-07 @contract @native @csharp
  Scenario: RPC 예시도 기본 보고 주기 30을 담고 양쪽이 같게 쓰고 읽는다
    Given 확인 주기 1, 줄 상한 8192, 보고 주기 30인 쓰기 설정과 contracts/shared-rule-memory/rpc-seq1.hex, 문서 rules/appendix-b/b2-1.canonical.json
    When C#이 문서를 일련번호 1로 쓰고, 네이티브가 예시 머리말과 문서로 채운 메모리를 읽는다
    Then C#이 쓴 머리말 128바이트는 rpc-seq1.hex와 같다
    And 네이티브가 읽은 결과는 문서이고 보고 주기는 30이다

  # 위치: Purplex.Agent.Core.Tests, purplex-hostkit-tests / 등급: unit
  @LDAP-005/S-08 @contract @native @csharp
  Scenario: 설정한 보고 주기 10이 머리말을 거쳐 그대로 읽힌다
    Given 확인 주기 1, 줄 상한 65536, 보고 주기 10인 쓰기 설정과 contracts/shared-rule-memory/sample-seq1-report10.hex, 문서 sample-seq1.doc
    When C#이 문서를 일련번호 1로 쓰고, 네이티브가 예시 머리말과 문서로 채운 메모리를 읽는다
    Then C#이 쓴 머리말 128바이트는 sample-seq1-report10.hex와 같다
    And 네이티브가 읽은 결과는 문서이고 보고 주기는 10이다
```

## 4. DLL이 머리말 값을 보고 주기로 바꾸기

이 절은 DLL이 머리말 값 0과 3601 이상을 30초로 보고, 그 값 때문에 문서를 거부하지 않는지 확인합니다. 근거는 BR-10~BR-12입니다.

```gherkin
Feature: 예전 에이전트나 잘못된 값이 와도 DLL은 기본 주기로 보고한다

  # 위치: purplex-hostkit-tests / 등급: unit
  @LDAP-005/S-09 @unit @native
  Scenario Outline: 머리말 값이 0이거나 3600을 넘으면 보고 주기는 30초이다
    Given 새 sample-seq1.hex와 sample-seq1.doc로 채우고 머리말 +24만 <header>로 바꾼 메모리
    When DLL이 마지막 일련번호 0으로 문서를 읽는다
    Then 읽은 결과는 문서이다
    And DLL이 쓸 보고 주기는 <seconds>초이다

    Examples:
      | header     | seconds |
      | 0          | 30      |
      | 1          | 1       |
      | 30         | 30      |
      | 3600       | 3600    |
      | 3601       | 30      |
      | 4294967295 | 30      |

  # 위치: purplex-hostkit-tests / 등급: unit
  @LDAP-005/S-10 @unit @native
  Scenario Outline: 머리말 값은 문서 거부 사유가 되지 않는다
    Given 머리말 +24가 <header>이고 문서 해시가 "<hash>"인 메모리
    When DLL이 마지막 일련번호 0으로 문서를 읽는다
    Then 읽은 결과는 "<kind>"이다
    And 거부 사유는 "<reason>"이다

    Examples:
      | header     | hash | kind | reason                         |
      | 0          | 맞음 | 문서 |                                |
      | 4294967295 | 맞음 | 문서 |                                |
      | 10         | 틀림 | 거부 | 문서 해시가 머리말과 다릅니다 |
```

## 5. 보고 시각 계산

이 절은 바뀐 보고 주기로 확인 시각을 계산하는지, 밀린 주기를 몰아서 보내지 않는지, 주기가 바뀌면 다음 확인부터 새 주기를 쓰는지 확인합니다. 근거는 BR-16~BR-19입니다. 계산은 순수 코드이고 가짜 시계를 씁니다.

```gherkin
Feature: DLL은 운영자가 정한 주기로 누적 수를 알린다

  # 위치: purplex-hostkit-tests / 등급: unit
  @LDAP-005/S-11 @unit @native
  Scenario Outline: 기본 보고 주기 30초로 확인하고 밀린 주기는 몰아서 보내지 않는다
    Given 보고 주기 30초이고 protection_added를 0밀리초에 보냈으며 직전 확인은 <last>이다
    When 작업 스레드가 <now>밀리초에 확인할 때인지 본다
    Then 확인은 <due>이다

    Examples:
      | last         | now   | due   |
      | 없음         | 29999 | 안 함 |
      | 없음         | 30000 | 함    |
      | 30000밀리초  | 59999 | 안 함 |
      | 30000밀리초  | 65000 | 함    |
      | 65000밀리초  | 94999 | 안 함 |
      | 65000밀리초  | 95000 | 함    |

  # 위치: purplex-hostkit-tests / 등급: unit
  @LDAP-005/S-12 @unit @native
  Scenario Outline: 설정한 보고 주기 10초로 확인한다
    Given 보고 주기 10초이고 protection_added를 0밀리초에 보냈으며 직전 확인은 <last>이다
    When 작업 스레드가 <now>밀리초에 확인할 때인지 본다
    Then 확인은 <due>이고 다음 확인까지 남은 시간은 <wait>밀리초이다

    Examples:
      | last         | now   | due   | wait  |
      | 없음         | 0     | 안 함 | 10000 |
      | 없음         | 9999  | 안 함 | 1     |
      | 없음         | 10000 | 함    | 0     |
      | 10000밀리초  | 19999 | 안 함 | 1     |
      | 10000밀리초  | 35000 | 함    | 0     |

  # 위치: purplex-hostkit-tests / 등급: unit
  @LDAP-005/S-13 @unit @native
  Scenario Outline: 보고 주기가 바뀌면 기준 시각은 그대로 두고 다음 확인부터 새 주기를 쓴다
    Given 보고 주기 30초이고 protection_added를 0밀리초에 보낸 뒤 확인한 적이 없다
    When <changed_at>밀리초에 보고 주기가 <new_sec>초로 바뀐 뒤 <now>밀리초에 확인할 때인지 본다
    Then 확인은 <due>이다

    Examples:
      | changed_at | new_sec | now   | due   |
      | 5000       | 10      | 9999  | 안 함 |
      | 5000       | 10      | 10000 | 함    |
      | 15000      | 10      | 15000 | 함    |
      | 20000      | 60      | 30000 | 안 함 |
      | 20000      | 60      | 59999 | 안 함 |
      | 20000      | 60      | 60000 | 함    |

  # 위치: purplex-rpc-tests / 등급: unit
  @LDAP-005/S-14 @unit @native
  Scenario Outline: RPC DLL은 설정한 주기로 확인하되 값이 바뀌었을 때만 보낸다
    Given 보고 주기 10초이고 protection_added를 0밀리초에 보냈으며 직전 확인은 <last>밀리초, 직전에 보낸 값은 "<sent>", 지금 값은 "<current>"이다
    When 작업 스레드가 <now>밀리초에 보고할 때인지 본다
    Then 보고는 "<send>"이다

    Examples:
      | last  | sent            | current         | now   | send       |
      | 0     | 보낸 적 없음    | (0, 0, 0, 0, 0) | 10000 | 안 함      |
      | 0     | 보낸 적 없음    | (0, 2, 0, 0, 0) | 9999  | 안 함      |
      | 0     | 보낸 적 없음    | (0, 2, 0, 0, 0) | 10000 | 함         |
      | 10000 | (0, 2, 0, 0, 0) | (0, 2, 0, 0, 0) | 20000 | 안 함      |
      | 10000 | (0, 2, 0, 0, 0) | (0, 2, 0, 0, 1) | 45000 | 한 번만 함 |
```

## 6. 새 주기를 쓰기 시작하는 때

이 절은 RPC DLL이 문서를 적용했을 때만 그 문서의 보고 주기를 쓰고, 거부한 문서의 값은 쓰지 않으며, 문서가 없으면 30초를 쓰는지 확인합니다. RPC의 규칙 받기 코드는 순수 코드라 자동으로 시험합니다. LDAP DLL의 같은 동작은 hook 껍데기 안에 있어 S-16에서 사람이 확인합니다. 근거는 BR-14, BR-15입니다.

```gherkin
Feature: 거부된 규칙 문서는 보고 주기를 바꾸지 않는다

  # 위치: purplex-rpc-tests / 등급: unit
  @LDAP-005/S-15 @unit @native
  Scenario Outline: RPC 규칙 받기는 적용한 문서의 보고 주기만 쓴다
    Given <before> 상태의 RPC 규칙 받기
    When 공유 메모리에 "<document>"이 있는 상태로 한 번 확인한다
    Then 보내는 적용 보고는 "<report>"이다
    And 그 뒤 보고 주기는 <seconds>초이다

    Examples:
      | before                       | document                              | report          | seconds |
      | 문서를 적용한 적 없음        | 문서 없음(일련번호 0)                 | 없음            | 30      |
      | 문서를 적용한 적 없음        | 머리말 +24가 10인 정상 문서           | config_updated  | 10      |
      | 보고 주기 30초 문서를 적용함 | 머리말 +24가 10이고 해시가 틀린 문서  | config_rejected | 30      |
      | 보고 주기 30초 문서를 적용함 | 머리말 +24가 10이고 컴파일되지 않는 문서 | config_rejected | 30   |
```

## 7. 실제 서버 확인

이 절은 테스트 DC에서 설정 값이 실제 LDAP·RPC DLL의 보고 간격으로 보이는지 사람이 확인합니다. hook DLL과 작업 스레드는 자동 테스트가 없기 때문입니다(스펙 7절). 근거는 BR-1, BR-5, BR-14~BR-18입니다.

```gherkin
Feature: 운영자가 바꾼 보고 주기가 실제 DC에서 그대로 동작한다

  # 위치: docs/e2e-test-scenario.md / 등급: 등급 밖
  @LDAP-005/S-16 @manual @native
  Scenario Outline: LDAP DLL의 dll_counters 간격이 설정을 따른다
    Given LDAP 보호가 도는 테스트 DC와, DllCounterReportIntervalSec을 <setting>으로 둔 에이전트 설정
    When 에이전트 서비스를 다시 시작하고 protection_added 뒤 3분 동안 LDAP 파이프의 관리 이벤트를 모은다
    Then 첫 dll_counters의 Timestamp는 protection_added보다 약 <seconds>초 뒤이다
    And 이어지는 dll_counters 사이의 Timestamp 차이는 약 <seconds>초이다
    And LDAP 요청의 허용·차단 결과는 설정을 바꾸기 전과 같다

    Examples:
      | setting  | seconds |
      | 키 없음  | 30      |
      | 10       | 10      |

  # 위치: docs/e2e-test-scenario.md / 등급: 등급 밖
  @LDAP-005/S-17 @manual @native
  Scenario: RPC DLL은 설정한 주기 안에 바뀐 누적 수를 보내고 바뀌지 않으면 보내지 않는다
    Given RPC 보호가 도는 테스트 DC와, DllCounterReportIntervalSec을 10, RpcNativeEventQueueMaxLines를 1로 둔 에이전트 설정
    When 에이전트 서비스를 다시 시작하고 다른 컴퓨터에서 spoolsv.exe의 인터페이스로 RPC 호출을 짧은 시간에 많이 보낸 뒤 멈추고 2분 기다린다
    Then 호출을 보내기 시작한 뒤 약 10초 안에 spoolsv.exe의 dll_counters가 EventsLost 1 이상으로 도착한다
    And 호출을 멈추고 20초가 지난 뒤부터는 spoolsv.exe의 새 dll_counters가 오지 않는다
    And RPC 호출의 허용·차단 결과는 설정을 바꾸기 전과 같다

  # 위치: purplex-rpc-tests / 등급: unit
  @LDAP-005/S-18 @unit @native
  Scenario Outline: RPC 작업 스레드는 문서를 적용한 주기로 보고 시각을 확인한다
    Given 보고 주기 10초(머리말 +24가 10)인 정상 문서가 공유 메모리에 있고 protection_added를 0밀리초에 보냈으며, 새 유실 5건이 있는 RPC 작업 스레드
    When 작업 스레드가 문서를 적용한 뒤 <now>밀리초에 한 주기를 돈다
    Then 그 주기에 새로 넣은 관리 줄에 dll_counters는 "<send>"이다

    Examples:
      | now   | send |
      | 9999  | 없음 |
      | 10000 | 있음 |
```
