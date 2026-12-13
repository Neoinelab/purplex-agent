# RPC-003 시나리오

이 문서는 RPC-003 스펙의 동작을 시험할 수 있는 예로 적습니다. 시나리오마다 첫 줄에 태그 세 개 이상을 붙입니다. 첫째는 시나리오 ID(`@RPC-003/S-NN`), 둘째는 확인 수준, 셋째부터는 언어(`@native`, `@csharp`)입니다.

- `@unit`: `purplex-rpc/core`나 `purplex-hostkit/core`의 순수 코드를 네이티브 테스트 실행 파일로, 또는 에이전트 Core를 `Purplex.Agent.Core.Tests`로 확인합니다. 실제 프로세스를 열거나 DLL을 주입하지 않습니다.
- `@contract`: 네이티브 쓰는 쪽과 C# 읽는 쪽이 `contracts/`의 같은 예시 파일로 확인합니다.
- `@manual`: 사람이 설치 전 스냅샷이 있는 테스트 DC(WS2022·WS2016)에서 Release DLL로 실행합니다. 같은 ID의 항목을 `docs/e2e-test-scenario.md`에 둡니다. 개발 PC에서는 실행하지 않습니다.

Given은 준비, When은 행동 하나, Then은 확인할 수 있는 결과입니다. 누적 수 다섯 값을 괄호로 적을 때의 순서는 (`ConnectionsDropped`, `EventsLost`, `OtherLost`, `DiagnosticsLost`, `FaultsCaught`)입니다. "빈 규칙 문서"는 `rules`가 빈 배열인 정상 `RpcRuleSet` 문서입니다(스펙 2절, BR-76). 2026-12-10부터 DLL은 첫 문서를 적용한 뒤에만 후킹하므로, 후킹한 DLL에는 언제나 정책이 있습니다(스펙 BR-9).

## 1. 공용 host 부품

이 절은 LDAP DLL의 부품을 공용으로 옮긴 뒤에도 LDAP의 신뢰 판단이 그대로이고, RPC 프로필은 읽는 주체의 쓰기 권한을 거부하는지 확인합니다.

```gherkin
Feature: LDAP·RPC DLL이 같은 공용 부품으로 커널 객체와 파이프 서버를 믿을지 정한다

  @RPC-003/S-01 @unit @native
  Scenario Outline: LDAP 프로필은 SYSTEM 전체 권한 ACE 하나만 믿는다
    Given LDAP 프로필과 "<object>" 모양의 소유자·상속·ACE 목록
    When 공용 신뢰 판단 코드로 객체를 확인한다
    Then 결과는 "<trusted>"이다

    Examples:
      | object                                         | trusted |
      | 소유자 SYSTEM, 상속 끊김, SYSTEM 전체 권한 ACE 하나 | 믿음    |
      | 소유자 Administrators, 같은 ACE 하나             | 믿음    |
      | SYSTEM ACE에 Administrators 읽기 ACE를 더함       | 안 믿음 |
      | NULL DACL                                      | 안 믿음 |
      | 상속이 끊기지 않음                                | 안 믿음 |
      | 소유자 NETWORK SERVICE                          | 안 믿음 |

  @RPC-003/S-02 @unit @native
  Scenario Outline: RPC 프로필은 쓰기 권한이 SYSTEM에만 있을 때 믿는다
    Given RPC 프로필과 "<object>" 모양의 소유자·상속·ACE 목록
    When 공용 신뢰 판단 코드로 객체를 확인한다
    Then 결과는 "<trusted>"이다

    Examples:
      | object                                                                   | trusted |
      | SYSTEM 전체 권한, Administrators·ALL SERVICES 프로필의 읽기 권한             | 믿음    |
      | 위와 같고 ALL SERVICES ACE에 쓰기 권한 하나가 더 있음                        | 안 믿음 |
      | 위와 같고 프로필에 없는 Everyone 읽기 ACE가 더 있음                          | 안 믿음 |
      | NULL DACL                                                                | 안 믿음 |
      | 소유자 LOCAL SERVICE                                                      | 안 믿음 |

  @RPC-003/S-45 @unit @native
  Scenario Outline: LDAP 프로필의 파이프 서버 확인은 서버 토큰만 보고 파이프 소유자는 보지 않는다
    Given LDAP 프로필, 서버 프로세스 열기 결과 "<open>", 서버 토큰 사용자 "<user>", 파이프 소유자 "<owner>"
    When 공용 파이프 서버 판단 코드로 확인한다
    Then 결과는 "<result>"이다

    Examples:
      | open   | user            | owner          | result     |
      | 성공    | SYSTEM          | SYSTEM         | 연결        |
      | 성공    | NETWORK SERVICE | SYSTEM         | 끊고 재시도  |
      | 오류 5  | -               | SYSTEM         | 끊고 재시도  |
      | 오류 5  | -               | Administrators | 끊고 재시도  |

  @RPC-003/S-03 @manual @native
  Scenario: 공용 부품으로 다시 빌드한 LDAP DLL이 LDAP-003·LDAP-004 수동 시험을 그대로 통과한다
    Given 공용 host 부품을 링크해 다시 빌드한 Release LDAP DLL이 설치된 테스트 DC
    When LDAP-003의 S-01, S-03, S-08과 LDAP-004의 S-19, S-27 절차를 다시 실행한다
    Then 다섯 시험의 결과는 각 스펙에 적힌 기대 결과와 같다
    And LSASS 크래시는 0회이다
```

## 2. DLL 시작과 첫 규칙

이 절은 DLL이 규칙 통로를 열고 첫 문서를 적용한 뒤에만 후킹하고, 보호 시작과 적용을 그 문서의 값으로 차례로 알리는지 확인합니다. 첫 문서가 25초 안에 없거나 거부되거나 확인 중 오류가 나면, 후킹 없이 정해진 보고를 보내고 빠지는지도 확인합니다.

```gherkin
Feature: RPC DLL은 LDAP DLL과 같이 첫 규칙을 적용한 뒤에 보호를 시작한다

  @RPC-003/S-04 @unit @native
  Scenario: 첫 문서를 적용한 뒤에 후킹하고 그 문서의 값으로 보호 시작과 적용을 차례로 알린다
    Given 규칙 DLL을 준비하고 진입점을 찾았으며 규칙 통로를 열어 믿을 수 있는 DLL 시작 상태, 프로세스 번호 812, 실행 파일 이름 lsass.exe
    And 일련번호 1, 규칙 2개인 정상 RpcRuleSet 문서가 든 공유 메모리 이미지
    When DLL 시작 판단을 실행하고 후킹 확정을 알린다
    Then 문서 읽기와 정책 넣기는 후킹 요청보다 먼저이고, 후킹 확정 전에는 관리 이벤트가 없다
    And 확정 뒤 첫 관리 이벤트는 ConfigSequence 1, DocumentHash와 RulesetHash가 그 문서의 해시, RuleCount 2, ProcessID 812, ProcessName lsass.exe인 protection_added이다
    And 둘째 관리 이벤트는 같은 값의 config_updated이다
    And 보호 시작 표시는 두 줄을 큐에 넣은 뒤에 켜진다

  @RPC-003/S-05 @unit @native
  Scenario Outline: 첫 문서를 거부하면 25초를 기다리지 않고 후킹 없이 해제와 거부를 차례로 알리고 빠진다
    Given 0밀리초에 작업 스레드가 시작하고 규칙 통로를 열어 믿을 수 있는 DLL 시작 상태
    And "<problem>"인 일련번호 1 문서가 든 공유 메모리 이미지
    When 작업 스레드가 100밀리초에 첫 문서를 확인한다
    Then 후킹 요청은 없다
    And 관리 이벤트는 dll_counters, protection_removed, config_rejected 순서이다
    And protection_removed의 Reason과 config_rejected의 Reason은 모두 "<reason>"이고 config_rejected의 ConfigSequence는 1이다
    And DLL 처리는 배경 스레드를 멈춘 뒤 DLL을 내림이다

    Examples:
      | problem                    | reason                    |
      | 칸 정보의 해시와 문서가 다름     | 문서 해시가 머리말과 다릅니다   |
      | 정규화 문서가 아님             | 컴파일 결과의 첫 오류 문구      |

  @RPC-003/S-58 @unit @native
  Scenario Outline: 통로를 열었어도 25초 안에 첫 문서를 적용하지 못하면 후킹 없이 시간 초과를 알린다
    Given 0밀리초에 작업 스레드가 시작하고 규칙 통로를 열어 믿을 수 있는 DLL 시작 상태
    And "<document>"인 공유 메모리 이미지
    When 작업 스레드가 "<now>"밀리초에 시도한다
    Then 결과는 "<result>"이다

    Examples:
      | document              | now   | result                                                                                          |
      | 문서 없음(일련번호 0)     | 24999 | 관리 이벤트 없음, 후킹 요청 없음, 250밀리초 뒤 다시 시도                                                 |
      | 문서 없음(일련번호 0)     | 25000 | 후킹 요청 없음, dll_counters와 Reason "첫 RPC 규칙 문서 대기 시간 초과 (25초)"인 protection_removed, DLL을 내림 |
      | 일련번호 1의 정상 문서     | 25000 | 후킹 요청, 확정 뒤 protection_added와 config_updated                                                |

  @RPC-003/S-64 @unit @native
  Scenario Outline: 후킹 전 첫 문서 확인이 오류로 끝나면 DLL 작업 오류로 끝낸다
    Given 규칙 통로를 열어 믿을 수 있는 DLL 시작 상태와 첫 문서를 확인하다 "<fault>"가 나는 공유 메모리 이미지
    When DLL 시작 판단을 실행한다
    Then 후킹 요청은 없다
    And 관리 이벤트는 dll_counters, protection_removed 순서이고 protection_removed의 Reason은 "DLL 작업 오류"이다
    And config_rejected는 없고 dll_counters의 FaultsCaught는 1이다
    And DLL 처리는 배경 스레드를 멈춘 뒤 DLL을 내림이다

    Examples:
      | fault                      |
      | C++ 예외                    |
      | 하드웨어 오류 0xC0000005       |

  @RPC-003/S-06 @unit @native
  Scenario Outline: 후킹 전 실패의 사유 문구가 정해진 글자와 같다
    Given "<situation>"인 DLL 시작 상태
    When DLL 시작 판단을 실행한다
    Then 후킹 요청은 없다
    And 관리 이벤트는 dll_counters, protection_removed 순서이고 protection_removed의 Reason은 "<reason>"이다

    Examples:
      | situation                                         | reason                                                  |
      | 작업 스레드 시작 뒤 25초 동안 규칙 통로를 열지 못함          | 첫 RPC 규칙 문서 대기 시간 초과 (25초)                        |
      | 작업 스레드 시작 뒤 25초 동안 규칙 통로의 권한이 프로필과 다름  | 첫 RPC 규칙 문서 대기 시간 초과 (25초)                        |
      | 규칙 DLL 함수를 미리 연결하지 못함                        | 규칙 DLL을 준비하지 못했습니다                                 |
      | 찾은 진입점이 0개                                     | 후킹할 RPC 진입점이 없습니다                                  |
      | 후킹 확정이 실패함                                    | 후킹을 시작하지 못했습니다                                     |
      | Debug 빌드                                         | Debug DLL은 후킹을 시작하지 않습니다. Release DLL을 사용하세요 |

  @RPC-003/S-07 @manual @native
  Scenario: 실제 서버에서 규칙 통로가 없거나 Debug DLL이면 후킹 없이 사유를 알린다
    Given RPC 규칙 통로(공유 메모리와 변경 알림)가 없는 상태와 Debug DLL을 각각 준비한 테스트 DC
    When 각 상태에서 RPC DLL을 테스트용 서비스 프로세스에 주입한다
    Then 규칙 통로가 없으면 25초 뒤 Reason "첫 RPC 규칙 문서 대기 시간 초과 (25초)"인 protection_removed가 온다
    And Debug DLL이면 Release DLL을 쓰라는 사유의 protection_removed가 온다
    And 두 경우 모두 그 프로세스는 계속 동작하고 DLL은 모듈 목록에서 빠진다

  @RPC-003/S-08 @manual @native
  Scenario: 실제 서버에서 주입한 프로세스는 현재 문서의 값으로 보호 시작과 적용을 차례로 알린다
    Given RPC 규칙 문서가 공유 메모리에 있는 테스트 DC
    When 에이전트가 spoolsv.exe에 RPC DLL을 주입한다
    Then 그 프로세스의 첫 이벤트는 현재 문서의 일련번호, 해시, 규칙 수를 담은 protection_added이다
    And 바로 다음 이벤트는 같은 값의 config_updated이다
    And 두 이벤트의 ProcessID와 ProcessName은 spoolsv.exe 프로세스의 값이다
    And 두 이벤트 앞에는 그 프로세스의 일반 이벤트가 없다
```

## 3. 규칙 받기와 정책 교체

이 절은 새 문서를 한 번에 적용하고, 잘못된 문서는 이전 정책을 지키며, 오래 걸리는 RPC 호출이 정책 교체를 막지 않고, 보호 중 확인 오류가 후킹을 풀지 않는지 확인합니다.

```gherkin
Feature: RPC DLL은 규칙이 바뀌면 진행 중인 판정을 깨지 않고 새 정책으로 바꾼다

  @RPC-003/S-09 @unit @native
  Scenario: 새 정상 문서는 정책을 바꾸고 두 해시가 같은 적용 보고를 만든다
    Given 일련번호 1의 정책이 적용된 상태와 규칙 3개짜리 새 문서가 일련번호 2로 든 공유 메모리 이미지
    When 규칙 받기 판단이 다음 주기에 문서를 읽는다
    Then 지금 정책의 해시는 새 문서의 해시이다
    And config_updated의 일련번호는 2이고 규칙 수는 3이다
    And config_updated의 문서 해시와 규칙 묶음 해시는 같은 값이다

  @RPC-003/S-10 @unit @native
  Scenario Outline: 잘못된 새 문서는 이전 정책을 바꾸지 않는다
    Given 일련번호 1의 정책이 적용된 상태와 "<problem>"인 일련번호 2 문서
    When 규칙 받기 판단이 다음 주기에 문서를 읽는다
    Then 지금 정책의 해시는 일련번호 1 문서의 해시 그대로이다
    And config_rejected의 일련번호는 2이고 Reason은 "<reason>"이다

    Examples:
      | problem                    | reason                                      |
      | 칸 정보의 해시와 문서가 다름     | 문서 해시가 머리말과 다릅니다                     |
      | 정규화 문서가 아님             | 컴파일 결과의 첫 오류 문구                        |

  @RPC-003/S-11 @unit @native
  Scenario: 원래 함수가 돌아오지 않아도 규칙 변경은 계속 적용된다
    Given 판정을 마치고 원래 함수 안에서 멈춰 있는 호출 하나
    When 규칙 받기 판단이 새 문서 70개를 차례로 적용한다
    Then 70개 모두 config_updated가 된다
    And 보관 중인 이전 정책은 0개이다

  @RPC-003/S-12 @unit @native
  Scenario: 정책을 쓰는 중인 호출이 있으면 이전 정책 보관은 64개에서 멈춘다
    Given 판정 도중에 멈춰 정책 사용 중 표시를 켠 호출 하나
    When 규칙 받기 판단이 새 문서 65개를 차례로 적용한다
    Then 앞의 64개는 적용된다
    And 65번째는 Reason "진행 중인 요청의 이전 정책 보관 상한 초과"인 config_rejected가 된다

  @RPC-003/S-13 @unit @native
  Scenario Outline: 확인 주기와 이벤트 큐 줄 상한은 칸 정보를 따른다
    Given 일련번호 "<sequence>", 칸 정보의 확인 주기 "<interval>"초, 줄 상한 "<limit>"인 공유 메모리 이미지
    When 규칙 받기 판단이 문서를 읽는다
    Then 다음 확인까지의 대기는 "<wait>"밀리초이다
    And 이벤트 큐 줄 상한은 "<applied>"이다

    Examples:
      | sequence | interval | limit | wait | applied |
      | 0        | -        | -     | 1000 | 65536   |
      | 3        | 5        | 1000  | 5000 | 1000    |

  @RPC-003/S-47 @unit @native
  Scenario Outline: 보호 중 규칙 확인 한 번이 오류로 끝나도 후킹을 풀지 않고 보고한다
    Given 일련번호 1의 정책으로 보호 중이고, 일련번호 2 문서를 확인하다 "<when>" 오류가 나는 상태
    When 규칙 받기 판단이 그 확인의 결과를 정한다
    Then 관리 이벤트는 "<report>" 하나이다
    And 지금 정책은 "<policy>"의 정책이다
    And 후킹 풀기 요청과 protection_removed는 없고 잡은 오류 수는 1이다

    Examples:
      | when           | report                                                           | policy    |
      | 정책을 바꾸기 전에 | config_rejected(일련번호 2, Reason "규칙 문서를 읽다가 오류가 났습니다") | 일련번호 1 |
      | 정책을 바꾼 뒤에   | config_updated(일련번호 2)                                          | 일련번호 2 |
```

## 4. 후킹 대상과 걸기

이 절은 진입점 6개 중 있는 것만 고르고, 하나도 없으면 후킹하지 않으며, 걸기 결과에 따라 DLL이 내려갈지 남을지 정하고, 실제 서버에서는 6개를 모두 거는지 확인합니다.

```gherkin
Feature: RPC DLL은 rpcrt4.dll의 NDR 서버 진입점을 이름으로 찾아 후킹한다

  @RPC-003/S-14 @unit @native
  Scenario Outline: 내보내기 표에 있는 진입점만 후킹 목록에 넣는다
    Given 이름으로 주소를 찾는 가짜 기능이 "<exported>"만 돌려준다
    When 진입점 표를 고른다
    Then 후킹 목록은 "<hooked>"이다
    And 건너뛴 이름은 "<skipped>"이다

    Examples:
      | exported                  | hooked                    | skipped                                 |
      | 6개 모두                    | 6개 모두                    | 없음                                     |
      | NdrServerCallNdr64를 뺀 5개 | NdrServerCallNdr64를 뺀 5개 | NdrServerCallNdr64                      |
      | 없음                        | 없음(후킹하지 않음)            | 6개 모두                                  |

  @RPC-003/S-46 @unit @native
  Scenario Outline: 걸기가 되돌려 실패하면 DLL이 내려가고 울타리가 오류를 잡으면 DLL이 남는다
    Given 규칙 통로를 열고 일련번호 1의 첫 문서를 적용한 DLL 시작 상태와 걸기 결과 "<attach>"
    When DLL 시작 판단이 걸기 결과를 처리한다
    Then 관리 이벤트는 dll_counters, protection_removed 순서이고 Reason은 "후킹을 시작하지 못했습니다"이다
    And protection_added와 config_updated는 없다
    And 잡은 오류 수는 "<faults>"이다
    And 보호 시작 표시는 꺼져 있고 DLL 처리는 "<unload>"이다

    Examples:
      | attach                         | faults | unload                         |
      | 걸기가 실패를 돌려줌(모두 되돌림)     | 0      | 배경 스레드를 멈춘 뒤 DLL을 내림     |
      | 울타리가 하드웨어 오류 0xC0000005를 잡음 | 1      | 배경 스레드를 멈추고 DLL은 내리지 않음 |

  @RPC-003/S-15 @manual @native
  Scenario Outline: 실제 서버의 rpcrt4.dll에서 진입점 6개를 모두 후킹한다
    Given <server> 테스트 DC와 verbose 규칙이 든 RPC 규칙 문서
    When RPC DLL이 주입된 프로세스에서 디버그 출력을 확인하고 NdrServerCall2를 쓰는 인터페이스를 원격으로 부른다
    Then 건너뛴 진입점 출력이 없고 protection_added가 온다
    And NdrServerCall2 인터페이스 호출도 이벤트 하나로 기록된다

    Examples:
      | server |
      | WS2022 |
      | WS2016 |
```

## 5. 호출 정보 읽기

이 절은 주소, 인터페이스 번호, 클라이언트 이름, SID, 긴 문자열을 정해진 규칙으로 읽고, 모르는 값은 빈 포인터 없이 "모름"이 되며, 상한을 넘은 값이 판정을 건너뛰게 하지 않는지 확인합니다.

```gherkin
Feature: RPC DLL은 호출 정보를 안전하게 읽어 판정과 이벤트에 넘긴다

  @RPC-003/S-16 @unit @native
  Scenario Outline: 연결 주소 구조를 주소 글자와 포트로 바꾼다
    Given 주소 종류 "<family>", 받은 길이 "<length>", 내용 "<content>"인 128바이트 주소 버퍼
    When 주소를 글자로 바꾼다
    Then 주소는 "<address>"이고 포트는 "<port>"이다

    Examples:
      | family | length     | content                | address  | port  |
      | IPv4   | 16         | 10.0.0.5 포트 49731      | 10.0.0.5 | 49731 |
      | IPv6   | 28         | fe80::1 포트 49731       | fe80::1  | 49731 |
      | 17     | 16         | 알 수 없는 종류           |          | 0     |
      | IPv6   | 16         | IPv6 구조보다 짧음         |          | 0     |

  @RPC-003/S-17 @unit @native
  Scenario Outline: 인터페이스 번호를 읽지 못하면 판정 전 오류가 된다
    Given "<message>"인 호출 메시지
    When 판정 입력을 읽는다
    Then 결과는 "<result>"이다

    Examples:
      | message                                                    | result                                         |
      | 길이 칸 96, UUID e3514235-4b06-11d1-ab04-00c04fc2dcd2, opnum 3 | 판정 입력의 UUID 16바이트와 opnum 3              |
      | 길이 칸 19                                                   | 판정 전 오류                                     |
      | 인터페이스 정보 포인터가 비어 있음                                   | 판정 전 오류                                     |

  @RPC-003/S-18 @unit @native
  Scenario Outline: 클라이언트 이름은 문자열을 주는 인증 서비스에서만 읽는다
    Given 인증 서비스 "<service>"와 이름 값 "<value>"
    When 클라이언트 이름을 고른다
    Then 클라이언트 이름은 "<name>"이다

    Examples:
      | service        | value                       | name               |
      | 10(NTLM)       | CORP\alice                  | CORP\alice         |
      | 16(Kerberos)   | alice@CORP.EXAMPLE          | alice@CORP.EXAMPLE |
      | 9(Negotiate)   | CORP\alice                  | CORP\alice         |
      | 14(Schannel)   | 인증서 정보 포인터              | 모름                |
      | 10(NTLM)       | 끝 표시 없는 1,025단위 글자      | 모름                |
      | 인증 조회 실패     | 없음                         | 모름                |

  @RPC-003/S-19 @unit @native
  Scenario Outline: SID를 글자로 바꾸지 못하면 빈 포인터 대신 모름이 된다
    Given "<sid>"인 SID 바이트
    When SID를 글자로 바꾼다
    Then 결과는 "<text>"이다

    Examples:
      | sid                                    | text                         |
      | S-1-5-21-1-2-3-500의 이진값                | S-1-5-21-1-2-3-500           |
      | 하위 권한 수가 실제 길이보다 큰 깨진 값         | 모름                          |

  @RPC-003/S-23 @unit @native
  Scenario: 상한을 넘는 클라이언트 바인딩 문자열은 자르지 않고 모름으로 판정한다
    Given 끝 표시가 4,097번째 단위에 있는 클라이언트 바인딩 문자열과 원격 주소 조회 실패
    And uuid와 ip 10.0.0.1이 있는 block 규칙
    When 호출을 처리한다
    Then 판정 입력의 프로토콜은 빈 값이고 IP를 모르는 호출이다
    And 판정은 차단이다

  @RPC-003/S-44 @unit @native
  Scenario Outline: 상한을 넘은 클라이언트 바인딩 문자열의 호출도 판정 없이 막지 않고 규칙대로 판정한다
    Given 끝 표시가 4,097번째 단위에 있는 클라이언트 바인딩 문자열, 원격 주소 조회 결과 "<remote>", 그리고 "<rules>" 규칙
    When 호출을 처리한다
    Then 판정 함수는 1번 불린다
    And 결과는 "<result>"이다
    And 잡은 오류 수는 0이다

    Examples:
      | remote             | rules                                         | result                                                            |
      | 10.0.0.5 포트 49731 | uuid만 있는 audit block                         | 차단(코드 5 예외), Protocol "", SourceAddress 10.0.0.5인 Blocked 이벤트 1개 |
      | 10.0.0.5 포트 49731 | protocol ncacn_np 조건의 audit block             | 원래 함수 1번, Protocol "", MatchedRuleName ""인 Allowed 이벤트 1개       |
      | 조회 실패            | ip 10.0.0.0/8 조건의 allow, uuid만 있는 audit block | 차단(코드 5 예외), allow는 맞지 않음, Blocked 이벤트 1개                    |
```

## 6. 토큰과 가장

이 절은 가장이 호출당 최대 한 번이고, 어떤 경우에도 원래대로 돌아오며, 토큰을 못 열면 SID 없음으로 판정하는지 확인합니다.

```gherkin
Feature: RPC DLL은 호출자의 SID를 읽을 때 스레드 상태를 남기지 않는다

  @RPC-003/S-20 @unit @native
  Scenario Outline: 가장 횟수는 판정과 기록 필요에 따라 0번 또는 1번이다
    Given "<rule>" 규칙과 맞는 원격 호출
    When 호출을 처리한다
    Then 가장 횟수는 "<count>"이다
    And 읽은 토큰 정보는 "<read>"이다

    Examples:
      | rule                                   | count | read            |
      | sid 조건이 있는 block, audit true          | 1     | 사용자 SID와 그룹  |
      | uuid만 있는 block, audit true             | 1     | 사용자 SID만      |
      | uuid만 있는 allow, audit false            | 0     | 없음             |

  @RPC-003/S-21 @unit @native
  Scenario Outline: 토큰을 읽다 실패해도 가장은 한 번 복귀하고 SID 없음으로 판정한다
    Given 토큰 읽기 중 "<failure>"가 나는 원격 호출과 sid 조건이 있는 allow 규칙
    When 호출을 처리한다
    Then 복귀 함수는 1번 불린다
    And 결과는 "<result>"이다

    Examples:
      | failure               | result                                                |
      | 스레드 토큰 열기 실패      | allow 규칙이 맞지 않고 이벤트의 ClientSID는 모름              |
      | 토큰 크기 1,048,577바이트 | allow 규칙이 맞지 않고 이벤트의 ClientSID는 모름              |
      | 메모리 접근 위반         | 판정 전 오류로 원래 함수 1번, 이벤트 없음, 오류 수 1             |

  @RPC-003/S-22 @unit @native
  Scenario: 이미 가장 중인 스레드에서는 가장하지 않는다
    Given 스레드에 가장 토큰이 이미 있는 원격 호출과 sid 조건이 있는 allow 규칙
    When 호출을 처리한다
    Then 가장과 복귀 함수는 불리지 않는다
    And allow 규칙은 맞지 않는다
```

## 7. 로컬 호출과 호출 문맥

이 절은 로컬 호출과 호출 문맥 없는 호출은 판정·기록하지 않고, 그 밖의 바인딩 실패는 빈 프로토콜과 IP 모름으로 판정하는지 확인합니다.

```gherkin
Feature: RPC DLL은 원격 호출만 판정하고 기록한다

  @RPC-003/S-24 @unit @native
  Scenario Outline: 프로토콜 자리가 ncalrpc인 호출만 판정 없이 통과한다
    Given 클라이언트 바인딩 문자열 "<binding>"인 호출과 protocol ncalrpc 조건의 block 규칙, 조건 없는 audit block 규칙
    When 호출을 처리한다
    Then 판정 함수 호출 수는 "<judged>"이다
    And 원래 함수는 "<original>"번 불린다

    Examples:
      | binding                                         | judged | original |
      | ncalrpc:[LRPC-0a1b2c]                           | 0      | 1        |
      | NCALRPC:[LRPC-0a1b2c]                           | 0      | 1        |
      | 12345678-1234-abcd-ef00-0123456789ab@ncalrpc:     | 0      | 1        |
      | ncacn_ip_tcp:10.0.0.5[ncalrpc-endpoint]          | 1      | 0        |

  @RPC-003/S-25 @unit @native
  Scenario Outline: 클라이언트 바인딩 조회 실패는 오류 코드에 따라 다르게 다룬다
    Given 클라이언트 바인딩 조회가 오류 "<status>"를 돌려주는 호출과 uuid만 있는 block 규칙
    When 호출을 처리한다
    Then 결과는 "<result>"이다

    Examples:
      | status | result                                                     |
      | 1725   | 판정 없음, 이벤트 없음, 원래 함수 1번                              |
      | 1702   | 빈 프로토콜과 IP를 모르는 호출로 판정해 차단, 이벤트 1개                |

  @RPC-003/S-26 @manual @native
  Scenario: 실제 서버에서 로컬 호출은 기록되지 않고 같은 원격 호출은 기록된다
    Given 원격 레지스트리 인터페이스에 audit block 규칙과 protocol ncalrpc 조건의 block 규칙이 든 테스트 DC
    When DC 안에서 로컬로, 그리고 다른 컴퓨터에서 원격으로 같은 인터페이스를 부른다
    Then 로컬 호출은 성공하고 이벤트가 없다
    And 원격 호출은 접근 거부를 받고 Blocked 이벤트가 하나 남는다
```

## 8. 판정, 차단, 예외

이 절은 차단이 이벤트를 먼저 넣고 접근 거부 예외로 끝나며, 판정 전·후 오류와 원래 함수 예외, 안쪽 진입이 정해진 결과를 내는지 확인합니다.

```gherkin
Feature: RPC DLL은 예외가 나도 판정을 지키고 서버 프로세스를 죽이지 않는다

  @RPC-003/S-27 @unit @native
  Scenario: 차단 판정은 이벤트를 넣은 뒤 접근 거부 예외로 끝난다
    Given uuid e3514235-4b06-11d1-ab04-00c04fc2dcd2, opnum 3에 맞는 audit block 규칙과 원격 호출
    When 호출을 처리한다
    Then 원래 함수는 불리지 않는다
    And 코드 5인 예외가 처리 코드 밖으로 나간다
    And 예외가 나가기 전에 Action이 Blocked인 이벤트 하나가 큐에 있다
    And 정책 사용 중 표시는 꺼져 있다

  @RPC-003/S-28 @unit @native
  Scenario Outline: 판정 뒤 이벤트 만들기 오류는 내린 판정을 바꾸지 않는다
    Given "<decision>" 판정 뒤 이벤트 만들기에서 메모리 부족 예외가 나는 호출
    When 호출을 처리한다
    Then 결과는 "<result>"이다
    And 오류 수는 1이다

    Examples:
      | decision | result                           |
      | 차단      | 원래 함수 0번, 코드 5인 예외         |
      | 허용      | 원래 함수 1번, 예외 없음             |

  @RPC-003/S-29 @unit @native
  Scenario: 판정 전 메모리 접근 위반은 원래 함수를 한 번 부른다
    Given 인터페이스 정보를 읽을 때 메모리 접근 위반이 나는 호출과 조건 없는 audit block 규칙
    When 호출을 처리한다
    Then 원래 함수는 1번 불린다
    And 이벤트는 없고 오류 수는 1이다

  @RPC-003/S-30 @unit @native
  Scenario: 원래 함수의 예외는 그대로 전달하고 다시 부르지 않는다
    Given 허용 판정이 나고 원래 함수가 코드 1783인 RPC 예외를 일으키는 호출
    When 호출을 처리한다
    Then 코드 1783인 예외가 처리 코드 밖으로 나간다
    And 원래 함수는 1번만 불린다
    And 가장 상태, 정책 사용 중 표시, 안쪽 진입 표시는 모두 정리되어 있다

  @RPC-003/S-31 @unit @native
  Scenario: 한 호출이 진입점 두 개를 지나도 판정과 이벤트는 한 번이다
    Given 바깥 진입점 NdrServerCallAll의 원래 함수가 같은 호출 메시지로 진입점 NdrStubCall2를 부르는 호출과 audit allow 규칙
    When 바깥 진입점으로 호출을 처리한다
    Then 판정 함수는 1번 불린다
    And 이벤트는 1개이고 FunctionName은 NdrServerCallAll이다
    And 두 진입점의 원래 함수는 각각 1번 불린다
```

## 9. 실제 서버의 차단

이 절은 테스트 DC에서 DCSync 차단, 허용 우선, 진입점 종류별 차단이 규칙과 같은지 확인합니다.

```gherkin
Feature: 운영자는 RPC 규칙으로 DC의 위험한 원격 호출을 막는다

  @RPC-003/S-32 @manual @native
  Scenario: DCSync를 IP 조건 규칙으로 막으면 호출한 쪽은 접근 거부를 받는다
    Given PRD B.2.2 규칙(다른 DC의 IP만 allow, 그 밖 DRSUAPI block)이 적용된 테스트 DC
    When DC가 아닌 컴퓨터에서 DCSync 도구로 계정 복제를 요청한다
    Then 도구는 접근 거부(5)로 실패한다
    And 이벤트는 UuidString e3514235-4b06-11d1-ab04-00c04fc2dcd2, OpNum 3, Action Blocked, MatchedRuleName "DRSUAPI 차단 - 그 밖"을 담는다
    And 다른 DC와의 정상 복제는 계속 된다

  @RPC-003/S-33 @manual @native
  Scenario: 허용 규칙이 이기면 복제는 허용되고 Overrode로 기록된다
    Given PRD B.2.1 규칙(sid DD allow, 같은 opnum의 audit block)이 적용된 테스트 DC
    When 다른 DC가 복제를 요청한다
    Then 복제는 성공한다
    And 이벤트의 Action은 Allowed이고 Overrode로 기록된다

  @RPC-003/S-34 @manual @native
  Scenario Outline: 진입점 종류와 관계없이 차단은 접근 거부로 끝난다
    Given verbose 출력으로 <entry> 진입점을 지나는 것을 확인한 인터페이스와 그 인터페이스의 block 규칙
    When 다른 컴퓨터에서 그 인터페이스를 부른다
    Then 호출한 쪽은 접근 거부를 받는다
    And 서버 프로세스는 계속 동작하고 다음 호출도 같은 결과이다

    Examples:
      | entry |
      | 동기   |
      | 비동기 |
      | DCOM  |
```

## 10. 이벤트와 전송

이 절은 DLL이 이벤트에 채우는 값, 파이프 서버 확인, 서비스 재시작 뒤 재연결, 서비스 계정 프로세스의 이벤트 도착을 확인합니다. 호출이 없을 때 전송 스레드가 드물게 깨어나면서도 관리 이벤트는 곧바로 보내는지(BR-78)도 확인합니다.

```gherkin
Feature: RPC DLL은 이벤트를 진짜 에이전트에만 보낸다

  @RPC-003/S-35 @unit @native
  Scenario: 이벤트에는 바깥 진입점, 폴더 없는 실행 파일 이름, 지금 정책 해시가 들어간다
    Given 실행 파일 경로 C:\Windows\System32\spoolsv.exe, 프로세스 번호 1234, 해시 H인 정책과 audit block 규칙
    When NdrAsyncServerCall 진입점으로 원격 호출을 처리한다
    Then 이벤트의 FunctionName은 NdrAsyncServerCall이다
    And ProcessID는 1234이고 ProcessName은 spoolsv.exe이다
    And RulesetHash는 H의 해시 글자이다

  @RPC-003/S-36 @unit @native
  Scenario Outline: 파이프 서버 확인은 서버 토큰을 먼저 보고 열 수 없으면 소유자를 본다
    Given 서버 프로세스 열기 결과 "<open>", 서버 토큰 사용자 "<user>", 파이프 소유자 "<owner>"
    When 파이프 서버를 확인한다
    Then 결과는 "<result>"이다

    Examples:
      | open      | user            | owner            | result     |
      | 성공       | SYSTEM          | SYSTEM           | 연결        |
      | 성공       | NETWORK SERVICE | NETWORK SERVICE  | 끊고 재시도  |
      | 오류 5     | -               | SYSTEM           | 연결        |
      | 오류 5     | -               | Administrators   | 연결        |
      | 오류 5     | -               | LOCAL SERVICE    | 끊고 재시도  |
      | 오류 87    | -               | SYSTEM           | 끊고 재시도  |

  @RPC-003/S-37 @manual @native
  Scenario: 서비스를 다시 시작해도 보호는 이어지고 가짜 파이프 서버로는 보내지 않는다
    Given RPC 보호가 도는 테스트 DC
    When 에이전트 서비스를 멈춘 사이 NETWORK SERVICE 계정의 시험 프로그램이 같은 이름의 파이프를 만들고, 그 뒤 시험 프로그램을 끄고 서비스를 다시 시작한다
    Then 서비스가 멈춘 동안에도 block 규칙의 호출은 접근 거부를 받는다
    And 시험 프로그램은 이벤트를 한 줄도 받지 못한다
    And 서비스가 다시 시작되면 재주입 없이 연결되고 멈춘 동안 쌓인 이벤트가 도착한다

  @RPC-003/S-38 @manual @native
  Scenario: 서비스 계정으로 도는 프로세스의 이벤트도 에이전트에 도착한다
    Given LOCAL SERVICE와 NETWORK SERVICE로 도는 RPC 서버 프로세스가 있는 테스트 DC와 audit 규칙
    When 다른 컴퓨터에서 각 프로세스의 인터페이스를 부른다
    Then 각 프로세스의 protection_added와 일반 이벤트가 에이전트에 도착한다

  @RPC-003/S-61 @unit @native
  Scenario Outline: 규칙 받기 스레드는 한 주기 동안 관리 줄을 새로 넣었을 때만 전송 스레드를 깨우라고 알린다
    Given 일련번호 1의 문서를 적용하고 0밀리초에 보호를 시작했으며 protection_added와 config_updated를 이미 비운 상태와 "<setup>"
    When 규칙 받기 스레드가 <now>밀리초에 한 주기를 돈다
    Then 그 주기에 새로 넣은 관리 줄은 "<lines>"이다
    And 전송 스레드를 깨우라는 알림은 "<wake>"이다

    Examples:
      | setup                                                                    | now   | lines          | wake |
      | 새 문서 없음(일련번호 1 그대로), 누적 수 모두 0                                   | 1000  | 없음            | 아님  |
      | 일련번호 2의 정상 문서가 공유 메모리에 있음                                       | 1000  | config_updated | 깨움  |
      | 새 문서 없음, OtherLost 1                                                    | 30000 | dll_counters   | 깨움  |
      | 새 문서 없음, OtherLost 1                                                    | 29999 | 없음            | 아님  |
      | 1000밀리초 주기에서 일련번호 2 문서를 적용해 넣은 config_updated가 아직 큐에 남음        | 2000  | 없음            | 아님  |

  @RPC-003/S-62 @manual @native
  Scenario: 호출이 없을 때 RPC 전송 스레드는 1초에 약 5번만 깨어나고 관리 이벤트는 곧바로 도착한다
    Given RPC 보호가 도는 테스트 DC에서 spoolsv.exe의 인터페이스에 아무도 RPC 호출을 하지 않는 상태
    When Process Explorer로 spoolsv.exe의 스레드 목록을 1초 갱신으로 보고, 그 사이 새 RPC 규칙 문서를 배포한다
    Then 시작 주소가 purplex-rpc.dll인 스레드 두 개(전송 스레드와 진단 스레드)의 문맥 전환 증가(Context Switch Delta)는 각각 1초에 약 5번이고, 1초에 50번을 넘는 스레드는 없다
    And 새 문서의 config_updated는 배포한 뒤 몇 초 안에 에이전트에 도착한다
```

## 11. verbose 진단

이 절은 verbose 진단이 대표 규칙이 verbose인 호출만, 상한 안에서, 판정에 영향 없이 디버그 출력으로 나가는지 확인합니다.

```gherkin
Feature: 운영자는 verbose 규칙으로 특정 호출의 상세 진단을 본다

  @RPC-003/S-39 @unit @native
  Scenario: 대표 규칙이 verbose인 호출만 상한 있는 진단 큐에 들어간다
    Given verbose true인 audit false allow 규칙 하나와 verbose false인 규칙 하나
    When verbose 규칙에 맞는 호출 1,025개와 다른 규칙에 맞는 호출 1개를 처리한다
    Then 진단 큐에는 1,024줄이 있고 유실 수는 1이다
    And 진단 줄은 "[purplex-rpc <PID>] "로 시작한다
    And 모든 호출의 판정은 진단이 없을 때와 같다

  @RPC-003/S-40 @manual @native
  Scenario: 실제 서버에서 verbose를 켜고 끄면 디버그 출력이 따라 바뀐다
    Given PRD B.2.7 규칙(Netlogon 관찰, verbose true)과 디버그 출력 보기 도구가 있는 테스트 DC
    When verbose를 켠 문서와 끈 문서를 차례로 배포하며 Netlogon 인증을 실행한다
    Then 켠 동안에만 "[purplex-rpc <PID>] "로 시작하는 줄이 보인다
    And 줄에 토큰이나 호출 인자 바이트가 없다
    And 판정과 이벤트는 두 경우가 같다
```

## 12. LSASS 동거와 안정성

이 절은 LSASS 안에 두 DLL이 함께 있어도 안정적이고, 여러 프로세스 주입과 분류가 보이며, RPC 서비스가 정상 종료되고, 보호를 시작한 DLL이 스스로 빠지지 않는지 확인합니다.

```gherkin
Feature: DC는 LDAP·RPC 보호를 함께 켜도 멈추지 않는다

  @RPC-003/S-41 @manual @native
  Scenario Outline: LSASS에 두 DLL이 함께 있어도 재부팅 다섯 번 동안 크래시가 없다
    Given <server> 테스트 DC와 설치 전 스냅샷, LDAP·RPC 규칙 문서
    When LDAP DLL 먼저, RPC DLL 먼저 두 순서로 주입하고 LDAP·RPC 허용·차단을 실행하며 다섯 번 재부팅한다
    Then 두 DLL 모두 protection_added와 config_updated를 보낸다
    And LDAP과 RPC의 허용·차단·기록이 규칙과 같다
    And LSASS 크래시는 0회이다

    Examples:
      | server |
      | WS2022 |
      | WS2016 |

  @RPC-003/S-42 @manual @native
  Scenario: 여러 프로세스에 주입하고 32비트·PPL 프로세스를 따로 센다
    Given 32비트 RPC 프로세스와 PPL 프로세스가 함께 도는 테스트 DC
    When 에이전트를 시작하고 한 조사 주기가 지난 뒤 injection 명령을 실행한다
    Then rpcrt4.dll을 로드한 x64 프로세스는 injected로 센다
    And 32비트 프로세스는 wow64, PPL 프로세스는 protected로 센다
    And injected 프로세스마다 config_updated가 한 번 이상 도착한다

  @RPC-003/S-43 @manual @native
  Scenario: RPC DLL이 든 서비스는 정상으로 멈추고 다시 시작된다
    Given RPC DLL이 주입된 Print Spooler 서비스가 있는 테스트 DC
    When Print Spooler 서비스를 멈췄다가 다시 시작한다
    Then 서비스는 시간 안에 멈추고 Windows 오류 보고가 남지 않는다
    And 다시 시작한 프로세스는 RPC-002 규칙대로 주입된다

  @RPC-003/S-48 @manual @native
  Scenario: 보호를 시작한 RPC DLL은 에이전트가 멈춰도 프로세스에 남아 차단을 계속한다
    Given PRD B.2.2 규칙으로 RPC 보호가 도는 테스트 DC
    When 에이전트 서비스를 멈추고 10분 기다린다
    Then lsass.exe와 spoolsv.exe의 모듈 목록에 purplex-rpc.dll이 그대로 있다
    And DC가 아닌 컴퓨터의 DCSync 요청은 접근 거부(5)로 실패한다
    And 두 프로세스는 계속 동작하고 Windows 오류 보고가 없다
```

## 13. 누적 수 보고

이 절은 RPC DLL이 누적 유실·오류 수를 정해진 모양과 때에 보내고, 에이전트가 그 줄을 관리 이벤트로 처리하며 값이 있을 때만 경고하는지 확인합니다.

```gherkin
Feature: 운영자는 RPC DLL이 어느 프로세스에서 이벤트를 잃었는지 안다

  @RPC-003/S-49 @contract @native @csharp
  Scenario: RPC 누적 수 보고 예시를 양쪽이 같게 만들고 읽는다
    Given contracts/rpc-event/dll-counters.jsonl과 dll-counters.fields.tsv
    When 네이티브가 필드 값으로 프로세스 정보가 있는 관리 줄을 만들고 C#이 예시 줄을 읽는다
    Then 네이티브가 만든 바이트는 .jsonl과 같고 ProcessID와 ProcessName은 Action 바로 뒤에 있다
    And C#이 읽은 Operation은 "dll_counters", ProcessID는 1234, ProcessName은 "spoolsv.exe"이다
    And C#이 읽은 다섯 값은 (0, 120, 2, 0, 1)이다

  @RPC-003/S-50 @unit @native
  Scenario Outline: 보호 중에는 보고 주기(기본 30초)마다 확인하고 값이 바뀌었을 때만 보낸다
    Given protection_added를 0밀리초에 보냈고, 직전 확인은 "<last>"밀리초, 직전에 보낸 값은 "<sent>", 지금 값은 "<current>"이다
    When 작업 스레드가 "<now>"밀리초에 보고할 때인지 확인한다
    Then 보고는 "<send>"이다

    Examples:
      | last  | sent            | current         | now    | send     |
      | 0     | 보낸 적 없음       | (0, 0, 0, 0, 0) | 30000  | 안 함     |
      | 0     | 보낸 적 없음       | (0, 2, 0, 0, 0) | 29999  | 안 함     |
      | 0     | 보낸 적 없음       | (0, 2, 0, 0, 0) | 30000  | 함        |
      | 30000 | (0, 2, 0, 0, 0) | (0, 2, 0, 0, 0) | 60000  | 안 함     |
      | 30000 | (0, 2, 0, 0, 0) | (0, 2, 0, 0, 1) | 95000  | 한 번만 함 |

  @RPC-003/S-51 @unit @native
  Scenario Outline: 보호 해제 알림 바로 앞에 프로세스 정보가 든 누적 수 보고를 둔다
    Given 누적 수 (0, 3, 1, 0, 2)와 프로세스 번호 812, 실행 파일 이름 lsass.exe
    When DLL이 사유 "<reason>"으로 보호 해제 알림 줄들을 만든다
    Then 줄은 두 개이고 첫 줄은 ProcessID 812, ProcessName lsass.exe, 값 (0, 3, 1, 0, 2)인 dll_counters이다
    And 둘째 줄은 ProcessID 812, ProcessName lsass.exe, Reason "<reason>"인 protection_removed이다
    And 첫 줄의 NativeEventId가 둘째 줄보다 1 작다

    Examples:
      | reason                                    |
      | 첫 RPC 규칙 문서 대기 시간 초과 (25초)          |
      | 규칙 DLL을 준비하지 못했습니다                  |
      | 후킹을 시작하지 못했습니다                      |

  @RPC-003/S-52 @unit @csharp
  Scenario: 에이전트는 RPC 누적 수 보고를 적용 보고가 아닌 관리 이벤트로 처리한다
    Given MaxEventsPerSecond가 1이고 이미 RPC 일반 이벤트 하나가 이번 1초를 쓴 RPC producer, 그리고 spoolsv.exe(1234)가 적용 집합에 있는 현재 RPC 문서
    When spoolsv.exe(1234)의 dll_counters 줄 하나를 받아 처리한다
    Then 메모리 큐에 이벤트 번호 518의 이벤트가 하나 들어간다
    And 그 이벤트에는 상태 첨부가 없다
    And 적용 집합과 거부 집합과 상태 사유는 바뀌지 않는다

  @RPC-003/S-53 @unit @csharp
  Scenario Outline: 값이 잘못된 RPC 누적 수 보고 줄은 버린다
    Given contracts/rpc-event/dll-counters.jsonl에서 "<change>"로 바꾼 줄
    When 에이전트가 RPC 줄을 읽는다
    Then 줄은 버려지고 읽기 실패 수가 1 늘어난다
    And 메모리 큐에는 아무것도 들어가지 않는다

    Examples:
      | change                         |
      | EventsLost 키를 뺌               |
      | FaultsCaught를 -1로 바꿈          |
      | OtherLost를 문자열 "2"로 바꿈      |
      | DiagnosticsLost를 1.5로 바꿈      |
      | ConnectionsDropped 키를 뺌        |

  @RPC-003/S-54 @unit @csharp
  Scenario Outline: 네 값 중 하나라도 0보다 크면 프로세스가 든 경고를 남긴다
    Given 앞선 60초 동안 RPC 누적 수 경고가 없었던 에이전트
    When "<process>"의 dll_counters "<values>"를 받아 처리한다
    Then 경고 로그는 "<log>"이다

    Examples:
      | process          | values          | log                                                                                                 |
      | spoolsv.exe(1234) | (0, 0, 0, 0, 0) | 없음                                                                                                |
      | spoolsv.exe(1234) | (0, 2, 0, 0, 0) | RPC DLL의 유실·오류 수가 늘었습니다 (프로세스 spoolsv.exe(1234), 이벤트 2, 그 밖 0, 진단 0, 잡은 오류 0)     |
      | lsass.exe(712)    | (0, 0, 1, 3, 4) | RPC DLL의 유실·오류 수가 늘었습니다 (프로세스 lsass.exe(712), 이벤트 0, 그 밖 1, 진단 3, 잡은 오류 4)        |
      | spoolsv.exe(1234) | (5, 0, 0, 0, 0) | 없음                                                                                                |

  @RPC-003/S-55 @unit @csharp
  Scenario: RPC 누적 수 경고는 프로세스가 달라도 60초에 한 줄로 묶인다
    Given 0초에 spoolsv.exe(1234)의 EventsLost 2 경고를 남긴 에이전트
    And 10초와 20초에 서로 다른 두 프로세스에서 값이 0보다 큰 dll_counters를 받아 처리한 상태
    When 61초에 lsass.exe(712)의 dll_counters (0, 1, 0, 0, 0)를 받아 처리한다
    Then 10초와 20초에는 경고가 남지 않았다
    And 61초의 경고는 "RPC DLL의 유실·오류 수가 늘었습니다 (프로세스 lsass.exe(712), 이벤트 1, 그 밖 0, 진단 0, 잡은 오류 0) (앞선 60초 동안 2건 더)"이다

  @RPC-003/S-60 @unit @csharp
  Scenario Outline: RPC 누적 수 경고의 프로세스 이름은 다듬어서 적는다
    Given 앞선 60초 동안 RPC 누적 수 경고가 없었던 에이전트
    When ProcessName이 "<name>"이고 ProcessID가 4321인 dll_counters (0, 1, 0, 0, 0)를 받아 처리한다
    Then 경고 로그의 프로세스 부분은 "<shown>(4321)"이다
    And 경고 로그는 한 줄이다

    Examples:
      | name                          | shown                                   |
      | x, 줄바꿈 U+000A, "가짜 줄"     | x\u000A가짜 줄 (줄바꿈 대신 6글자 \u000A) |
      | 빈 글자                        | ?                                       |
      | a 300개                        | a 256개 뒤에 …(U+2026)                  |

  @RPC-003/S-56 @manual @native
  Scenario: 실제 DC에서 RPC 이벤트를 잃으면 에이전트 로그에 프로세스가 든 경고가 남는다
    Given RpcNativeEventQueueMaxLines가 1이고 spoolsv.exe의 인터페이스에 audit 규칙이 켜진 테스트 DC
    When 에이전트를 멈춘 채 다른 컴퓨터에서 그 인터페이스를 5번 부른 뒤 에이전트를 다시 시작하고 2분 기다린다
    Then 에이전트 로그에 "RPC DLL의 유실·오류 수가 늘었습니다 (프로세스 spoolsv.exe("로 시작하는 WRN 줄이 있고 이벤트 값이 1 이상이다
    And 그 뒤 새 유실이 없으면 같은 프로세스의 경고가 다시 나오지 않는다
```

## 14. 빈 규칙 정책과 시작 보고의 처리

이 절은 빈 규칙 문서를 적용한 DLL이 원격 호출을 판정 함수로 허용하고 기록하는지, 정책이 없는 방어 경우에 원래 함수만 부르는지 확인합니다. 에이전트가 RPC `protection_added`를 받아도 적용 판단을 바꾸지 않고, 첫 문서 거부의 두 보고를 받으면 그 프로세스를 거부 집합에 두는지도 확인합니다. 2026-11-12 판의 "규칙 없음 상태"는 2026-12-10부터 생기지 않습니다(스펙 BR-76).

```gherkin
Feature: 운영자는 빈 규칙에서도 원격 호출을 이벤트로 보고, 첫 문서 거부를 상태 사유로 본다

  @RPC-003/S-63 @unit @native
  Scenario Outline: 빈 규칙 문서를 적용한 DLL은 원격 호출을 판정 함수로 허용하고 기록한다
    Given 일련번호 1의 빈 규칙 문서("rules": [])를 적용하고 보호를 시작한 상태
    And uuid e3514235-4b06-11d1-ab04-00c04fc2dcd2, opnum 3이고 클라이언트 바인딩 조회 결과가 "<binding>"인 호출
    When NdrServerCallAll 진입점으로 호출을 처리한다
    Then 판정 함수는 "<judged>"번, 원래 함수는 1번 불린다
    And 일반 이벤트는 "<event>"이다
    And verbose 진단은 0줄이고 잡은 오류 수는 0이다

    Examples:
      | binding                       | judged | event                                                                                                          |
      | ncacn_ip_tcp:10.0.0.5[49731]  | 1      | Action Allowed, MatchedRuleName "", RulesetHash가 빈 규칙 문서의 해시, Protocol ncacn_ip_tcp, FunctionName NdrServerCallAll인 이벤트 1개 |
      | ncalrpc:[LRPC-0a1b2c]         | 0      | 없음                                                                                                           |
      | 오류 1725                      | 0      | 없음                                                                                                           |
      | 오류 1702                      | 1      | Action Allowed, MatchedRuleName "", RulesetHash가 빈 규칙 문서의 해시, Protocol ""인 이벤트 1개                           |

  @RPC-003/S-57 @unit @native
  Scenario: 보호 시작 표시가 켜졌는데 정책이 없으면 원래 함수만 부른다
    Given 보호 시작 표시가 켜졌지만 정책을 넣지 않은 상태(정상 흐름에서는 생기지 않는 방어 경우)
    And uuid e3514235-4b06-11d1-ab04-00c04fc2dcd2, opnum 3이고 클라이언트 바인딩이 ncacn_ip_tcp:10.0.0.5[49731]인 원격 호출
    When NdrServerCallAll 진입점으로 호출을 처리한다
    Then 판정 함수는 0번, 원래 함수는 1번 불린다
    And 일반 이벤트와 verbose 진단은 없고 가장 횟수와 잡은 오류 수는 0이다
    And 정책 사용 중 표시는 꺼져 있다

  @RPC-003/S-59 @unit @csharp
  Scenario Outline: 에이전트는 RPC protection_added를 값과 관계없이 읽고 적용 판단을 바꾸지 않는다
    Given 일련번호 3, 규칙 수 2인 현재 RPC 문서가 있고 spoolsv.exe(1234)가 적용 집합에 없는 에이전트
    When spoolsv.exe(1234)의 protection_added 줄("<values>")을 받아 처리한다
    Then 줄은 읽기 실패 없이 이벤트 번호 514의 관리 이벤트로 메모리 큐에 들어가고 상태 첨부의 규칙 수는 2이다
    And 적용 집합, 거부 집합, 상태 사유는 바뀌지 않는다

    Examples:
      | values                                                              |
      | ConfigSequence 3, DocumentHash와 RulesetHash가 현재 문서의 해시, RuleCount 2 |
      | ConfigSequence 0, DocumentHash "", RulesetHash "", RuleCount 0          |

  @RPC-003/S-65 @unit @csharp
  Scenario: 첫 문서 거부의 해제와 거부 보고를 차례로 받으면 그 프로세스는 거부 집합에 남는다
    Given 일련번호 3인 현재 RPC 문서가 있고 spoolsv.exe(1234)가 어느 집합에도 없는 에이전트
    When spoolsv.exe(1234)의 protection_removed(Reason "문서 해시가 머리말과 다릅니다")와 config_rejected(ConfigSequence 3, 같은 Reason)를 차례로 받아 처리한다
    Then spoolsv.exe(1234)는 거부 집합에 있고 적용 집합에는 없다
    And RPC 적용 상태 사유는 거부 사유이고 그 안의 거부 이유는 "문서 해시가 머리말과 다릅니다"이다
    And 주입 시도 기록은 spoolsv.exe(1234)의 해제를 사유 "문서 해시가 머리말과 다릅니다"로 받는다
```
