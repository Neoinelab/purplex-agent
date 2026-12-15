# DIAG-001 시나리오

규칙: 시나리오마다 첫 줄 태그에 ID 하나, 검증 수준 하나, 언어를 적습니다.

## 1. 진단 표시

규칙 파일의 옛 키를 무시하고, 로그 수준에 따라 진단 기록이 켜지는지 확인합니다.

```gherkin
Feature: 관리자는 에이전트 로그 수준으로 DLL 진단 기록을 켠다

  @DIAG-001/S-01 @unit @native
  Scenario: 옛 debug·verbose 키는 받되 정규화 문서에 남기지 않는다
    Given settings.debug 가 true 인 LDAP 문서와 verbose 가 true 인 RPC 문서
    When 정규화한다
    Then 통과하고 결과에 debug 와 verbose 글자가 없다

  @DIAG-001/S-02 @unit @csharp
  Scenario: 문서를 쓸 때 진단 표시는 로그 수준을 따른다
    Given 로그 수준이 Debug
    When 후킹 설정 문서를 쓴다
    Then 머리말 +28 의 값은 1 이다

  @DIAG-001/S-03 @unit @csharp
  Scenario: 수준을 바꾸면 문서를 다시 쓰지 않고 진단 표시만 고친다
    Given 문서를 한 번 쓴 공유 메모리
    When 로그 수준을 Debug 로 바꾼 뒤 진단 표시를 다시 알린다
    Then 일련번호는 그대로이고 진단 표시는 1 이며 변경 알림이 한 번 더 간다

  @DIAG-001/S-04 @unit @native
  Scenario: DLL은 머리말의 진단 표시를 읽는다
    Given 진단 표시가 1 인 공유 메모리
    When 진단 표시를 읽는다
    Then 켬이다

  @DIAG-001/S-05 @unit @native
  Scenario: 진단 표시가 켜진 RPC DLL은 규칙에 맞은 호출의 진단 줄을 만든다
    Given block 규칙 하나와 진단 표시 켬
    When 그 규칙에 맞는 호출이 온다
    Then 진단 줄이 하나 생긴다
```
