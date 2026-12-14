# LDAP-003 시나리오

이 시나리오는 DLL의 시작, 차단, 예외, 입력 상한과 제거를 확인합니다. 순수 코드 시험은 자동으로 실행합니다. 실제 서버 절차는 `docs/e2e-test-scenario.md`에 연결합니다.

2026-12-10 개정으로 S-01의 대기 시간이 10초로 바뀌고, 빈 규칙 문서와 첫 문서 대기 값을 확인하는 S-21~S-23이 더해졌습니다. 에이전트가 해제 사유 글자를 `time_over`로 읽는 시나리오는 PORTAL-004 S-39·S-40에 있습니다. 에이전트가 규칙 파일이 없을 때 빈 규칙을 고르는 시나리오는 LDAP-001 S-38입니다.

```gherkin
Feature: 실제 LDAP 보호가 정해진 순서와 안전 규칙을 지킨다

  @LDAP-003/S-13 @unit @native
  Scenario: 속성 이름만 받는 검색도 필터 판정과 차단을 거친다
    Given 다음 값이 1인 presence 검색 필터와 맞는 차단 규칙
    When 검색을 해석하고 판정한다
    Then 필터와 속성은 일반 검색과 같고 판정은 차단이다
    And 조건을 바꾼 원래 함수는 한 번만 실행된다

  @LDAP-003/S-14 @unit @native
  Scenario: 요청 접근 오류와 원래 함수의 예외가 자원을 남기지 않는다
    Given 긴 DN을 읽은 뒤 메모리 읽기가 접근 위반을 내는 입력
    When 같은 오류를 100회 처리한다
    Then 요청 자원은 모두 정리되고 원래 함수는 요청마다 한 번 실행된다
    And 판정 뒤 쓰기 오류는 차단을 유지한다
    And 원래 함수의 예외는 자원을 정리한 뒤 그대로 전달된다

  @LDAP-003/S-15 @unit @native
  Scenario: 상세 진단은 설정과 생성 당시 경로를 따르며 상한이 있다
    Given 진단을 끈 정책과 서로 다른 로그 경로의 켠 정책 두 개
    When 요청을 기록하고 배경 쓰기를 실행한다
    Then 끈 정책은 아무 내용도 기록하지 않는다
    And 켠 정책은 생성 당시 경로에 진단을 보낸다
    And 큐 초과와 쓰기 실패는 유실 수만 늘린다

  @LDAP-003/S-16 @unit @native
  Scenario: 전송 실패를 기록한 뒤 재시도 간격을 계산한다
    Given 연속 실패하는 전송과 그 뒤의 성공
    When 실패마다 다음 대기 시간을 계산한다
    Then 간격은 100, 200, 400, 800, 1600, 3000, 3000 밀리초이다
    And 성공 뒤 첫 실패는 100밀리초이다

  @LDAP-003/S-17 @manual @native
  Scenario: 실제 상세 로그는 설정 변경과 로그 경로를 따른다
    Given Release LDAP 보호와 서로 다른 로그 경로의 debug 설정 문서
    When debug를 켜고 끄며 허용과 차단 요청을 실행한다
    Then 켠 정책의 진단만 해당 경로에 UTF-8로 추가된다
    And 이벤트 전송 실패와 진단 쓰기 실패가 판정을 바꾸지 않는다

  @LDAP-003/S-12 @unit @csharp
  Scenario: SDK dbghelp.dll이 없으면 시스템 파일로 대체하지 않는다
    Given symsrv.dll만 있는 실행 파일 폴더
    When 내부 심볼 이름을 찾는다
    Then 찾지 못했다고 돌려준다
    And dbghelp.dll이 없다는 경고를 남긴다

  @LDAP-003/S-11 @unit @powershell
  Scenario: 설치 파일 모으기는 x64 디버그 도구만 선택한다
    Given x64, x86, 손상된 PE 파일과 파일이 없는 폴더
    When 각 폴더에서 symsrv.dll을 찾는다
    Then x64 파일만 선택하고 나머지는 오류로 알린다

  @LDAP-003/S-10 @unit @native
  Scenario: 충돌한 연결을 지워도 다른 연결의 주소와 사용자는 남는다
    Given 같은 시작 위치를 쓰는 연결 두 개
    When 앞 연결을 지우고 뒤 연결의 사용자 정보를 바꾼다
    Then 뒤 연결의 주소와 포트는 그대로이다
    And 뒤 연결을 지우면 중복 항목이 남지 않는다

  @LDAP-003/S-18 @unit @native
  Scenario: 다른 연결과 같은 빈 칸을 두고 경합해도 연결 기록이 빠지지 않는다
    Given 같은 시작 위치를 쓰는 서로 다른 연결 여럿과 넉넉한 연결 표
    When 여러 스레드가 동시에 각 연결의 주소를 기록한다
    Then 모든 연결의 주소와 포트를 찾을 수 있다
    And 유실 수는 0이다

  @LDAP-003/S-19 @unit @native
  Scenario: 탐색할 칸이 모두 차면 기록하지 않고 유실 수를 늘린다
    Given 새 연결의 시작 위치부터 탐색할 칸이 모두 다른 연결로 찬 연결 표
    When 새 연결의 주소를 기록한다
    Then 새 연결을 찾으면 빈 주소가 나온다
    And 유실 수가 1 늘고 기존 연결의 기록은 그대로이다

  @LDAP-003/S-09 @unit @native
  Scenario: 이름 캐시는 조회 전 SID를 쓰고 큐 상한 변경은 새 이벤트에 적용한다
    Given 비어 있는 계정 이름 캐시와 이벤트 큐
    When 이름 조회를 예약하고 배경 결과와 새 큐 상한을 적용한다
    Then 조회 전에는 SID를 쓰고 조회 뒤에는 받은 이름을 쓴다
    And 줄이 새 상한보다 많으면 새 이벤트만 버리고 기존 줄은 유지한다

  @LDAP-003/S-01 @manual @native
  Scenario: 첫 규칙을 적용한 뒤 보호 시작을 먼저 알린다
    Given 첫 후킹 설정 문서가 준비된 테스트 DC
    When LDAP DLL을 주입한다
    Then 첫 이벤트는 protection_added이다
    And 바로 다음 적용 보고는 같은 문서의 config_updated이다
    And 첫 문서가 없으면 10초 뒤 후킹 없이 사유 "첫 후킹 설정 문서 대기 시간 초과 (10초)"의 protection_removed를 보낸다

  @LDAP-003/S-02 @contract @native
  Scenario: 잘못된 새 문서는 이전 정책을 바꾸지 않는다
    Given 적용 중인 정상 정책과 잘못된 후킹 설정 문서
    When 새 문서를 적용한다
    Then 이전 정책의 해시와 판정은 그대로이다
    And 거부 보고는 받은 일련번호와 문서 해시를 담는다

  @LDAP-003/S-03 @manual @native
  Scenario: 검색 차단은 결과를 돌려주지 않는다
    Given 검색 요청과 맞는 차단 규칙이 있는 테스트 DC
    When LDAP 검색을 실행한다
    Then 결과는 0건이다
    And 차단 이벤트에 원래 검색 조건이 남는다

  @LDAP-003/S-04 @manual @native
  Scenario Outline: 검색 외 요청은 오류 50으로 차단한다
    Given <operation> 요청과 맞는 차단 규칙이 있는 테스트 DC
    When 해당 요청을 실행한다
    Then LDAP 오류는 50이다
    And 원래 함수는 실행되지 않는다

    Examples:
      | operation |
      | 추가 |
      | 삭제 |
      | 수정 |
      | 이름 변경 |
      | 비교 |
      | 확장 작업 |

  @LDAP-003/S-05 @unit @native
  Scenario: 이벤트 작성 오류가 차단을 허용으로 바꾸지 않는다
    Given 차단 판정 뒤 이벤트 작성이 예외를 던지는 요청 처리
    When 요청을 처리한다
    Then 차단 결과를 유지한다
    And 원래 함수를 추가로 부르지 않는다

  @LDAP-003/S-06 @unit @native
  Scenario: 너무 깊은 검색 조건과 너무 많은 속성에는 상한을 적용한다
    Given 깊이 33인 검색 조건과 속성이 1025개인 시험 입력
    When 각 입력을 읽는다
    Then 검색 조건은 상한 초과 "filter_depth"가 되어 판정 없이 막힌다
    And 속성이 너무 많은 이벤트는 버리고 판정은 유지한다

  @LDAP-003/S-07 @manual @native
  Scenario: 서비스 중지는 보호를 유지하고 제거 신호는 후킹을 해제한다
    Given LDAP 보호가 도는 테스트 DC
    When 서비스 재시작과 제품 제거를 차례로 시험한다
    Then 서비스 재시작 뒤 DLL은 재연결한다
    And 식별 수준으로 연결해도 재연결 뒤 이벤트가 에이전트에 도착한다
    And 제품 제거 때 후킹을 해제하고 protection_removed를 보낸다
    And 진행 중인 후킹 호출보다 DLL을 먼저 해제하지 않는다

  @LDAP-003/S-08 @manual @native
  Scenario Outline: 서버를 다섯 번 재부팅해도 LSASS가 종료되지 않는다
    Given <server> 테스트 DC와 설치 전 스냅샷
    When 규칙을 배포하고 요청을 실행하며 다섯 번 재부팅한다
    Then LDAP 허용과 차단 및 감사가 규칙과 같다
    And LSASS 크래시는 0회이다

    Examples:
      | server |
      | WS2022 |
      | WS2016 |

  @LDAP-003/S-20 @unit @native
  Scenario: 계정 이름 조회 하나가 예외로 끝나도 다음 예약 조회는 진행된다
    Given 서로 다른 SID 두 개의 이름 조회가 차례로 예약되어 있다
    And 첫 번째 SID의 조회는 예외를 던진다
    When 조회 스레드가 예약을 두 번 처리한다
    Then 두 번째 SID의 이름이 캐시에 들어간다
    And 첫 번째 SID는 캐시에 없어 다음 요청에서 다시 예약된다
```

## 2026-12-10 추가: 빈 규칙 문서와 첫 문서 대기 값

이 절은 규칙이 하나도 없는 후킹 설정 문서를 DLL이 받아들이고 모든 요청을 허용하며 기록하는지(BR-34·BR-35), 첫 문서 대기 값과 사유 글자가 core 한 곳에 정해진 값인지(BR-36) 확인합니다. S-21·S-22는 실제 LSASS 없이 `purplex-ldap-tests`에서 돕니다. S-23은 테스트 DC에서 사람이 합니다.

```gherkin
Feature: 규칙이 없어도 LDAP 보호는 시작하고 모든 요청을 허용하며 기록한다

  # 위치: purplex-ldap-tests / 등급: unit
  @LDAP-003/S-21 @unit @native
  Scenario Outline: 빈 규칙 문서로 만든 정책은 모든 요청을 허용하고 기록한다
    Given contracts/hook-config/ldap-empty.hook-config.json을 DLL의 문서 읽기로 읽었다
    And 읽기는 거부 이유 없이 성공했고 정책의 규칙 수는 0, debug는 false이다
    And 원래 함수는 부를 때마다 7을 돌려준다
    When 주소 10.0.0.5, 사용자 CORP\alice인 <operation> 요청을 그 정책으로 판정하고 집행한다
    Then 규칙 DLL의 판정은 allow, 대표 규칙 -1, 기록 1이다
    And 원래 함수는 1번 불리고 요청 처리 결과는 7이다
    And 검색 조건을 바꾸는 동작은 0번 불린다
    And 기록되는 이벤트는 1개이고 Action "Allowed", MatchedRuleName "", RulesetHash는 읽은 문서의 규칙 묶음 해시이다
    And 상세 진단은 0줄이다

    Examples:
      | operation |
      | 추가 |
      | 삭제 |
      | 수정 |
      | 이름 변경 |
      | 비교 |
      | 검색 |
      | 확장 작업 |

  # 위치: purplex-ldap-tests / 등급: unit
  @LDAP-003/S-22 @unit @native
  Scenario: 첫 문서 대기 값과 시간 초과 사유는 core 한 곳에 정해진 값이다
    Given purplex-ldap/core의 첫 문서 대기 상수
    When 시험이 그 값을 읽는다
    Then 첫 문서 대기 시간은 10000밀리초이다
    And 대기 중 공유 메모리 확인 간격은 50밀리초이다
    And 시간 초과 사유 글자는 정확히 "첫 후킹 설정 문서 대기 시간 초과 (10초)"이다

  @LDAP-003/S-23 @manual @native
  Scenario Outline: 규칙이 없는 테스트 DC에서도 DLL은 후킹하고 모든 요청을 허용하며 기록한다
    Given <condition>인 테스트 DC에서 Release LDAP 보호를 설치했다
    When 서비스를 시작해 DLL이 들어간 뒤 10.0.0.5에서 LDAP 검색과 추가 요청을 보낸다
    Then 에이전트 로그에 protection_added가 있고 그 RuleCount는 0이다
    And 바로 다음 적용 보고는 같은 문서의 config_updated이다
    And 검색은 결과를 돌려주고 추가는 성공한다
    And 요청마다 Action "Allowed", MatchedRuleName ""인 LDAP 이벤트가 에이전트에 온다
    And 사유 "첫 후킹 설정 문서 대기 시간 초과 (10초)"의 protection_removed는 없다

    Examples:
      | condition |
      | 규칙 파일 rules\ldap-rules.json이 없음 |
      | 규칙 파일의 rules가 빈 배열 |
```
