# XXX-000 시나리오

이 문서는 스펙의 동작을 테스트할 수 있는 예로 적습니다. 처음 보는 개발자도 읽을 수 있게 씁니다(`docs/dev/writing-guide.md` 5.2절).

규칙: 시나리오마다 첫 줄 태그 = ID 하나 + 검증 수준 하나(`@unit` / `@feature` / `@contract` / `@integration` / `@functional` / `@manual`) + 언어(`@csharp` / `@native`).
When은 하나, Then은 확인할 수 있는 결과만. 정상·거부·경계·장애 시나리오를 갖춥니다. (`docs/harness-guide.md` 6장)

## 1. 절 제목

이 절이 무엇을 확인하는지 한두 문장으로 적습니다.

```gherkin
Feature: 사용자(관리자·운영자·DC) 관점의 기능 한 문장

  @XXX-000/S-01 @unit @csharp
  Scenario: 정상 경로
    Given 사전 상태
    When 행동 하나
    Then 확인할 수 있는 결과

  @XXX-000/S-02 @unit @csharp
  Scenario: 거부 경로
    Given 잘못된 입력
    When 행동 하나
    Then 오류 결과

  @XXX-000/S-03 @feature @native
  Scenario Outline: 값 표로 같은 규칙 확인
    Given 값 "<value>"
    When 행동 하나
    Then 결과 "<result>"
    Examples:
      | value | result |
      | a     | b      |
```
