# AGT-002 시나리오

이 문서는 스펙의 동작을 시험할 수 있는 예로 적습니다. Given은 준비, When은 행동 하나, Then은 확인할 결과입니다.

`@unit`·`@feature` 시험은 실제 AD와 공유 메모리를 쓰지 않고 가짜 시계, 가짜 계정 조회, 가짜 문서 쓰기를 씁니다.

예에 나오는 값: 그룹 `CORP\Helpdesk`, 옛 SID `S-1-5-21-1-2-3-1105`, 새 SID `S-1-5-21-1-2-3-1190`.

## 1. 조회 결과와 기억한 SID

조회 실패를 원인별로 나누고, 성공했던 SID를 지키는지 확인합니다.

```gherkin
Feature: AD 조회가 실패해도 규칙의 그룹 조건이 풀리지 않는다

  @AGT-002/S-01 @unit @csharp
  Scenario Outline: 조회 결과에 따라 이름을 SID로 바꾸거나 그대로 둔다
    Given 기억한 SID가 없고 계정 조회가 "<결과>"를 돌려준다
    When 에이전트가 그 그룹 이름이 든 LDAP 문서를 만든다
    Then 문서의 그룹 값은 "<값>"이다
    Examples:
      | 결과      | 값                  |
      | 성공      | S-1-5-21-1-2-3-1105 |
      | 이름 없음 | CORP\Helpdesk       |
      | 일시 실패 | CORP\Helpdesk       |

  @AGT-002/S-02 @unit @csharp
  Scenario Outline: 배포 때 조회가 실패하면 기억한 SID를 쓴다
    Given 이번 실행에서 CORP\Helpdesk를 옛 SID로 바꾼 적이 있다
    And 지금은 조회가 "<결과>"를 돌려준다
    When 대소문자만 다른 corp\helpdesk가 든 규칙을 배포한다
    Then 문서의 그룹 값은 옛 SID다
    Examples:
      | 결과      |
      | 이름 없음 |
      | 일시 실패 |

  @AGT-002/S-03 @unit @csharp
  Scenario: 적용이 확인된 문서에 없는 이름의 기억만 버린다
    Given CORP\Helpdesk의 SID를 기억하고 있다
    And 그 이름이 없는 새 규칙을 썼지만 아직 적용 보고가 없다
    When 새 규칙의 config_updated를 받는다
    Then CORP\Helpdesk의 기억한 SID와 실패 횟수가 없다
```

## 2. 주기적 다시 조회

SID가 바뀐 때에만 DLL에 새 문서가 가는지, 실패해도 안전하게 되돌리는지 확인합니다.

```gherkin
Feature: 그룹을 다시 만들면 서비스를 다시 시작하지 않아도 반영된다

  @AGT-002/S-04 @feature @csharp
  Scenario: SID가 바뀌면 새 문서를 보낸다
    Given 옛 SID가 든 문서가 적용되어 있고 조회가 새 SID를 돌려준다
    When 600초가 지난다
    Then 새 SID가 든 문서가 새 일련번호로 공유 메모리에 쓰인다
    And 규칙 파일과 .bak은 그대로이고 마지막 규칙 배포 시각이 바뀌지 않는다
    And 로그 L1이 한 번 남는다

  @AGT-002/S-05 @unit @csharp
  Scenario: SID가 그대로면 아무것도 쓰지 않는다
    Given 적용된 문서의 SID와 조회 결과가 같다
    When 600초가 지난다
    Then 공유 메모리 쓰기가 없고 로그도 없다

  @AGT-002/S-06 @unit @csharp
  Scenario: 디스크의 적용되지 않은 파일이 아니라 지금 문서의 원본으로 만든다
    Given 지금 문서를 만든 뒤 규칙 파일이 검증에 실패하는 내용으로 바뀌었다
    And 조회가 새 SID를 돌려준다
    When 다시 조회 차례가 온다
    Then 보낸 문서의 규칙은 지금 문서와 같고 SID만 다르다

  @AGT-002/S-07 @feature @csharp
  Scenario: 다시 보낸 문서를 DLL이 거부하면 공유 메모리만 되돌린다
    Given SID가 바뀌어 새 문서를 다시 보냈다
    When DLL이 config_rejected를 보낸다
    Then 마지막 적용 문서가 공유 메모리에 다시 쓰이고 규칙 파일은 그대로다
    And 상태 사유 "LDAP rules not applied by hook:"이 켜진다

  @AGT-002/S-08 @unit @csharp
  Scenario: 실패한 문서와 해시가 같으면 다시 보내지 않는다
    Given 다시 보낸 문서가 거부되어 되돌렸고 조회 결과는 그대로다
    When 다음 다시 조회 차례가 온다
    Then 공유 메모리 쓰기가 없다

  @AGT-002/S-09 @unit @csharp
  Scenario: 적용 보고를 기다리는 동안에는 다시 보내지 않는다
    Given 포털 배포의 적용 보고를 기다리는 중이고 조회가 새 SID를 돌려준다
    When 다시 조회 차례가 온다
    Then 공유 메모리에 새로 쓰지 않고 다음 차례로 미룬다

  @AGT-002/S-10 @unit @csharp
  Scenario: 조회하는 동안 새 규칙이 배포되면 옛 문서로 덮지 않는다
    Given 다시 조회가 계정 조회를 기다리는 중이다
    And 그 사이에 새 규칙이 배포되어 공유 메모리에 쓰였다
    When 계정 조회가 새 SID를 돌려준다
    Then 옛 규칙으로 만든 문서를 쓰지 않는다
    And 새 SID는 기억한다
```

## 3. 조회 실패 재시도

실패 원인에 따라 다시 조회하는 때가 맞는지 확인합니다.

```gherkin
Feature: 조회에 실패한 그룹은 성공할 때까지 다시 조회한다

  @AGT-002/S-11 @unit @csharp
  Scenario: 일시 실패는 간격을 늘려 계속 다시 조회한다
    Given 다시 조회 주기가 3600초이고 CORP\Helpdesk의 조회가 계속 일시 실패한다
    When 0초에 문서를 만들고 750초까지 시간이 흐른다
    Then 조회한 때는 0, 30, 90, 210, 450, 750초다

  @AGT-002/S-12 @unit @csharp
  Scenario: 이름 없음은 주기에만 다시 조회한다
    Given CORP\Helpdesk의 조회가 이름 없음이다
    When 0초에 문서를 만들고 1200초까지 시간이 흐른다
    Then 조회한 때는 0, 600, 1200초다

  @AGT-002/S-13 @feature @csharp
  Scenario: 늦게 성공하면 새 문서를 보낸다
    Given 시작할 때 조회가 일시 실패해 문서에 이름이 그대로 들어갔다
    When 30초 뒤의 재시도가 성공한다
    Then SID가 든 문서가 새 일련번호로 쓰인다
```

## 4. 경고와 로그

운영자가 상태에서 문제를 알 수 있고 로그가 쌓이지 않는지 확인합니다.

```gherkin
Feature: 조회하지 못한 그룹을 상태에서 알 수 있다

  @AGT-002/S-14 @unit @csharp
  Scenario: 일시 실패가 3번 연속되면 상태가 warn이 된다
    Given 실패 사유가 없고 CORP\Helpdesk의 조회가 일시 실패를 두 번 했다
    When 세 번째 조회도 실패한다
    Then 상태는 "warn"이고 메시지는 "LDAP group SID not resolved: CORP\Helpdesk"다

  @AGT-002/S-23 @unit @csharp
  Scenario: 없는 이름은 첫 실패에 바로 상태가 warn이 된다
    Given 실패 사유가 없고 CORP\Helpdsk라는 계정은 없다
    When 그 이름이 든 규칙을 배포한다
    Then 상태는 "warn"이고 메시지는 "LDAP group SID not resolved: CORP\Helpdsk"다

  @AGT-002/S-15 @unit @csharp
  Scenario: 이름이 10개를 넘으면 나머지는 개수로 적는다
    Given 12개 그룹이 경고 대상이다
    When 상태 사유를 만든다
    Then 이름 순서로 10개를 적고 끝에 " 외 2개"를 붙인다

  @AGT-002/S-16 @unit @csharp
  Scenario Outline: 문제가 없어지면 경고를 끈다
    Given CORP\Helpdesk 하나 때문에 경고가 켜져 있다
    When <일>
    Then 경고 사유가 없다
    Examples:
      | 일                                        |
      | 그 이름의 조회가 성공한다                 |
      | 그 이름이 없는 규칙의 적용이 확인된다     |

  @AGT-002/S-17 @unit @csharp
  Scenario: 같은 실패는 로그를 되풀이하지 않는다
    Given CORP\Helpdesk의 조회가 계속 일시 실패한다
    When 다섯 번 조회한 뒤 여섯 번째에 성공한다
    Then L2, L3, L4가 한 번씩 남는다
```

## 5. 횟수, 알림 보존, 겹침, 글자 다듬기

검증용 조회가 횟수를 늘리지 않는지, 다시 보내기가 다른 알림을 지우지 않는지 확인합니다.

```gherkin
Feature: 다시 조회가 다른 상태를 어지럽히지 않는다

  @AGT-002/S-24 @feature @csharp
  Scenario: 검증과 포털 조회의 정규화는 실패 횟수를 늘리지 않는다
    Given CORP\Helpdesk의 조회가 일시 실패하고 그 이름이 든 규칙 파일이 있다
    When 포털이 LDAP 규칙을 다섯 번 조회한다
    Then 경고 사유와 로그 L2가 늘지 않는다

  @AGT-002/S-25 @feature @csharp
  Scenario: 다시 보내기가 확인돼도 거부된 배포의 알림은 남는다
    Given 포털 배포가 거부되어 이전 문서로 되돌렸고 실패 사유와 미적용 기록이 있다
    And 이전 문서의 그룹 SID가 바뀌어 다시 보냈다
    When 다시 보낸 문서의 config_updated를 받는다
    Then 거부의 실패 사유와 미적용 기록이 그대로다

  @AGT-002/S-26 @unit @csharp
  Scenario: 앞의 조회가 끝나지 않았으면 이번 차례를 건너뛴다
    Given 다시 조회가 계정 조회를 기다리는 중이다
    When 다음 차례가 온다
    Then 계정 조회를 새로 시작하지 않는다

  @AGT-002/S-27 @unit @csharp
  Scenario: 이름의 제어 문자는 로그와 상태에 그대로 남기지 않는다
    Given 줄바꿈 문자가 든 그룹 이름의 계정이 없다
    When 그 이름이 든 문서를 만든다
    Then 상태 사유와 로그에 줄바꿈 문자가 없다

  @AGT-002/S-28 @unit @csharp
  Scenario: 다시 보내기가 실패해도 앞선 실패 알림은 남는다
    Given 배포가 거부되어 이전 문서로 되돌렸고 실패 사유와 미적용 기록이 있다
    And 이전 문서의 그룹 SID가 바뀌어 다시 보냈다
    When 다시 보낸 문서가 거부, 해시 불일치, 응답 없음 중 하나로 끝난다
    Then 앞선 실패 사유와 미적용 기록이 그대로다

  @AGT-002/S-29 @unit @csharp
  Scenario: 다시 보내기의 실패 뒤 되돌려도 마지막 규칙 배포 시각은 그대로다
    Given 그룹 SID가 바뀐 문서를 다시 보냈다
    When 다시 보낸 문서가 실패해 이전 문서를 다시 쓴다
    Then 마지막 규칙 배포 시각이 그대로다

  @AGT-002/S-30 @unit @csharp
  Scenario: 멈추기 시작한 뒤에 끝난 조회는 다시 보내지 않는다
    Given 다시 조회가 계정 조회를 기다리는 중이다
    And 서비스가 멈추기 시작했다
    When 계정 조회가 바뀐 SID를 돌려준다
    Then 공유 메모리에 새 문서를 쓰지 않는다

  @AGT-002/S-31 @unit @csharp
  Scenario: 다른 문서가 확인되는 동안 조회한 새 이름도 바로 알린다
    Given 다시 보낸 문서가 적용 보고를 기다리고 있다
    And 없는 그룹 이름이 새로 든 규칙을 배포하며 그 이름을 조회하는 중이다
    When 조회가 끝나기 전에 기다리던 문서의 config_updated를 받는다
    Then 조회가 끝나면 그 이름의 경고 사유가 바로 켜진다
```

## 6. 설정, RPC, 실제 환경

설정 값과 바뀌지 않아야 할 동작, 실제 AD에서의 확인입니다.

```gherkin
Feature: 설정과 실제 환경에서의 동작

  @AGT-002/S-18 @unit @csharp
  Scenario: 다시 조회 주기의 기본값은 600초다
    Given SidRefreshIntervalSec를 설정하지 않았다
    When 설정을 읽는다
    Then 값은 600이고 60과 3600은 받아들이며 59와 3601은 범위 밖이다

  @AGT-002/S-19 @unit @csharp
  Scenario: RPC 규칙은 다시 조회하지 않는다
    Given RPC 규칙에 SDDL 별칭 DA가 있고 RPC 문서가 적용되어 있다
    When 600초가 지난다
    Then RPC 규칙의 조회와 RPC 공유 메모리 쓰기가 없다

  @AGT-002/S-20 @manual @csharp
  Scenario: 테스트 DC에서 그룹을 다시 만들면 새 SID로 판정한다
    Given 그룹 조건 block 규칙이 적용된 테스트 DC가 있다
    When 그 그룹을 지우고 같은 이름으로 만들어 사용자를 넣은 뒤 재조회 주기를 기다린다
    Then 새로 로그온한 그 사용자의 요청이 차단된다

  @AGT-002/S-21 @integration @csharp
  Scenario: 실제 Windows에서 없는 계정 이름은 이름 없음이다
    Given 도메인에 닿는 테스트 환경에 없는 그룹 이름이 있다
    When 계정 조회를 한다
    Then 결과는 이름 없음이다

  @AGT-002/S-22 @manual @csharp
  Scenario: AD가 준비되기 전의 조회 결과와 복구를 확인한다
    Given 그룹 조건 규칙이 있는 테스트 DC가 있다
    When 재부팅해 AD가 늦게 준비되게 한다
    Then 로그 L2의 원인이 "일시 실패"이고 AD가 준비된 뒤 SID가 반영된다
```
