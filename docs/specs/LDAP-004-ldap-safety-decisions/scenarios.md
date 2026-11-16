# LDAP-004 시나리오

이 문서는 LDAP-004 스펙의 동작 규칙을 테스트할 수 있는 예로 적습니다. 규칙은 같은 폴더의 `spec.md`에 있고, 이 문서는 입력과 기대 결과를 보여 줍니다.

표기 약속은 다음과 같습니다.

- 시나리오마다 첫 줄 태그에 ID 하나, 검증 수준 하나, 언어를 적습니다. 수준은 `@unit`(코드 한 덩어리), `@contract`(C#과 C++가 같은 예시 파일을 읽음), `@manual`(사람이 테스트 DC에서 시험)입니다. 언어는 `@native`(C++)와 `@csharp`(C#)입니다.
- `@unit`과 `@contract`는 unit 등급이라 빌드 단계에서 돕니다. `@manual`은 `docs/e2e-test-scenario.md`에 같은 ID의 행을 둡니다(스펙 부록 A).
- 각 시나리오 위의 `# 위치:` 주석은 테스트를 둘 곳입니다.
- When은 하나만 쓰고, Then에는 확인할 수 있는 결과만 씁니다.
- 시간은 가짜 시계의 밀리초로 적습니다. "0밀리초"는 시나리오가 시작한 시각입니다.
- 요청 처리 시나리오의 "원래 함수"는 Fake입니다. 몇 번 불렸는지와 돌려준 값을 셉니다.

| 수준·언어 | 등급 | 수 | 시나리오 |
| --- | --- | --- | --- |
| `@unit @native` | unit | 14 | S-01~S-05, S-13~S-18, S-21, S-22, S-26 |
| `@unit @csharp` | unit | 8 | S-08~S-12, S-23~S-25 |
| `@contract @native @csharp` | unit | 2 | S-06, S-20 |
| `@manual @native` | 등급 밖 | 3 | S-07, S-19, S-27 |
| 합계 | | 27 | |

## 1. 입력 상한을 넘은 요청

이 절은 상한의 경계 값, 상한을 넘은 요청을 막는 방법, 상한이 아닌 오류는 지금처럼 허용하는지를 확인합니다. 근거는 BR-1~BR-7입니다. 요청 메모리는 테스트용 메모리 배열로 흉내 냅니다.

```gherkin
Feature: 요청자가 요청을 크게 만들어도 판정과 감사를 건너뛰지 못한다

  # 위치: purplex-ldap-tests / 등급: unit
  @LDAP-004/S-01 @unit @native
  Scenario Outline: 상한의 값까지는 읽고 넘으면 상한 초과가 된다
    Given <request> 요청의 <part>이 <size>인 테스트 메모리
    When DLL의 core가 요청을 읽는다
    Then 결과는 <result>이다

    Examples:
      | request | part                                 | size              | result                       |
      | 삭제    | DN 길이                              | 1,048,576바이트   | 읽음                         |
      | 삭제    | DN 길이                              | 1,048,577바이트   | 상한 초과 string_bytes       |
      | 검색    | 조건 중첩 깊이                       | 32단              | 읽음                         |
      | 검색    | 조건 중첩 깊이                       | 33단              | 상한 초과 filter_depth       |
      | 검색    | 조건 항목 수                         | 65,536개          | 읽음                         |
      | 검색    | 조건 항목 수                         | 65,537개          | 상한 초과 filter_items       |
      | 검색    | 600,000바이트 값 두 개로 만든 조건 글자 | 1,048,576바이트 초과 | 상한 초과 filter_bytes    |
      | 추가    | 속성 목록 개수                       | 65,536개          | 읽음                         |
      | 추가    | 속성 목록 개수                       | 65,537개          | 상한 초과 attribute_count    |
      | 수정    | 속성 이름 길이의 합                  | 4,194,304바이트   | 읽음                         |
      | 수정    | 속성 이름 길이의 합                  | 4,194,305바이트   | 상한 초과 attribute_bytes    |

  # 위치: purplex-ldap-tests / 등급: unit
  @LDAP-004/S-02 @unit @native
  Scenario Outline: 상한을 넘은 요청은 판정 없이 막고 상한 초과 이벤트를 하나 만든다
    Given block 규칙이 하나도 없는 정책과 <request> 요청이 상한 <limit>을 넘은 상태
    When 요청 처리 core가 이 요청을 처리한다
    Then 판정 함수는 불리지 않는다
    And 원래 함수는 <calls>번 불리고 돌려준 값은 <result>이다
    And 감사 이벤트는 하나이고 Action은 "Blocked", InputLimit은 "<limit>", MatchedRuleName은 ""이다
    And 잡은 오류 수는 그대로이다

    Examples:
      | request   | limit           | calls          | result             |
      | 검색      | filter_depth    | 1(조건을 바꿈) | 원래 함수의 값     |
      | 추가      | attribute_count | 0              | 50                 |
      | 이름 변경 | string_bytes    | 0              | 50                 |

  # 위치: purplex-ldap-tests / 등급: unit
  @LDAP-004/S-03 @unit @native
  Scenario Outline: 확장·비교 값의 크기는 요청을 막지 않고 이벤트 크기만 자른다
    Given <request> 요청의 값 크기가 <size>인 테스트 메모리
    When DLL의 core가 요청을 읽는다
    Then 읽기는 상한 초과가 아니다
    And 이벤트의 RequestValueSize는 <event>이다

    Examples:
      | request   | size          | event   |
      | 확장 작업 | 1048576       | 1048576 |
      | 확장 작업 | 1048577       | 1048576 |
      | 비교      | 1099511627776 | 1048576 |
      | 비교      | 10            | 10      |

  # 위치: purplex-ldap-tests / 등급: unit
  @LDAP-004/S-04 @unit @native
  Scenario: 요청을 읽다 메모리 접근 오류가 나면 지금처럼 원래 함수를 부른다
    Given DN을 읽는 도중 메모리 접근 위반을 내는 테스트 메모리와 차단 규칙이 있는 정책
    When 요청 처리 core가 이 요청을 처리한다
    Then 원래 함수는 한 번 불린다
    And 감사 이벤트는 없다
    And 잡은 오류 수가 1 늘어난다

  # 위치: purplex-ldap-tests / 등급: unit
  @LDAP-004/S-05 @unit @native
  Scenario Outline: 상한도 메모리 오류도 아닌 해석 오류는 지금처럼 판정 전 오류이다
    Given <error>가 있는 검색 요청 테스트 메모리
    When 요청 처리 core가 이 요청을 처리한다
    Then 원래 함수는 한 번 불린다
    And 상한 초과 이벤트는 없다

    Examples:
      | error                       |
      | 값 3인 검색 범위            |
      | 알 수 없는 조건 종류 번호 11 |
      | 자식이 없는 조건 묶음       |

  # 위치: purplex-ldap-tests, Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-004/S-06 @contract @native @csharp
  Scenario: 상한 초과 이벤트 예시를 양쪽이 같게 만들고 읽는다
    Given contracts/ldap-event/search-limit-exceeded.jsonl과 search-limit-exceeded.fields.tsv
    When 네이티브가 필드 값으로 줄을 만들고 C#이 예시 줄을 읽는다
    Then 네이티브가 만든 바이트는 .jsonl과 같고 InputLimit 키는 ExemptedRuleName 바로 뒤에 있다
    And C#이 읽은 InputLimit은 "filter_depth", Filter는 "", Attributes는 빈 목록이다

  # 위치: docs/e2e-test-scenario.md / 등급: manual
  @LDAP-004/S-07 @manual @native
  Scenario: 실제 DC에서 상한을 넘은 검색은 0건이 되고 큰 확장 값은 막히지 않는다
    Given 빈 LDAP 규칙으로 보호가 켜진 테스트 DC
    When 깊이 33 조건의 검색과 1,048,577바이트 값의 확장 작업을 차례로 보낸다
    Then 검색 결과는 0건이고 InputLimit이 filter_depth인 Blocked 이벤트가 하나 있다
    And 확장 작업은 막히지 않는다
    And LSASS는 종료되지 않는다
```

## 2. RunAsPPL 서버의 주입

이 절은 에이전트가 LSASS의 보호 여부를 먼저 읽는 규칙, 확실한 실패의 범위, RunAsPPL 안내 글자를 확인합니다. 근거는 BR-8~BR-12입니다. 주입 포트, 크래시 방지 표시 파일, 시계는 Fake입니다. 사유는 앞머리 `DLL not injected into LSASS: `를 빼고 적습니다.

```gherkin
Feature: RunAsPPL 서버에서 에이전트가 크래시 반복으로 잘못 멈추지 않는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-004/S-08 @unit @csharp
  Scenario: LSASS가 보호 프로세스이면 표시를 건드리지 않고 주입하지 않는다
    Given Fake 주입 포트의 보호 여부가 "예"이고 Fake 표시 파일의 값이 2이다
    When 새 주입 경로를 진행한다
    Then 표시 파일 읽기와 쓰기는 0번이고 값은 2이다
    And 주입 시도는 0번이다
    And 사유는 "LSASS가 보호 프로세스라 주입을 건너뛰었습니다 (RunAsPPL 확인 필요)"이다
    And 경고 로그 "LSASS가 보호 프로세스로 실행 중이라 DLL을 주입하지 않습니다. 서버의 RunAsPPL 설정을 확인하세요"가 한 줄 있다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-004/S-09 @unit @csharp
  Scenario Outline: 보호 여부에 따라 표시와 주입이 정해진다
    Given Fake 주입 포트의 보호 여부가 <protected>이고 표시 파일이 없으며 주입 시도는 성공한다
    When 새 주입 경로를 진행한다
    Then 표시에 쓴 값은 <written>이다
    And 주입 시도는 <attempts>번이다
    And 경고 로그는 <warning>이다

    Examples:
      | protected   | written | attempts | warning                                                         |
      | 예          | 없음    | 0        | "LSASS가 보호 프로세스로 실행 중이라 DLL을 주입하지 않습니다. 서버의 RunAsPPL 설정을 확인하세요" |
      | 아니요      | 1       | 1        | 없음                                                            |
      | 모름(오류 5) | 1       | 1        | "LSASS의 보호 여부를 읽지 못했습니다 (오류 5). 주입을 시도합니다" |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-004/S-10 @unit @csharp
  Scenario Outline: 시도 첫 단계 읽기 실패만 확실한 실패로 세어 표시를 되돌린다
    Given 보호 여부가 "아니요", 시작 전 표시 값이 <before>이고 세 시도의 실패 단계가 <steps>이다
    When 새 주입 경로가 끝난다
    Then 표시의 최종 값은 <after>이다

    Examples:
      | before | steps                                                    | after      |
      | 없음   | 시도 첫 단계 읽기, 시도 첫 단계 읽기, 시도 첫 단계 읽기 | 없음(지움) |
      | 2      | 대상 열기, 시도 첫 단계 읽기, 대상 열기                  | 2          |
      | 없음   | 스레드 대기, 시도 첫 단계 읽기, 시도 첫 단계 읽기        | 1          |
      | 없음   | 대상 열기, 8단계 읽기, 대상 열기                         | 1          |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-004/S-11 @unit @csharp
  Scenario Outline: RunAsPPL 안내는 대상을 열기 전 접근 거부에만 붙는다
    Given 세 시도가 모두 <step>에서 오류 <code>로 실패한다
    When 새 주입 경로가 끝난다
    Then 사유는 "<reason>"이다

    Examples:
      | step              | code | reason                                                      |
      | 시도 첫 단계 읽기 | 5    | 주입 실패 (단계 모듈 목록 읽기, 오류 5, RunAsPPL 확인 필요) |
      | 대상 열기         | 5    | 주입 실패 (단계 대상 열기, 오류 5, RunAsPPL 확인 필요)      |
      | 시도 첫 단계 읽기 | 87   | 주입 실패 (단계 모듈 목록 읽기, 오류 87)                    |
      | 8단계 읽기        | 5    | 주입 실패 (단계 모듈 목록 읽기, 오류 5)                     |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-004/S-12 @unit @csharp
  Scenario: 보호 여부를 모르는 RunAsPPL 서버를 네 번 시작해도 크래시 반복 사유가 나오지 않는다
    Given 보호 여부가 "모름"이고 모든 시도가 시도 첫 단계 읽기에서 오류 5로 실패하는 Fake 포트와 비어 있는 표시 파일
    When 새 주입 경로를 네 번 진행한다
    Then 네 번째 진행이 끝난 뒤 표시 파일은 없다
    And 네 번 모두 사유는 "주입 실패 (단계 모듈 목록 읽기, 오류 5, RunAsPPL 확인 필요)"이다
```

## 3. 요청자 이름 캐시

이 절은 조회 실패의 만료, 가득 찬 캐시의 내보내기, 공개 실패 때 예약 유지를 확인합니다. 근거는 BR-14~BR-18입니다. 조회 스레드의 시계는 가짜 시계이고, 계정 조회는 테스트가 넘긴 함수입니다.

```gherkin
Feature: 계정 이름 조회 실패와 큰 조직이 이름 조건을 영구히 막지 않는다

  # 위치: purplex-ldap-tests / 등급: unit
  @LDAP-004/S-13 @unit @native
  Scenario Outline: 조회 실패 결과는 300초 동안만 다시 예약하지 않는다
    Given SID "S-1-5-21-7"의 조회가 0밀리초에 실패해 캐시에 실패 결과로 들어갔다
    When 시계가 <elapsed>밀리초일 때 요청이 이 SID를 만난다
    Then 요청은 이름으로 "S-1-5-21-7"을 쓴다
    And 조회 예약은 <reserved>이다

    Examples:
      | elapsed | reserved |
      | 1       | 없음     |
      | 299999  | 없음     |
      | 300000  | 한 번    |

  # 위치: purplex-ldap-tests / 등급: unit
  @LDAP-004/S-14 @unit @native
  Scenario: 만료 뒤 다시 조회해 얻은 이름을 쓴다
    Given SID "S-1-5-21-7"의 실패 결과가 만료되어 다시 예약되었고 이번 조회는 "CORP\bob"을 돌려준다
    When 조회 스레드가 예약을 처리한다
    Then 다음 요청은 이름으로 "CORP\bob"을 쓴다
    And 캐시의 항목 수는 그대로이다

  # 위치: purplex-ldap-tests / 등급: unit
  @LDAP-004/S-15 @unit @native
  Scenario: 가득 찬 캐시에 새 이름을 넣으면 가장 먼저 넣은 항목이 빠진다
    Given SID 1,024개의 이름이 차례로 들어가 가득 찬 캐시와, 1,025번째 SID를 만난 요청
    When 조회 스레드가 1,025번째 SID의 예약을 처리한다
    Then 캐시의 항목 수는 1,024개이다
    And 1,025번째 SID는 이름으로 찾아진다
    And 첫 번째로 넣은 SID는 캐시에 없어 다음 요청에서 다시 예약된다
    And 두 번째로 넣은 SID는 그대로 이름으로 찾아진다

  # 위치: purplex-ldap-tests / 등급: unit
  @LDAP-004/S-16 @unit @native
  Scenario: 새 캐시를 공개하지 못하면 예약을 남기고 다음 차례에 넣는다
    Given 진행 중인 요청이 이전 캐시 64개를 붙잡고 있어 다음 공개가 실패하고, SID "S-1-5-21-9"의 조회가 예약되어 있다
    When 조회 스레드가 예약을 처리한다
    Then 예약 큐의 맨 앞은 여전히 "S-1-5-21-9"이다
    And 요청이 모두 끝난 뒤 조회 스레드가 다시 처리하면 이 SID의 이름이 캐시에 들어간다
```

## 4. 후킹 풀기와 DLL 내리기

이 절은 풀기를 다시 시도할지 포기할지의 판단과, DLL을 내려도 되는지의 스레드 판단을 순수 코드로 확인합니다. 실제 풀기와 내리기는 테스트 DC에서 사람이 확인합니다. 근거는 BR-19~BR-25입니다.

```gherkin
Feature: DLL은 모든 스레드가 DLL 코드를 떠난 뒤에만 내려가고, 풀지 못하면 남는다

  # 위치: purplex-ldap-tests / 등급: unit
  @LDAP-004/S-17 @unit @native
  Scenario Outline: 풀기 실패 때 잰 시간으로 다시 시도할지 포기할지 정한다
    Given 첫 풀기 시도를 0밀리초에 시작했다
    When 풀기 시도가 <elapsed>밀리초에 <outcome>로 끝난다
    Then 다음 행동은 <next>이다

    Examples:
      | elapsed | outcome | next              |
      | 0       | 실패    | 100밀리초 뒤 다시 |
      | 9999    | 실패    | 100밀리초 뒤 다시 |
      | 10000   | 실패    | 포기              |
      | 10050   | 실패    | 포기              |
      | 9999    | 성공    | 내리기로 진행     |

  # 위치: purplex-ldap-tests / 등급: unit
  @LDAP-004/S-18 @unit @native
  Scenario Outline: 스레드 목록 하나로 DLL을 내려도 되는지 판단한다
    Given DLL 범위가 0x10000부터 0x20000 전까지이고 작업 스레드 번호가 7이다
    When 스레드 목록 <threads>를 판단한다
    Then 결과는 <result>이다

    Examples:
      | threads                                         | result     |
      | 스레드 1 위치 0x30000, 스레드 2 위치 0x5000     | 내려도 됨  |
      | 스레드 1 위치 0x30000, 스레드 2 위치 0x10010    | 기다림     |
      | 끝난 스레드 3 마지막 위치 0x10010               | 내려도 됨  |
      | 스레드 4 위치를 읽지 못함                       | 기다림     |
      | 작업 스레드 7 위치 0x10010, 스레드 1 위치 0x30000 | 내려도 됨 |
      | 스레드 5 위치 0x20000                           | 내려도 됨  |

  # 위치: docs/e2e-test-scenario.md / 등급: manual
  @LDAP-004/S-19 @manual @native
  Scenario: LDAP 부하 중 제거를 반복해도 LSASS가 죽지 않는다
    Given 긴 검색을 포함한 LDAP 부하가 계속 걸린 테스트 DC
    When 제거 신호를 켜고 다시 주입하기를 10번 반복한다
    Then LSASS 크래시는 0회이다
    And 매번 dll_counters 바로 뒤에 사유 "제거 신호 또는 DLL 작업 종료"의 protection_removed가 온다
    And 매번 LSASS 모듈 목록에서 purplex-ldap.dll이 사라진다
```

## 5. 누적 수 보고

이 절은 `dll_counters`의 형식, DLL이 보내는 때, 에이전트가 처리하는 방법과 경고 로그를 확인합니다. 근거는 BR-26~BR-31입니다. 값 다섯 개는 `ConnectionsDropped`, `EventsLost`, `OtherLost`, `DiagnosticsLost`, `FaultsCaught` 순서로 `(a, b, c, d, e)`처럼 적습니다.

```gherkin
Feature: DLL 안에서 버린 이벤트와 잡은 오류가 운영자에게 보인다

  # 위치: purplex-ldap-tests, Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-004/S-20 @contract @native @csharp
  Scenario: 누적 수 보고 예시를 양쪽이 같게 만들고 읽는다
    Given contracts/ldap-event/dll-counters.jsonl과 dll-counters.fields.tsv
    When 네이티브가 필드 값으로 관리 줄을 만들고 C#이 예시 줄을 읽는다
    Then 네이티브가 만든 바이트는 .jsonl과 같고 끝에 줄바꿈이 하나 있다
    And C#이 읽은 Operation은 "dll_counters"이고 다섯 값은 (3, 120, 2, 0, 1)이다

  # 위치: purplex-ldap-tests / 등급: unit
  @LDAP-004/S-21 @unit @native
  Scenario Outline: 보호를 시작한 뒤 보고 주기(기본 30초)마다 한 번 보고하고 밀린 주기는 몰아서 보내지 않는다
    Given protection_added를 0밀리초에 보냈고 직전 보고는 <last>이다
    When 작업 스레드가 <now>밀리초에 보고할 때인지 확인한다
    Then 보고는 <send>이다

    Examples:
      | last          | now    | send |
      | 없음          | 29999  | 안 함 |
      | 없음          | 30000  | 함   |
      | 30000밀리초   | 59999  | 안 함 |
      | 30000밀리초   | 65000  | 함   |
      | 65000밀리초   | 94999  | 안 함 |
      | 65000밀리초   | 95000  | 함   |

  # 위치: purplex-ldap-tests / 등급: unit
  @LDAP-004/S-22 @unit @native
  Scenario Outline: 보호 해제 알림 바로 앞에 누적 수 보고를 둔다
    Given 누적 수가 (1, 0, 0, 0, 2)이다
    When DLL이 사유 "<reason>"으로 보호 해제 알림 줄들을 만든다
    Then 줄은 두 개이고 첫 줄은 dll_counters (1, 0, 0, 0, 2), 둘째 줄은 사유 "<reason>"의 protection_removed이다
    And 첫 줄의 NativeEventId가 둘째 줄보다 1 작다

    Examples:
      | reason                                        |
      | 제거 신호 또는 DLL 작업 종료                  |
      | 후킹을 10초 안에 풀지 못해 DLL을 남겨 둡니다  |
      | 첫 후킹 설정 문서 대기 시간 초과 (25초)       |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-004/S-23 @unit @csharp
  Scenario: 에이전트는 누적 수 보고를 적용 보고가 아닌 관리 이벤트로 처리한다
    Given MaxEventsPerSecond가 1이고 이미 일반 이벤트 하나가 이번 1초를 쓴 producer, 그리고 적용 결과를 기다리는 문서 하나
    When dll_counters 줄 하나를 받아 처리한다
    Then 메모리 큐에 이벤트 번호 268의 이벤트가 하나 들어간다
    And 그 이벤트에는 상태 첨부가 없다
    And 기다리는 문서의 적용 판단은 바뀌지 않는다
    And 보호 시작·해제 알림은 불리지 않는다

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-004/S-24 @unit @csharp
  Scenario Outline: 값이 늘었을 때만 경고 로그를 한 줄 남긴다
    Given 직전 dll_counters 값이 <before>이고 그 사이 받은 관리 이벤트는 <between>이다
    When dll_counters <now>를 받아 처리한다
    Then 경고 로그는 <log>이다

    Examples:
      | before          | between          | now             | log                                                                                         |
      | 없음            | 없음             | (0, 0, 0, 0, 0) | 없음                                                                                        |
      | (0, 0, 0, 0, 0) | 없음             | (0, 2, 0, 0, 0) | "LDAP DLL의 유실·오류 수가 늘었습니다 (연결 기록 0, 이벤트 2, 그 밖 0, 진단 0, 잡은 오류 0)" |
      | (0, 2, 0, 0, 0) | 없음             | (0, 2, 0, 0, 0) | 없음                                                                                        |
      | (0, 2, 0, 0, 0) | protection_added | (0, 1, 0, 0, 0) | "LDAP DLL의 유실·오류 수가 늘었습니다 (연결 기록 0, 이벤트 1, 그 밖 0, 진단 0, 잡은 오류 0)" |
      | (5, 2, 0, 0, 0) | 없음             | (4, 2, 0, 0, 0) | 없음                                                                                        |

  # 위치: Purplex.Agent.Core.Tests / 등급: unit
  @LDAP-004/S-25 @unit @csharp
  Scenario Outline: 값이 잘못된 누적 수 보고 줄은 버린다
    Given dll-counters.jsonl에서 <change>로 바꾼 줄
    When 에이전트가 줄을 읽는다
    Then 줄은 버려지고 읽기 실패 수가 1 늘어난다
    And 메모리 큐에는 아무것도 들어가지 않는다

    Examples:
      | change                    |
      | EventsLost 키를 뺌        |
      | FaultsCaught 값을 -1      |
      | OtherLost 값을 "2"(문자열) |
      | DiagnosticsLost 값을 1.5  |

  # 위치: purplex-ldap-tests / 등급: unit
  @LDAP-004/S-26 @unit @native
  Scenario: 큐 줄 수 설정값 때문에 버린 일반 줄은 EventsLost로 센다
    Given 줄 수 설정값이 1이고 일반 줄 하나가 이미 들어 있는 DLL 이벤트 큐
    When 감사 이벤트 두 개를 더 넣는다
    Then 큐의 줄은 하나이다
    And EventsLost에 들어갈 큐의 유실 수는 2이고 OtherLost는 그대로이다

  # 위치: docs/e2e-test-scenario.md / 등급: manual
  @LDAP-004/S-27 @manual @native
  Scenario: 실제 DC에서 이벤트를 잃으면 에이전트 로그에 경고가 남는다
    Given NativeEventQueueMaxLines가 1이고 audit 규칙이 켜진 테스트 DC
    When 에이전트를 멈춘 채 감사 대상 요청을 5번 보낸 뒤 에이전트를 다시 시작하고 2분 기다린다
    Then 에이전트 로그에 "LDAP DLL의 유실·오류 수가 늘었습니다 ("로 시작하는 WRN 줄이 있고 이벤트 값이 1 이상이다
    And 그 뒤 새 유실이 없으면 같은 경고가 다시 나오지 않는다
```
