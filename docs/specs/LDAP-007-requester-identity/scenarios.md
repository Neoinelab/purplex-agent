# LDAP-007 시나리오

2026-12-17: 사용자 정규화와 이름 비교 시나리오는 LDAP-009의 승인된 SID 전용 정책으로 개정했습니다.

이 문서는 스펙의 동작을 테스트할 수 있는 예로 적습니다. 처음 보는 개발자도 읽을 수 있게 씁니다(`docs/dev/writing-guide.md` 5.2절).

규칙: 시나리오마다 첫 줄 태그 = ID 하나 + 검증 수준 하나(`@unit` / `@feature` / `@contract` / `@integration` / `@functional` / `@manual`) + 언어(`@csharp` / `@native`).
When은 하나, Then은 확인할 수 있는 결과만 적습니다. 예에 쓰는 계정은 `CORP\alice`(SID `S-1-5-21-1-2-3-1105`)입니다.

## 1. 에이전트 정규화

에이전트가 `users`의 이름 항목 뒤에 SID 항목을 붙이는지, 조회에 실패하면 이름만 남기는지 확인합니다.

```gherkin
Feature: LDAP 규칙의 users 이름을 SID로도 적는다

  @LDAP-007/S-01 @unit @csharp
  Scenario: 이름 항목은 SID로 바뀐다
    Given 계정 조회가 CORP\alice를 S-1-5-21-1-2-3-1105로 돌려준다
    And 규칙의 users가 ["CORP\\alice"]이다
    When 에이전트가 규칙을 정규화한다
    Then 정규화된 users는 ["S-1-5-21-1-2-3-1105"]이다

  @LDAP-007/S-02 @unit @csharp
  Scenario: 조회에 실패하면 문서 전체 갱신을 거부한다
    Given 계정 조회가 CORP\ghost를 찾지 못한다
    And 규칙의 users가 ["CORP\\ghost"]이다
    When 에이전트가 규칙을 정규화한다
    Then 문서 전체가 거부되고 실패 계정과 위치가 오류에 있다

  @LDAP-007/S-03 @contract @csharp
  Scenario: except.users도 같게 정규화되고 DLL이 같은 문서를 읽는다
    Given contracts의 예시 규칙 문서에 users와 except.users가 이름으로 적혀 있다
    When 에이전트가 규칙을 정규화하고 purplex-rules.dll이 그 바이트를 다시 읽는다
    Then 두 목록에는 SID만 있고 재읽기가 통과한다
```

## 2. 판정: users 비교

글자 비교와 요청자 SID 비교 중 하나만 맞아도 맞는지, 요청자 SID가 없을 때 어떻게 되는지 확인합니다.

```gherkin
Feature: users는 사용자 글자 또는 요청자 SID로 맞는다

  @LDAP-007/S-04 @unit @native
  Scenario: 표시 이름이 같아도 사용자 SID만 비교한다
    Given block 규칙의 users가 ["CORP\\alice", "S-1-5-21-1-2-3-1105"]이다
    When 사용자 SID가 다르고 표시 이름만 같은 요청을 판정한다
    Then 사용자 조건에 맞지 않는다

  @LDAP-007/S-05 @unit @native
  Scenario: 사용자 글자가 SID 글자여도 요청자 SID로 맞는다
    Given block 규칙의 users가 ["CORP\\alice", "S-1-5-21-1-2-3-1105"]이다
    And 요청의 사용자 글자는 "S-1-5-21-1-2-3-1105"이다
    When 요청자 SID가 같은 값인 요청을 판정한다
    Then 차단된다

  @LDAP-007/S-06 @unit @native
  Scenario: 사용자 글자가 이름 항목과 달라도 요청자 SID가 같으면 맞는다
    Given block 규칙의 users가 ["CORP\\alice", "S-1-5-21-1-2-3-1105"]이다
    And 요청의 사용자 글자는 UPN "alice@corp.example"이다
    When 요청자 SID가 S-1-5-21-1-2-3-1105인 요청을 판정한다
    Then 차단된다

  @LDAP-007/S-07 @unit @native
  Scenario: 요청자 SID를 못 구하면 사용자 조건에 맞지 않는다
    Given block 규칙의 users가 ["CORP\\alice", "S-1-5-21-1-2-3-1105"]이다
    And 요청의 사용자 글자는 "unknown"이다
    When SID 제공 콜백이 실패하는 요청을 판정한다
    Then 규칙에 맞지 않아 허용된다

  @LDAP-007/S-08 @unit @native
  Scenario: 요청자 SID가 없으면 except.users의 SID 항목에 맞지 않는다
    Given block 규칙에 except.users ["CORP\\alice", "S-1-5-21-1-2-3-1105"]가 있다
    And 요청의 사용자 글자는 "unknown"이다
    When SID 제공 콜백이 실패하는 요청을 판정한다
    Then 면제되지 않고 차단된다

  @LDAP-007/S-09 @unit @native
  Scenario: 사용자 이름이 남은 전달 문서는 거부된다
    Given block 규칙의 users가 ["CORP\\alice"]뿐이다
    When 이 문서를 전달 문서로 읽는다
    Then 문서 전체가 거부된다
```

## 3. LDAP DLL의 콜백

DLL의 콜백이 요청자 SID를 채우고, 한쪽만 못 읽어도 나머지를 돌려주는지 확인합니다. hook 껍데기는 자동 테스트가 없으므로 순수 부분만 시험하고 나머지는 사람이 확인합니다.

```gherkin
Feature: LDAP DLL이 요청자 SID를 판정에 내보낸다

  @LDAP-007/S-10 @manual @native
  Scenario: 콜백이 요청자 SID와 그룹을 함께 채운다
    Given 테스트 DC에 purplex-ldap.dll이 주입되어 있다
    When 이름 캐시가 비어 있는 alice가 검색을 보낸다
    Then 진단 로그의 요청자 SID가 alice의 SID이다

  @LDAP-007/S-11 @manual @native
  Scenario: 그룹을 못 읽어도 요청자 SID는 돌려준다
    Given 그룹 읽기가 실패하도록 만든 시험 DLL이 있다
    When users에 SID 항목이 있는 규칙을 맞추는 요청을 보낸다
    Then 요청자 SID로 규칙에 맞아 차단된다
```

## 4. 기록 없는 연결

주소 기록이 없는 요청을 세고, 판정은 지금과 같게 두는지 확인합니다.

```gherkin
Feature: 주소 기록이 없는 연결을 센다

  @LDAP-007/S-12 @unit @native
  Scenario: 주소를 못 찾으면 수가 하나 늘어난다
    Given 연결 표에 이 연결의 기록이 없다
    When 그 연결의 요청 하나를 처리한다
    Then 기록 없는 연결 요청 수가 1이다

  @LDAP-007/S-13 @unit @native
  Scenario: 기록 없는 연결의 판정은 지금과 같다
    Given ips가 ["10.0.0.0/8"]인 block 규칙과 연결 기록이 없는 요청이 있다
    When 그 요청을 판정한다
    Then IP를 모르는 요청으로 보아 차단된다

  @LDAP-007/S-14 @unit @csharp
  Scenario: 수가 늘면 경고가 한 줄 남는다
    Given 직전 dll_counters의 기록 없는 연결 요청 수가 3이다
    When 수가 5인 dll_counters를 읽는다
    Then 경고 로그가 한 줄 남는다
```

## 5. 실제 DC

이름 캐시가 비어 있을 때 첫 요청부터 막히는지는 실제 DC에서만 확인할 수 있습니다. 실행은 사람이 하고 `docs/e2e-test-scenario.md`에 같은 ID 항목을 둡니다.

```gherkin
Feature: 첫 요청부터 이름 차단 규칙이 적용된다

  @LDAP-007/S-15 @manual @native
  Scenario: 캐시가 비었을 때 첫 검색이 막힌다
    Given 테스트 DC에 users가 ["CORP\\alice"]인 검색 차단 규칙이 적용되어 있다
    And DLL을 방금 주입해 이름 캐시가 비어 있다
    When alice가 처음으로 LDAP 검색을 보낸다
    Then 결과가 0건이다
```
