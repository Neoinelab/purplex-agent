# HAR-002 시나리오

이 문서는 `spec.md`의 동작을 Given(준비), When(행동), Then(결과)으로 적은 시나리오 모음입니다. 테스트는 이 시나리오를 코드로 옮깁니다.

읽기 전에 알아 둘 표기 약속은 아래와 같습니다.

- 시나리오마다 첫 줄에 태그를 답니다. 태그는 ID 하나, 검증 수준 하나, 언어(`@csharp` / `@native` / `@powershell`)입니다.
- When은 하나만 쓰고, Then에는 확인할 수 있는 결과만 씁니다.
- 각 시나리오 위의 `# 위치:` 주석은 테스트를 둘 파일을 알려 줍니다.
- 이 스펙의 시나리오는 `@unit`과 `@manual`만 씁니다. 이 스펙이 구현되기 전의 `check-spec-trace.ps1`은 `@integration`을 모르고, 이 스펙은 외부 시스템을 쓰는 케이스를 만들지 않기 때문입니다.
- `@unit @powershell` 시나리오는 실제 외부 시스템과 실제 `dotnet test` 없이 수 초 안에 끝납니다. 예시 파일, 임시 폴더, 가짜 실행기만 씁니다.
- `@manual` 시나리오는 승인 뒤 `docs/e2e-test-scenario.md`에 같은 ID 항목을 둡니다. 개발 PC에서 설치 없이 사람 또는 quality-gate가 실행합니다.
- 아래의 "스크립트"는 `tools/run-integration-tests.ps1`입니다.

아래 표는 검증 수준별 시나리오 수입니다.

| 수준 | 수 | 시나리오 | 테스트 위치 |
| --- | --- | --- | --- |
| `@unit @powershell` | 6 | S-01~S-04, S-21, S-38 | `tools/tests/Test-TestTiers.ps1` |
| `@unit @powershell` | 3 | S-06~S-08 | `tools/tests/Test-RunGates.ps1` |
| `@unit @powershell` | 22 | S-10~S-20, S-24~S-26, S-30~S-37 | `tools/tests/Test-RunIntegrationTests.ps1` |
| `@unit @powershell` | 1 | S-39 | `tools/tests/Test-CheckTestIntegrity.ps1` |
| `@unit @powershell` | 3 | S-41~S-43 | `tools/tests/Test-CheckSpecTrace.ps1` |
| `@unit @csharp` | 2 | S-22, S-23 | `purplex-agent/tests/Purplex.Agent.Core.Tests` |
| `@unit @native` | 4 | S-27~S-29, S-45 | `purplex-hostkit/tests` |
| `@manual @powershell` | 4 | S-05, S-09, S-40, S-44 | `docs/e2e-test-scenario.md` |
| 합계 | 45 | S-01~S-45 | |

## 1. 기본 실행에서 빠지기 (AC-1~AC-3)

빌드 단계의 명령이 integration·functional을 돌리지 않는지 확인합니다. 설정 파일을 읽어 확인하는 시나리오와, 실제로 돌려 확인하는 시나리오가 있습니다.

```gherkin
Feature: 빌드 단계에서는 unit 등급만 돈다

  # 위치: tools/tests/Test-TestTiers.ps1
  @HAR-002/S-01 @unit @powershell
  Scenario Outline: 기본 test preset은 라벨 perf와 integration을 뺀다
    Given 저장소의 CMakePresets.json을 읽는다
    When test preset "<preset>"의 filter를 본다
    Then filter.exclude.label 값은 "^(perf|integration)$"이다
    Examples:
      | preset  |
      | debug   |
      | release |

  # 위치: tools/tests/Test-TestTiers.ps1
  @HAR-002/S-02 @unit @powershell
  Scenario: integration preset은 Release에서 라벨 integration만 고른다
    Given 저장소의 CMakePresets.json을 읽는다
    When test preset "integration"을 본다
    Then configuration 값은 "Release"이다
    And filter.include.label 값은 "^integration$"이다
    And test preset "perf"의 filter.include.label 값은 "perf" 그대로이다

  # 위치: tools/tests/Test-TestTiers.ps1
  @HAR-002/S-03 @unit @powershell
  Scenario Outline: 등급 프로젝트는 스위치가 없으면 테스트 프로젝트가 아니다
    Given "<project>" csproj를 읽는다
    When IsTestProject를 정하는 요소를 찾는다
    Then 값은 "false"이다
    And 조건은 PurplexRunTierTests가 "true"가 아닐 때이다
    Examples:
      | project                         |
      | Purplex.Agent.Integration.Tests |
      | Purplex.Agent.Functional.Tests  |

  # 위치: tools/tests/Test-TestTiers.ps1
  @HAR-002/S-04 @unit @powershell
  Scenario: 솔루션은 세 프로젝트를 컴파일 대상으로 갖는다
    Given 저장소의 purplex-agent/Purplex.Agent.sln을 읽는다
    When 프로젝트 목록을 본다
    Then Purplex.Agent.Integration.Tests가 있다
    And Purplex.Agent.Functional.Tests가 있다
    And Purplex.Agent.TestEnvironment가 있다

  # 위치: docs/e2e-test-scenario.md (개발 PC 또는 quality-gate, 시스템 전역 변경 없음)
  @HAR-002/S-05 @manual @powershell
  Scenario: 실패하는 integration 테스트가 있어도 기본 실행은 통과한다
    Given Purplex.Agent.Integration.Tests에 언제나 실패하는 [Fact]를 임시로 넣었다
    When 기본 "dotnet test purplex-agent/Purplex.Agent.sln", "ctest --preset release", "tools/run-gates.ps1 -All -Only tests"를 차례로 실행한다
    Then 세 명령의 종료 코드는 모두 0이다
    And dotnet test 출력에 그 테스트 이름이 나오지 않는다
    And 임시로 넣은 테스트를 되돌린 뒤 작업 트리에 남은 파일이 없다
```

## 2. 게이트 (AC-4, AC-5)

등급 프로젝트가 바뀌면 게이트가 실행은 하지 않고 컴파일만 하는지 확인합니다. 지금 정규식은 이런 프로젝트를 테스트 대상으로 잡으므로, 그대로 두면 빌드도 실행도 하지 않은 채 통과합니다.

```gherkin
Feature: 게이트는 등급 프로젝트를 컴파일만 확인한다

  # 위치: tools/tests/Test-RunGates.ps1
  @HAR-002/S-06 @unit @powershell
  Scenario Outline: 등급 프로젝트 파일이 바뀌면 테스트가 아니라 빌드 대상이 된다
    Given 바뀐 파일이 "<file>"이다
    When 영향 대상을 계산한다
    Then C# 테스트 대상은 "<tests>"이다
    And C# 빌드 대상은 "<builds>"이다
    Examples:
      | file                                                             | tests         | builds                              |
      | purplex-agent/tests/Purplex.Agent.Integration.Tests/XTests.cs    | (없음)        | Integration.Tests                   |
      | purplex-agent/tests/Purplex.Agent.Functional.Tests/UseCases/X.cs | (없음)        | Functional.Tests                    |
      | purplex-agent/tests/Purplex.Agent.TestEnvironment/X.cs           | Core.Tests    | Integration.Tests, Functional.Tests |
      | purplex-agent/src/Purplex.Agent.Service/X.cs                     | Service.Tests | Integration.Tests, Functional.Tests |

  # 위치: tools/tests/Test-RunGates.ps1
  @HAR-002/S-07 @unit @powershell
  Scenario: 네이티브 integration 폴더가 바뀌면 그 실행 파일만 빌드한다
    Given 바뀐 파일이 "purplex-ldap/tests/integration/symbol_tests.cpp"이다
    When 영향 대상을 계산한다
    Then 네이티브 테스트 대상은 비어 있다
    And 네이티브 빌드 대상은 "purplex-ldap-integration-tests"이다
    And 스펙 추적과 테스트 무결성 검사 대상이다

  # 위치: tools/tests/Test-RunGates.ps1
  @HAR-002/S-08 @unit @powershell
  Scenario: -All은 테스트 대상을 늘리지 않고 빌드 대상만 더한다
    Given 전체 실행을 요청한다
    When 영향 대상을 계산한다
    Then C# 테스트 대상은 4개이다
    And 네이티브 테스트 대상은 4개이다
    And C# 빌드 대상에 Integration.Tests와 Functional.Tests가 있다
    And 네이티브 빌드 대상에 "purplex-rpc-integration-tests"가 있다

  # 위치: docs/e2e-test-scenario.md (개발 PC 또는 quality-gate, 시스템 전역 변경 없음)
  @HAR-002/S-09 @manual @powershell
  Scenario: 결함 주입이 등급 위치 위반과 컴파일 오류를 잡는다
    Given 결함 주입 사례 tier-placement와 tier-build가 있다
    And tier-placement는 Core.Tests에 @integration 시나리오를 가리키는 테스트를 넣는다
    And tier-build는 Integration.Tests에 컴파일되지 않는 파일을 넣는다
    When "tools/fault-injection.ps1 -Full -Case tier-placement,tier-build"를 실행한다
    Then 두 사례 모두 "[ OK ] 잡음"이다
    And 종료 코드는 0이다
```

## 3. 실행 스크립트 (AC-6~AC-9)

스크립트의 입력 검사, 종료 코드, 실행 장애를 확인합니다. 이 절의 테스트는 실제 `dotnet test` 대신 가짜 실행기를 씁니다.

```gherkin
Feature: integration test는 별도 스크립트로 돈다

  # 위치: tools/tests/Test-RunIntegrationTests.ps1
  @HAR-002/S-10 @unit @powershell
  Scenario Outline: 잘못된 매개변수는 실행 전에 거부한다
    Given 올바른 설정 파일이 있다
    When 스크립트를 "<args>"로 실행한다
    Then 종료 코드는 2이다
    And 출력에 "<message>"가 있다
    And 결과 md는 만들어지지 않는다
    Examples:
      | args                                  | message                                                           |
      | -Target web                           | -Target 값이 올바르지 않습니다: web (all, csharp, native 중 하나) |
      | -Scenario HAR-900/S-01                | -Scenario는 -Target csharp와 함께 씁니다                          |
      | -Target native -Scenario HAR-900/S-01 | -Scenario는 -Target csharp와 함께 씁니다                          |
      | -Target csharp -Scenario S-01         | -Scenario 형식이 올바르지 않습니다: S-01                          |

  # 위치: tools/tests/Test-RunIntegrationTests.ps1
  @HAR-002/S-11 @unit @powershell
  Scenario Outline: 종료 코드와 판정은 합계로 정해진다
    Given 성공 <pass>건, 실패 <fail>건, 건너뜀 <skip>건이고 FailOnSkip은 "<failOnSkip>"이다
    When 종료 코드를 판정한다
    Then 종료 코드는 <code>이고 판정은 "<verdict>"이다
    Examples:
      | pass | fail | skip | failOnSkip | code | verdict |
      | 1    | 0    | 0    | 꺼짐       | 0    | PASS    |
      | 1    | 0    | 1    | 꺼짐       | 0    | PASS    |
      | 1    | 0    | 1    | 켜짐       | 1    | FAIL    |
      | 1    | 1    | 0    | 꺼짐       | 1    | FAIL    |
      | 0    | 1    | 2    | 꺼짐       | 1    | FAIL    |
      | 0    | 0    | 0    | 꺼짐       | 3    | NO-RUN  |
      | 0    | 0    | 2    | 꺼짐       | 3    | NO-RUN  |
      | 0    | 0    | 2    | 켜짐       | 1    | FAIL    |

  # 위치: tools/tests/Test-RunIntegrationTests.ps1
  @HAR-002/S-12 @unit @powershell
  Scenario: 대상이 제한 시간을 넘기면 실패 줄을 남기고 다음 대상으로 넘어간다
    Given timeoutSeconds가 5이고 첫 대상의 가짜 실행기가 시간 초과를 돌려준다
    And 다음 대상의 가짜 실행기는 성공 케이스 하나를 돌려준다
    When 스크립트가 두 대상을 실행한다
    Then 결과에 메시지가 "시간 초과 (5초)"인 실패 줄이 있다
    And 다음 대상의 성공 케이스도 결과에 있다
    And 종료 코드는 1이다

  # 위치: tools/tests/Test-RunIntegrationTests.ps1
  @HAR-002/S-13 @unit @powershell
  Scenario: 빌드가 실패해 TRX가 없으면 종료 코드 2와 ERROR md를 남긴다
    Given C# 대상의 가짜 실행기가 종료 코드 1을 돌려주고 TRX를 만들지 않는다
    When 스크립트가 실행된다
    Then 종료 코드는 2이다
    And md의 판정은 "ERROR"이다
    And md에 "- 오류: " 줄이 있다
    And 네이티브 대상은 실행되지 않는다

  # 위치: tools/tests/Test-RunIntegrationTests.ps1
  @HAR-002/S-14 @unit @powershell
  Scenario: 결과 파일을 쓸 수 없으면 종료 코드 2로 끝난다
    Given -Report 경로에 같은 이름의 폴더가 있다
    When 스크립트가 md를 쓴다
    Then 종료 코드는 2이다
    And 출력에 "결과 파일을 쓸 수 없습니다: "가 있다

  # 위치: tools/tests/Test-RunIntegrationTests.ps1
  @HAR-002/S-15 @unit @powershell
  Scenario Outline: C# 대상의 실행 인수를 만든다
    Given 원본 결과 폴더가 "R"이다
    When "<scenario>" 값으로 dotnet 인수를 만든다
    Then 인수에 "-c", "Release", "-p:PurplexRunTierTests=true", "--nologo"가 있다
    And 인수에 "--logger", "trx;LogFileName=csharp.trx", "--results-directory", "R"이 있다
    And 필터 인수는 "<filter>"이다
    Examples:
      | scenario     | filter                         |
      | (없음)       | (없음)                         |
      | HAR-900/S-01 | --filter Scenario=HAR-900/S-01 |
```

## 4. 설정 파일 (AC-10~AC-13)

전용 설정 파일이 어떤 값을 받고 거부하는지, 그 값이 테스트까지 어떻게 전달되는지 확인합니다. 비밀 값이 들어오거나 출력되는 일이 없어야 합니다.

```gherkin
Feature: integration test의 환경 설정은 전용 파일에 있다

  # 위치: tools/tests/Test-RunIntegrationTests.ps1
  @HAR-002/S-16 @unit @powershell
  Scenario: 올바른 설정은 환경 변수가 된다
    Given 설정의 values가 "collector.url"은 "https://collector.test", "symbolServer.url"은 "https://symbols.test", "portal.url"은 빈 문자열이다
    When 설정을 읽어 환경 변수 표를 만든다
    Then PURPLEX_IT_COLLECTOR_URL 값은 "https://collector.test"이다
    And PURPLEX_IT_SYMBOLSERVER_URL 값은 "https://symbols.test"이다
    And PURPLEX_IT_PORTAL_URL은 표에 없다

  # 위치: tools/tests/Test-RunIntegrationTests.ps1
  @HAR-002/S-17 @unit @powershell
  Scenario Outline: 잘못된 설정은 실행 전에 거부한다
    Given 설정 파일이 "<case>" 상태이다
    When 스크립트를 실행한다
    Then 종료 코드는 2이다
    And 출력에 "<message>"가 있다
    And 결과 md는 만들어지지 않는다
    Examples:
      | case                  | message                                                            |
      | 없음                  | tools/integration/integration-tests.example.json을 복사해 만드세요 |
      | JSON이 깨짐           | 설정 파일을 읽을 수 없습니다:                                      |
      | schemaVersion이 2     | 설정 파일 오류: schemaVersion은 1이어야 합니다                     |
      | timeoutSeconds가 0    | 설정 파일 오류: timeoutSeconds는 1~7200의 정수여야 합니다          |
      | timeoutSeconds가 7201 | 설정 파일 오류: timeoutSeconds는 1~7200의 정수여야 합니다          |
      | values 없음           | 설정 파일 오류: values가 없습니다                                  |
      | 최상위에 extra 항목   | 설정 파일 오류: 모르는 항목입니다: extra                           |
      | 키가 Collector.url    | 설정 파일 오류: 키 형식이 올바르지 않습니다: Collector.url         |
      | a.url 값이 숫자 5     | 설정 파일 오류: 값은 문자열이어야 합니다: a.url                    |
      | 키가 a.bC와 a.bc      | 설정 파일 오류: 같은 환경 변수가 됩니다: a.bC, a.bc                |

  # 위치: tools/tests/Test-RunIntegrationTests.ps1
  @HAR-002/S-18 @unit @powershell
  Scenario Outline: 비밀을 뜻하는 키는 값을 출력하지 않고 거부한다
    Given values의 키가 "<key>"이고 값이 "s3cr3t-value"이다
    When 설정을 읽는다
    Then 종료 코드는 2이다
    And 출력에 "비밀 값을 설정 파일에 둘 수 없습니다: <key>"가 있다
    And 출력에 "s3cr3t-value"가 없다
    Examples:
      | key              |
      | portal.token     |
      | db.password      |
      | collector.apiKey |
      | ad.credential    |
      | tls.privateKey   |

  # 위치: tools/tests/Test-RunIntegrationTests.ps1
  @HAR-002/S-19 @unit @powershell
  Scenario: URL에 사용자 정보가 있으면 값을 출력하지 않고 거부한다
    Given values의 "collector.url" 값이 "https://svc:s3cr3t-value@collector.test"이다
    When 설정을 읽는다
    Then 종료 코드는 2이다
    And 출력에 "값에 사용자 정보를 넣을 수 없습니다: collector.url"이 있다
    And 출력에 "s3cr3t-value"가 없다

  # 위치: tools/tests/Test-RunIntegrationTests.ps1
  @HAR-002/S-20 @unit @powershell
  Scenario: 설정 파일 밖의 값은 자식 환경에서 지우고 비밀 값은 남긴다
    Given 부모 환경에 PURPLEX_IT_PORTAL_URL과 PURPLEX_IT_SECRET_PORTAL이 있다
    And 설정의 "portal.url" 값은 빈 문자열이다
    When 자식 프로세스의 환경 변수 표를 만든다
    Then PURPLEX_IT_PORTAL_URL은 지울 목록에 있다
    And PURPLEX_IT_SECRET_PORTAL은 지울 목록에 없다

  # 위치: tools/tests/Test-TestTiers.ps1
  @HAR-002/S-21 @unit @powershell
  Scenario: 예시 파일은 검사를 통과하고 로컬 파일은 Git에서 빠진다
    Given 저장소의 tools/integration/integration-tests.example.json이 있다
    When 스크립트의 설정 검사로 읽는다
    Then 오류가 없다
    And .gitignore에 "*.local.json" 규칙이 있다
    And .gitignore에 tools/integration 아래를 다시 포함하는 "!" 규칙이 없다
```

## 5. 건너뜀과 실패 구분 (AC-14)

"시험할 환경이 없음"은 건너뜀이고 "시험했는데 틀림"은 실패입니다. 연결 실패가 건너뜀으로 가려지면 안 됩니다.

```gherkin
Feature: 환경이 없는 케이스만 건너뛴다

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests (설정 값 읽기 단위 테스트)
  @HAR-002/S-22 @unit @csharp
  Scenario Outline: 값이 없으면 건너뜀 표시로 시작하는 예외가 나온다
    Given 환경 변수 PURPLEX_IT_COLLECTOR_URL이 "<state>"이다
    When 값 이름 "collector.url"을 요구한다
    Then 예외 메시지는 "[integration-skip] 설정 값이 없습니다: collector.url (PURPLEX_IT_COLLECTOR_URL)"이다
    Examples:
      | state     |
      | 없음      |
      | 빈 문자열 |

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests (설정 값 읽기 단위 테스트)
  @HAR-002/S-23 @unit @csharp
  Scenario: 값이 있으면 그 값을 돌려준다
    Given 환경 변수 PURPLEX_IT_SYMBOLSERVER_URL이 "https://symbols.test"이다
    When 값 이름 "symbolServer.url"을 요구한다
    Then 돌려받은 값은 "https://symbols.test"이다

  # 위치: tools/tests/Test-RunIntegrationTests.ps1
  @HAR-002/S-24 @unit @powershell
  Scenario Outline: 실패 메시지의 첫 줄로 건너뜀과 실패를 가른다
    Given 원본 결과가 실패이고 메시지가 "<message>"이다
    When 케이스를 분류한다
    Then 결과는 "<result>"이다
    And md에 쓸 메시지는 "<shown>"이다
    Examples:
      | message                                                          | result | shown                                               |
      | [integration-skip] 설정 값이 없습니다: collector.url             | 건너뜀 | 설정 값이 없습니다: collector.url                   |
      | Sample.MissingValue : [integration-skip] 설정 값이 없습니다: a.b | 건너뜀 | 설정 값이 없습니다: a.b                             |
      | Assert.Equal() Failure: [integration-skip]                       | 실패   | Assert.Equal() Failure: [integration-skip]          |
      | 연결이 거부됐습니다: collector.test:443                          | 실패   | 연결이 거부됐습니다: collector.test:443             |
      | System.Net.Sockets.SocketException : 연결 시간 초과              | 실패   | System.Net.Sockets.SocketException : 연결 시간 초과 |
```

## 6. 결과 합치기 (AC-15~AC-17)

C#의 TRX와 네이티브의 케이스 결과를 같은 모양으로 읽는지 확인합니다. 프로세스가 비정상으로 끝나도 조용히 성공으로 보이면 안 됩니다.

```gherkin
Feature: C#과 네이티브의 결과를 케이스별로 모은다

  # 위치: tools/tests/Test-RunIntegrationTests.ps1 (TRX 예시 파일)
  @HAR-002/S-25 @unit @powershell
  Scenario Outline: TRX의 outcome을 케이스 결과로 바꾼다
    Given TRX에 outcome이 "<outcome>"이고 duration이 "00:00:01.2000000"인 UnitTestResult가 있다
    When TRX를 읽는다
    Then 케이스 결과는 "<result>"이다
    And 시간은 1.20초이다
    Examples:
      | outcome     | result |
      | Passed      | 성공   |
      | Failed      | 실패   |
      | NotExecuted | 건너뜀 |
      | Timeout     | 실패   |

  # 위치: tools/tests/Test-RunIntegrationTests.ps1 (임시 폴더의 테스트 소스)
  @HAR-002/S-26 @unit @powershell
  Scenario Outline: 시나리오 ID는 테스트 소스에서 잇는다
    Given 테스트 소스의 메서드 "<source>"이 있다
    When TRX의 testName "<testName>"에 시나리오 ID를 잇는다
    Then 시나리오 ID 칸은 "<id>"이다
    Examples:
      | source                                    | testName                 | id                         |
      | A.One에 Trait HAR-900/S-01                | Sample.A.One             | HAR-900/S-01               |
      | A.Two에 Trait HAR-900/S-03과 HAR-900/S-02 | Sample.A.Two             | HAR-900/S-02, HAR-900/S-03 |
      | A.Three에 Trait HAR-900/S-04 (Theory)     | Sample.A.Three(value: 1) | HAR-900/S-04               |
      | A.Four에 Trait 없음                       | Sample.A.Four            | (없음)                     |
      | 도우미 클래스 뒤의 B.Five에 Trait HAR-900/S-05 | Sample.B.Five       | HAR-900/S-05               |
      | 중첩 테스트 클래스 B.Inner.Six에 Trait HAR-900/S-06 | Sample.B+Inner.Six | HAR-900/S-06           |
      | 중첩 클래스가 끝난 뒤의 B.Seven에 Trait HAR-900/S-07 | Sample.B.Seven   | HAR-900/S-07               |

  # 위치: purplex-hostkit/tests (contracts/test-report/cases.jsonl 을 읽음)
  @HAR-002/S-27 @unit @native
  Scenario: 네이티브 케이스 결과 줄은 계약 예시와 글자까지 같다
    Given contracts/test-report/cases.jsonl의 각 줄과 같은 값의 케이스 결과가 있다
    And 그중 하나의 message에 큰따옴표와 역슬래시가 있다
    When 케이스 결과를 한 줄로 만든다
    Then 만든 줄은 예시의 그 줄과 같다
    And 필드 순서는 name, status, elapsedMs, message이다

  # 위치: purplex-hostkit/tests
  @HAR-002/S-28 @unit @native
  Scenario: 환경 변수가 없으면 파일을 만들지 않고 콘솔 출력도 그대로다
    Given PURPLEX_TEST_REPORT가 없다
    When 성공 케이스 하나와 실패 케이스 하나를 돌린다
    Then 결과 파일을 쓰지 않는다
    And 콘솔에 "[ PASS ] ", "[ FAIL ] ", "passed 1, failed 1, skipped 0" 줄이 지금과 같이 나온다

  # 위치: purplex-hostkit/tests
  @HAR-002/S-29 @unit @native
  Scenario: 결과 파일을 열 수 없으면 실패로 끝난다
    Given PURPLEX_TEST_REPORT가 없는 폴더 안의 파일을 가리킨다
    When 성공 케이스 하나를 돌린다
    Then 콘솔에 "report file not writable: "가 나온다
    And 돌려주는 값은 0이 아니다

  # 위치: tools/tests/Test-RunIntegrationTests.ps1 (contracts/test-report/cases.jsonl 을 읽음)
  @HAR-002/S-30 @unit @powershell
  Scenario: 스크립트는 계약 예시를 케이스로 읽는다
    Given contracts/test-report/cases.jsonl이 있다
    When 네이티브 결과를 읽는다
    Then 줄마다 케이스가 하나 나온다
    And status "pass", "fail", "skip"은 성공, 실패, 건너뜀이다
    And elapsedMs 340은 0.34초이다
    And 큰따옴표와 역슬래시가 든 message가 원래 글자로 복원된다

  # 위치: tools/tests/Test-RunIntegrationTests.ps1
  @HAR-002/S-31 @unit @powershell
  Scenario Outline: 대상이 비정상으로 끝나면 대상 전체 실패 줄을 남긴다
    Given 대상 "<target>"의 종료 코드가 <exit>이고 결과가 "<report>"이다
    When 대상 결과를 합친다
    Then 메시지가 "<message>"인 실패 줄이 있다
    Examples:
      | target | exit | report               | message                                                   |
      | csharp | 3    | Failed 0건인 TRX     | 실행 프로그램이 케이스 결과 없이 끝났습니다 (종료 코드 3) |
      | native | 5    | 성공 줄만 있는 파일  | 실행 프로그램이 케이스 결과 없이 끝났습니다 (종료 코드 5) |
      | native | 0    | 없는 파일            | 케이스 결과 파일이 없습니다                               |
      | native | 0    | 빈 파일              | 케이스 결과 파일이 없습니다                               |
      | native | 1    | 2번째 줄이 깨진 파일 | 케이스 결과 줄을 읽을 수 없습니다: 2                      |

  # 위치: tools/tests/Test-RunIntegrationTests.ps1
  @HAR-002/S-32 @unit @powershell
  Scenario: 네이티브 항목이 0개면 오류 없이 넘어간다
    Given C# 대상에 성공 케이스 하나가 있고 "ctest --preset integration -N"의 가짜 결과가 항목 0개이다
    When 스크립트가 "-Target all"로 실행된다
    Then 네이티브 빌드와 실행을 부르지 않는다
    And 종료 코드는 0이다
```

## 7. 결과 파일 (AC-18~AC-20)

사람이 바로 읽는 Markdown 형식을 글자까지 확인합니다. 어떤 메시지가 와도 표가 깨지지 않고 비밀이 새지 않아야 합니다.

```gherkin
Feature: integration test 결과는 케이스별 Markdown 파일로 남는다

  # 위치: tools/tests/Test-RunIntegrationTests.ps1 (시각과 커밋은 입력으로 줌)
  @HAR-002/S-33 @unit @powershell
  Scenario: 머리에 합계를 쓰고 케이스를 실패, 건너뜀, 성공 순으로 쓴다
    Given 성공 케이스 HAR-900/S-01, 실패 케이스 HAR-900/S-02, 건너뜀 케이스 HAR-900/S-03이 입력 순서대로 있다
    And 시작 시각은 "2026-11-05 14:03:21 +09:00"이고 걸린 시간은 12.4초이고 커밋은 "b4bd5f3 (작업 트리 변경 있음)"이다
    When md를 만든다
    Then 첫 줄은 "# Integration test 결과"이다
    And "- 판정: FAIL" 줄이 있다
    And "- 합계: 전체 3건, 성공 1건, 실패 1건, 건너뜀 1건" 줄이 있다
    And "- 걸린 시간: 12.40초" 줄이 있다
    And "- 시나리오 없는 케이스: 0건" 줄이 있다
    And 표 머리는 "| 결과 | 시나리오 ID | 테스트 | 대상 | 시간(초) | 메시지 |"이다
    And 표의 줄 순서는 HAR-900/S-02, HAR-900/S-03, HAR-900/S-01이다

  # 위치: tools/tests/Test-RunIntegrationTests.ps1
  @HAR-002/S-34 @unit @powershell
  Scenario: 케이스가 0건이면 표 대신 문장을 쓴다
    Given 케이스가 없다
    When md를 만든다
    Then "- 판정: NO-RUN" 줄이 있다
    And "- 합계: 전체 0건, 성공 0건, 실패 0건, 건너뜀 0건" 줄이 있다
    And "실행한 케이스가 없습니다." 줄이 있다
    And 표 머리 줄이 없다

  # 위치: tools/tests/Test-RunIntegrationTests.ps1
  @HAR-002/S-35 @unit @powershell
  Scenario Outline: 메시지 칸은 표를 깨지 않는다
    Given 실패 케이스의 메시지가 "<message>"이다
    When 메시지 칸을 만든다
    Then 칸의 값은 "<cell>"이다
    Examples:
      | message               | cell                     |
      | 세로줄이 든 글자 a와 b | a \| b                   |
      | 줄바꿈이 든 첫 줄과 둘째 줄 | 첫 줄<br>둘째 줄    |
      | 앞뒤 공백이 있는 값   | 앞뒤 공백을 지운 값      |
      | 글자 501개            | 앞 500글자 + " … (잘림)" |
      | 글자 500개            | 500글자 그대로           |

  # 위치: tools/tests/Test-RunIntegrationTests.ps1
  @HAR-002/S-36 @unit @powershell
  Scenario: 비밀 값은 메시지에서 가리고 설정 값은 md에 쓰지 않는다
    Given 환경 변수 PURPLEX_IT_SECRET_PORTAL 값이 "s3cr3t-value"이다
    And 설정의 "collector.url" 값이 "https://collector.test"이다
    And 실패 메시지가 "거부됨: s3cr3t-value"이다
    When md를 만든다
    Then md에 "거부됨: ***"가 있다
    And md에 "s3cr3t-value"가 없다
    And md에 "https://collector.test"가 없다

  # 위치: tools/tests/Test-RunIntegrationTests.ps1
  @HAR-002/S-37 @unit @powershell
  Scenario: 기본 위치에 쓰고 마지막 줄에 경로를 알린다
    Given -Report를 주지 않았고 시각이 2026-11-05 14:03:21이다
    When 스크립트가 끝난다
    Then md는 "artifacts/integration/integration-20261105-140321.md"이다
    And 원본 결과 폴더는 "artifacts/integration/integration-20261105-140321/"이다
    And 마지막 출력 줄은 "결과 파일: artifacts/integration/integration-20261105-140321.md"이다
```

## 8. functional 뼈대 (AC-21~AC-23)

Collector와 포털이 없어도 코드 구조가 있고, 비어 있어도 빌드와 게이트가 깨지지 않는지 확인합니다.

```gherkin
Feature: functional test는 나중에 채울 구조만 있다

  # 위치: tools/tests/Test-TestTiers.ps1
  @HAR-002/S-38 @unit @powershell
  Scenario: 뼈대에 폴더가 있고 테스트는 없다
    Given 저장소의 purplex-agent/tests/Purplex.Agent.Functional.Tests가 있다
    When 폴더를 읽는다
    Then README.md, UseCases/.gitkeep, Systems/Collector/.gitkeep, Systems/Portal/.gitkeep이 있다
    And 이 폴더의 .cs 파일에 [Fact]와 [Theory]가 없다
    And 두 프로젝트의 README에 "tools/run-integration-tests.ps1"이 있다

  # 위치: tools/tests/Test-CheckTestIntegrity.ps1
  @HAR-002/S-39 @unit @powershell
  Scenario: 빈 뼈대는 통과하고 등급 프로젝트의 테스트 감소는 잡는다
    Given Purplex.Agent.Functional.Tests의 새 .cs 파일에 테스트가 없다
    And Purplex.Agent.Integration.Tests의 기존 파일에서 [Fact] 하나가 사라졌다
    When 테스트 변경을 비교한다
    Then 새 파일에 대한 위반은 없다
    And 사라진 [Fact]는 "테스트 수" 위반이다

  # 위치: docs/e2e-test-scenario.md (개발 PC 또는 quality-gate, 시스템 전역 변경 없음)
  @HAR-002/S-40 @manual @powershell
  Scenario: 빈 프로젝트로 빌드와 전체 게이트가 통과한다
    Given 두 등급 프로젝트에 테스트가 없다
    When "dotnet build purplex-agent/Purplex.Agent.sln", "tools/run-gates.ps1 -All", "tools/run-integration-tests.ps1 -Target csharp -Config tools/integration/integration-tests.example.json"을 차례로 실행한다
    Then 앞의 두 명령의 종료 코드는 0이다
    And 게이트 결과에 architecture 통과와 두 프로젝트의 build 통과가 있다
    And 마지막 명령의 종료 코드는 3이다
```

## 9. 스펙 추적 (AC-24~AC-26)

시나리오의 수준과 테스트 위치가 맞는지 확인합니다. 외부 시스템 테스트가 빌드 단계로 새어 들어가면 안 됩니다. 아래 표의 파일 경로는 임시 폴더 안의 예시입니다.

```gherkin
Feature: 스펙 추적은 등급과 테스트 위치를 함께 본다

  # 위치: tools/tests/Test-CheckSpecTrace.ps1
  @HAR-002/S-41 @unit @powershell
  Scenario Outline: 새 수준 태그를 인정한다
    Given draft 스펙의 시나리오 태그가 "<tags>"이다
    When 스펙 추적을 검사한다
    Then 위반은 <count>건이다
    Examples:
      | tags                               | count |
      | @RPC-014/S-01 @feature @native     | 0     |
      | @RPC-014/S-01 @integration @csharp | 0     |
      | @RPC-014/S-01 @functional @csharp  | 0     |
      | @RPC-014/S-01 @feature @integration | 1    |

  # 위치: tools/tests/Test-CheckSpecTrace.ps1
  @HAR-002/S-42 @unit @powershell
  Scenario Outline: 수준과 테스트 위치가 어긋나면 실패한다
    Given approved 스펙의 시나리오 RPC-014/S-01의 수준이 "<level>"이다
    And 그 시나리오를 가리키는 테스트가 "<file>"에 있다
    When 스펙 추적을 검사한다
    Then 결과는 "<result>"이다
    Examples:
      | level       | file                                                       | result                                               |
      | integration | purplex-agent/tests/Purplex.Agent.Integration.Tests/A.cs   | 통과                                                 |
      | integration | purplex-ldap/tests/integration/a_tests.cpp                 | 통과                                                 |
      | integration | purplex-agent/tests/Purplex.Agent.Core.Tests/A.cs          | @integration 시나리오의 테스트가 등급 폴더 밖에 있음 |
      | functional  | purplex-agent/tests/Purplex.Agent.Functional.Tests/A.cs    | 통과                                                 |
      | functional  | purplex-agent/tests/Purplex.Agent.Integration.Tests/A.cs   | @functional 시나리오의 테스트가 등급 폴더 밖에 있음  |
      | unit        | purplex-agent/tests/Purplex.Agent.Integration.Tests/A.cs   | @unit 시나리오의 테스트가 등급 폴더 안에 있음        |
      | feature     | purplex-agent/tests/Purplex.Agent.Functional.Tests/A.cs    | @feature 시나리오의 테스트가 등급 폴더 안에 있음     |
      | feature     | purplex-agent/tests/Purplex.Agent.Core.Tests/Features/A.cs | 통과                                                 |

  # 위치: tools/tests/Test-CheckSpecTrace.ps1
  @HAR-002/S-43 @unit @powershell
  Scenario Outline: 사람이 돌리는 등급도 테스트가 없으면 실패한다
    Given approved 스펙의 시나리오 RPC-014/S-01의 수준이 "<level>"이다
    And 그 시나리오를 가리키는 테스트가 없다
    When 스펙 추적을 검사한다
    Then 위반은 "RPC-014/S-01 테스트 없음 (@<level>)"이다
    Examples:
      | level       |
      | integration |
      | functional  |

  # 위치: docs/e2e-test-scenario.md (개발 PC 또는 quality-gate, 시스템 전역 변경 없음)
  @HAR-002/S-44 @manual @powershell
  Scenario: 저장소의 기존 시나리오 태그가 모두 바뀌었다
    Given 태그 변경이 끝난 작업 트리가 있다
    When "tools/check-spec-trace.ps1"을 실행한다
    Then 종료 코드는 0이다
    And docs/specs의 태그 줄 중 @functional이 달린 줄은 Functional.Tests를 가리키는 시나리오뿐이다
    And 태그를 바꾼 스펙마다 변경 이력에 "태그 이름만 바꿈" 줄이 있다

  # 위치: purplex-hostkit/tests
  @HAR-002/S-45 @unit @native
  Scenario: 환경 변수가 있으면 케이스마다 결과 한 줄을 쓴다
    Given PURPLEX_TEST_REPORT가 쓸 수 있는 파일을 가리킨다
    When 성공 케이스 하나와 실패 케이스 하나를 돌린다
    Then 결과 파일에 케이스마다 한 줄씩 두 줄이 있다
```
