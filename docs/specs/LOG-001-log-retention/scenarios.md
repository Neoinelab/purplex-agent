# LOG-001 시나리오

이 문서는 스펙의 동작을 테스트할 수 있는 예로 적습니다. 처음 보는 개발자도 읽을 수 있게 씁니다(`docs/dev/writing-guide.md` 5.2절).

- 시나리오마다 첫 줄 태그에 ID 하나, 검증 수준 하나, 언어를 적습니다. 수준은 `@unit`(코드 한 덩어리), `@feature`(실제 Core와 어댑터를 조립하고 외부 경계만 가짜로 바꿈), `@integration`(외부 시스템 하나와 연동), `@manual`(사람이 테스트 DC에서 시험)입니다. 언어는 모두 `@csharp`입니다. 이 스펙은 네이티브 코드를 바꾸지 않습니다.
- `@unit`·`@feature`는 unit 등급이라 빌드 단계에서 돕니다. 파일은 임시 폴더에 만들고 지웁니다(BR-42). `@integration`은 `tools/run-integration-tests.ps1`이 돌립니다(BR-43). `@manual`은 `docs/e2e-test-scenario.md`에 같은 ID의 행을 둡니다(BR-44).
- 각 시나리오 위의 `# 위치:` 주석은 테스트를 둘 곳의 제안입니다. 파일 이름은 담당 Agent가 정해도 됩니다. 프로젝트는 스펙 7절 표를 따릅니다.
- When은 하나만 쓰고, Then에는 확인할 수 있는 결과만 씁니다.
- 별도 말이 없으면 오늘은 현지 날짜 2026-12-02, `LogPath`는 `<임시 폴더>\logs\agent-.log`, 보낸 이벤트 기록 폴더는 `<임시 폴더>\sent-logs`, `LogRetentionDays`는 30, `LogCompressAfterDays`는 7, `LogDiskThresholdPercent`는 95입니다. 가짜 드라이브 용량은 사용률 50%를 돌려주고, 두 폴더는 같은 드라이브입니다.
- "회차"는 스펙 2장의 정리 한 번입니다. "적극 정리"는 사용률이 기준 이상일 때의 정리입니다(BR-23).

| 수준·언어 | 등급 | 수 | 시나리오 |
| --- | --- | --- | --- |
| `@unit @csharp` | unit | 32 | S-01~S-05, S-07~S-15, S-17~S-28, S-33, S-34, S-37, S-39~S-41 |
| `@feature @csharp` | unit | 10 | S-06, S-16, S-29~S-32, S-35, S-36, S-38, S-42 |
| `@integration @csharp` | integration | 1 | S-43 |
| `@manual @csharp` | 등급 밖 | 3 | S-44~S-46 |
| 합계 | | 46 | |

FR-LOG-01·05·06의 확인(AC-21)은 새 시나리오가 아니라 스펙 3.9절 표의 기존 시나리오로 합니다.

## 1. 설정 키

이 절은 두 새 키의 기본값·허용·오류 문구, 모르는 키 경고가 사라지는지, 두 키의 크기 관계를 검사하지 않는지 확인합니다. 근거는 BR-1·BR-2입니다.

```gherkin
Feature: 운영자는 로그를 얼마나 두고 언제 압축할지 설정으로 정한다

  # 위치: Purplex.Agent.Core.Tests(Settings/LogRetentionSettingTests.cs)
  @LOG-001/S-01 @unit @csharp
  Scenario Outline: 보관·압축 기간 키의 기본값과 허용 범위를 확인한다
    Given 설정 값 Agent:<key>가 "<value>"이다
    When 설정을 읽는다
    Then 결과는 "<result>"이다
    Examples:
      | key                  | value | result                                                                                       |
      | LogRetentionDays     | (없음) | 값 30                                                                                        |
      | LogCompressAfterDays | (없음) | 값 7                                                                                         |
      | LogRetentionDays     | 1     | 값 1                                                                                         |
      | LogRetentionDays     | 3650  | 값 3650                                                                                      |
      | LogRetentionDays     | 0     | 설정 오류: Agent:LogRetentionDays 값 '0'이(가) 올바르지 않습니다 (허용: 1~3650)               |
      | LogRetentionDays     | 3651  | 설정 오류: Agent:LogRetentionDays 값 '3651'이(가) 올바르지 않습니다 (허용: 1~3650)            |
      | LogCompressAfterDays | -1    | 설정 오류: Agent:LogCompressAfterDays 값 '-1'이(가) 올바르지 않습니다 (허용: 1~3650)          |
      | LogCompressAfterDays | 7.5   | 설정 오류: Agent:LogCompressAfterDays 값 '7.5'이(가) 올바르지 않습니다 (허용: 1~3650)         |

  # 위치: Purplex.Agent.Core.Tests(Settings/LogRetentionSettingTests.cs)
  @LOG-001/S-02 @unit @csharp
  Scenario: 두 키는 더 이상 모르는 키로 다루지 않는다
    Given 설정 값 Agent:LogRetentionDays가 "60"이고 Agent:LogCompressAfterDays가 "14"이다
    When 설정을 읽는다
    Then 설정 오류가 없고 모르는 키 목록에 두 키가 없다
    And 보관 기간은 60, 압축 기간은 14이다

  # 위치: Purplex.Agent.Core.Tests(LogRetention/RetentionPlanTests.cs)
  @LOG-001/S-03 @unit @csharp
  Scenario: 압축 기간이 보관 기간 이상이면 보통 정리는 압축하지 않고 지우기만 한다
    Given 보관 기간 7, 압축 기간 7이고 정리 대상 파일 agent-20261124.log(나이 8)와 agent-20261125.log(나이 7)가 있다
    When 보통 정리 계획을 만든다
    Then agent-20261124.log는 지우기이고 agent-20261125.log는 그대로이다
    And 압축하기는 하나도 없다
```

## 2. 정리 대상 파일

이 절은 어떤 이름이 정리 대상인지, 대상이 아닌 파일이 그대로 남는지, 압축 파일 이름을 포털 로그 기능이 알아보는지 확인합니다. 근거는 BR-4~BR-8입니다.

```gherkin
Feature: 에이전트는 자기가 만든 날짜 이름의 로그만 정리한다

  # 위치: Purplex.Agent.Core.Tests(LogRetention/RetentionFileNameTests.cs)
  @LOG-001/S-04 @unit @csharp
  Scenario Outline: 주 로그 폴더의 이름을 정리 대상인지 가린다
    Given LogPath 파일 이름이 "<template>"이다
    When 파일 이름 "<name>"을 가린다
    Then 결과는 "<result>"이다
    Examples:
      | template     | name                         | result                         |
      | agent-.log   | agent-20261102.log           | 대상, 날짜 2026-11-02, 압축 아님 |
      | agent-.log   | AGENT-20261102.LOG           | 대상, 날짜 2026-11-02, 압축 아님 |
      | agent-.log   | agent-20261102_001.log       | 대상, 날짜 2026-11-02, 압축 아님 |
      | agent-.log   | agent-20261102_1234.log      | 대상, 날짜 2026-11-02, 압축 아님 |
      | agent-.log   | agent-20261102.log.gz        | 대상, 날짜 2026-11-02, 압축     |
      | agent-.log   | agent-20261102_001.log.gz    | 대상, 날짜 2026-11-02, 압축     |
      | agent-.log   | agent-.log                   | 대상 아님                       |
      | agent-.log   | agent-1.log                  | 대상 아님                       |
      | agent-.log   | agent-notes.log              | 대상 아님                       |
      | agent-.log   | agent-20261302.log           | 대상 아님                       |
      | agent-.log   | agent-20260230.log           | 대상 아님                       |
      | agent-.log   | agent-2026110.log            | 대상 아님                       |
      | agent-.log   | agent-20261102_01.log        | 대상 아님                       |
      | agent-.log   | agent-20261102.log.zip       | 대상 아님                       |
      | agent-.log   | agent-20261102.log.gz.tmp    | 대상 아님                       |
      | agent-.log   | appsettings.json             | 대상 아님                       |
      | purplex-.txt | purplex-20261102.txt.gz      | 대상, 날짜 2026-11-02, 압축     |
      | purplex-.txt | agent-20261102.log           | 대상 아님                       |

  # 위치: Purplex.Agent.Core.Tests(LogRetention/RetentionFileNameTests.cs)
  @LOG-001/S-05 @unit @csharp
  Scenario Outline: 보낸 이벤트 기록 폴더의 이름을 정리 대상인지 가린다
    Given 보낸 이벤트 기록 폴더이다
    When 파일 이름 "<name>"을 가린다
    Then 결과는 "<result>"이다
    Examples:
      | name                        | result                         |
      | ldap-sent-20261102.log      | 대상, 날짜 2026-11-02, 압축 아님 |
      | rpc-sent-20261102.log       | 대상, 날짜 2026-11-02, 압축 아님 |
      | RPC-SENT-20261102.LOG.GZ    | 대상, 날짜 2026-11-02, 압축     |
      | ldap-sent-.log              | 대상 아님                       |
      | smb-sent-20261102.log       | 대상 아님                       |
      | ldap-sent-20261102_001.log  | 대상 아님                       |
      | ldap-sent-20261131.log      | 대상 아님                       |

  # 위치: Purplex.Agent.Service.Tests(Features/LogCleanupFeature.cs)
  @LOG-001/S-06 @feature @csharp
  Scenario: 정리 대상이 아닌 파일과 하위 폴더는 한 바이트도 바뀌지 않는다
    Given 주 로그 폴더에 나이 40인 agent-20261023.log와 agent-notes.log, notes.gz.tmp, 하위 폴더 old\agent-20261001.log가 있고 모두 고친 시각이 2026-10-23이다
    When 회차 하나를 돈다
    Then agent-20261023.log는 없다
    And agent-notes.log, notes.gz.tmp, old\agent-20261001.log는 내용과 고친 시각이 처음과 같다

  # 위치: Purplex.Agent.Core.Tests(LogRetention/RetentionFileNameTests.cs)
  @LOG-001/S-07 @unit @csharp
  Scenario Outline: 압축 파일 이름은 원래 이름 뒤에 .gz를 붙이고 포털 로그 기능이 압축 파일로 알아본다
    Given LogPath 파일 이름이 "agent-.log"이다
    When 정리 대상 "<name>"의 압축 파일 이름을 정한다
    Then 압축 파일 이름은 "<gz>"이다
    And 포털 로그 파일 판단(PORTAL-003 BR-32)은 "<gz>"를 압축 파일로 본다
    Examples:
      | name                    | gz                         |
      | agent-20261102.log      | agent-20261102.log.gz      |
      | agent-20261102_001.log  | agent-20261102_001.log.gz  |
```

## 3. 나이와 보통 정리

이 절은 나이를 이름의 날짜로 세는지, 오늘과 미래 날짜를 건드리지 않는지, 보통 정리의 경계와 처리 순서를 확인합니다. 근거는 BR-9~BR-12입니다.

```gherkin
Feature: 에이전트는 정해진 기간이 지난 로그만 압축하고 지운다

  # 위치: Purplex.Agent.Core.Tests(LogRetention/RetentionPlanTests.cs)
  @LOG-001/S-08 @unit @csharp
  Scenario Outline: 나이는 오늘 날짜에서 이름의 날짜를 뺀 날 수이다
    Given 오늘 현지 날짜가 "<today>"이고 파일 agent-<date>.log의 고친 시각은 "2020-01-01"이다
    When 나이를 센다
    Then 나이는 <age>이다
    Examples:
      | today      | date     | age |
      | 2026-12-02 | 20261202 | 0   |
      | 2026-12-02 | 20261201 | 1   |
      | 2026-12-02 | 20261124 | 8   |
      | 2026-12-02 | 20261101 | 31  |
      | 2026-03-01 | 20260228 | 1   |
      | 2026-12-02 | 20261203 | -1  |

  # 위치: Purplex.Agent.Core.Tests(LogRetention/RetentionPlanTests.cs)
  @LOG-001/S-09 @unit @csharp
  Scenario Outline: 보통 정리는 나이가 보관 기간보다 크면 지우고 압축 기간보다 크면 압축한다
    Given 보관 기간 30, 압축 기간 7이고 정리 대상 파일 "<name>"이 있다
    When 보통 정리 계획을 만든다
    Then 그 파일의 처리는 "<action>"이다
    Examples:
      | name                       | action |
      | agent-20261031.log.gz      | 지우기 |
      | agent-20261101.log         | 지우기 |
      | agent-20261102.log.gz      | 그대로 |
      | agent-20261102.log         | 압축   |
      | agent-20261124.log         | 압축   |
      | agent-20261124_001.log     | 압축   |
      | agent-20261125.log         | 그대로 |
      | agent-20261124.log.gz      | 그대로 |
      | ldap-sent-20261101.log     | 지우기 |
      | rpc-sent-20261124.log      | 압축   |

  # 위치: Purplex.Agent.Core.Tests(LogRetention/AggressivePlanTests.cs)
  @LOG-001/S-10 @unit @csharp
  Scenario Outline: 오늘과 미래 날짜의 파일은 보통 정리와 적극 정리 모두 건드리지 않는다
    Given 보관 기간 1, 압축 기간 1이고 정리 대상 파일 agent-20261202.log와 agent-20261205.log만 있다
    And 사용률이 "<usage>"를 차례로 돌려준다
    When 회차 계획을 만든다
    Then 압축하기와 지우기가 하나도 없다
    Examples:
      | usage       |
      | 50          |
      | 99, 99, 99  |

  # 위치: Purplex.Agent.Core.Tests(LogRetention/RetentionPlanTests.cs)
  @LOG-001/S-11 @unit @csharp
  Scenario: 회차는 날짜가 오래된 파일부터, 같은 날짜는 전체 경로 글자 순서로 처리한다
    Given 보관 기간 30이고 정리 대상 파일 sent-logs\rpc-sent-20261101.log, logs\agent-20261102.log.gz, logs\agent-20261101.log, sent-logs\ldap-sent-20261101.log이 이 순서로 목록에 있다
    And 오늘이 2026-12-04이다
    When 보통 정리 계획을 만든다
    Then 지우기 순서는 logs\agent-20261101.log, sent-logs\ldap-sent-20261101.log, sent-logs\rpc-sent-20261101.log, logs\agent-20261102.log.gz이다
```

## 4. 압축

이 절은 압축 결과가 원본과 같은지, 원본을 언제 지우는지, 실패와 멈춤에서 반쯤 만든 파일이 남지 않는지, 사용 중인 파일을 건너뛰는지 확인합니다. 근거는 BR-13~BR-18입니다.

```gherkin
Feature: 압축은 원본 내용을 잃지 않는다

  # 위치: Purplex.Agent.Core.Tests(LogRetention/GzipLogCompressorTests.cs)
  @LOG-001/S-12 @unit @csharp
  Scenario: 압축하면 .gz를 풀었을 때 원본과 바이트가 같고 고친 시각이 같으며 원본은 지워진다
    Given 임시 폴더에 고친 시각이 2026-11-24T23:59:58Z이고 내용이 한글 줄 1,000개인 agent-20261124.log가 있다
    When 그 파일을 압축한다
    Then agent-20261124.log.gz가 있고 gzip으로 풀면 원본과 바이트가 같다
    And agent-20261124.log.gz의 고친 시각은 2026-11-24T23:59:58Z이다
    And agent-20261124.log와 agent-20261124.log.gz.tmp는 없다

  # 위치: Purplex.Agent.Core.Tests(LogRetention/GzipLogCompressorTests.cs)
  @LOG-001/S-13 @unit @csharp
  Scenario: 20,971,520바이트 파일도 조각으로 압축해 원본과 같게 풀린다
    Given 임시 폴더에 무작위 바이트 20,971,520개로 된 agent-20261120.log가 있다
    When 그 파일을 압축한다
    Then agent-20261120.log.gz를 풀면 원본과 바이트가 같고 원본은 없다

  # 위치: Purplex.Agent.Core.Tests(LogRetention/GzipLogCompressorTests.cs)
  @LOG-001/S-14 @unit @csharp
  Scenario: 같은 이름의 .gz가 이미 있으면 원본으로 다시 만들어 덮어쓴다
    Given 임시 폴더에 내용 "새 내용"인 agent-20261120.log와 내용 "깨진 옛 파일"인 agent-20261120.log.gz가 있다
    When agent-20261120.log를 압축한다
    Then agent-20261120.log.gz를 풀면 "새 내용"이고 agent-20261120.log는 없다

  # 위치: Purplex.Agent.Core.Tests(LogRetention/GzipLogCompressorTests.cs)
  @LOG-001/S-15 @unit @csharp
  Scenario Outline: 압축 도중 실패하면 임시 압축 파일이 남지 않고 원본과 기존 .gz가 그대로이다
    Given 임시 폴더에 agent-20261120.log와 내용 "옛 압축"인 agent-20261120.log.gz가 있다
    And 압축 쓰기가 "<failure>"로 실패한다
    When agent-20261120.log를 압축한다
    Then agent-20261120.log.gz.tmp가 없다
    And agent-20261120.log는 처음과 바이트가 같고 agent-20261120.log.gz를 풀면 "옛 압축"이다
    And 결과는 "<result>"이다
    Examples:
      | failure                                     | result                      |
      | 1,048,576바이트를 쓴 뒤 IOException(디스크 가득 참) | 실패, 예외 형식 IOException |
      | 1,048,576바이트를 쓴 뒤 멈춤 요청            | 멈춤                        |

  # 위치: Purplex.Agent.Service.Tests(Features/LogCleanupFeature.cs)
  @LOG-001/S-16 @feature @csharp
  Scenario: 이름을 바꾼 뒤 원본을 지우지 못하면 다음 회차가 다시 압축하고 원본을 지운다
    Given 주 로그 폴더에 나이 8인 agent-20261124.log가 있고, 첫 회차에서만 원본 지우기가 접근 거부로 실패한다
    When 회차를 두 번 돈다
    Then 첫 회차 뒤에는 agent-20261124.log와 agent-20261124.log.gz가 함께 있고 경고 "로그 파일을 지우지 못했습니다: agent-20261124.log (UnauthorizedAccessException)"가 한 번 있다
    And 두 번째 회차 뒤에는 agent-20261124.log.gz만 있고 풀면 원본과 바이트가 같다

  # 위치: Purplex.Agent.Core.Tests(LogRetention/RetentionRoundTests.cs)
  @LOG-001/S-17 @unit @csharp
  Scenario: 회차 처음에 지난 실행이 남긴 임시 압축 파일을 지운다
    Given 주 로그 폴더에 agent-20261120.log, agent-20261120.log.gz.tmp, notes.gz.tmp, agent-20261120.log.gz.gz.tmp가 있고 보낸 이벤트 기록 폴더에 ldap-sent-20261120.log.gz.tmp가 있다
    When 회차 하나를 돈다
    Then agent-20261120.log.gz.tmp와 ldap-sent-20261120.log.gz.tmp는 없다
    And notes.gz.tmp와 agent-20261120.log.gz.gz.tmp는 그대로 있다
    And 회차 요약의 압축·삭제·건너뜀·실패 수에 임시 압축 파일은 들어가지 않는다

  # 위치: Purplex.Agent.Core.Tests(LogRetention/GzipLogCompressorTests.cs)
  @LOG-001/S-18 @unit @csharp
  Scenario: 다른 프로그램이 쓰려고 열어 둔 파일은 경고 없이 건너뛰고 닫힌 뒤 다음 회차에 압축한다
    Given 임시 폴더에 나이 8인 agent-20261124.log가 있고 시험이 그 파일을 쓰기로 열어 두었다(읽기만 함께 허용)
    When 회차를 돈 뒤 시험이 파일을 닫고 회차를 한 번 더 돈다
    Then 첫 회차의 건너뜀 수는 1이고 경고 로그는 없다
    And 두 번째 회차 뒤에는 agent-20261124.log.gz만 있다
```

## 5. 지우기와 수 세기

이 절은 사용 중인 파일과 그 밖의 실패를 지우기에서 어떻게 다루는지, 줄어든 바이트를 바르게 세는지 확인합니다. 근거는 BR-19·BR-20입니다.

```gherkin
Feature: 지우기 실패는 그 파일에만 머문다

  # 위치: Purplex.Agent.Core.Tests(LogRetention/LogFileRemoverTests.cs)
  @LOG-001/S-19 @unit @csharp
  Scenario: 사용 중이라 지우지 못한 파일은 경고 없이 건너뛴다
    Given 임시 폴더에 나이 31인 agent-20261101.log가 있고 시험이 그 파일을 지우기 공유 없이 읽기로 열어 두었다
    When 회차 하나를 돈다
    Then agent-20261101.log는 그대로 있고 건너뜀 수는 1이다
    And 경고 로그는 없다

  # 위치: Purplex.Agent.Core.Tests(LogRetention/LogFileRemoverTests.cs)
  @LOG-001/S-20 @unit @csharp
  Scenario: 읽기 전용이라 지우지 못한 파일은 L603을 남기고 다음 파일을 지운다
    Given 임시 폴더에 나이 32인 읽기 전용 agent-20261031.log.gz와 나이 31인 agent-20261101.log가 있다
    When 회차 하나를 돈다
    Then 경고 "로그 파일을 지우지 못했습니다: agent-20261031.log.gz (UnauthorizedAccessException)"가 한 번 있다
    And agent-20261101.log는 없고 실패 수는 1, 삭제 수는 1이다

  # 위치: Purplex.Agent.Core.Tests(LogRetention/RetentionRoundTests.cs)
  @LOG-001/S-21 @unit @csharp
  Scenario: 줄어든 바이트는 지운 크기와 압축으로 줄어든 크기의 합이다
    Given 가짜 파일 작업에서 나이 8인 1,000,000바이트 agent-20261124.log가 100,000바이트 .gz로 압축되고 나이 31인 300,000바이트 agent-20261101.log.gz가 지워진다
    When 회차 하나를 돈다
    Then 정보 로그 "로그 정리를 마쳤습니다 (압축 1개, 삭제 1개, 건너뜀 0개, 실패 0개, 줄어든 바이트 1200000)"이 한 줄 있다
```

## 6. 적극 정리

이 절은 사용률 계산, 드라이브 묶기, 적극 정리의 단계와 멈출 조건, 로그가 한 번씩만 남는지, 반복 상한을 확인합니다. 근거는 BR-21~BR-27입니다. 가짜 드라이브 용량은 사용률을 차례로 돌려주며, 목록의 값을 다 쓰면 마지막 값을 계속 돌려줍니다.

```gherkin
Feature: 디스크가 거의 차면 에이전트는 오래된 로그부터 줄인다

  # 위치: Purplex.Agent.Core.Tests(LogRetention/DriveUsageMathTests.cs)
  @LOG-001/S-22 @unit @csharp
  Scenario Outline: 로그 드라이브 사용률은 소수점 아래를 버린 정수이다
    Given 드라이브 전체가 <total>바이트, 남은 공간이 <free>바이트이다
    When 사용률을 구한다
    Then 결과는 "<result>"이다
    Examples:
      | total | free  | result     |
      | 1000  | 50    | 95         |
      | 1000  | 51    | 94         |
      | 1000  | 0     | 100        |
      | 1000  | 1000  | 0          |
      | 0     | 0     | 구하지 못함 |

  # 위치: Purplex.Agent.Core.Tests(LogRetention/AggressivePlanTests.cs)
  @LOG-001/S-23 @unit @csharp
  Scenario Outline: 경로 뿌리가 같은 두 폴더는 한 드라이브로 합쳐 다룬다
    Given 주 로그 폴더가 "<logs>"이고 보낸 이벤트 기록 폴더가 "<sent>"이다
    When 드라이브를 묶는다
    Then 드라이브 묶음은 <groups>이다
    Examples:
      | logs                              | sent                                  | groups                         |
      | C:\ProgramData\PurpleXAgent\logs  | C:\ProgramData\PurpleXAgent\sent-logs | C:\ 하나(두 폴더)              |
      | c:\Logs                           | C:\ProgramData\PurpleXAgent\sent-logs | C:\ 하나(두 폴더)              |
      | D:\PurplexLogs                    | C:\ProgramData\PurpleXAgent\sent-logs | D:\(주 로그), C:\(보낸 기록) 둘 |

  # 위치: Purplex.Agent.Core.Tests(LogRetention/AggressivePlanTests.cs)
  @LOG-001/S-24 @unit @csharp
  Scenario: 기준 이상이면 나이 1 이상을 모두 압축하고, 그것으로 기준 아래가 되면 지우지 않는다
    Given 정리 대상 파일 agent-20261125.log(나이 7), agent-20261201.log(나이 1), ldap-sent-20261130.log(나이 2), agent-20261202.log(나이 0)가 있다
    And 사용률이 96, 90을 차례로 돌려준다
    When 회차 하나를 돈다
    Then 압축 순서는 agent-20261125.log, ldap-sent-20261130.log, agent-20261201.log이다
    And agent-20261202.log는 그대로이고 지우기는 없다
    And 경고 L604 "로그 드라이브 사용률이 기준 이상이라 오래된 로그부터 압축하고 지웁니다 (C:\, 사용률 96%, 기준 95%)"와 정보 L606 "로그 드라이브 사용률이 기준 아래로 내려갔습니다 (C:\, 사용률 90%, 기준 95%)"가 한 번씩 있다

  # 위치: Purplex.Agent.Core.Tests(LogRetention/AggressivePlanTests.cs)
  @LOG-001/S-25 @unit @csharp
  Scenario: 압축으로 부족하면 오래된 것부터 하나씩 지우고 지울 때마다 다시 확인해 기준 아래에서 멈춘다
    Given 정리 대상 파일 agent-20261103.log.gz, agent-20261104.log.gz, agent-20261105.log.gz, agent-20261106.log.gz, agent-20261202.log가 있다
    And 사용률이 97, 97, 96, 95, 94를 차례로 돌려준다
    When 회차 하나를 돈다
    Then 지운 파일은 agent-20261103.log.gz, agent-20261104.log.gz, agent-20261105.log.gz 셋이고 이 순서이다
    And agent-20261106.log.gz와 agent-20261202.log는 그대로이다
    And 사용률은 모두 5번 구했다

  # 위치: Purplex.Agent.Core.Tests(LogRetention/AggressivePlanTests.cs)
  @LOG-001/S-26 @unit @csharp
  Scenario: 후보를 다 써도 기준 이상이면 L605를 남기고, 같은 상태가 이어지는 동안 다시 남기지 않는다
    Given 정리 대상 파일 agent-20261130.log.gz와 agent-20261202.log가 있다
    And 회차마다 사용률이 1회차 내내 96, 2회차 내내 96, 3회차 내내 90이다
    When 회차를 세 번 돈다
    Then 1회차 뒤 agent-20261130.log.gz는 없고 agent-20261202.log는 그대로이다
    And 1회차에는 L604와 "로그를 정리했지만 로그 드라이브 사용률이 아직 기준 이상입니다 (C:\, 사용률 96%, 기준 95%)"(L605)가 한 번씩 있다
    And 2회차에는 L604·L605·L606이 없다
    And 3회차에는 L606 "로그 드라이브 사용률이 기준 아래로 내려갔습니다 (C:\, 사용률 90%, 기준 95%)"만 있다

  # 위치: Purplex.Agent.Core.Tests(LogRetention/AggressivePlanTests.cs)
  @LOG-001/S-27 @unit @csharp
  Scenario Outline: 사용률을 구하지 못하면 적극 정리를 하지 않고 L607을 한 번만 남긴다
    Given 나이 31인 agent-20261101.log와 나이 2인 agent-20261130.log가 있다
    And 드라이브 용량 읽기가 <failure>
    When 회차를 두 번 돈다
    Then agent-20261101.log는 없고(보통 정리) agent-20261130.log는 그대로이다
    And 경고 "<log>"는 두 회차를 통틀어 한 번만 있다
    Examples:
      | failure                    | log                                                                       |
      | IOException을 던진다       | 로그 드라이브 사용률을 구하지 못해 적극 정리를 하지 않습니다 (C:\): IOException |
      | 전체 0을 돌려준다          | 로그 드라이브 사용률을 구하지 못해 적극 정리를 하지 않습니다 (C:\): 전체 용량 0 |

  # 위치: Purplex.Agent.Core.Tests(LogRetention/AggressivePlanTests.cs)
  @LOG-001/S-28 @unit @csharp
  Scenario: 한 회차에서 사용률 구하기는 후보 수 + 2번을 넘지 않고 폴더 목록은 한 번만 읽는다
    Given 나이 1~40인 정리 대상 .gz 파일 40개와 오늘 파일 하나가 있다
    And 사용률이 늘 99를 돌려준다
    When 회차 하나를 돈다
    Then 지운 파일은 40개이고 오늘 파일은 그대로이다
    And 사용률은 42번 이하로 구했고 각 폴더 목록은 한 번씩만 읽었다
```

## 7. 회차와 주기

이 절은 정리가 서비스 모드 호스트에서만, 정해진 때에 돌고, 시작을 막지 않으며, 폴더가 없거나 읽지 못할 때와 멈출 때 바르게 끝나는지 확인합니다. 근거는 BR-28~BR-32입니다.

```gherkin
Feature: 정리는 서비스 뒤에서 한 시간마다 조용히 돈다

  # 위치: Purplex.Agent.Service.Tests(Features/LogCleanupFeature.cs)
  @LOG-001/S-29 @feature @csharp
  Scenario Outline: 정리 작업은 서비스 모드 호스트에서만 만든다
    Given 임시 폴더의 주 로그 폴더에 나이 40인 agent-20261023.log가 있고 실행 형태가 "<host>"이다
    When 호스트를 시작하고 가짜 시계를 61초 옮긴다
    Then agent-20261023.log는 "<result>"
    Examples:
      | host                                              | result |
      | Windows 서비스, SYSTEM 계정, ProtectionMode Both  | 없다   |
      | 콘솔                                               | 있다   |
      | Windows 서비스, SYSTEM이 아닌 계정(두 잠금 모두 거절) | 있다   |
      | validate 명령                                      | 있다   |

  # 위치: Purplex.Agent.Service.Tests(Features/LogCleanupFeature.cs)
  @LOG-001/S-30 @feature @csharp
  Scenario: 첫 회차는 시작 60초 뒤, 다음 회차는 앞 회차가 끝난 때부터 3,600초 뒤이다
    Given 서비스 모드 호스트이고 회차 하나가 가짜 시계로 5초 걸린다
    When 호스트를 시작하고 가짜 시계를 7,300초까지 옮긴다
    Then 회차 시작 시각은 60초, 3,665초, 7,270초이다
    And 두 회차가 겹친 적이 없다

  # 위치: Purplex.Agent.Service.Tests(Features/LogCleanupFeature.cs)
  @LOG-001/S-31 @feature @csharp
  Scenario: 첫 회차가 막혀 있어도 호스트 시작과 다른 배경 작업은 기다리지 않는다
    Given 서비스 모드 호스트이고 파일 목록 읽기가 시험이 풀 때까지 막힌다
    When 호스트를 시작하고 가짜 시계를 61초 옮긴다
    Then 호스트 시작이 끝났고 상태 판정은 0초와 30초와 60초에 돌았다

  # 위치: Purplex.Agent.Service.Tests(Features/LogCleanupFeature.cs)
  @LOG-001/S-32 @feature @csharp
  Scenario: 보낸 이벤트 기록을 꺼 두어도 남은 기록 파일을 정리한다
    Given SentEventLogEnabled가 false이고 sent-logs 폴더에 나이 31인 ldap-sent-20261101.log와 나이 8인 rpc-sent-20261124.log가 있다
    When 서비스 모드 호스트를 시작하고 가짜 시계를 61초 옮긴다
    Then ldap-sent-20261101.log는 없고 rpc-sent-20261124.log.gz가 있다

  # 위치: Purplex.Agent.Core.Tests(LogRetention/RetentionRoundTests.cs)
  @LOG-001/S-33 @unit @csharp
  Scenario: 폴더가 없으면 로그 없이 넘어가고 다른 폴더는 정리한다
    Given sent-logs 폴더가 없고 주 로그 폴더에 나이 31인 agent-20261101.log가 있다
    When 회차 하나를 돈다
    Then agent-20261101.log는 지워졌다
    And 경고 로그와 오류 로그가 없다

  # 위치: Purplex.Agent.Core.Tests(LogRetention/RetentionRoundTests.cs)
  @LOG-001/S-34 @unit @csharp
  Scenario: 목록을 읽지 못한 폴더만 빼고 L609는 성공할 때까지 한 번만 남긴다
    Given 주 로그 폴더 목록 읽기가 UnauthorizedAccessException을 던지고 sent-logs 폴더에 나이 31인 rpc-sent-20261101.log가 있다
    When 회차를 두 번 돈다
    Then rpc-sent-20261101.log는 지워졌다
    And 경고 "로그 폴더를 읽지 못했습니다: <주 로그 폴더> (UnauthorizedAccessException)"는 두 회차를 통틀어 한 번만 있다

  # 위치: Purplex.Agent.Service.Tests(Features/LogCleanupFeature.cs)
  @LOG-001/S-35 @feature @csharp
  Scenario: 압축 도중 서비스가 멈추면 압축을 그만두고 임시 압축 파일을 지우며 요약을 남기지 않는다
    Given 서비스 모드 호스트이고 나이 8인 agent-20261124.log와 agent-20261123.log가 있으며 첫 파일의 압축 쓰기가 시험이 풀 때까지 막힌다
    When 첫 압축이 막힌 동안 서비스를 멈춘다
    Then agent-20261123.log와 agent-20261124.log는 처음과 바이트가 같고 .gz와 .gz.tmp 파일은 없다
    And "로그 정리를 마쳤습니다"로 시작하는 로그가 없다

  # 위치: Purplex.Agent.Service.Tests(Features/LogCleanupFeature.cs)
  @LOG-001/S-36 @feature @csharp
  Scenario: 회차가 멈춤 알림에 답하지 않아도 멈춤은 5,000ms만 기다린다
    Given 서비스 모드 호스트이고 파일 지우기가 멈춤 알림과 관계없이 시험이 풀 때까지 막힌다
    When 지우기가 막힌 동안 서비스를 멈춘다
    Then 정리 작업의 멈춤은 가짜 시계로 5,000ms가 지났을 때 끝나고 나머지 멈춤 단계가 이어서 돈다
```

## 8. 실패 격리와 로그

이 절은 실패가 다른 파일과 다음 회차를 막지 않는지, 요약과 경고가 정해진 때만 남는지, 로그에 파일 내용과 예외 메시지가 없는지 확인합니다. 근거는 BR-33~BR-37입니다.

```gherkin
Feature: 정리 실패는 조용히 한 번만 알리고 다른 일을 막지 않는다

  # 위치: Purplex.Agent.Core.Tests(LogRetention/RetentionRoundTests.cs)
  @LOG-001/S-37 @unit @csharp
  Scenario: 한 파일의 압축 실패는 같은 회차의 다른 파일을 막지 않는다
    Given 나이 8인 agent-20261124.log의 압축이 IOException으로 실패하고 나이 9인 agent-20261123.log와 나이 31인 agent-20261101.log는 정상이다
    When 회차 하나를 돈다
    Then agent-20261123.log.gz가 있고 agent-20261101.log는 없다
    And 경고 "로그 파일을 압축하지 못했습니다: agent-20261124.log (IOException)"가 한 번 있다
    And 요약은 "로그 정리를 마쳤습니다 (압축 1개, 삭제 1개, 건너뜀 0개, 실패 1개, 줄어든 바이트 <b>)"이다

  # 위치: Purplex.Agent.Service.Tests(Features/LogCleanupFeature.cs)
  @LOG-001/S-38 @feature @csharp
  Scenario: 회차에서 예상하지 못한 예외가 나면 L608만 남기고 다음 회차는 주기대로 돈다
    Given 서비스 모드 호스트이고 첫 회차의 목록 정리 단계가 InvalidOperationException을 던진다
    When 호스트를 시작하고 가짜 시계를 3,700초 옮긴다
    Then 오류 "로그 정리 중 오류가 났습니다: InvalidOperationException"이 한 줄 있다
    And 두 번째 회차가 돌아 나이 31인 agent-20261101.log가 지워졌다
    And 상태 사유 목록에 새 사유가 없다

  # 위치: Purplex.Agent.Core.Tests(LogRetention/RetentionLogTextTests.cs)
  @LOG-001/S-39 @unit @csharp
  Scenario Outline: 요약 L601은 압축·삭제·실패 중 하나라도 있을 때만 남는다
    Given 회차 결과가 압축 <c>개, 삭제 <d>개, 건너뜀 <s>개, 실패 <f>개, 줄어든 바이트 <b>이다
    When 회차가 끝난다
    Then 정보 로그는 "<log>"이다
    Examples:
      | c | d | s | f | b       | log                                                                                   |
      | 0 | 0 | 0 | 0 | 0       | (없음)                                                                                |
      | 0 | 0 | 2 | 0 | 0       | (없음)                                                                                |
      | 2 | 0 | 0 | 0 | 9000000 | 로그 정리를 마쳤습니다 (압축 2개, 삭제 0개, 건너뜀 0개, 실패 0개, 줄어든 바이트 9000000) |
      | 0 | 0 | 1 | 1 | 0       | 로그 정리를 마쳤습니다 (압축 0개, 삭제 0개, 건너뜀 1개, 실패 1개, 줄어든 바이트 0)       |

  # 위치: Purplex.Agent.Core.Tests(LogRetention/RetentionRoundTests.cs)
  @LOG-001/S-40 @unit @csharp
  Scenario: 같은 파일·같은 원인의 압축 실패는 성공할 때까지 한 번만 알린다
    Given 나이 8인 agent-20261124.log의 압축이 1·2회차에는 IOException, 3회차에는 UnauthorizedAccessException으로 실패하고 4회차에는 성공한다
    When 회차를 네 번 돈다
    Then 경고 "로그 파일을 압축하지 못했습니다: agent-20261124.log (IOException)"는 한 번 있다
    And 경고 "로그 파일을 압축하지 못했습니다: agent-20261124.log (UnauthorizedAccessException)"는 한 번 있다
    And 4회차 뒤 agent-20261124.log.gz가 있다

  # 위치: Purplex.Agent.Core.Tests(LogRetention/RetentionRoundTests.cs)
  @LOG-001/S-41 @unit @csharp
  Scenario: 정리 로그에는 파일 내용과 예외 메시지가 없다
    Given 나이 8인 agent-20261124.log의 내용에 "TOKEN-T-7731"과 "CN=Alice,DC=corp"가 있고, 그 압축이 메시지 "C:\secret\EXC-MSG-42 쓰기 실패"인 IOException으로 실패한다
    And 나이 31인 agent-20261101.log에도 "TOKEN-T-7731"이 있다
    When 회차 하나를 돈다
    Then 남은 모든 로그 줄에 "TOKEN-T-7731", "CN=Alice", "EXC-MSG-42"가 없다
    And 로그 줄의 파일 이름은 경로 없이 적혀 있다
```

## 9. FR-LOG-01 확인

이 절은 에이전트 로그 파일 열기가 오래된 파일을 스스로 지우지 않는지 확인합니다. 지우는 곳이 정리 작업 하나뿐이어야 보관 기간이 지켜지기 때문입니다. 근거는 BR-38입니다. FR-LOG-01·05·06의 나머지는 스펙 3.9절 표의 기존 시나리오로 확인합니다.

```gherkin
Feature: 로그를 지우는 곳은 정리 작업 하나뿐이다

  # 위치: Purplex.Agent.Service.Tests(Features/HostLoggingFeature.cs)
  @LOG-001/S-42 @feature @csharp
  Scenario: 에이전트 로그 파일을 열고 하루를 넘겨 써도 오래된 날짜 파일은 그대로 남는다
    Given 임시 로그 폴더에 agent-20261001.log부터 agent-20261130.log까지 날짜 파일 61개가 있다
    When 가짜 시계 2026-12-01 23:59:59에 로그 파일을 열고 한 줄 쓴 뒤 시계를 2026-12-02 00:00:01로 옮겨 한 줄 더 쓴다
    Then 날짜 파일 61개가 모두 그대로 있고 agent-20261201.log와 agent-20261202.log가 새로 있다
```

## 10. 실제 드라이브와 테스트 DC

이 절은 실제 운영체제의 드라이브 정보로 사용률을 구할 수 있는지와, 테스트 DC에서 서비스로 돌 때의 정리를 확인합니다. 근거는 BR-43·BR-44입니다.

```gherkin
Feature: 실제 서버에서도 로그가 정해진 대로 정리된다

  # 위치: Purplex.Agent.Integration.Tests(LogRetention/LogDriveUsageIntegrationTests.cs)
  @LOG-001/S-43 @integration @csharp
  Scenario: 임시 폴더가 있는 실제 드라이브의 용량으로 사용률을 구한다
    Given 실제 임시 폴더 경로이다
    When 그 폴더의 드라이브 용량을 읽고 사용률을 구한다
    Then 전체는 0보다 크고 남은 공간은 0 이상 전체 이하이다
    And 사용률은 0~100의 정수이고 같은 드라이브의 운영체제 드라이브 정보로 계산한 값과 1 이하로 다르다

  # 위치: docs/e2e-test-scenario.md
  @LOG-001/S-44 @manual @csharp
  Scenario: 테스트 DC에서 서비스가 오래된 로그를 압축하고 지운다
    Given 테스트 DC의 C:\ProgramData\PurpleXAgent\logs에 나이 8인 agent-<8일 전>.log와 나이 31인 agent-<31일 전>.log 복사본을, sent-logs에 나이 31인 ldap-sent-<31일 전>.log 복사본을 둔다
    When 서비스를 다시 시작하고 2분 기다린다
    Then agent-<8일 전>.log.gz가 생기고 풀면 원래 복사본과 같다
    And 나이 31인 두 파일은 없고 오늘 로그는 그대로이다
    And 에이전트 로그에 "로그 정리를 마쳤습니다 (압축 1개, 삭제 2개"로 시작하는 줄이 있고 작업 관리자에서 정리 동안 CPU가 눈에 띄게 오르지 않는다

  # 위치: docs/e2e-test-scenario.md
  @LOG-001/S-45 @manual @csharp
  Scenario: 테스트 DC에서 사용률이 기준 이상이면 오래된 로그부터 지운다
    Given 테스트 DC의 로그 드라이브 사용률을 확인하고, LogDiskThresholdPercent를 그 사용률 이하의 값으로 override에 넣고, logs 폴더에 나이 2~5인 날짜 로그 복사본 4개를 둔다
    When 서비스를 다시 시작하고 2분 기다린다
    Then 에이전트 로그에 L604가 있고 나이 2~5 파일이 압축된 뒤 오래된 것부터 지워졌다
    And 후보를 다 써도 기준 이상이면 L605가 한 줄 있고 오늘 로그는 그대로이다
    And 시험이 끝나면 LogDiskThresholdPercent를 원래 값으로 되돌린다

  # 위치: docs/e2e-test-scenario.md
  @LOG-001/S-46 @manual @csharp
  Scenario: 포털에서 압축된 로그를 목록으로 보고 내려받는다
    Given S-44 뒤 logs 폴더에 agent-<8일 전>.log.gz가 있다
    When 포털에서 이 에이전트의 로그 파일 목록을 열고 그 .gz를 내려받는다
    Then 목록에 agent-<8일 전>.log.gz가 원래 로그의 날짜로 보이고, 내려받은 파일을 풀면 원래 복사본과 같다
```
