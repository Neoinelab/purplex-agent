# INS-002 시나리오

이 문서는 `spec.md`의 동작을 Given(준비), When(행동), Then(결과) 형식의 예로 적습니다. 테스트는 이 시나리오를 코드로 옮긴 것입니다.

표기 약속은 다음과 같습니다(`docs/harness-guide.md` 6장, `.claude/skills/tdd/references/`).

- 시나리오마다 첫 줄에 태그를 답니다. 태그는 ID 하나, 검증 수준 하나(`@unit` / `@feature` / `@integration` / `@manual`), 언어(`@csharp` / `@powershell`)입니다.
- When은 하나만 씁니다. Then에는 확인할 수 있는 결과만 씁니다.
- 각 시나리오 위의 `# 위치:` 주석은 테스트를 둘 곳이고, 괄호 안은 준비 방법입니다.
- C# 테스트에는 `[Trait("Scenario", "INS-002/S-NN")]`과 그 위 주석 `// Scenario: INS-002/S-NN <시나리오 설명>`을, PowerShell 테스트에는 `# Scenario: INS-002/S-NN <시나리오 설명>`을 붙입니다.
- `@unit`·`@feature`는 실제 `C:\ProgramData`, `C:\Symbols`, 실제 DPAPI, 실제 권한 걸기를 쓰지 않습니다. 경로는 임시 폴더로 바꾸고, DPAPI·권한·연결 지점 확인·함수 주소 계산은 가짜로 대체합니다. `purplex-rules.dll`은 외부 시스템이 아니므로 실제 것을 씁니다.
- `@integration`은 `tools/run-integration-tests.ps1`로만 돕니다. 실제 DPAPI(`portal.dpapi`)와 실제 파일 시스템 권한(`install.aclTests`)이 외부 시스템입니다.
- `@manual`은 사람이 시험합니다. 승인과 같은 변경에서 `docs/e2e-test-scenario.md`에 같은 ID 행을 둡니다. S-37·S-38은 개발 PC에서 설치 없이, S-39~S-46은 테스트 VM에서 실행합니다.
- `Scenario Outline`은 `Examples` 표의 행마다 한 번씩 실행하는 시나리오입니다. `<이름>`처럼 꺾쇠로 쓴 말은 표의 같은 이름 칸 값으로 바뀝니다.

| 수준 | 수 | 시나리오 | 위치 |
| --- | --- | --- | --- |
| `@unit @csharp` | 16 | S-01~S-16 | `purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/` |
| `@feature @csharp` | 7 | S-17~S-23 | `purplex-agent/tests/Purplex.Agent.Service.Tests/Features/InstallSetupFeature.cs` |
| `@integration @csharp` | 3 | S-24~S-26 | `purplex-agent/tests/Purplex.Agent.Integration.Tests/InstallSetup/` |
| `@unit @powershell` | 10 | S-27~S-36 | `tools/tests/Test-InstallBuild.ps1` |
| `@manual @powershell`(개발 PC, 설치 없음) | 2 | S-37, S-38 | `docs/e2e-test-scenario.md` |
| `@manual @powershell`(테스트 VM) | 8 | S-39~S-46 | `docs/e2e-test-scenario.md` |
| 합계 | 46 | | |

## 공통 준비

- **기본 속성 묶음**: 9개 이름을 모두 담은 인수 목록입니다. 값은 `SERVER_PORTAL_URL=`, `PROTECTION_MODE=`, `AGENT_PROFILE=Production`, `AGENT_ID=`, `USE_TLS=`, `GRPC_TLS=`, `TLS_CERT_DIR=`, `RUN_OFFSET_EXTRACTION=0`, `PORTAL_TOKEN=`입니다. 시나리오는 이 묶음에서 바꾸는 값만 적습니다.
- **가짜 경로**: 데이터 폴더(`<ProgramData>`), 설치 폴더, 심볼 캐시 폴더(`C:\Symbols` 자리)를 각각 임시 폴더로 바꿉니다. 아래 `<데이터>`·`<설치>`는 그 임시 폴더입니다.
- **가짜 OS 경계**: DPAPI 암호화는 받은 바이트·엔트로피·범위를 기록하고 정해진 바이트를 돌려줍니다. 권한 걸기는 요청(경로, 보호 여부, 계정 목록, 상속, 소유자)을 기록만 합니다. 폴더 상태(없음, 보통 폴더, 파일, 연결 지점, 소유자)와 실패는 시나리오가 정합니다. 설치 입력값 레지스트리와 서비스 환경 값 쓰기도 가짜입니다(INS-003 승인으로 더함). 따로 적지 않으면 레지스트리는 비어 있고 쓰기는 성공합니다.
- **토큰 T**: `tok-INS002-abc`입니다. 출력 검사는 이 글자가 어디에도 없는지 봅니다.
- **패키지 정의 읽기**: INS-001과 같이 `install/PurplexAgent.wxs`를 XML로 읽고 이름공간을 뺀 이름으로 요소를 찾습니다. WiX를 실행하지 않습니다.
- **5단계 대체**: INS-001 S-09~S-16처럼 `install/build.ps1`을 점(.)으로 불러오고, `Get-BuildPaths`가 임시 폴더의 가짜 `contracts/rules/appendix-b`와 `install/publish`를 돌려주게 합니다.

## 1. 인수와 속성 검증 (Core)

이 절은 `setup`이 인수를 어떻게 읽고, 어떤 값을 받고 거부하는지 확인합니다. 근거는 BR-6, BR-7, BR-13~BR-16입니다.

```gherkin
Feature: setup은 설치 옵션을 에이전트 설정과 같은 기준으로 검증한다

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (순수 로직)
  @INS-002/S-01 @unit @csharp
  Scenario: 올바른 값 9개는 오류 없이 받아들인다
    Given 기본 속성 묶음에서 SERVER_PORTAL_URL=https://portal.example:8443, PROTECTION_MODE=Rpc, AGENT_ID=dc01, USE_TLS=1, GRPC_TLS=false, TLS_CERT_DIR=D:\certs, RUN_OFFSET_EXTRACTION=1, PORTAL_TOKEN=tok-INS002-abc로 바꾼 인수
    When 인수를 해석하고 검증한다
    Then 오류 줄이 없다
    And 쓰기 단계 계획이 BR-42 표의 2~9단계를 차례로 담는다

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (순수 로직)
  @INS-002/S-02 @unit @csharp
  Scenario Outline: 허용 밖 값은 속성 이름과 허용 문구로 거부한다
    Given 기본 속성 묶음에서 <name>=<value>로 바꾼 인수
    When 인수를 해석하고 검증한다
    Then 오류 줄은 "설정 오류: <name> 값 '<value>'이(가) 올바르지 않습니다 (허용: <allowed>)" 하나다
    And 종료 코드는 1이다
    Examples:
      | name                  | value              | allowed                                                                 |
      | SERVER_PORTAL_URL     | ftp://portal       | http:// 또는 https://로 시작하고 사용자 정보·쿼리·조각이 없는 절대 URL |
      | SERVER_PORTAL_URL     | https://u:p@portal | http:// 또는 https://로 시작하고 사용자 정보·쿼리·조각이 없는 절대 URL |
      | PROTECTION_MODE       | ldpa               | Ldap, Rpc, Both                                                         |
      | AGENT_PROFILE         | Test               | Local, Dev, Production                                                  |
      | AGENT_ID              | (공백 세 칸)       | auto 또는 비어 있지 않은 이름                                           |
      | USE_TLS               | yes                | 1, 0, true, false                                                       |
      | GRPC_TLS              | 2                  | 1, 0, true, false                                                       |
      | TLS_CERT_DIR          | certs              | 절대 경로                                                               |
      | TLS_CERT_DIR          | \certs             | 절대 경로                                                               |
      | RUN_OFFSET_EXTRACTION | true               | 0, 1                                                                    |

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (순수 로직)
  @INS-002/S-03 @unit @csharp
  Scenario: 틀린 값이 여럿이면 모두 BR-1 순서로 알리고 쓰기 단계를 계획하지 않는다
    Given 기본 속성 묶음에서 GRPC_TLS=maybe, PROTECTION_MODE=all로 바꾼 인수
    When 인수를 해석하고 검증한다
    Then 오류 줄은 두 개이고 첫 줄은 PROTECTION_MODE, 둘째 줄은 GRPC_TLS다
    And 쓰기 단계 계획이 비어 있다
    And 종료 코드는 1이다

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (순수 로직)
  @INS-002/S-04 @unit @csharp
  Scenario Outline: 틀린 토큰은 값을 숨긴 채 거부한다
    Given 기본 속성 묶음에서 PORTAL_TOKEN=<token>으로 바꾼 인수
    When 인수를 해석하고 검증한다
    Then 오류 줄은 "설정 오류: PORTAL_TOKEN 값 '(숨김)'이(가) 올바르지 않습니다 (허용: 공백·제어 문자가 없는 글자)" 하나다
    And 오류 줄에 "tok"과 "INS002"가 들어 있지 않다
    Examples:
      | token                    |
      | tok INS002               |
      | tok(탭 문자)INS002       |
      | (공백 세 칸)             |

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (순수 로직)
  @INS-002/S-05 @unit @csharp
  Scenario Outline: 대소문자를 가리지 않는 값과 빈 값을 받아들인다
    Given 기본 속성 묶음에서 <name>=<value>로 바꾼 인수
    When 인수를 해석하고 검증한다
    Then 오류 줄이 없다
    And <name>의 해석 결과는 <result>다
    Examples:
      | name                  | value                         | result                       |
      | PROTECTION_MODE       | ldap                          | Ldap                         |
      | PROTECTION_MODE       | (빈 글자)                     | 주지 않음                    |
      | AGENT_PROFILE         | production                    | Production                   |
      | USE_TLS               | TRUE                          | 참                           |
      | GRPC_TLS              | 0                             | 거짓                         |
      | AGENT_ID              | auto                          | auto                         |
      | TLS_CERT_DIR          | (빈 글자)                     | <데이터>\certs               |
      | RUN_OFFSET_EXTRACTION | (빈 글자)                     | 끔                           |
      | PORTAL_TOKEN          | (공백)tok-INS002-abc(공백)    | tok-INS002-abc(앞뒤 공백 뺌) |

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (순수 로직)
  @INS-002/S-06 @unit @csharp
  Scenario Outline: 인수 형식이 틀리면 사용 오류 한 줄과 종료 코드 2다
    Given <args>
    When 인수를 해석한다
    Then 오류 줄은 "<message>" 하나다
    And 오류 줄에는 받은 인수의 값이 없다
    And 종료 코드는 2이고 쓰기 단계 계획이 비어 있다
    Examples:
      | args                                                        | message                                              |
      | 기본 속성 묶음에서 AGENT_ID=를 뺀 인수                      | setup 인수가 없습니다: AGENT_ID                      |
      | 기본 속성 묶음 뒤에 AGENT_ID=dc02를 더한 인수               | 사용 오류: 10번째 인수의 형식이 올바르지 않습니다  |
      | 기본 속성 묶음 뒤에 COLLECTOR_URL=x를 더한 인수             | 사용 오류: 10번째 인수의 형식이 올바르지 않습니다  |
      | 기본 속성 묶음 뒤에 VERBOSE를 더한 인수                     | 사용 오류: 10번째 인수의 형식이 올바르지 않습니다  |
      | 기본 속성 묶음의 PROTECTION_MODE=를 protection_mode=로 바꾼 인수 | 사용 오류: 2번째 인수의 형식이 올바르지 않습니다   |
      | 기본 속성 묶음 뒤에 PORTAL_TOKEN=tok-INS002-abc를 더한 인수 | 사용 오류: 10번째 인수의 형식이 올바르지 않습니다  |
      | 아무 인수 없음                                              | setup 인수가 없습니다: SERVER_PORTAL_URL             |
```

## 2. 설정 덮어쓰기 파일과 빈 규칙 파일 (Core)

이 절은 설치 옵션이 어떤 설정 파일 내용이 되는지, 빈 규칙 파일이 어떤 바이트인지 확인합니다. 근거는 BR-18, BR-31, BR-33, BR-34입니다.

```gherkin
Feature: setup은 설치 옵션을 정해진 순서의 설정 키로 옮긴다

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (순수 로직, JSON으로 다시 읽어 비교)
  @INS-002/S-07 @unit @csharp
  Scenario: 모든 옵션을 주면 키 8개를 정해진 순서와 값으로 만든다
    Given 기본 속성 묶음에서 SERVER_PORTAL_URL=https://portal.example:8443, PROTECTION_MODE=ldap, AGENT_ID=dc01, USE_TLS=true, GRPC_TLS=0으로 바꾼 인수
    When 설정 덮어쓰기 파일의 내용을 만든다
    Then 내용은 BOM 없는 UTF-8이고 최상위 키는 "Agent" 하나다
    And "Agent"의 키와 값은 spec 4.2절 예와 같은 순서·같은 값이다(경로의 데이터 폴더는 <데이터>)
    And "PortalTls"와 "GrpcTls"는 JSON 참·거짓이고 나머지는 문자열이다

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (순수 로직)
  @INS-002/S-08 @unit @csharp
  Scenario: 옵션을 하나도 주지 않으면 인증서 경로 세 키만 쓰고 기본 인증서 폴더를 만든다
    Given 기본 속성 묶음 그대로인 인수
    When 설정 덮어쓰기 파일의 내용과 인증서 폴더 단계를 계획한다
    Then "Agent"의 키는 GrpcTlsCertPath, GrpcTlsKeyPath, GrpcTlsCaCertPath 셋뿐이다
    And 세 값은 <데이터>\certs\client.crt, <데이터>\certs\client.key, <데이터>\certs\collector-ca.crt다
    And 인증서 폴더 단계는 "<데이터>\certs가 없으면 만든다"이다
    And 어느 단계에도 인증서 파일을 쓰는 일이 없다

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (순수 로직)
  @INS-002/S-09 @unit @csharp
  Scenario: 인증서 폴더를 주면 그 아래 경로를 쓰고 그 폴더는 건드리지 않는다
    Given 기본 속성 묶음에서 TLS_CERT_DIR=D:\pki\purplex로 바꾼 인수
    When 설정 덮어쓰기 파일의 내용과 인증서 폴더 단계를 계획한다
    Then GrpcTlsCertPath는 D:\pki\purplex\client.crt, GrpcTlsKeyPath는 D:\pki\purplex\client.key, GrpcTlsCaCertPath는 D:\pki\purplex\collector-ca.crt다
    And 인증서 폴더 단계는 아무 폴더도 만들거나 권한을 바꾸지 않는다

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (순수 로직, contracts 파일 바이트 비교)
  @INS-002/S-10 @unit @csharp
  Scenario Outline: 설치 때 만드는 규칙 파일 내용은 contracts의 설치용 문서와 바이트가 같다
    Given 저장소의 contracts/rules/<fixture>
    When <file>의 빈 문서 바이트를 만든다
    Then 만든 바이트와 fixture의 바이트가 같다
    Examples:
      | file            | fixture         |
      | ldap-rules.json | ldap-install-default.json |
      | rpc-rules.json  | rpc-empty.json  |
```

## 3. 단계 순서, 폴더 판단, 기록 (Core)

이 절은 단계가 정해진 순서로 돌고, 실패·경고가 종료 코드와 기록 줄에 어떻게 이어지는지 확인합니다. 근거는 BR-25~BR-29, BR-35~BR-44입니다.

```gherkin
Feature: setup은 단계를 정해진 순서로 실행하고 결과를 한 줄씩 남긴다

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (단계 실행을 가짜로 대체)
  @INS-002/S-11 @unit @csharp
  Scenario Outline: 필수 단계가 실패하면 종료 코드 3이고 뒤 단계를 실행하지 않는다
    Given 기본 속성 묶음에서 PORTAL_TOKEN=tok-INS002-abc로 바꾼 인수
    And <step> 단계가 메시지 "디스크 오류"인 IOException으로 실패하게 한 가짜 단계 실행
    When setup을 실행한다
    Then 실행된 단계는 <ran>이다
    And 기록에 "실패: <step> (<reason>)" 줄이 있다
    And 마지막 줄은 "종료 코드 3"이다
    Examples:
      | step               | ran                                                                                | reason      |
      | 설정 덮어쓰기 파일 | 데이터 폴더, 이전 입력값, 설정 덮어쓰기 파일                                       | 디스크 오류 |
      | 포털 토큰          | 데이터 폴더, 이전 입력값, 설정 덮어쓰기 파일, 포털 토큰                            | IOException |
      | 빈 규칙 파일       | 데이터 폴더, 이전 입력값, 설정 덮어쓰기 파일, 포털 토큰, 빈 규칙 파일              | 디스크 오류 |
      | 인증서 폴더        | 데이터 폴더, 이전 입력값, 설정 덮어쓰기 파일, 포털 토큰, 빈 규칙 파일, 인증서 폴더 | 디스크 오류 |

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (폴더 상태 가짜)
  @INS-002/S-12 @unit @csharp
  Scenario Outline: 심볼 캐시 폴더는 상태에 따라 만들거나 권한을 맞추거나 경고만 남긴다
    Given 심볼 캐시 자리의 상태가 <state>다
    When 심볼 캐시 폴더 단계를 실행한다
    Then 권한 요청은 <acl>이다
    And 기록 줄은 "<line>"이다
    And 이 단계 때문에 종료 코드가 바뀌지 않는다
    Examples:
      | state                                       | acl                                                                                         | line                                   |
      | 없음                                        | 폴더를 만들고 보호된 DACL, SYSTEM·Administrators 전체 권한, 하위 상속, 소유자 Administrators | 완료: 심볼 캐시 폴더                   |
      | 보통 폴더(일반 사용자 쓰기 권한)            | 같은 권한 요청 하나. 폴더 안 파일은 그대로                                                  | 완료: 심볼 캐시 폴더                   |
      | 파일                                        | 없음                                                                                        | 경고: 심볼 캐시 폴더 (파일입니다)      |
      | 연결 지점                                   | 없음                                                                                        | 경고: 심볼 캐시 폴더 (연결 지점입니다) |
      | 보통 폴더, 권한 걸기가 메시지 "접근 거부"로 실패 | 요청 하나(실패)                                                                         | 경고: 심볼 캐시 폴더 (접근 거부)       |

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (폴더 상태 가짜)
  @INS-002/S-13 @unit @csharp
  Scenario Outline: 데이터 폴더는 연결 지점이거나 소유자가 낯설면 실패한다
    Given 데이터 폴더의 상태가 <state>다
    When setup을 실행한다
    Then 데이터 폴더 권한 요청은 <acl>이다
    And 기록 또는 표준 출력에 "<line>"이 있다
    And 종료 코드는 <code>다
    Examples:
      | state                            | acl                                       | line                                                              | code |
      | 없음                             | 만들고 보호된 DACL, 소유자 Administrators | 완료: 데이터 폴더                                                 | 0    |
      | 보통 폴더, 소유자 SYSTEM         | 보호된 DACL, 소유자 Administrators        | 완료: 데이터 폴더                                                 | 0    |
      | 보통 폴더, 소유자 Administrators | 보호된 DACL, 소유자 Administrators        | 완료: 데이터 폴더                                                 | 0    |
      | 연결 지점                        | 없음                                      | 실패: 데이터 폴더 (연결 지점입니다)                               | 3    |
      | 보통 폴더, 소유자 일반 사용자    | 없음                                      | 실패: 데이터 폴더 (소유자가 SYSTEM이나 Administrators가 아닙니다) | 3    |

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (함수 주소 계산 가짜, 제어 가능한 시간)
  @INS-002/S-14 @unit @csharp
  Scenario Outline: 함수 주소 계산은 켤 때만 돌고 결과가 종료 코드를 바꾸지 않는다
    Given 기본 속성 묶음에서 RUN_OFFSET_EXTRACTION=<flag>로 바꾼 인수
    And 함수 주소 계산 가짜가 <result>
    When setup을 실행한다
    Then 계산 호출 수는 <calls>다
    And 기록에 <lines>
    And 종료 코드는 0이다
    Examples:
      | flag | result                                              | calls | lines                                                           |
      | 0    | 성공하게 되어 있다                                  | 0     | "함수 주소 계산"이 든 줄이 없다                                 |
      | 1    | 머리줄과 키 16줄을 돌려준다                         | 1     | 그 17줄이 순서대로 있다                                         |
      | 1    | "offsets-error: 심볼을 찾을 수 없습니다"를 돌려준다 | 1     | "경고: 함수 주소 계산 (심볼을 찾을 수 없습니다)"가 있다         |
      | 1    | 120초가 지나도 끝나지 않는다                        | 1     | "경고: 함수 주소 계산 (120초 안에 끝나지 않았습니다)"가 있다    |

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (단계 실행 가짜)
  @INS-002/S-15 @unit @csharp
  Scenario: 성공한 실행의 기록은 단계 순서대로 한 줄씩이고 마지막 줄은 종료 코드다
    Given 기본 속성 묶음에서 PORTAL_TOKEN=tok-INS002-abc로 바꾼 인수
    And 규칙 파일 둘이 없는 데이터 폴더
    When setup을 실행한다
    Then 기록 줄은 차례로 "완료: 데이터 폴더", "완료: 이전 입력값 (가져온 값 0개)", "완료: 설정 덮어쓰기 파일", "완료: 포털 토큰", "완료: 빈 규칙 파일 (만든 파일 2개)", "완료: 인증서 폴더", "완료: 서비스 환경 값", "완료: 설치 입력값 저장", "완료: 심볼 캐시 폴더", "종료 코드 0"이다
    And 표준 출력의 줄도 같다

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (단계 실행 가짜)
  @INS-002/S-16 @unit @csharp
  Scenario: 토큰을 주지 않으면 내장 기본 토큰을 저장한다
    Given 기본 속성 묶음 그대로인 인수
    When setup을 실행한다
    Then 내장 기본 토큰이 암호화되어 토큰 파일에 쓰인다
    And 기록에 "완료: 포털 토큰 (내장 값)"이 있고 토큰 글자는 없다
    And 종료 코드는 0이다
```

## 4. 명령 전체 (Service feature)

이 절은 실제 Core와 파일 쓰기 어댑터를 조립해, 임시 폴더에서 `setup` 명령을 처음부터 끝까지 실행합니다. OS 경계(DPAPI, 권한 걸기, 함수 주소 계산)만 가짜입니다. 근거는 BR-7, BR-8, BR-17~BR-26, BR-30~BR-32, BR-41~BR-44입니다.

```gherkin
Feature: 설치 프로그램은 setup 한 번으로 서비스가 처음 시작할 준비를 마친다

  # 위치: purplex-agent/tests/Purplex.Agent.Service.Tests/Features/InstallSetupFeature.cs (임시 폴더, 가짜 DPAPI·권한)
  @INS-002/S-17 @feature @csharp
  Scenario: 만든 설정 덮어쓰기 파일을 에이전트가 오류 없이 같은 값으로 읽는다
    Given <설치> 폴더에 publish의 appsettings*.json 네 개를 복사했다
    And 기본 속성 묶음에서 SERVER_PORTAL_URL=https://portal.example:8443, PROTECTION_MODE=Rpc, AGENT_ID=dc01, USE_TLS=false, GRPC_TLS=true로 바꾼 인수
    When setup 명령을 실행한다
    Then 종료 코드는 0이다
    And <설치>\appsettings.override.json이 있고 <설치>에 임시 파일이 남아 있지 않다
    And <설치>를 응용 프로그램 폴더로 에이전트 설정을 겹쳐 읽으면 설정 오류가 없다
    And 읽은 ServerPortalUrl은 https://portal.example:8443, ProtectionMode는 Rpc, AgentId는 dc01, PortalTls는 거짓, GrpcTls는 참이다
    And 읽은 GrpcTlsCertPath는 <데이터>\certs\client.crt다

  # 위치: purplex-agent/tests/Purplex.Agent.Service.Tests/Features/InstallSetupFeature.cs (임시 폴더, 실제 purplex-rules.dll)
  @INS-002/S-18 @feature @csharp
  Scenario: 빈 규칙 파일은 없는 것만 만들고 있던 파일은 바이트가 그대로다
    Given <데이터>\rules\rpc-rules.json과 rpc-rules.json.bak에 운영자 규칙이 있고 ldap-rules.json은 없다
    When 기본 속성 묶음으로 setup 명령을 실행한다
    Then <데이터>\rules\ldap-rules.json이 새로 있고 purplex-rules.dll 검증을 통과하며 규칙 수는 0이다
    And rpc-rules.json과 rpc-rules.json.bak의 바이트는 실행 전과 같다
    And <데이터>\rules\rpc-platform-filters.json은 없다
    And 기록에 "완료: 빈 규칙 파일 (만든 파일 1개)"가 있다

  # 위치: purplex-agent/tests/Purplex.Agent.Service.Tests/Features/InstallSetupFeature.cs (임시 폴더, 가짜 DPAPI·권한)
  @INS-002/S-19 @feature @csharp
  Scenario: 토큰은 정해진 엔트로피로 암호화되어 관리자 전용 숨김 파일이 되고 어디에도 새지 않는다
    Given 기본 속성 묶음에서 PORTAL_TOKEN을 앞뒤에 공백 한 칸씩 붙인 tok-INS002-abc로 바꾼 인수
    When setup 명령을 실행한다
    Then 가짜 DPAPI가 받은 바이트는 UTF-8 "tok-INS002-abc"이고 엔트로피는 UTF-8 "Purplex.Agent.PortalToken.v1"이며 범위는 컴퓨터다
    And <데이터>\.portal-token의 내용은 가짜 DPAPI가 돌려준 바이트이고 숨김 특성이 켜져 있다
    And 토큰 파일과 그 임시 파일의 권한 요청은 내용을 쓰기 전에 있었고, 보호된 DACL에 SYSTEM·Administrators 전체 권한뿐이다
    And 표준 출력, 표준 오류, <데이터>\install-setup.log, <설치>\appsettings.override.json에 "tok-INS002-abc"가 없다

  # 위치: purplex-agent/tests/Purplex.Agent.Service.Tests/Features/InstallSetupFeature.cs (임시 폴더, 가짜 DPAPI·권한)
  @INS-002/S-20 @feature @csharp
  Scenario: 다시 설치하면 설정과 토큰은 새 값으로 바뀌고 규칙 파일은 그대로다
    Given PROTECTION_MODE=Ldap, PORTAL_TOKEN=tok-INS002-abc로 setup을 한 번 실행한 폴더
    And 그 뒤 운영자가 <데이터>\rules\ldap-rules.json에 규칙 하나를 넣었다
    When PROTECTION_MODE=Both, PORTAL_TOKEN=tok-INS002-new로 setup 명령을 다시 실행한다
    Then appsettings.override.json의 ProtectionMode는 Both다
    And 가짜 DPAPI가 두 번째로 받은 바이트는 UTF-8 "tok-INS002-new"이고 .portal-token의 내용은 그 결과다
    And ldap-rules.json의 바이트는 두 번째 실행 전과 같다
    And 기록에 "완료: 빈 규칙 파일 (만든 파일 0개)"가 있다

  # 위치: purplex-agent/tests/Purplex.Agent.Service.Tests/Features/InstallSetupFeature.cs (임시 폴더)
  @INS-002/S-21 @feature @csharp
  Scenario: 속성이 틀리면 데이터 폴더와 기록 말고는 아무것도 만들지 않는다
    Given 빈 <설치>와 아직 없는 <데이터>
    And 기본 속성 묶음에서 PROTECTION_MODE=ldpa, PORTAL_TOKEN=tok-INS002-abc로 바꾼 인수
    When setup 명령을 실행한다
    Then 종료 코드는 1이다
    And <설치>에 appsettings.override.json이 없다
    And <데이터> 안에 있는 것은 install-setup.log 하나뿐이다
    And 기록 줄은 차례로 "완료: 데이터 폴더", "완료: 이전 입력값 (가져온 값 0개)", "설정 오류: PROTECTION_MODE 값 'ldpa'이(가) 올바르지 않습니다 (허용: Ldap, Rpc, Both)", "종료 코드 1"이다
    And 심볼 캐시 자리에 권한 요청이 없다

  # 위치: purplex-agent/tests/Purplex.Agent.Service.Tests/Features/InstallSetupFeature.cs (명령줄 해석과 도움말, 임시 폴더)
  @INS-002/S-22 @feature @csharp
  Scenario Outline: setup은 명령으로 해석되지만 도움말에는 없고, 다른 명령의 해석은 그대로다
    Given 명령줄 인수 <args>
    When 에이전트의 명령줄을 해석해 실행한다
    Then <result>
    Examples:
      | args                         | result                                                                             |
      | setup과 기본 속성 묶음       | setup 명령으로 해석되고 종료 코드는 0이다                                          |
      | setup 하나                   | 표준 오류는 "setup 인수가 없습니다: SERVER_PORTAL_URL" 한 줄이고 종료 코드는 2다   |
      | --help                       | 도움말 줄 어디에도 "setup"이 없고 종료 코드는 0이다                                |
      | --Agent:LogLevel=Debug       | 호스트 실행으로 해석된다                                                           |
      | status                       | status 명령으로 해석된다                                                           |
      | Setup과 기본 속성 묶음       | 표준 오류의 첫 줄은 "알 수 없는 명령입니다: Setup"이고 종료 코드는 2다             |

  # 위치: purplex-agent/tests/Purplex.Agent.Service.Tests/Features/InstallSetupFeature.cs (임시 폴더, 쓰기 실패 가짜)
  @INS-002/S-23 @feature @csharp
  Scenario: 설정 덮어쓰기 파일을 쓰지 못하면 종료 코드 3이고 뒤 단계를 하지 않는다
    Given <설치> 폴더 쓰기가 메시지 "접근이 거부되었습니다"로 실패하게 한 파일 쓰기 어댑터
    And 기본 속성 묶음에서 PORTAL_TOKEN=tok-INS002-abc로 바꾼 인수
    When setup 명령을 실행한다
    Then 종료 코드는 3이다
    And 기록에 "실패: 설정 덮어쓰기 파일 (접근이 거부되었습니다)"가 있고 마지막 줄은 "종료 코드 3"이다
    And <데이터>\.portal-token과 <데이터>\rules\가 없다
```

## 5. 실제 OS와의 연동 (integration)

이 절은 가짜로 대체했던 DPAPI와 권한 걸기를 실제 Windows로 한 번씩 확인합니다. 근거는 BR-22~BR-24, BR-27, BR-35, BR-36입니다. 설정 값 `portal.dpapi`(PORTAL-001에 있음)와 `install.aclTests`(새로 더함)가 `true`일 때만 돕니다. `install.aclTests`는 관리자 권한 셸에서만 켭니다. 보호된 DACL을 건 임시 폴더를 시험이 다시 지우려면 Administrators 권한이 필요하기 때문입니다.

```gherkin
Feature: setup이 쓴 토큰과 권한은 실제 Windows에서 그대로 동작한다

  # 위치: purplex-agent/tests/Purplex.Agent.Integration.Tests/InstallSetup/ (portal.dpapi, 임시 폴더)
  @INS-002/S-24 @integration @csharp
  Scenario: setup의 토큰 쓰기로 만든 파일을 에이전트의 토큰 읽기가 같은 토큰으로 푼다
    Given 설정 값 portal.dpapi가 true다
    When setup의 토큰 쓰기로 임시 폴더에 토큰 tok-INS002-abc의 토큰 파일을 만들고 에이전트의 토큰 읽기로 읽는다
    Then 읽기 결과는 "풀림"이고 토큰은 tok-INS002-abc다
    And 파일에 숨김 특성이 켜져 있다

  # 위치: purplex-agent/tests/Purplex.Agent.Integration.Tests/InstallSetup/ (install.aclTests, 관리자 셸, 임시 폴더)
  @INS-002/S-25 @integration @csharp
  Scenario: 데이터 폴더 권한은 상속을 끊고 SYSTEM과 Administrators만 남는다
    Given 설정 값 install.aclTests가 true이고, Users에게 쓰기 권한을 준 임시 폴더 D와 그 안의 파일 F
    When D에 데이터 폴더 권한 걸기를 실행한다
    Then D의 DACL은 보호되어 있고 ACE는 SYSTEM 전체 권한과 Administrators 전체 권한 둘이며 둘 다 하위 폴더·파일로 물려준다
    And D의 소유자는 Administrators다
    And F의 실제 권한에 Users가 없다

  # 위치: purplex-agent/tests/Purplex.Agent.Integration.Tests/InstallSetup/ (install.aclTests, 관리자 셸, 임시 폴더)
  @INS-002/S-26 @integration @csharp
  Scenario: 실제 연결 지점은 연결 지점으로 알아보고 대상 폴더의 권한을 바꾸지 않는다
    Given 설정 값 install.aclTests가 true이고, 임시 폴더 T와 T를 가리키는 정션 J
    And T의 DACL을 기록해 두었다
    When J를 심볼 캐시 자리로 심볼 캐시 폴더 단계를 실행한다
    Then 기록 줄은 "경고: 심볼 캐시 폴더 (연결 지점입니다)"다
    And T의 DACL은 기록해 둔 것과 같다
```

## 6. 패키지 정의 (PowerShell)

이 절은 `install/PurplexAgent.wxs`와 `install/build.ps1`을 WiX 없이 읽어, 속성·Custom Action·서비스·예시 규칙이 spec 4.3·4.4절과 같은지 확인합니다. 근거는 BR-1~BR-4, BR-9, BR-21, BR-46~BR-58입니다.

```gherkin
Feature: MSI 패키지 정의는 설치 옵션, setup 호출, 서비스 등록을 정해진 값으로 담는다

  # 위치: tools/tests/Test-InstallBuild.ps1 (패키지 정의 읽기)
  @INS-002/S-27 @unit @powershell
  Scenario: 설치 속성 9개와 재부팅 관련 속성이 정해진 값이다
    Given install/PurplexAgent.wxs
    When Property 요소를 모두 읽는다
    Then Property는 19개이고 Id는 BR-1의 9개, KEEP_DATA, TOKEN_ONLY, REBOOT, MSIRESTARTMANAGERCONTROL, PX_LAST_PORTAL_URL, PX_LAST_PROFILE, PX_LAST_AGENT_ID, PX_LAST_PORTAL_TLS, PX_LAST_GRPC_TLS, PX_LAST_CERT_DIR다
    And BR-1의 9개와 KEEP_DATA는 모두 Secure="yes"이고 PX_LAST_ 6개에는 Value와 Secure가 없다(INS-005 4.1절)
    And Value가 있는 것은 RUN_OFFSET_EXTRACTION=0, REBOOT=ReallySuppress, MSIRESTARTMANAGERCONTROL=Disable 셋뿐이다
    And Hidden="yes"는 PORTAL_TOKEN 하나뿐이다

  # 위치: tools/tests/Test-InstallBuild.ps1 (패키지 정의 읽기)
  @INS-002/S-28 @unit @powershell
  Scenario: setup Custom Action은 정해진 속성과 명령줄로 서비스 등록 뒤에 제거가 아닐 때만 돈다
    Given install/PurplexAgent.wxs와 install/PurplexAgentScreens.wxs
    When CustomAction과 InstallExecuteSequence의 Custom을 읽는다
    Then CustomAction은 8개이고(RunAgentTokenChange·SetAgentDelayedStart·SetAgentRecovery 포함, 제거용 셋은 INS-003 S-36, PxStartOldRemoval은 INS-005 S-09), 그중 Id=RunAgentSetup인 것은 FileRef=AgentExe, Execute=deferred, Impersonate=no, Return=check, HideTarget=yes다
    And ExeCommand는 spec 4.3절의 글자와 같다
    And Action=RunAgentSetup인 Custom은 하나이고 After=InstallServices, Condition은 NOT REMOVE~="ALL" AND NOT TOKEN_ONLY="1"이다
    And File Id=AgentExe의 Source는 publish\purplex-agent.exe다

  # 위치: tools/tests/Test-InstallBuild.ps1 (패키지 정의 읽기)
  @INS-002/S-29 @unit @powershell
  Scenario: 서비스는 정해진 이름·계정·시작 방식으로 등록된다
    Given install/PurplexAgent.wxs
    When ServiceInstall을 읽는다
    Then ServiceInstall은 하나이고 File Id=AgentExe와 같은 Component 안에 있다
    And Name=PurplexAgent, DisplayName=Purplex Agent, Type=ownProcess, Start=auto, ErrorControl=normal, Account=LocalSystem, Vital=yes다
    And Arguments와 Password 속성이 없다

  # 위치: tools/tests/Test-InstallBuild.ps1 (패키지 정의 읽기)
  @INS-002/S-30 @unit @powershell
  Scenario: 서비스는 지연 시작하고 세 번 모두 5초 뒤 재시작하며 하루 뒤 실패 횟수를 지운다
    Given install/PurplexAgent.wxs
    When 서비스 설정에 관한 요소를 읽는다
    Then ServiceConfig·ServiceConfigFailureActions 요소가 없다
    And SetAgentDelayedStart는 sc.exe config PurplexAgent start= delayed-auto를 부른다
    And SetAgentRecovery는 sc.exe failure PurplexAgent reset= 86400 actions= restart/5000 세 번을 부른다
    And 둘 다 deferred, Impersonate=no, Return=check, 조건 NOT REMOVE~="ALL"이다

  # 위치: tools/tests/Test-InstallBuild.ps1 (패키지 정의 읽기)
  @INS-002/S-31 @unit @powershell
  Scenario: 서비스는 설치 때 기다리지 않고 시작하고, 설치·제거 때 멈추기를 기다리며, 제거 때 지워진다
    Given install/PurplexAgent.wxs
    When ServiceControl을 읽는다
    Then ServiceControl은 2개이고 둘 다 File Id=AgentExe와 같은 Component 안에 있다
    And AgentServiceStart는 Name=PurplexAgent, Start=install, Wait=no이고 Stop·Remove가 없다
    And AgentServiceStop은 Name=PurplexAgent, Stop=both, Remove=uninstall, Wait=yes이고 Start가 없다

  # 위치: tools/tests/Test-InstallBuild.ps1 (패키지 정의 읽기)
  @INS-002/S-32 @unit @powershell
  Scenario: 패키지는 서비스 환경 값과 환경 변수를 만들지 않는다
    Given install/PurplexAgent.wxs
    When RegistryValue와 Environment 요소를 읽는다
    Then RegistryValue 요소가 없다(서비스 환경 값은 setup이 씀, INS-003 BR-45)
    And Environment 요소가 없다

  # 위치: tools/tests/Test-InstallBuild.ps1 (패키지 정의 읽기)
  @INS-002/S-33 @unit @powershell
  Scenario: 제거하면 설정 덮어쓰기 파일을 지운다
    Given install/PurplexAgent.wxs
    When RemoveFile을 읽는다
    Then RemoveFile은 하나이고 File Id=AgentExe와 같은 Component 안에 있다
    And Id=RemoveOverrideFile, Name=appsettings.override.json, On=uninstall이다

  # 위치: tools/tests/Test-InstallBuild.ps1 (패키지 정의 읽기 + 5단계 대체)
  @INS-002/S-34 @unit @powershell
  Scenario: 예시 규칙 19개는 패키지와 빌드 5단계의 목록이 같다
    Given install/PurplexAgent.wxs와, 가짜 contracts/rules/appendix-b에 부록 B의 모든 예시 파일(b1-10.json, b4-*.json 포함)이 있는 5단계 준비
    When 패키지의 RuleSamples 파일 목록과 5단계가 publish\samples에 복사한 파일 목록을 읽는다
    Then 두 목록은 같고 b1-1.json~b1-9.json, b2-1.json~b2-9.json, b3.json의 19개다
    And RuleSamples의 Directory는 SAMPLESFOLDER이고, SAMPLESFOLDER(samples) → RULESFOLDER(rules) → DATAFOLDER(PurpleXAgent) → CommonAppDataFolder 순으로 들어 있다
    And 각 File Source는 publish\samples\<이름>이다

  # 위치: tools/tests/Test-InstallBuild.ps1 (패키지 정의 읽기, 저장소의 contracts 읽기)
  @INS-002/S-35 @unit @powershell
  Scenario: 패키지 정의는 새 허용 목록 그대로이고 재부팅 요소가 없으며 예시 원본이 저장소에 있다
    Given install/PurplexAgent.wxs, install/PurplexAgentScreens.wxs와 저장소의 contracts/rules/appendix-b
    When 모든 요소와 속성을 읽는다
    Then 요소와 속성은 INS-001 4.5절과 INS-002 4.4절(INS-003 4.4절과 INS-005 4.4절의 변경을 반영)을 합친 목록 밖의 것이 없다
    And Property 19개, StandardDirectory 3개, Directory 4개, Component 30개, CustomAction 8개다
    And Binary, RegistryKey, RegistryValue, ScheduleReboot, ForceReboot, Environment 요소가 없고, 이름공간 선언은 WiX 기본과 ui(http://wixtoolset.org/schemas/v4/wxs/ui) 둘뿐이다
    And RuleSamples의 19개 이름이 모두 저장소 contracts/rules/appendix-b에 있고, b1-10.json과 b4로 시작하는 이름이 없다

  # 위치: tools/tests/Test-InstallBuild.ps1 (5단계 대체)
  @INS-002/S-36 @unit @powershell
  Scenario: 예시 파일 하나가 없으면 5단계가 실패한다
    Given 가짜 contracts/rules/appendix-b에서 b2-4.json만 뺀 5단계 준비
    When 5단계 설치 파일 모으기를 실행한다
    Then 단계 종료 코드는 1이다
    And 출력에 "설치 파일을 찾을 수 없습니다: "로 시작하고 b2-4.json으로 끝나는 줄이 있다
```

## 7. 실제 MSI 만들기 (개발 PC, 설치 없음)

이 절은 개발 PC에서 실제 WiX로 MSI를 만들고, 설치하지 않은 채 MSI 안의 표를 읽어 확인합니다. 표 읽기는 INS-001 2장의 읽기 전용 열기를 씁니다.

```gherkin
Feature: 실제 WiX가 새 요소를 받아들이고 MSI 표에 정해진 값이 들어간다

  # 위치: docs/e2e-test-scenario.md (개발 PC 또는 quality-gate, 설치 없음)
  @INS-002/S-37 @manual @powershell
  Scenario: 실행기로 만든 MSI가 WiX 오류 없이 나온다
    Given 구현이 반영된 작업 트리
    When 저장소 밖의 폴더에서 전체 경로로 build-msi.cmd를 실행한다
    Then 종료 코드는 0이고 마지막 줄은 "빌드 완료: install/bin/Release/PurplexAgent-<버전>.msi (건너뛴 단계 2개)"다
    And WiX 출력에 오류(error)가 없다
    And ICE61 말고 새로 생긴 경고가 있으면 그 목록을 결과에 적는다

  # 위치: docs/e2e-test-scenario.md (개발 PC 또는 quality-gate, 읽기 전용 COM, 설치 없음)
  @INS-002/S-38 @manual @powershell
  Scenario Outline: 만든 MSI의 표를 읽기 전용으로 확인한다
    Given S-37로 만든 install\bin\Release\PurplexAgent-<버전>.msi
    When 읽기 전용으로 열어 <target>을 읽는다
    Then <expected>
    Examples:
      | target                               | expected                                                                                                                        |
      | File 표                              | 30행이고 긴 이름에 b1-1.json~b1-9.json, b2-1.json~b2-9.json, b3.json이 있다                                                     |
      | ServiceInstall 표                    | 1행. Name=PurplexAgent, DisplayName=Purplex Agent, StartType=2(자동), ServiceType=16(자기 프로세스), StartName=LocalSystem       |
      | CustomAction 표의 서비스 설정        | SetAgentDelayedStart·SetAgentRecovery 행이 있고 MsiServiceConfig 계열 표는 비었거나 없다                                         |
      | ServiceControl 표                    | 2행. AgentServiceStart는 Event=1·Wait=0, AgentServiceStop은 Event=162·Wait=1이다(INS-003 4.3절)                                 |
      | CustomAction 표                      | RunAgentSetup 행의 Type=11282, Source=AgentExe이고 Target이 "setup "으로 시작한다                                               |
      | InstallExecuteSequence 표            | RunAgentSetup의 순서 번호가 InstallServices보다 크고 StartServices보다 작다                                                     |
      | Property 표                          | AGENT_PROFILE 행이 없고 RUN_OFFSET_EXTRACTION=0, MSIRESTARTMANAGERCONTROL=Disable, REBOOT=ReallySuppress다                      |
      | Property 표의 SecureCustomProperties | BR-1의 9개 이름이 모두 있다                                                                                                     |
      | Property 표의 MsiHiddenProperties    | PORTAL_TOKEN이 있다                                                                                                             |
      | Registry 표                          | 키 SYSTEM\CurrentControlSet\Services\PurplexAgent의 행이 없다                                                                   |
      | RemoveFile 표                        | FileName이 appsettings.override.json이고 InstallMode=2(제거 때)다                                                               |
```

## 8. 테스트 VM 시험

이 절은 사람이 테스트 VM(도메인 컨트롤러, 설치 전 스냅샷)에서 실제로 설치·업그레이드·제거해 확인합니다. 개발 PC에서는 하지 않습니다.

```gherkin
Feature: 운영자는 화면 없는 설치 한 번으로 보호를 시작한다

  # 위치: docs/e2e-test-scenario.md (테스트 VM, 설치 전 스냅샷)
  @INS-002/S-39 @manual @powershell
  Scenario: 옵션을 주어 화면 없이 설치하면 서비스가 돌고 파일·폴더·권한이 갖춰진다
    Given Purplex Agent가 설치되지 않은 테스트 VM과, Users에게 쓰기 권한을 준 채 미리 만든 C:\Symbols
    When 관리자 권한으로 msiexec /i PurplexAgent-<버전>.msi /qn SERVER_PORTAL_URL=https://<포털> PROTECTION_MODE=Both PORTAL_TOKEN=<시험 토큰> /l*v install.log를 실행한다
    Then 종료 코드는 0 또는 3010이고 VM이 재부팅되지 않는다
    And sc qc PurplexAgent는 AUTO_START (DELAYED), SERVICE_START_NAME LocalSystem이고 BINARY_PATH_NAME은 인수 없는 purplex-agent.exe다
    And sc qfailure PurplexAgent는 RESET_PERIOD 86400이고 "RESTART -- Delay = 5000 milliseconds."가 세 번이다
    And sc query PurplexAgent는 RUNNING이다
    And C:\Program Files\PurpleXAgent\appsettings.override.json의 ServerPortalUrl과 ProtectionMode가 준 값이다
    And C:\ProgramData\PurpleXAgent는 상속이 끊겨 있고 SYSTEM·Administrators만 있으며, .portal-token은 숨김이고 같은 두 계정만 있다
    And rules\ldap-rules.json·rpc-rules.json이 빈 문서이고 rules\samples\에 파일 19개가 있으며 certs\는 비어 있다
    And C:\Symbols는 상속이 끊겨 있고 SYSTEM·Administrators만 있다
    And install.log, install-setup.log, 에이전트 로그 어디에도 <시험 토큰>이 없다
    And purplex-agent status의 종료 코드가 0 또는 1이다

  # 위치: docs/e2e-test-scenario.md (테스트 VM, 설치 전 스냅샷)
  @INS-002/S-40 @manual @powershell
  Scenario: 틀린 속성으로 설치하면 1603으로 끝나고 되돌려진다
    Given Purplex Agent가 설치되지 않은 테스트 VM
    When msiexec /i PurplexAgent-<버전>.msi /qn PROTECTION_MODE=ldpa /l*v bad.log를 실행한다
    Then 종료 코드는 1603이다
    And C:\Program Files\PurpleXAgent가 없고 sc query PurplexAgent는 서비스가 없다고 답한다
    And C:\ProgramData\PurpleXAgent\install-setup.log에 "설정 오류: PROTECTION_MODE 값 'ldpa'이(가) 올바르지 않습니다 (허용: Ldap, Rpc, Both)"와 "종료 코드 1"이 있다
    And bad.log에 RunAgentSetup의 명령줄 글자("setup "으로 시작하는 글자)가 없다

  # 위치: docs/e2e-test-scenario.md (테스트 VM)
  @INS-002/S-41 @manual @powershell
  Scenario Outline: 서비스는 설치할 때 고른 프로필로 돈다
    Given Purplex Agent가 설치되지 않은 테스트 VM
    When msiexec /i PurplexAgent-<버전>.msi /qn AGENT_PROFILE=<profile>로 설치하고 서비스가 RUNNING이 될 때까지 기다린다
    Then 서비스 레지스트리 키의 Environment 값은 PURPLEX_PROFILE=<profile>이다
    And 시스템 환경 변수 PURPLEX_PROFILE이 없다
    And http://localhost:9101/metrics 요청은 <metrics>
    Examples:
      | profile    | metrics           |
      | Dev        | 응답 200을 받는다 |
      | Production | 연결이 거부된다   |

  # 위치: docs/e2e-test-scenario.md (테스트 VM, LDAP 보호가 돌고 있는 상태)
  @INS-002/S-42 @manual @powershell
  Scenario: LSASS에 LDAP DLL이 있는 채로 업그레이드하면 재부팅 없이 3010으로 끝나고 재부팅 뒤 새 DLL이 쓰인다
    Given S-39로 설치되어 lsass.exe에 purplex-ldap.dll이 있고 운영자 규칙을 넣은 VM
    And version.props만 올려 만든 새 MSI(작업 트리에서 임시로 만들고 커밋하지 않음)
    When msiexec /i <새 MSI> /qn /l*v upgrade.log를 실행한다
    Then 종료 코드는 3010이고 VM이 재부팅되지 않는다
    And 설치 전후로 purplex-rpc.dll이 든 RPC 서비스 프로세스의 프로세스 ID가 같다
    And 설치된 프로그램 목록에 Purplex Agent 항목이 하나이고 버전이 새 버전이다
    And rules\ldap-rules.json의 바이트가 업그레이드 전과 같다
    And 재부팅 뒤 lsass.exe가 불러온 purplex-ldap.dll의 해시가 새 MSI의 파일 해시와 같다

  # 위치: docs/e2e-test-scenario.md (테스트 VM)
  @INS-002/S-43 @manual @powershell
  Scenario: 다시 설치할 때 토큰을 주지 않으면 내장 기본 토큰으로 다시 쓴다
    Given S-39로 설치된 VM에서 .portal-token의 해시를 기록했다
    When 같은 MSI를 msiexec /fa PurplexAgent-<버전>.msi /qn으로 PORTAL_TOKEN 없이 다시 설치한다
    Then .portal-token의 해시가 같다
    And install-setup.log에 "완료: 포털 토큰 (내장 값)"이 있다
    And 다른 속성도 다시 주지 않았지만 setup이 저장한 이전 입력값을 써서 appsettings.override.json의 ServerPortalUrl과 ProtectionMode가 S-39에서 준 값 그대로다(INS-003 BR-39)

  # 위치: docs/e2e-test-scenario.md (테스트 VM, 인터넷 차단, C:\Symbols 비어 있음)
  @INS-002/S-44 @manual @powershell
  Scenario: 폐쇄망에서 함수 주소 계산을 켜도 설치는 성공한다
    Given 인터넷이 차단되고 C:\Symbols가 비어 있는 VM
    When msiexec /i PurplexAgent-<버전>.msi /qn RUN_OFFSET_EXTRACTION=1을 실행한다
    Then 종료 코드는 0 또는 3010이다
    And 설치는 시작부터 끝까지 5분 안에 끝난다
    And install-setup.log에 "경고: 함수 주소 계산 ("으로 시작하는 줄이 있고 마지막 줄은 "종료 코드 0"이다

  # 위치: docs/e2e-test-scenario.md (테스트 VM)
  @INS-002/S-45 @manual @powershell
  Scenario: 서비스 프로세스가 죽으면 5초 뒤 다시 시작한다
    Given S-39로 설치되어 서비스가 RUNNING인 VM
    When 관리자 권한으로 taskkill /f /im purplex-agent.exe를 실행한다
    Then 15초 안에 sc query PurplexAgent가 다시 RUNNING이다
    And 새 프로세스 ID는 죽기 전과 다르다

  # 위치: docs/e2e-test-scenario.md (테스트 VM)
  @INS-002/S-46 @manual @powershell
  Scenario: 제거하면 서비스·설정 덮어쓰기 파일·예시 규칙이 사라진다
    Given S-39로 설치된 VM
    When msiexec /x PurplexAgent-<버전>.msi /qn /l*v uninstall.log를 실행한다
    Then 종료 코드는 0 또는 3010이다
    And sc query PurplexAgent는 서비스가 없다고 답한다
    And 재부팅 뒤 C:\Program Files\PurpleXAgent가 없다
    And C:\ProgramData\PurpleXAgent\rules\samples\가 없다
    And C:\ProgramData\PurpleXAgent\rules\ldap-rules.json과 .portal-token이 없다(KEEP_DATA 없이 제거하면 데이터를 지우고 토큰은 늘 지움, INS-003 BR-32·BR-33)
```

## 토큰만 바꾸기

```gherkin
Feature: 운영자는 설치한 서버에서 토큰만 바꾼다

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/
  @INS-002/S-47 @unit @csharp
  Scenario: 새 토큰을 저장하고 돌고 있는 서비스를 다시 시작한다
    Given 서비스가 돌고 있는 서버
    When set-token "PORTAL_TOKEN=T"를 실행한다
    Then 토큰 파일만 새로 쓰이고 서비스를 한 번 다시 시작하며 종료 코드는 0이다
    And 출력과 token-change.log에 T가 없다

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/
  @INS-002/S-48 @unit @csharp
  Scenario Outline: 틀린 인수는 아무것도 바꾸지 않는다
    Given 서비스가 돌고 있는 서버
    When set-token <arguments>를 실행한다
    Then 종료 코드는 <code>이고 토큰 파일 쓰기와 다시 시작이 없다
    Examples:
      | arguments            | code |
      | (없음)               | 2    |
      | "TOKEN=T"            | 2    |
      | "PORTAL_TOKEN=T" "x" | 2    |
      | "PORTAL_TOKEN="      | 1    |
      | "PORTAL_TOKEN=a b"   | 1    |

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/
  @INS-002/S-49 @unit @csharp
  Scenario: 멈춰 있는 서비스는 시작하지 않는다
    Given 멈춰 있는 서비스
    When set-token "PORTAL_TOKEN=T"를 실행한다
    Then 토큰은 저장되고 종료 코드는 0이며 다시 시작했다는 줄이 없다

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/
  @INS-002/S-50 @unit @csharp
  Scenario: 다시 시작에 실패하면 종료 코드 3이다
    Given 다시 시작이 실패하는 서버
    When set-token "PORTAL_TOKEN=T"를 실행한다
    Then 종료 코드는 3이고 실패 줄에 T가 없다

  # 위치: tools/tests/Test-InstallBuild.ps1
  @INS-002/S-51 @unit @powershell
  Scenario: MSI의 TOKEN_ONLY는 설치된 같은 패키지에서만 토큰을 바꾼다
    Given install/PurplexAgent.wxs
    When 속성, 실행 조건, Custom Action을 읽는다
    Then TOKEN_ONLY는 Secure이고 Launch 조건 둘이 미설치와 빈 PORTAL_TOKEN을 거부한다
    And RunAgentTokenChange는 HideTarget="yes"로 set-token을 부르고 RunAgentSetup은 이때 돌지 않는다

  # 위치: docs/e2e-test-scenario.md (테스트 VM)
  @INS-002/S-52 @manual @powershell
  Scenario: 설치한 서버에서 MSI로 토큰만 바꾼다
    Given 제품을 설치한 테스트 VM과 설치에 쓴 MSI
    When msiexec /i <MSI> /qn TOKEN_ONLY=1 PORTAL_TOKEN=T /l*v token.log를 실행한다
    Then 종료 코드는 0이고 .portal-token이 바뀌고 서비스가 다시 시작되며 appsettings.override.json은 그대로이고 token.log에 T가 없다
```

## 다시 설치할 때 데이터 지우기

```gherkin
Feature: 다시 설치는 이전 데이터를 남기지 않는다

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/
  @INS-002/S-53 @unit @csharp
  Scenario: 다시 설치할 때는 예시 규칙만 남기고 데이터를 지운다
    Given 규칙, 로그, 인증서와 rules\samples가 있는 데이터 폴더
    When SYSTEM이 clean-data를 실행한다
    Then rules\samples와 clean-data.log만 남는다

  # 위치: tools/tests/Test-InstallBuild.ps1
  @INS-002/S-54 @unit @powershell
  Scenario: Reinstall은 CLEAN_INSTALL을 켜고 clean-data는 setup 앞에서 돈다
    Given 설치 정의 파일
    When CleanAgentData와 Reinstall 단추를 읽는다
    Then CleanAgentData는 RunAgentSetup 앞이고 CLEAN_INSTALL="1"일 때만 돌며 Reinstall이 그 속성을 1로 둔다
```

## 변경 이력

| 날짜 | 변경 | 사유 |
| --- | --- | --- |
| 2026-12-03 | 초안 작성(46개: unit C# 16, feature 7, integration 3, unit PowerShell 10, manual 개발 PC 2, manual VM 8) | spec.md 초안과 같음 |
| 2026-12-07 | INS-005 승인에 따른 변경(시나리오 ID와 수는 그대로): S-27(속성 19개), S-28(`CustomAction` 5개, 두 정의 파일), S-35(허용 목록·개수·금지 요소·이름공간, 제목) | INS-005 10장, 4.4절 |
| 2026-12-03 | INS-003 승인에 따른 변경(시나리오 ID와 수는 그대로): 공통 준비에 가짜 레지스트리·서비스 환경 값, S-01(2~9단계), S-02(`AGENT_PROFILE` 빈 값 행 삭제, 빈 값은 INS-003 S-05), S-11·S-15·S-21(`이전 입력값`·`서비스 환경 값`·`설치 입력값 저장` 단계), S-27(속성 12개), S-28(`After=InstallServices`, 제목), S-31(서비스 제어 둘, 제목), S-32(`RegistryValue` 없음, 제목), S-35(허용 목록·개수), S-38(MSI 표 값), S-43(이전 입력값이 이어짐), S-46(토큰·규칙이 지워짐) | INS-003 10절, spec.md BR-42 |
| 2026-12-07 | INS-005 리뷰 반영(BR-28): `Property` 19→20(`INSTALLFOLDER` 추가), `SetProperty` 10→12 | INS-005 4.1·4.4절 |
| 2026-12-07 | INS-005의 설치 폴더 고정: `Property` 20→18(`INSTALLFOLDER`·`PX_LAST_FOLDER` 제외, S-27·S-35), `SetProperty` 12→10 | 사용자 결정(설치 폴더 선택 화면을 뺌), INS-005 BR-22 |
| 2026-12-14 | 새로 만드는 `ldap-rules.json`의 내용을 `contracts/rules/ldap-install-default.json`(`settings.inputLimits` 기본값 6개 포함)으로 바꿈. 정규화 바이트와 해시는 빈 규칙과 같음 | LDAP-008 승인 |
