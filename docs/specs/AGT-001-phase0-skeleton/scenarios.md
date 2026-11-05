# AGT-001 시나리오

이 문서는 AGT-001 스펙의 동작을 Given(준비), When(행동), Then(결과)으로 적은 시나리오 모음입니다. 테스트는 이 시나리오를 바탕으로 만듭니다. 코드 블록(Gherkin 형식)을 읽기 전에 아래 표기 약속을 먼저 봅니다.

시나리오를 쓰는 규칙은 다음과 같습니다.

- 시나리오마다 첫 줄에 태그를 답니다. 태그는 ID 하나, 검증 수준 하나(`@unit` / `@functional` / `@contract` / `@manual`), 언어(`@csharp` / `@native` / `@powershell`)로 이루어집니다.
- When은 하나만 쓰고, Then에는 확인할 수 있는 결과만 씁니다.
- 각 시나리오 위의 `# 위치:` 주석은 테스트를 둘 곳입니다(`docs/harness-guide.md` 6장, `.claude/skills/tdd/references/`).

검증 수준의 뜻은 이렇습니다. `@unit`은 단위 테스트이고, `@functional`은 기능의 전 구간을 지나는 기능 테스트입니다. `@contract`는 C#과 C++ 테스트가 같은 예시 파일(fixture)을 읽어 형식을 맞춰 보는 계약 테스트입니다. `@manual`은 실제 서버, 설치, hook 본체처럼 사람이 직접 실행하는 시험입니다.

언어마다 테스트를 두는 곳과 시나리오 ID를 적는 방법은 아래와 같습니다.

- 네이티브 테스트 exe: `purplex-rules-tests`(`purplex-rules/tests/`), `purplex-hostkit-tests`(`purplex-hostkit/tests/`)입니다. 테스트는 표기 `PURPLEX_TEST` / `check_that`로 적고, 함수 위에 `// Scenario: AGT-001/S-NN`을 붙입니다.
- C#: `Purplex.Agent.Core.Tests`(Core + Infrastructure + fixture 읽는 쪽), `Purplex.Agent.Service.Tests`(명령·호스트·설정 계층)입니다. 테스트에 `[Trait("Scenario", "AGT-001/S-NN")]`를 붙이고, 기능 테스트는 `Features/<Feature>Feature.cs`에 둡니다.
- PowerShell: `tools/tests/Test-InstallBuild.ps1`에 두고 `# Scenario: AGT-001/S-NN`을 붙입니다.
- `@manual`: 승인 뒤 `docs/e2e-test-scenario.md`에 같은 ID 행을 둡니다. 실행은 사람이 합니다.

코드 블록에서 자주 나오는 표기입니다.

- `Scenario Outline`: 아래 `Examples` 표의 행마다 한 번씩 실행하는 시나리오입니다. `<length>`처럼 꺾쇠로 묶은 말은 그 행의 값으로 바뀝니다.
- `<임시 폴더>`, `<경로>`처럼 표에 없는 꺾쇠 말은 테스트가 실행할 때 실제 값으로 채우는 자리입니다. 다만 출력 문구 `validate <파일>`의 `<파일>`은 글자 그대로입니다.
- 대체 환경 변수: 테스트가 프로세스의 실제 환경을 바꾸지 않고 에이전트에 넘기는 환경 변수 값입니다.

아래 표는 시나리오를 검증 수준별로 센 것입니다.

| 수준 | 수 | 시나리오 |
| --- | --- | --- |
| `@unit @native` | 7 | S-01, S-03, S-05, S-06, S-07, S-08, S-31 |
| `@contract` (C#·C++ 양쪽) | 1 | S-02 |
| `@unit @csharp` | 8 | S-10, S-11, S-13, S-18, S-22, S-25, S-26, S-32 |
| `@functional @csharp` | 20 | S-04, S-09, S-14~S-17, S-19~S-21, S-23, S-24, S-27~S-29, S-37~S-42 |
| `@unit @powershell` | 3 | S-33, S-34, S-35 |
| `@manual` | 3 | S-12, S-30, S-36 |
| 합계 | 42 | |

## 1. purplex-rules C ABI

이 절은 `purplex-rules.dll`이 내보내는 C 함수가 스펙대로 동작하는지 확인합니다. 버전 조회, 빈 문서와 1MB 상한, 잘못된 인수, 예외 처리를 다룹니다.

블록의 상태는 호출 자체의 성공 여부이고, 판정은 문서의 통과(1)·거부(0)입니다. 기대 kind 0(ANY)은 문서 종류를 따지지 않는다는 뜻입니다. 내보내기 울타리는 C++ 예외가 DLL 밖으로 나가지 못하게 감싸는 코드입니다.

```gherkin
Feature: 에이전트와 두 hook DLL은 purplex-rules.dll의 C 함수로 규칙 문서를 검증한다

  # 위치: purplex-rules-tests (ABI 내보내기를 링크해 호출)
  @AGT-001/S-01 @unit @native
  Scenario: ABI 버전은 1이다
    Given purplex-rules.dll이 로드되어 있다
    When purplex_rules_abi_version()을 부른다
    Then 1을 돌려받는다

  # 위치: purplex-rules-tests + Purplex.Agent.Core.Tests (같은 fixture를 양쪽이 읽음)
  @AGT-001/S-02 @contract @native @csharp
  Scenario Outline: 빈 규칙 문서 fixture는 네이티브와 C#에서 똑같이 통과한다
    Given fixture "<fixture>"의 바이트와 기대 kind 0(ANY)
    When 네이티브 테스트는 purplex_rules_validate로, C# 테스트는 래퍼로 검증한다
    Then 양쪽 모두 상태 0, 판정 통과(1), 오류 0개다
    Examples:
      | fixture               |
      | rules/ldap-empty.json |
      | rules/rpc-empty.json  |

  # 위치: purplex-rules-tests
  @AGT-001/S-03 @unit @native
  Scenario: 길이 0 문서는 거부되고 오류 하나를 낸다
    Given bytes가 NULL이고 length가 0인 입력
    When purplex_rules_validate를 부른다
    Then 상태는 0이고 판정은 거부(0)다
    And 오류 수는 1이고 0번 오류는 UTF-8 "offset 0: 문서가 비어 있습니다"다

  # 위치: Purplex.Agent.Core.Tests Features/ (실제 purplex-rules.dll + Infrastructure 래퍼)
  @AGT-001/S-04 @functional @csharp
  Scenario: 한국어 오류 문자열이 P/Invoke 경계를 그대로 넘는다
    Given 길이 0 바이트 배열
    When 래퍼로 검증한다
    Then 판정은 거부이고 오류 목록은 정확히 ["offset 0: 문서가 비어 있습니다"]다

  # 위치: purplex-rules-tests
  # 1048576바이트 행은 크기 오류가 없다는 것만 단언합니다. 판정(통과/거부)은 Phase 1이 정하므로 단언하지 않습니다(spec BR-6).
  @AGT-001/S-05 @unit @native
  Scenario Outline: 1MB 상한의 경계
    Given 공백 문자(0x20)로 채운 <length>바이트 입력
    When purplex_rules_validate를 부른다
    Then 상태는 0이다
    And "문서 크기가 상한"을 담은 오류는 "<size_error>"다
    Examples:
      | length  | size_error                                                                  |
      | 1048576 | (없음)                                                                      |
      | 1048577 | offset 1048576: 문서 크기가 상한 1048576바이트를 넘었습니다 (1048577바이트) |
      | 2097152 | offset 1048576: 문서 크기가 상한 1048576바이트를 넘었습니다 (2097152바이트) |

  # 위치: purplex-rules-tests
  @AGT-001/S-06 @unit @native
  Scenario Outline: 잘못된 호출 인수는 상태 -1이고 결과를 내지 않는다
    Given 호출 인수 "<case>"
    When purplex_rules_validate를 부른다
    Then 상태는 -1이다
    And result 포인터가 주어졌다면 *result는 NULL이다
    Examples:
      | case                     |
      | input이 NULL             |
      | result가 NULL            |
      | bytes가 NULL, length가 5 |
      | expected_kind가 4        |
      | expected_kind가 -1       |

  # 위치: purplex-rules-tests
  @AGT-001/S-07 @unit @native
  Scenario: 결과 조회 함수는 NULL과 범위 밖에 안전하다
    Given 길이 0 입력으로 만든 결과 개체(오류 1개)와 NULL 결과 개체
    When 조회 함수들을 부른다(verdict(NULL), error_count(NULL), error(NULL, 0), error(결과, 1), free(NULL))
    Then 각각 0(거부), 0, NULL, NULL을 돌려주고 free(NULL)은 아무 일 없이 돌아온다

  # 위치: purplex-rules-tests (내보내기 울타리 단위를 직접 호출)
  @AGT-001/S-08 @unit @native
  Scenario Outline: 내보내기 울타리는 C++ 예외를 상태 코드로 바꾼다
    Given "<thrown>"을 던지는 본문
    When 내보내기 울타리로 본문을 실행한다
    Then 예외가 밖으로 나오지 않고 상태 <status>를 돌려받는다
    Examples:
      | thrown             | status |
      | std::bad_alloc     | -2     |
      | std::runtime_error | -3     |
      | int 값 7           | -3     |
      | 예외 없음          | 0      |
```

## 2. C# 래퍼

이 절은 에이전트의 C# 코드가 같은 DLL을 불러 결과를 그대로 옮기는지 확인합니다. ABI 버전 확인, 호출 실패 메시지, DLL을 실행 파일 폴더에서만 찾는 동작을 다룹니다.

S-37의 `(RuleKind)4`는 허용 범위 밖의 기대 종류 값을 C# 열거형으로 넘긴 것이고, `RulesLibraryException`은 이때 나는 예외입니다.

```gherkin
Feature: 에이전트는 purplex-rules.dll을 P/Invoke로 불러 같은 검증 결과를 받는다

  # 위치: Purplex.Agent.Core.Tests Features/ (실제 purplex-rules.dll)
  @AGT-001/S-09 @functional @csharp
  Scenario: C#이 P/Invoke로 ABI 버전을 얻는다
    Given 테스트 출력 폴더에 build/msvc-x64/bin/Release/purplex-rules.dll이 복사되어 있다
    When 래퍼로 ABI 버전을 조회한다
    Then 1을 돌려받고 ABI 확인은 통과한다

  # 위치: Purplex.Agent.Core.Tests (Core의 ABI 확인 규칙)
  @AGT-001/S-10 @unit @csharp
  Scenario: ABI 버전이 다르면 정해진 메시지로 멈춘다
    Given DLL이 보고한 ABI 버전 2
    When 기대 버전 1과 비교한다
    Then 오류 메시지는 "purplex-rules.dll ABI 버전이 맞지 않습니다 (기대 1, 실제 2)"다

  # 위치: Purplex.Agent.Core.Tests
  @AGT-001/S-11 @unit @csharp
  Scenario Outline: 호출 실패 상태 코드는 정해진 메시지가 된다
    Given DLL 호출 상태 <status>
    When 상태를 해석한다
    Then 오류 메시지는 "규칙 해석 DLL 호출에 실패했습니다 (상태 <status>)"다
    Examples:
      | status |
      | -1     |
      | -2     |
      | -3     |

  # 위치: Purplex.Agent.Core.Tests (Features/RulesWrapperFeature.cs, 실제 purplex-rules.dll)
  @AGT-001/S-37 @functional @csharp
  Scenario: 래퍼는 DLL이 돌려준 실패 상태를 문서 거부로 바꾸지 않는다
    Given 실제 purplex-rules.dll과 contracts/rules/ldap-empty.json 바이트가 있다
    When 범위 밖 기대 종류 (RuleKind)4로 검증한다
    Then RulesLibraryException이 나고 메시지는 "규칙 해석 DLL 호출에 실패했습니다 (상태 -1)"이다

  # 위치: docs/e2e-test-scenario.md (개발 PC 또는 테스트 VM, 사람이 실행)
  @AGT-001/S-12 @manual @csharp
  Scenario: 실행 파일 폴더에 DLL이 없으면 다른 곳의 DLL을 쓰지 않는다
    Given install/publish/를 임시 폴더로 복사하고 purplex-rules.dll만 지웠다
    And PATH에 있는 다른 폴더와 현재 폴더에 purplex-rules.dll 사본을 두었다
    When 임시 폴더의 purplex-agent.exe validate contracts\rules\ldap-empty.json을 실행한다
    Then 종료 코드는 3이다
    And 표준 오류는 "purplex-rules.dll을 불러올 수 없습니다: <임시 폴더>\purplex-rules.dll ("로 시작한다
```

## 3. 실행 형태와 validate 명령

이 절은 `purplex-agent.exe`가 인수를 보고 실행 형태를 바르게 정하는지, `validate` 명령의 출력과 종료 코드가 스펙대로인지 확인합니다. 호스트는 서비스처럼 계속 도는 실행 형태입니다. 표의 `(없음)`은 인수를 주지 않았다는 뜻입니다.

```gherkin
Feature: 운영자는 같은 exe로 서비스를 돌리거나 읽기 전용 명령을 실행한다

  # 위치: Purplex.Agent.Core.Tests (순수 인수 해석)
  @AGT-001/S-13 @unit @csharp
  Scenario Outline: 인수로 실행 형태를 정한다
    Given 명령줄 인수 "<args>"
    When 실행 형태를 해석한다
    Then 결과는 "<result>"다
    Examples:
      | args                                         | result                   |
      | (없음)                                       | 호스트, 설정 인수 0개    |
      | --Agent:LogLevel=Debug                       | 호스트, 설정 인수 1개    |
      | --Agent:LogLevel=Debug --Agent:MetricsPort=0 | 호스트, 설정 인수 2개    |
      | -h                                           | 도움말                   |
      | --help                                       | 도움말                   |
      | validate a.json                              | validate, 파일 a.json    |
      | validate                                     | 사용 오류                |
      | validate a.json b.json                       | 사용 오류                |
      | --Agent:LogLevel Debug                       | 사용 오류                |
      | --Agent:LogLevel=Debug validate a.json       | 사용 오류                |
      | Validate a.json                              | 알 수 없는 명령 Validate |
      | bogus                                        | 알 수 없는 명령 bogus    |

  # 위치: Purplex.Agent.Service.Tests Features/ (명령 진입점을 프로세스 안에서 호출, 출력은 TextWriter로 받음)
  @AGT-001/S-14 @functional @csharp
  Scenario: 빈 규칙 fixture를 validate하면 통과하고 로그 파일을 만들지 않는다
    Given contracts/rules/ldap-empty.json 경로
    And 대체 환경 변수 PURPLEX_Agent__LogPath가 비어 있는 임시 폴더 아래 agent-.log를 가리킨다
    When "validate <경로>"로 실행한다
    Then 종료 코드는 0이고 표준 출력은 "통과: <경로>" 한 줄이다
    And 임시 로그 폴더에 파일이 생기지 않는다

  # 위치: Purplex.Agent.Service.Tests Features/
  @AGT-001/S-15 @functional @csharp
  Scenario: 빈 파일을 validate하면 거부와 오류 목록을 낸다
    Given 임시 폴더의 0바이트 파일 empty.json
    When "validate <empty.json 경로>"로 실행한다
    Then 종료 코드는 1이다
    And 표준 출력은 "거부: <empty.json 경로>"와 "  - offset 0: 문서가 비어 있습니다" 두 줄이다

  # 위치: Purplex.Agent.Service.Tests Features/
  @AGT-001/S-16 @functional @csharp
  Scenario Outline: 사용 오류와 읽을 수 없는 파일은 종료 코드 2다
    Given 명령줄 인수 "<args>"
    When 실행한다
    Then 종료 코드는 2이고 표준 오류는 "<stderr>"를 담는다
    Examples:
      | args                      | stderr                                      |
      | validate                  | 사용법: purplex-agent validate <파일>       |
      | validate a.json b.json    | 사용법: purplex-agent validate <파일>       |
      | validate <없는 파일 경로> | 파일을 읽을 수 없습니다: <없는 파일 경로> ( |

  # 위치: Purplex.Agent.Service.Tests Features/
  @AGT-001/S-17 @functional @csharp
  Scenario Outline: 도움말과 알 수 없는 명령
    Given 명령줄 인수 "<args>"
    When 실행한다
    Then 종료 코드는 <code>이고 <stream>은 "<text>"를 담는다
    And 표준 출력과 표준 오류에 "injection", "filters", "offsets", "status"가 없다
    Examples:
      | args   | code | stream    | text                         |
      | --help | 0    | 표준 출력 | validate <파일>              |
      | -h     | 0    | 표준 출력 | validate <파일>              |
      | bogus  | 2    | 표준 오류 | 알 수 없는 명령입니다: bogus |
```

## 4. 설정

이 절은 에이전트가 설정 출처를 정해진 순서로 겹쳐 읽는지, 기본값과 프로필이 맞는지, 잘못된 값과 모르는 키를 정해진 대로 다루는지 확인합니다.

`Agent:MetricsPort`처럼 쓴 키는 환경 변수에서 `PURPLEX_Agent__MetricsPort`로 씁니다. S-18의 `D:\pd`, `D:\pf`는 `<ProgramData>`와 `<ProgramFiles>` 자리에 테스트가 넣는 값입니다. S-39의 위 파일 계층은 순서가 뒤인 파일을 뜻합니다.

```gherkin
Feature: 에이전트는 설정을 정해진 계층으로 겹쳐 읽고 잘못된 값을 거부한다

  # 위치: Purplex.Agent.Core.Tests (기본값. <ProgramData>=D:\pd, <ProgramFiles>=D:\pf, 컴퓨터 이름 DC01을 주입)
  @AGT-001/S-18 @unit @csharp
  Scenario Outline: 아무 설정도 없으면 기본값이다
    Given 설정 출처가 모두 비어 있다
    When 설정을 만든다
    Then Agent:<key>는 "<value>"다
    Examples:
      | key                    | value                                 |
      | AgentId                | DC01                                  |
      | ProtectionMode         | Both                                  |
      | LdapRulesPath          | D:\pd\rules\ldap-rules.json           |
      | RpcRulesPath           | D:\pd\rules\rpc-rules.json            |
      | RpcPlatformFiltersPath | D:\pd\rules\rpc-platform-filters.json |
      | LdapHookDllPath        | D:\pf\purplex-ldap.dll                |
      | RpcHookDllPath         | D:\pf\purplex-rpc.dll                 |
      | LogLevel               | Information                           |
      | LogPath                | D:\pd\logs\agent-.log                 |
      | MetricsPort            | 9101                                  |

  # 위치: Purplex.Agent.Service.Tests Features/ (실행 파일 폴더 = 임시 폴더, 환경 변수는 대체 출처로 주입)
  # 표의 <layer>까지의 계층에만 값을 둡니다: appsettings.json 1001, appsettings.Dev.json 1002, override 1003, PURPLEX_Agent__MetricsPort 1004, --Agent:MetricsPort=1005.
  @AGT-001/S-19 @functional @csharp
  Scenario Outline: 뒤 계층이 앞 계층을 덮는다
    Given appsettings.json부터 "<layer>"까지의 계층에 Agent:MetricsPort 값이 있다
    When PURPLEX_PROFILE=Dev로 설정을 만든다
    Then Agent:MetricsPort는 <port>다
    Examples:
      | layer            | port |
      | appsettings.json | 1001 |
      | 프로필 파일      | 1002 |
      | override 파일    | 1003 |
      | 환경 변수        | 1004 |
      | 명령줄           | 1005 |

  # 위치: Purplex.Agent.Service.Tests Features/
  @AGT-001/S-20 @functional @csharp
  Scenario: 정해진 다섯 출처 밖의 설정은 반영되지 않는다
    Given 임시 폴더에 Agent:MetricsPort 1234를 담은 appsettings.Development.json이 있다
    And 대체 환경 변수에 DOTNET_ENVIRONMENT=Development와 Agent__MetricsPort=4321(접두어 없음)이 있다
    When PURPLEX_PROFILE 없이 설정을 만든다
    Then Agent:MetricsPort는 9101이다

  # 위치: Purplex.Agent.Service.Tests Features/ (배포용 프로필 파일 3개를 임시 폴더로 복사)
  @AGT-001/S-21 @functional @csharp
  Scenario Outline: 프로필이 MetricsPort를 정한다
    Given 대체 환경 변수 PURPLEX_PROFILE="<profile>"
    When 설정을 만든다
    Then 결과는 "<result>"다
    Examples:
      | profile    | result                                                                                                    |
      | (없음)     | 프로필 Local, MetricsPort 9101                                                                            |
      | (빈 값)    | 프로필 Local, MetricsPort 9101                                                                            |
      | Dev        | 프로필 Dev, MetricsPort 9101                                                                              |
      | Production | 프로필 Production, MetricsPort 0                                                                          |
      | production | 프로필 Production, MetricsPort 0                                                                          |
      | Staging    | 설정 오류 "설정 오류: PURPLEX_PROFILE 값 'Staging'이(가) 올바르지 않습니다 (허용: Local, Dev, Production)" |

  # 위치: Purplex.Agent.Core.Tests (순수 검증)
  @AGT-001/S-22 @unit @csharp
  Scenario Outline: 잘못된 값은 정해진 메시지의 설정 오류다
    Given Agent:<key> 값 "<value>"
    When 설정을 검증한다
    Then 오류는 "설정 오류: Agent:<key> 값 '<value>'이(가) 올바르지 않습니다 (허용: <allowed>)" 하나다
    Examples:
      | key            | value       | allowed                            |
      | ProtectionMode | All         | Ldap, Rpc, Both                    |
      | LogLevel       | Verbose     | Debug, Information, Warning, Error |
      | MetricsPort    | 70000       | 0~65535                            |
      | MetricsPort    | -1          | 0~65535                            |
      | LogPath        | logs\a.log  | 절대 경로                          |
      | LdapRulesPath  | rules.json  | 절대 경로                          |
      | AgentId        | (공백 하나) | auto 또는 비어 있지 않은 이름      |

  # 위치: Purplex.Agent.Service.Tests Features/ (호스트를 프로세스 안에서 시작)
  @AGT-001/S-23 @functional @csharp
  Scenario: 호스트는 설정 오류면 시작하지 않고 종료 코드 1로 끝난다
    Given LogPath는 임시 폴더의 agent-.log이고 대체 환경 변수 PURPLEX_Agent__ProtectionMode=All이다
    When 호스트 실행을 시작한다
    Then 종료 코드는 1이다
    And 로그 파일에 "[ERR] 설정 오류: Agent:ProtectionMode 값 'All'이(가) 올바르지 않습니다 (허용: Ldap, Rpc, Both)" 줄이 있다
    And 로그 파일에 "에이전트를 시작합니다"가 없다

  # 위치: Purplex.Agent.Service.Tests Features/ (임시 실행 파일 폴더의 override 파일)
  @AGT-001/S-38 @functional @csharp
  Scenario Outline: 읽을 수 없는 설정 파일은 경로만 담은 설정 오류다
    Given 실행 파일 폴더의 appsettings.override.json이 <state>이다
    When 설정을 읽는다
    Then 설정 오류 하나가 나고 메시지는 "설정 오류: 설정 파일을 읽을 수 없습니다: <override 전체 경로>"다
    And 메시지에 파일 내용이 들어 있지 않다
    Examples:
      | state                                              |
      | 깨진 JSON(`{"Agent": {"AgentId": "secret-x"`)      |
      | 현재 사용자에게 읽기가 거부된 파일(ACL Deny Read)  |

  # 위치: Purplex.Agent.Service.Tests Features/ (임시 실행 파일 폴더의 설정 파일)
  @AGT-001/S-39 @functional @csharp
  Scenario Outline: 위 파일 계층의 빈 값·null은 아래 계층 값을 덮고 설정 오류가 된다
    Given 실행 파일 폴더의 appsettings.json에 Agent:<key> 값 "<lower>"가 있다
    And appsettings.override.json의 Agent:<key>가 <upper>이다
    When 설정을 읽는다
    Then 설정 오류 하나가 나고 메시지는 "<message>"다
    Examples:
      | key            | lower       | upper    | message                                                                                      |
      | AgentId        | base        | `""`     | 설정 오류: Agent:AgentId 값 ''이(가) 올바르지 않습니다 (허용: auto 또는 비어 있지 않은 이름) |
      | ProtectionMode | Ldap        | `null`   | 설정 오류: Agent:ProtectionMode 값 ''이(가) 올바르지 않습니다 (허용: Ldap, Rpc, Both)        |
      | LogPath        | C:\x\a.log  | `""`     | 설정 오류: Agent:LogPath 값 ''이(가) 올바르지 않습니다 (허용: 절대 경로)                     |

  # 위치: Purplex.Agent.Service.Tests Features/ (호스트를 프로세스 안에서 시작하고 취소 토큰으로 멈춤)
  @AGT-001/S-40 @functional @csharp
  Scenario: 프레임워크(Microsoft.*) 범주의 Warning 미만 로그는 에이전트 로그에 쓰지 않는다
    Given 대체 환경 변수 PURPLEX_Agent__LogLevel=Debug
    When 호스트를 시작했다가 정상 종료한다
    Then 로그 파일에 "Hosting starting", "Hosting started", "Hosting stopping", "Hosting stopped", "Application started", "Application is shutting down"을 담은 줄이 없다
    And "에이전트를 시작합니다"와 "에이전트를 멈춥니다" 줄은 있다

  # 위치: Purplex.Agent.Service.Tests Features/
  @AGT-001/S-24 @functional @csharp
  Scenario: 모르는 키는 이름만 경고하고 값은 어디에도 남기지 않는다
    Given override 파일에 Agent:PortalToken "tok-3f9a-secret"가 있고 대체 환경 변수 PURPLEX_Agent__ClientKey=key-77b1-secret가 있다
    When 호스트를 시작했다가 정상 종료한다
    Then 로그 파일에 "[WRN] 알 수 없는 설정 키를 무시합니다: Agent:PortalToken" 줄과 "[WRN] 알 수 없는 설정 키를 무시합니다: Agent:ClientKey" 줄이 있다
    And 로그 파일과 표준 출력·오류에 "tok-3f9a-secret"와 "key-77b1-secret"가 없다

  # 위치: Purplex.Agent.Service.Tests (저장소의 배포 파일을 읽음)
  @AGT-001/S-25 @unit @csharp
  Scenario: 배포하는 설정 파일에는 고객 값이 없고 프로필 파일은 MetricsPort만 바꾼다
    Given Purplex.Agent.Service의 appsettings.json, appsettings.Local.json, appsettings.Dev.json, appsettings.Production.json
    When 파일 내용을 읽는다
    Then 어느 파일에도 "://", ".crt", ".key", ".pfx", ".pem"이 없다
    And appsettings.json의 Agent 구역에는 값이 없다
    And 프로필 파일의 값 키는 Agent:MetricsPort 하나이고 Local 9101, Dev 9101, Production 0이다

  # 위치: Purplex.Agent.Core.Tests (컴퓨터 이름 DC01 주입)
  @AGT-001/S-26 @unit @csharp
  Scenario Outline: AgentId auto는 컴퓨터 이름이 된다
    Given Agent:AgentId 값 "<value>"
    When 설정을 만든다
    Then AgentId는 "<result>"다
    Examples:
      | value  | result |
      | auto   | DC01   |
      | AUTO   | DC01   |
      | dc-a17 | dc-a17 |
```

## 5. 로그와 호스트 실행

이 절은 호스트 실행이 시작과 종료를 날짜별 로그 파일에 남기고, 로그 수준을 지키며, 로그 파일을 열 수 없어도 멈추지 않는지 확인합니다. S-30은 테스트 VM에서 실제 서비스로 등록해 사람이 확인합니다.

프레임워크 범주는 이름이 `Microsoft` 또는 `System`으로 시작하는 로그입니다. S-41과 S-42의 `probe-`로 시작하는 문구는 테스트가 일부러 써 보는 로그 문구이고, 로그 세션은 로그 파일을 열어 둔 객체입니다.

```gherkin
Feature: 빈 서비스는 시작·종료를 날짜별 로그 파일에 남긴다

  # 위치: Purplex.Agent.Service.Tests Features/ (호스트를 프로세스 안에서 시작하고 취소 토큰으로 멈춤)
  @AGT-001/S-27 @functional @csharp
  Scenario: 호스트 시작과 정상 종료가 로그에 남는다
    Given LogPath는 아직 없는 임시 폴더 아래 logs\agent-.log, 컴퓨터 이름은 DC01, 그 밖의 설정은 기본값이다
    When 호스트를 시작했다가 정상 종료한다
    Then 종료 코드는 0이다
    And logs 폴더에 "agent-" + 8자리 숫자 + ".log" 이름의 파일이 하나 있다
    And 그 파일에 정규식 "^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\.\d{3} [+-]\d{2}:\d{2} \[INF\] 에이전트를 시작합니다 \(에이전트 ID DC01, 프로필 Local, 보호 모드 Both\)$"에 맞는 줄이 있다
    And 그 뒤에 "[INF] 에이전트를 멈춥니다"로 끝나는 줄이 있다

  # 위치: Purplex.Agent.Service.Tests Features/
  @AGT-001/S-28 @functional @csharp
  Scenario: LogLevel보다 낮은 줄은 쓰지 않는다
    Given 대체 환경 변수 PURPLEX_Agent__LogLevel=Warning
    When 호스트를 시작했다가 정상 종료한다
    Then 로그 파일에 "[INF]"와 "[DBG]" 줄이 없다

  # 위치: Purplex.Agent.Service.Tests Features/
  @AGT-001/S-29 @functional @csharp
  Scenario: 로그 파일을 열 수 없어도 호스트는 돈다
    Given LogPath의 상위 경로가 폴더가 아니라 이미 있는 파일이다(임시 폴더의 blocker.txt\logs\agent-.log)
    When 호스트를 시작했다가 정상 종료한다
    Then 종료 코드는 0이다
    And 표준 오류에 "로그 파일을 열 수 없습니다: <LogPath> ("로 시작하는 줄이 정확히 한 번 있다

  # 위치: Purplex.Agent.Service.Tests Features/HostLoggingFeature.cs
  # 조립: AgentHarness 환경 → 설정 읽기(SettingsLoader.Load) → 그 설정의 LogPath·LogLevel로 AgentLogOpener.Open → 그 세션의 로거로 AgentHostFactory.Build.
  #       호스트는 시작하지 않고, 호스트 서비스에서 꺼낸 ILoggerFactory로 범주 로거를 만듭니다. 모두 공개 형식이라 제품 코드에 테스트용 주입 지점이 필요 없습니다.
  # 왜 "시작했다가 정상 종료"가 아닌가: Phase 0 호스트는 정상 시작·종료 중 프레임워크 범주의 Warning을 내지 않아, 그 경로만으로는 BR-33 위반을 재현할 수 없습니다(red가 나지 않음).
  # 파일 확인은 호스트를 Dispose하고 로그 세션을 Dispose(파일 비움)한 뒤에 합니다.
  @AGT-001/S-41 @functional @csharp
  Scenario Outline: LogLevel=Error면 프레임워크 범주의 Warning 줄도 쓰지 않는다
    Given 대체 환경 변수 PURPLEX_Agent__LogLevel=Error와 PURPLEX_Agent__LogPath=<임시 폴더>\logs\agent-.log로 읽은 설정
    And 그 설정으로 연 로그 세션과, 그 세션의 로거로 조립한 호스트
    When 호스트의 ILoggerFactory로 만든 "<category>" 범주 로거가 Warning "probe-warn-41"과 Error "probe-error-41"을 차례로 쓰고 호스트와 로그 세션을 닫는다
    Then 로그 파일에 "probe-warn-41"을 담은 줄이 없고 "[WRN]"을 담은 줄도 없다
    And "[ERR] probe-error-41"로 끝나는 줄이 정확히 하나 있다
    Examples:
      | category                                   |
      | Microsoft.Extensions.Hosting.Internal.Host |
      | System.Net.Http.HttpClient                 |

  # 위치: Purplex.Agent.Service.Tests Features/HostLoggingFeature.cs (S-41과 같은 조립, LogLevel은 기본값 Information)
  # 이 시나리오가 지키는 것: 호스트 로깅이 에이전트 로그 파일(Serilog)에 연결되어 있다는 사실. 연결을 빼면 호스트의 ILoggerFactory에 공급자가 없어 파일에 줄이 생기지 않으므로 실패합니다.
  # "호스팅 서비스 시작 실패 → ERR 줄" 방식은 쓰지 않습니다: 하네스(AgentHarness → AgentProgram)에는 호스팅 서비스를 더할 자리가 없어 제품 코드에 테스트용 주입 지점이 필요하고, 시작 실패 때의 종료 코드·로그는 스펙에 정해져 있지 않습니다(spec Q13).
  @AGT-001/S-42 @functional @csharp
  Scenario: 호스트(프레임워크) 범주의 Error 줄은 에이전트 로그 파일에 남는다
    Given PURPLEX_Agent__LogPath=<임시 폴더>\logs\agent-.log 외에는 기본값으로 읽은 설정(LogLevel Information)
    And 그 설정으로 연 로그 세션과, 그 세션의 로거로 조립한 호스트
    When 호스트의 ILoggerFactory로 만든 "Microsoft.Hosting.Lifetime" 범주 로거가 Error "probe-host-error-42"를 쓰고 호스트와 로그 세션을 닫는다
    Then logs 폴더의 agent-YYYYMMDD.log에 정규식 "^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\.\d{3} [+-]\d{2}:\d{2} \[ERR\] probe-host-error-42$"에 맞는 줄이 정확히 하나 있다

  # 위치: docs/e2e-test-scenario.md (테스트 VM, 사람이 실행. 개발 PC에서 하지 않음)
  @AGT-001/S-30 @manual @csharp
  Scenario: 테스트 VM에서 서비스로 등록·시작·중지한다
    Given install/build.ps1 결과를 C:\Program Files\PurpleXAgent에 복사하고 같은 폴더에 Agent:AgentId "vm-check-01"을 담은 appsettings.override.json을 두었다
    And sc create PurplexAgent binPath= "C:\Program Files\PurpleXAgent\purplex-agent.exe" start= delayed-auto obj= LocalSystem DisplayName= "Purplex Agent"로 등록했다
    When sc start PurplexAgent 뒤 30초 기다려 sc stop PurplexAgent를 실행한다
    Then C:\ProgramData\PurpleXAgent\logs\agent-YYYYMMDD.log에 "에이전트를 시작합니다 (에이전트 ID vm-check-01, 프로필 Local, 보호 모드 Both)" 줄과 "에이전트를 멈춥니다" 줄이 있다
    And 실행 중 netstat -ano에 purplex-agent.exe 프로세스 ID의 LISTENING 포트가 없다
    And sc query PurplexAgent의 STATE가 STOPPED이고 WIN32_EXIT_CODE가 0이다
    And 확인 뒤 sc delete PurplexAgent로 등록을 지운다
```

## 6. fixture 리더

이 절은 C#과 C++의 fixture 리더가 같은 파일을 같은 결과로 읽는지 확인합니다. 표의 `\r\n`은 CRLF 줄바꿈이고 `\n`은 LF 줄바꿈입니다. 두 시나리오의 표가 같은 것은 양쪽 결과가 같아야 하기 때문입니다.

```gherkin
Feature: C#과 C++ 테스트는 contracts/ fixture를 같은 방식으로 읽는다

  # 위치: purplex-hostkit-tests (임시 폴더에 contracts/ 트리를 만들어 시작 위치를 바꿈)
  @AGT-001/S-31 @unit @native
  Scenario Outline: 네이티브 fixture 리더의 정리 규칙
    Given 시작 위치 두 단계 위에 contracts/sample/a.txt가 있고 내용은 "<raw>"다
    When contract_samples로 sample/a.txt를 읽는다
    Then 결과는 "<read>"다
    Examples:
      | raw               | read                                                         |
      | x\r\ny\r\n        | x\ny                                                         |
      | x\ny\n\n          | x\ny                                                         |
      | x\ny              | x\ny                                                         |
      | (contracts/ 없음) | 실패 "contracts/ 폴더를 찾지 못했습니다 (시작: <시작 위치>)" |

  # 위치: Purplex.Agent.Core.Tests (C# fixture 리더)
  @AGT-001/S-32 @unit @csharp
  Scenario Outline: C# fixture 리더의 정리 규칙은 네이티브와 같다
    Given 시작 위치 두 단계 위에 contracts/sample/a.txt가 있고 내용은 "<raw>"다
    When C# fixture 리더로 sample/a.txt를 읽는다
    Then 결과는 "<read>"다
    Examples:
      | raw               | read                                                         |
      | x\r\ny\r\n        | x\ny                                                         |
      | x\ny\n\n          | x\ny                                                         |
      | x\ny              | x\ny                                                         |
      | (contracts/ 없음) | 실패 "contracts/ 폴더를 찾지 못했습니다 (시작: <시작 위치>)" |
```

## 7. 빌드 스크립트

이 절은 `install/build.ps1`이 8단계를 순서대로 실행하고, 한 단계가 실패하면 멈추며, VC++ 런타임 DLL에 의존하는 DLL을 잡아내는지 확인합니다.

`-DryRun`은 명령을 실행하지 않고 단계 줄만 쓰는 실행 방식입니다. 정적 CRT 검사는 네이티브 DLL이 VC++ 런타임 DLL을 가져오지 않는지 보는 검사입니다. S-36의 `dumpbin`은 DLL이 가져오거나 내보내는 이름을 보여 주는 MSVC 도구입니다.

```gherkin
Feature: 한 스크립트가 정해진 순서로 모든 모듈을 빌드하고 설치 파일을 모은다

  # 위치: tools/tests/Test-InstallBuild.ps1
  @AGT-001/S-33 @unit @powershell
  Scenario: DryRun은 8단계를 순서대로 알리고 건너뛸 단계를 표시한다
    Given install/build.ps1
    When -DryRun으로 실행한다
    Then 종료 코드는 0이다
    And 출력의 단계 줄은 차례로 "[1/8] purplex-rules 빌드", "[2/8] purplex-ldap 빌드", "[3/8] purplex-rpc 빌드", "[4/8] 에이전트 게시", "[5/8] 설치 파일 모으기", "[6/8] 코드 서명: 건너뜀 (Phase 8에서 구현)", "[7/8] MSI 생성", "[8/8] MSI 서명: 건너뜀 (Phase 8에서 구현)"이다
    And install/publish/를 만들거나 바꾸지 않는다

  # 위치: tools/tests/Test-InstallBuild.ps1 (단계 실행기를 가짜 단계로 호출)
  @AGT-001/S-34 @unit @powershell
  Scenario: 한 단계가 실패하면 뒤 단계를 실행하지 않는다
    Given 3단계 "purplex-rpc 빌드"가 종료 코드 5로 실패하는 가짜 단계 목록
    When 단계 실행기를 돌린다
    Then 종료 코드는 1이고 "단계 실패: purplex-rpc 빌드 (종료 코드 5)"를 쓴다
    And 4~8단계는 실행되지 않는다

  # 위치: tools/tests/Test-InstallBuild.ps1 (가져오는 DLL 이름 목록 → 판정, 순수 함수)
  @AGT-001/S-35 @unit @powershell
  Scenario Outline: 정적 CRT 검사는 VC++ 런타임 DLL만 잡는다
    Given purplex-ldap.dll이 가져오는 DLL 목록 "<imports>"
    When 정적 CRT 검사를 한다
    Then 결과는 "<result>"다
    Examples:
      | imports                               | result                                                                                               |
      | KERNEL32.dll                          | 통과                                                                                                 |
      | KERNEL32.dll, ADVAPI32.dll, ntdll.dll | 통과                                                                                                 |
      | KERNEL32.dll, VCRUNTIME140.dll        | 실패 "정적 CRT 검사 실패: purplex-ldap.dll이(가) VCRUNTIME140.dll을(를) 가져옵니다"                  |
      | msvcp140.dll                          | 실패 "정적 CRT 검사 실패: purplex-ldap.dll이(가) msvcp140.dll을(를) 가져옵니다"                      |
      | ucrtbased.dll                         | 실패 "정적 CRT 검사 실패: purplex-ldap.dll이(가) ucrtbased.dll을(를) 가져옵니다"                     |
      | api-ms-win-crt-runtime-l1-1-0.dll     | 실패 "정적 CRT 검사 실패: purplex-ldap.dll이(가) api-ms-win-crt-runtime-l1-1-0.dll을(를) 가져옵니다" |

  # 위치: docs/e2e-test-scenario.md (개발 PC에서 사람 또는 quality-gate가 실행. 시스템 전역 변경 없음)
  @AGT-001/S-36 @manual @native
  Scenario: 깨끗한 작업 트리에서 전체 빌드 스크립트를 실행한다
    Given build/와 install/publish/가 없는 작업 트리
    When powershell -NoProfile -ExecutionPolicy Bypass -File install\build.ps1을 실행한다
    Then 종료 코드는 0이고 마지막 줄은 "빌드 완료: install/bin/Release/PurplexAgent-<버전>.msi (건너뛴 단계 2개)"다
    And install/publish/에 purplex-agent.exe, appsettings.json, appsettings.Local.json, appsettings.Dev.json, appsettings.Production.json, purplex-rules.dll, purplex-ldap.dll, purplex-rpc.dll이 있고 *-tests.exe와 VC++ 런타임 DLL이 없다
    And dumpbin /dependents로 본 네이티브 DLL 3개의 가져오기에 VC++ 런타임 DLL이 없다
    And dumpbin /exports로 본 purplex-ldap.dll·purplex-rpc.dll의 내보내기는 0개이고, purplex-rules.dll은 purplex_rules_로 시작하는 함수 29개를 내보낸다(Phase 0의 6개 + RULE-001 12개 + RULE-002 11개, RULE-001 7절 1)
    And install\publish\purplex-agent.exe validate contracts\rules\ldap-empty.json의 종료 코드는 0이다
```
