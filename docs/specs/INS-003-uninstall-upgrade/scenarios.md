# INS-003 시나리오

이 문서는 `spec.md`의 동작을 Given(준비), When(행동), Then(결과) 형식의 예로 적습니다. 테스트는 이 시나리오를 코드로 옮긴 것입니다.

표기 약속은 다음과 같습니다(`docs/harness-guide.md` 6장, `.claude/skills/tdd/references/`).

- 시나리오마다 첫 줄에 태그를 답니다. 태그는 ID 하나, 검증 수준 하나(`@unit` / `@feature` / `@integration` / `@manual`), 언어(`@csharp` / `@powershell`)입니다.
- When은 하나만 씁니다. Then에는 확인할 수 있는 결과만 씁니다.
- 각 시나리오 위의 `# 위치:` 주석은 테스트를 둘 곳이고, 괄호 안은 준비 방법입니다.
- C# 테스트에는 `[Trait("Scenario", "INS-003/S-NN")]`과 그 위 주석 `// Scenario: INS-003/S-NN <시나리오 설명>`을, PowerShell 테스트에는 `# Scenario: INS-003/S-NN <시나리오 설명>`을 붙입니다.
- `@unit`·`@feature`는 실제 레지스트리, 실제 `C:\ProgramData`, 서비스 관리자, LSASS, Windows 필터 엔진, 커널 객체, 이벤트 로그를 쓰지 않습니다. 경로는 임시 폴더로 바꾸고, 나머지 OS 경계는 가짜로 대체합니다. 시간은 제어 가능한 시계(`TimeProvider`)로 흐르게 합니다.
- `@integration`은 `tools/run-integration-tests.ps1`로만 돕니다. 외부 시스템은 실제 레지스트리(시험용 키, `install.registryTests`), 실제 파일 시스템의 연결 지점(`install.aclTests`), 실제 커널 이벤트 객체(`ldapChannels.objectPrefix`)입니다.
- `@manual`은 사람이 시험합니다. 승인과 같은 변경에서 `docs/e2e-test-scenario.md`에 같은 ID 행을 둡니다. S-41·S-42는 개발 PC에서 설치 없이, S-43~S-51은 테스트 VM(도메인 컨트롤러, 설치 전 스냅샷)에서 실행합니다.
- `Scenario Outline`은 `Examples` 표의 행마다 한 번씩 실행하는 시나리오입니다. `<이름>`처럼 꺾쇠로 쓴 말은 표의 같은 이름 칸 값으로 바뀝니다.

| 수준 | 수 | 시나리오 | 위치 |
| --- | --- | --- | --- |
| `@unit @csharp` | 25 | S-01~S-25 | `purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/` |
| `@feature @csharp` | 6 | S-26~S-31 | `purplex-agent/tests/Purplex.Agent.Service.Tests/Features/UninstallFeature.cs`, `InstallSetupFeature.cs` |
| `@integration @csharp` | 3 | S-32~S-34 | `purplex-agent/tests/Purplex.Agent.Integration.Tests/InstallSetup/` |
| `@unit @powershell` | 6 | S-35~S-40 | `tools/tests/Test-InstallBuild.ps1` |
| `@manual @powershell`(개발 PC, 설치 없음) | 2 | S-41, S-42 | `docs/e2e-test-scenario.md` |
| `@manual @powershell`(테스트 VM) | 9 | S-43~S-51 | `docs/e2e-test-scenario.md` |
| 합계 | 51 | | |

## 공통 준비

- **기본 속성 묶음**: INS-002 시나리오의 묶음과 같되 `AGENT_PROFILE=`(빈 값)입니다. 곧 `SERVER_PORTAL_URL=`, `PROTECTION_MODE=`, `AGENT_PROFILE=`, `AGENT_ID=`, `USE_TLS=`, `GRPC_TLS=`, `TLS_CERT_DIR=`, `RUN_OFFSET_EXTRACTION=0`, `PORTAL_TOKEN=`입니다.
- **가짜 레지스트리**: 이름=값 표 하나입니다. 읽기·쓰기·지우기를 기록하고, 시나리오가 "읽기 실패"를 정할 수 있습니다.
- **가짜 경로**: 데이터 폴더(`<데이터>`)와 설치 폴더(`<설치>`)를 임시 폴더로 바꿉니다. 설치 폴더의 LDAP DLL 경로는 `<설치>\purplex-ldap.dll`입니다.
- **가짜 OS 경계(정리 명령)**: 서비스 상태(멈춤·돌고 있음·없음·읽기 실패), 빼기 신호(열림·없음, 켠 횟수 기록), LSASS 모듈 목록(시각마다 정한 목록, 읽기 실패 코드), 필터 "모두 지우기"(정해진 `filters-removed` 결과 또는 RPC-005 오류), 이벤트 로그 원본(있음·없음·실패), 프로세스 계정(`S-1-5-18` 또는 다른 SID)을 시나리오가 정합니다.
- **토큰 T**: `tok-INS003-xyz`입니다. 출력 검사는 이 글자가 어디에도 없는지 봅니다.
- **패키지 정의 읽기**: INS-002와 같이 `install/PurplexAgent.wxs`를 XML로 읽고 이름공간을 뺀 이름으로 요소를 찾습니다. WiX를 실행하지 않습니다.

## 1. 이전 입력값 합치기와 저장 (Core)

이 절은 `setup`이 속성·레지스트리·기본값 중 어느 값을 쓰는지, 무엇을 저장하는지 확인합니다. 근거는 BR-38~BR-44입니다.

```gherkin
Feature: setup은 속성을 주지 않은 설치 옵션에 이전 입력값을 쓴다

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (순수 로직, 가짜 레지스트리)
  @INS-003/S-01 @unit @csharp
  Scenario Outline: 값은 속성, 레지스트리, 기본값 순서로 정해진다
    Given 가짜 레지스트리에 <name>=<registry>가 있다
    And 기본 속성 묶음에서 <name>=<property>로 바꾼 인수
    When 인수를 해석하고 이전 입력값과 합친다
    Then <name>의 합친 값은 <merged>이고 출처는 <source>다
    Examples:
      | name              | property           | registry           | merged             | source     |
      | SERVER_PORTAL_URL | https://p2.example | https://p1.example | https://p2.example | 속성       |
      | SERVER_PORTAL_URL | (빈 글자)          | https://p1.example | https://p1.example | 레지스트리 |
      | SERVER_PORTAL_URL | (빈 글자)          | (없음)             | 주지 않음          | 기본값     |
      | PROTECTION_MODE   | (빈 글자)          | Ldap               | Ldap               | 레지스트리 |
      | AGENT_PROFILE     | (빈 글자)          | Dev                | Dev                | 레지스트리 |
      | AGENT_PROFILE     | (빈 글자)          | (없음)             | Production         | 기본값     |
      | AGENT_PROFILE     | Local              | Dev                | Local              | 속성       |
      | TLS_CERT_DIR      | (빈 글자)          | D:\certs           | D:\certs           | 레지스트리 |

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (순수 로직, 가짜 레지스트리)
  @INS-003/S-02 @unit @csharp
  Scenario: 함수 주소 계산 여부와 토큰은 레지스트리에서 읽지도 저장하지도 않는다
    Given 가짜 레지스트리에 RUN_OFFSET_EXTRACTION=1과 PORTAL_TOKEN=tok-INS003-xyz가 있다
    And 기본 속성 묶음에서 PORTAL_TOKEN=tok-INS003-xyz로 바꾼 인수
    When 인수를 해석하고 이전 입력값과 합친 뒤 저장 계획을 만든다
    Then 함수 주소 계산은 하지 않는 것으로 정해진다
    And 저장 계획의 이름은 BR-38의 7개 안에만 있고 RUN_OFFSET_EXTRACTION과 PORTAL_TOKEN이 없다
    And 어떤 줄에도 tok-INS003-xyz가 없다

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (순수 로직, 가짜 레지스트리)
  @INS-003/S-03 @unit @csharp
  Scenario: 허용 밖의 레지스트리 값은 쓰지 않고 경고한 뒤 기본값으로 간다
    Given 가짜 레지스트리에 PROTECTION_MODE=ldpa와 SERVER_PORTAL_URL=https://p1.example이 있다
    And 기본 속성 묶음
    When 인수를 해석하고 이전 입력값과 합친다
    Then 줄 "경고: 이전 입력값 (PROTECTION_MODE 값이 올바르지 않아 쓰지 않습니다)"가 있다
    And PROTECTION_MODE의 합친 값은 주지 않음이다
    And 줄 "완료: 이전 입력값 (가져온 값 1개: SERVER_PORTAL_URL)"이 있다
    And 속성 검증 오류는 없고 종료 코드 1이 아니다

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (순수 로직, 가짜 레지스트리)
  @INS-003/S-04 @unit @csharp
  Scenario: 레지스트리를 읽지 못해도 속성과 기본값으로 설치를 계속한다
    Given 가짜 레지스트리 읽기가 UnauthorizedAccessException으로 실패한다
    And 기본 속성 묶음에서 PROTECTION_MODE=Rpc로 바꾼 인수
    When setup 단계를 끝까지 실행한다
    Then 데이터 폴더 줄 바로 뒤에 "경고: 이전 입력값 (UnauthorizedAccessException)"이 있다
    And PROTECTION_MODE는 Rpc, AGENT_PROFILE은 Production이다
    And 종료 코드는 0이다

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (순수 로직)
  @INS-003/S-05 @unit @csharp
  Scenario: 빈 AGENT_PROFILE 속성은 더는 거부하지 않는다
    Given 비어 있는 가짜 레지스트리
    And 기본 속성 묶음(AGENT_PROFILE 빈 값)
    When 인수를 해석하고 검증한다
    Then 오류 줄이 없다
    And AGENT_PROFILE의 합친 값은 Production이다
    And 줄 "완료: 이전 입력값 (가져온 값 0개)"가 있다

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (순수 로직, 가짜 레지스트리)
  @INS-003/S-06 @unit @csharp
  Scenario: 저장은 표준 표기로 쓰고 기본값에서 온 이름은 지우며 다른 이름은 건드리지 않는다
    Given 가짜 레지스트리에 AGENT_ID=dc01, OTHER=keep이 있다
    And 기본 속성 묶음에서 PROTECTION_MODE=ldap, USE_TLS=true, GRPC_TLS=False, AGENT_ID=dc02로 바꾼 인수
    When setup 단계를 끝까지 실행한다
    Then 가짜 레지스트리의 값은 PROTECTION_MODE=Ldap, USE_TLS=1, GRPC_TLS=0, AGENT_ID=dc02, OTHER=keep이다
    And SERVER_PORTAL_URL, AGENT_PROFILE, TLS_CERT_DIR 값은 없다
    And 줄 "완료: 설치 입력값 저장"이 있다
```

## 2. `setup` 단계 표와 서비스 환경 값 (Core)

이 절은 `setup`에 새로 생긴 두 단계의 순서와 실패 처리를 확인합니다. 근거는 BR-45~BR-48입니다.

```gherkin
Feature: setup은 서비스 환경 값을 필수 단계로 쓰고 입력값 저장은 경고로 다룬다

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (가짜 포트)
  @INS-003/S-07 @unit @csharp
  Scenario Outline: 단계는 BR-48 순서이고 서비스 환경 값이 실패하면 종료 코드 3으로 멈춘다
    Given 서비스 환경 값 쓰기가 <env>
    And 기본 속성 묶음에서 RUN_OFFSET_EXTRACTION=1로 바꾼 인수
    When setup 단계를 끝까지 실행한다
    Then 단계 줄의 이름 순서는 <steps>다
    And 종료 코드는 <code>이고 마지막 줄은 "종료 코드 <code>"다
    Examples:
      | env                                 | steps                                                                                                                                       | code |
      | 성공한다                            | 데이터 폴더, 이전 입력값, 설정 덮어쓰기 파일, 포털 토큰, 빈 규칙 파일, 인증서 폴더, 서비스 환경 값, 설치 입력값 저장, 심볼 캐시 폴더, 함수 주소 계산 | 0    |
      | IOException("키 없음")으로 실패한다 | 데이터 폴더, 이전 입력값, 설정 덮어쓰기 파일, 포털 토큰, 빈 규칙 파일, 인증서 폴더, 서비스 환경 값                                           | 3    |

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (가짜 포트)
  @INS-003/S-08 @unit @csharp
  Scenario: 설치 입력값 저장이 실패해도 경고만 남기고 종료 코드 0이다
    Given 가짜 레지스트리 쓰기가 UnauthorizedAccessException으로 실패한다
    And 기본 속성 묶음
    When setup 단계를 끝까지 실행한다
    Then 줄 "경고: 설치 입력값 저장 (UnauthorizedAccessException)"이 있다
    And 그 뒤에 심볼 캐시 폴더 줄이 있다
    And 종료 코드는 0이다

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (가짜 포트)
  @INS-003/S-09 @unit @csharp
  Scenario Outline: 서비스 환경 값은 합친 프로필 하나만 담는다
    Given 가짜 레지스트리에 AGENT_PROFILE=<registry>가 있다
    And 기본 속성 묶음에서 AGENT_PROFILE=<property>로 바꾼 인수
    When setup 단계를 끝까지 실행한다
    Then 서비스 환경 값으로 쓴 다중 문자열은 항목 하나 "PURPLEX_PROFILE=<expected>"다
    Examples:
      | property  | registry | expected   |
      | (빈 글자) | Dev      | Dev        |
      | (빈 글자) | (없음)   | Production |
      | local     | Dev      | Local      |
```

## 3. `uninstall` 명령의 모양과 `KEEP_DATA` (Core)

이 절은 정리 명령이 받는 인수와 `KEEP_DATA`를 읽는 규칙을 확인합니다. 근거는 BR-11·BR-12·BR-17입니다.

```gherkin
Feature: uninstall은 정해진 세 모양만 받는다

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (순수 로직)
  @INS-003/S-10 @unit @csharp
  Scenario Outline: 인수 모양이 틀리면 사용 오류다
    Given 프로세스 계정이 S-1-5-18이다
    When "uninstall <args>"를 해석한다
    Then 결과는 <result>다
    Examples:
      | args                            | result                                                                  |
      | prepare                         | prepare                                                                 |
      | cancel                          | cancel                                                                  |
      | cleanup KEEP_DATA=              | cleanup, KEEP_DATA 값은 빈 글자                                         |
      | cleanup KEEP_DATA=a=b           | cleanup, KEEP_DATA 값은 "a=b"                                           |
      | (인수 없음)                     | 표준 오류 "사용 오류: uninstall 인수가 올바르지 않습니다", 종료 코드 2 |
      | Prepare                         | 표준 오류 "사용 오류: uninstall 인수가 올바르지 않습니다", 종료 코드 2 |
      | prepare extra                   | 표준 오류 "사용 오류: uninstall 인수가 올바르지 않습니다", 종료 코드 2 |
      | cleanup                         | 표준 오류 "사용 오류: uninstall 인수가 올바르지 않습니다", 종료 코드 2 |
      | cleanup KEEP=1                  | 표준 오류 "사용 오류: uninstall 인수가 올바르지 않습니다", 종료 코드 2 |
      | cleanup KEEP_DATA=1 KEEP_DATA=0 | 표준 오류 "사용 오류: uninstall 인수가 올바르지 않습니다", 종료 코드 2 |

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (순수 로직)
  @INS-003/S-11 @unit @csharp
  Scenario Outline: KEEP_DATA 값은 지움과 남김으로 읽고 모르는 값은 남김이다
    When KEEP_DATA=<value>를 읽는다
    Then 뜻은 <meaning>이다
    And 경고 줄은 <warning>이다
    Examples:
      | value     | meaning | warning                                                          |
      | (빈 글자) | 지움    | 없음                                                             |
      | 0         | 지움    | 없음                                                             |
      | 1         | 남김    | 없음                                                             |
      | yes       | 남김    | "경고: KEEP_DATA (값 'yes'을(를) 알 수 없어 데이터를 남깁니다)" |
```

## 4. 정리 명령의 단계 (Core)

이 절은 `uninstall cleanup`의 단계별 판단을 가짜 OS 경계로 확인합니다. 근거는 BR-14~BR-37입니다.

```gherkin
Feature: 정리 명령은 정해진 순서로 끝까지 정리하고 결과를 줄로 남긴다

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (가짜 OS 경계)
  @INS-003/S-12 @unit @csharp
  Scenario Outline: 단계는 여덟 개 순서대로 돌고 경고가 있으면 종료 코드 1이다
    Given 모든 가짜 경계가 성공하고 <change>
    When KEEP_DATA= 로 정리 명령을 실행한다
    Then 단계 이름 순서는 서비스 멈춤 확인, 제거 표시 파일, LDAP DLL 빼기, Windows 필터 지우기, 포털 토큰 지우기, 데이터 정리, 설치 입력값 지우기, 이벤트 로그 원본 지우기다
    And 종료 코드는 <code>다
    Examples:
      | change           | code |
      | 표시 파일이 있다 | 0    |
      | 표시 파일이 없다 | 1    |

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (가짜 서비스 상태, 제어 가능한 시계)
  @INS-003/S-13 @unit @csharp
  Scenario: 서비스가 30초 안에 멈추지 않으면 데이터 정리만 건너뛴다
    Given 서비스 상태가 계속 "돌고 있음"이다
    When KEEP_DATA= 로 정리 명령을 실행하고 시계가 30초 흐른다
    Then 줄 "경고: 서비스 멈춤 확인 (30초 안에 멈추지 않았습니다)"와 "경고: 데이터 정리 (서비스가 멈추지 않아 건너뜁니다)"가 있다
    And 빼기 신호를 켰고 필터 지우기를 불렀고 토큰 파일이 지워졌다
    And <데이터>\rules가 그대로 있다

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (가짜 신호·모듈 목록, 제어 가능한 시계)
  @INS-003/S-14 @unit @csharp
  Scenario Outline: LDAP DLL 빼기 결과 줄은 상황마다 정해져 있다
    Given 빼기 신호는 <signal>이고 LSASS 모듈 목록은 <modules>다
    When LDAP DLL 빼기 단계를 실행한다
    Then 줄은 "<line>"이다
    And 빼기 신호를 켠 횟수는 <set>이다
    Examples:
      | signal       | modules                                              | line                                                                     | set |
      | 열림         | 처음부터 <설치>\purplex-ldap.dll 없음                 | 완료: LDAP DLL 빼기 (LSASS에 DLL이 없습니다)                              | 1   |
      | 없음         | 처음부터 <설치>\purplex-ldap.dll 없음                 | 완료: LDAP DLL 빼기 (LSASS에 DLL이 없습니다)                              | 0   |
      | 열림         | 있다가 5초 뒤 사라짐                                  | 완료: LDAP DLL 빼기                                                      | 1   |
      | 열림         | 대문자 경로 <설치>\PURPLEX-LDAP.DLL이 5초 뒤 사라짐   | 완료: LDAP DLL 빼기                                                      | 1   |
      | 열림         | 30초가 지나도 있음                                    | 경고: LDAP DLL 빼기 (30초 안에 빠지지 않았습니다. 재부팅하면 사라집니다)   | 1   |
      | 없음(오류 2) | 있음                                                  | 경고: LDAP DLL 빼기 (빼기 신호를 열지 못했습니다: 오류 0x00000002)         | 0   |
      | 열림         | 읽기 실패(오류 5)                                     | 경고: LDAP DLL 빼기 (LSASS 모듈 목록을 읽지 못했습니다: 오류 0x00000005)   | 1   |

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (가짜 모듈 목록, 제어 가능한 시계)
  @INS-003/S-15 @unit @csharp
  Scenario: DLL 빼기는 500밀리초마다 확인하고 30초에서 기다리기를 멈춘다
    Given 빼기 신호가 열리고 LSASS 모듈 목록에 <설치>\purplex-ldap.dll이 계속 있다
    When LDAP DLL 빼기 단계를 실행하고 시계를 500밀리초씩 흘린다
    Then 모듈 목록을 읽은 시각은 0, 500, 1000, ..., 30000밀리초다
    And 30000밀리초 뒤에 단계가 끝나고 신호는 새로 만들지 않고 열기만 했다

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (가짜 필터 엔진)
  @INS-003/S-16 @unit @csharp
  Scenario Outline: 필터 지우기는 모두 지우기 결과를 그대로 싣고 실패해도 다음 단계로 간다
    Given 필터 "모두 지우기"가 <result>
    When KEEP_DATA= 로 정리 명령을 실행한다
    Then 줄 "<line>"이 있다
    And 그 뒤에 포털 토큰 지우기 줄이 있다
    Examples:
      | result                                                                   | line                                                                                                            |
      | filters-removed: decision=3 audit=3 sublayer=yes provider=yes를 돌려준다 | 완료: Windows 필터 지우기 (filters-removed: decision=3 audit=3 sublayer=yes provider=yes)                       |
      | filters-removed: decision=0 audit=0 sublayer=no provider=no를 돌려준다   | 완료: Windows 필터 지우기 (filters-removed: decision=0 audit=0 sublayer=no provider=no)                         |
      | 공급자 지우기에서 오류 0x80320009로 실패한다                             | 경고: Windows 필터 지우기 (Windows 필터 엔진 오류: 공급자 지우기 (오류 0x80320009))                              |
      | 접근 거부 0x00000005로 실패한다                                          | 경고: Windows 필터 지우기 (Windows 필터 엔진을 쓸 권한이 없습니다. 관리자 권한으로 실행하세요 (오류 0x00000005)) |

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (임시 폴더)
  @INS-003/S-17 @unit @csharp
  Scenario: 기본 데이터 정리는 파일이 든 인증서 폴더와 제거 기록만 남긴다
    Given <데이터>에 rules\ldap-rules.json, logs\a.log, sent-logs\b.log, ldap-queue\segment-00000001.wal, certs\client.crt, mycerts\collector-ca.crt, emptycerts\, install-setup.log, uninstall-pending.flag가 있다
    And 가짜 레지스트리에 TLS_CERT_DIR=<데이터>\mycerts가 있다
    When KEEP_DATA= 로 정리 명령을 실행한다
    Then <데이터>에 남은 것은 certs\client.crt, mycerts\collector-ca.crt, uninstall.log뿐이다
    And 줄 "남김: certs"와 "남김: mycerts"가 있다
    And 데이터 정리 줄은 "완료: 데이터 정리 (지운 항목 <n>개)"이고 <n>은 지운 파일과 폴더의 수다
    # 같은 ID의 추가 사례(BR-33·BR-35): TLS_CERT_DIR이 데이터 폴더 자체이거나 상위 폴더이거나 값에 ~가 있으면
    # 아무것도 지우지 않고 경고 줄 "경고: 데이터 정리 (...)" 하나만 쓴다. 형제 폴더는 계속 정리한다.
    # 설치 입력값 읽기에 실패해도 아무것도 지우지 않고 "경고: 데이터 정리 (<예외 형식 이름>)"를 쓴다.

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (임시 폴더)
  @INS-003/S-18 @unit @csharp
  Scenario: KEEP_DATA=1이면 제거 표시 파일만 지우고 나머지를 남긴다
    Given S-17과 같은 <데이터>와 .portal-token
    When KEEP_DATA=1로 정리 명령을 실행한다
    Then .portal-token과 uninstall-pending.flag가 없다
    And rules, logs, sent-logs, ldap-queue, certs, install-setup.log가 그대로 있다
    And 줄 "완료: 데이터 정리 (KEEP_DATA=1이라 제거 표시 파일만 지웁니다)"가 있다

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (가짜 폴더 상태)
  @INS-003/S-19 @unit @csharp
  Scenario Outline: 데이터 폴더와 안쪽 연결 지점은 따라가지 않는다
    Given <state>
    When KEEP_DATA= 로 정리 명령을 실행한다
    Then 데이터 정리 줄은 "<line>"이다
    And <result>
    Examples:
      | state                                                | line                                                              | result                                           |
      | 데이터 폴더가 없다                                   | 완료: 데이터 정리 (데이터 폴더가 없습니다)                        | uninstall.log를 쓰지 않는다                      |
      | 데이터 폴더가 연결 지점이다                          | 경고: 데이터 정리 (연결 지점입니다)                               | 아무것도 지우지 않고 uninstall.log를 쓰지 않는다 |
      | 데이터 폴더의 소유자가 Users다                       | 경고: 데이터 정리 (소유자가 SYSTEM이나 Administrators가 아닙니다) | 아무것도 지우지 않고 uninstall.log를 쓰지 않는다 |
      | <데이터>\logs가 다른 폴더 X를 가리키는 연결 지점이다 | 완료: 데이터 정리 (지운 항목 <n>개)                               | 연결 지점은 지워지고 X 안의 파일은 그대로다      |

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (가짜 지우기 실패)
  @INS-003/S-20 @unit @csharp
  Scenario: 지우지 못한 항목은 상대 경로와 예외 형식으로 적고 계속한다
    Given <데이터>\logs\a.log를 지우면 IOException이 난다
    And <데이터>\rules\ldap-rules.json은 읽기 전용·숨김 특성이다
    When KEEP_DATA= 로 정리 명령을 실행한다
    Then 줄 "지우지 못함: logs\a.log (IOException)"과 "경고: 데이터 정리 (지우지 못한 항목 1개)"가 있다
    And rules\ldap-rules.json은 지워졌다
    And 설치 입력값 지우기와 이벤트 로그 원본 지우기 줄이 그 뒤에 있다

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (임시 폴더)
  @INS-003/S-21 @unit @csharp
  Scenario Outline: 포털 토큰은 KEEP_DATA와 관계없이 지운다
    Given <token>
    When KEEP_DATA=<keep>로 정리 명령을 실행한다
    Then 줄 "<line>"이 있고 .portal-token이 없다
    Examples:
      | token                               | keep | line                                     |
      | 숨김·읽기 전용 .portal-token이 있다 | 1    | 완료: 포털 토큰 지우기                   |
      | 숨김·읽기 전용 .portal-token이 있다 | 0    | 완료: 포털 토큰 지우기                   |
      | .portal-token이 없다                | 0    | 완료: 포털 토큰 지우기 (파일이 없습니다) |

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (가짜 레지스트리)
  @INS-003/S-22 @unit @csharp
  Scenario Outline: 설치 입력값은 지움일 때만 지운다
    Given 가짜 레지스트리에 SERVER_PORTAL_URL=https://p1.example이 있다
    When KEEP_DATA=<keep>로 정리 명령을 실행한다
    Then 줄 "<line>"이 있다
    And 가짜 레지스트리의 Settings 키는 <state>
    Examples:
      | keep      | line                                                | state    |
      | (빈 글자) | 완료: 설치 입력값 지우기                            | 없다     |
      | 1         | 완료: 설치 입력값 지우기 (KEEP_DATA=1이라 남깁니다) | 그대로다 |

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (가짜 이벤트 로그)
  @INS-003/S-23 @unit @csharp
  Scenario Outline: 이벤트 로그 원본은 늘 지우고 실패하면 경고한다
    Given 원본 PurplexAgent가 <state>
    When KEEP_DATA=1로 정리 명령을 실행한다
    Then 줄 "<line>"이 있다
    Examples:
      | state                            | line                                              |
      | 있다                             | 완료: 이벤트 로그 원본 지우기                     |
      | 없다                             | 완료: 이벤트 로그 원본 지우기                     |
      | 지울 때 SecurityException이 난다 | 경고: 이벤트 로그 원본 지우기 (SecurityException) |

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (가짜 파일 상태)
  @INS-003/S-24 @unit @csharp
  Scenario Outline: 제거 표시는 보통 파일일 때만 "제거 중"이다
    Given <데이터>\uninstall-pending.flag가 <state>
    When "제거 중" 입력을 판단한다
    Then 결과는 <result>다
    Examples:
      | state                        | result    |
      | 0바이트 보통 파일이다        | 제거 중   |
      | 내용이 있는 보통 파일이다    | 제거 중   |
      | 없다                         | 제거 아님 |
      | 같은 이름의 폴더다           | 제거 아님 |
      | 연결 지점이다                | 제거 아님 |
      | 확인할 때 IOException이 난다 | 제거 아님 |

  # 위치: purplex-agent/tests/Purplex.Agent.Core.Tests/InstallSetup/ (임시 폴더, 가짜 경계)
  @INS-003/S-25 @unit @csharp
  Scenario: 제거 기록은 마지막 줄이 종료 코드이고 토큰 값이 없으며 못 써도 종료 코드는 그대로다
    Given <데이터>\.portal-token의 내용이 tok-INS003-xyz이고 필터 지우기가 실패한다
    And uninstall.log 쓰기가 IOException으로 실패한다
    When KEEP_DATA= 로 정리 명령을 실행한다
    Then 표준 출력의 마지막 줄은 "종료 코드 1"이다
    And 표준 출력 어디에도 tok-INS003-xyz가 없다
    And 종료 코드는 1이다
```

## 5. 명령 전체와 서비스 연결 (Service feature)

이 절은 실제 Core와 어댑터를 조립하고 OS 경계만 바꿔서 명령과 서비스 동작을 확인합니다. 근거는 BR-5~BR-13, BR-39~BR-48입니다.

```gherkin
Feature: 제거 표시 파일이 서비스의 종료 메시지와 정리 명령을 잇는다

  # 위치: purplex-agent/tests/Purplex.Agent.Service.Tests/Features/UninstallFeature.cs (임시 데이터 폴더, 가짜 포털 세션)
  @INS-003/S-26 @feature @csharp
  Scenario Outline: 서비스가 멈출 때 표시 파일이 있으면 unregister를 보낸다
    Given 포털에 연결된 서비스 모드 에이전트와 <state>
    When 서비스를 멈춘다
    Then 가짜 포털 세션이 받은 종료 메시지는 <message>다
    And 빼기 신호를 켜지 않았고 필터 지우기를 부르지 않았다
    Examples:
      | state                                  | message                         |
      | <데이터>\uninstall-pending.flag가 있다 | unregister 하나                 |
      | 표시 파일이 없다                       | 종료 heartbeat(status off) 하나 |

  # 위치: purplex-agent/tests/Purplex.Agent.Service.Tests/Features/UninstallFeature.cs (임시 데이터 폴더)
  @INS-003/S-27 @feature @csharp
  Scenario: 서비스가 시작할 때 남은 표시 파일을 지우고 경고를 남긴다
    Given <데이터>\uninstall-pending.flag가 있다
    When 서비스 모드 에이전트를 시작한다
    Then 표시 파일이 없다
    And 경고 로그 "남아 있던 제거 표시 파일을 지웠습니다 (제거가 끝나지 않은 것으로 봅니다)"가 있다

  # 위치: purplex-agent/tests/Purplex.Agent.Service.Tests/Features/UninstallFeature.cs (임시 데이터 폴더, 가짜 계정)
  @INS-003/S-28 @feature @csharp
  Scenario Outline: prepare와 cancel은 표시 파일을 만들고 지우며 SYSTEM이 아니면 아무것도 하지 않는다
    Given 프로세스 계정이 <sid>이고 <before>
    When "purplex-agent uninstall <command>"를 실행한다
    Then 표준 출력 또는 표준 오류는 "<line>"이다
    And 종료 코드는 <code>이고 표시 파일은 <after>
    Examples:
      | sid          | before           | command            | line                                              | code | after |
      | S-1-5-18     | 표시 파일이 없다 | prepare            | 완료: 제거 표시 파일                              | 0    | 있다  |
      | S-1-5-18     | 표시 파일이 있다 | cancel             | 완료: 제거 표시 파일 지우기                       | 0    | 없다  |
      | S-1-5-18     | 표시 파일이 없다 | cancel             | 완료: 제거 표시 파일 지우기                       | 0    | 없다  |
      | S-1-5-32-544 | 표시 파일이 없다 | prepare            | 사용 오류: uninstall은 설치 프로그램만 실행합니다 | 2    | 없다  |
      | S-1-5-32-544 | 표시 파일이 있다 | cleanup KEEP_DATA= | 사용 오류: uninstall은 설치 프로그램만 실행합니다 | 2    | 있다  |

  # 위치: purplex-agent/tests/Purplex.Agent.Service.Tests/Features/UninstallFeature.cs (임시 데이터 폴더, 가짜 OS 경계)
  @INS-003/S-29 @feature @csharp
  Scenario: 정리 명령은 필터 지우기가 실패해도 끝까지 가고 제거 기록을 남긴다
    Given 계정 S-1-5-18, 표시 파일과 토큰 파일과 rules\가 있고 certs\가 없는 <데이터>
    And 서비스는 멈춰 있고 LSASS에 DLL이 없으며 필터 지우기는 오류 0x80320009로 실패한다
    When "purplex-agent uninstall cleanup KEEP_DATA="를 실행한다
    Then 종료 코드는 1이다
    And <데이터>\uninstall.log의 단계 줄은 BR-14 순서의 여덟 단계이고 마지막 줄이 "종료 코드 1"이다
    And <데이터>에는 uninstall.log만 남는다

  # 위치: purplex-agent/tests/Purplex.Agent.Service.Tests/Features/InstallSetupFeature.cs (임시 폴더, 가짜 레지스트리·서비스 키)
  @INS-003/S-30 @feature @csharp
  Scenario: 업그레이드처럼 속성 없이 setup을 돌려도 이전 설정이 이어진다
    Given 가짜 레지스트리에 SERVER_PORTAL_URL=https://p1.example, PROTECTION_MODE=Ldap, AGENT_PROFILE=Dev가 있다
    When 기본 속성 묶음에서 PROTECTION_MODE=Both로 바꾼 인수로 setup을 실행한다
    Then <설치>\appsettings.override.json을 설정 겹쳐 읽기로 읽으면 ServerPortalUrl은 https://p1.example, ProtectionMode는 Both다
    And 서비스 환경 값은 "PURPLEX_PROFILE=Dev"다
    And 가짜 레지스트리는 SERVER_PORTAL_URL=https://p1.example, PROTECTION_MODE=Both, AGENT_PROFILE=Dev다
    And 종료 코드는 0이다

  # 위치: purplex-agent/tests/Purplex.Agent.Service.Tests/Features/UninstallFeature.cs (콘솔 대체)
  @INS-003/S-31 @feature @csharp
  Scenario: 도움말에 uninstall이 없고 다른 명령의 해석은 그대로다
    Given 실행 파일의 명령 해석과 도움말
    When --help를 실행한다
    Then 도움말 글자에 "uninstall"이 없다
    And validate, injection, filters, filters remove, status, offsets, setup의 해석 결과는 INS-002 때와 같다
```

## 6. 실제 OS와의 연동 (integration)

이 절은 가짜로 바꾼 OS 경계가 실제로도 그렇게 움직이는지 하나씩 확인합니다. 실제 `HKLM`, 실제 `C:\ProgramData`, LSASS는 쓰지 않습니다.

```gherkin
Feature: 레지스트리·파일 시스템·커널 이벤트 어댑터가 실제 Windows에서 정한 대로 동작한다

  # 위치: purplex-agent/tests/Purplex.Agent.Integration.Tests/InstallSetup/ (설정 값 install.registryTests, 시험용 키 HKCU\Software\PurplexAgentTests\<새 GUID>)
  @INS-003/S-32 @integration @csharp
  Scenario: 입력값 저장·읽기·지우기가 실제 레지스트리에서 왕복한다
    Given 시험용 키를 가리키는 레지스트리 어댑터
    When PROTECTION_MODE=Both, AGENT_PROFILE=Dev를 쓰고 AGENT_ID를 지운 뒤 다시 읽고 키를 지운다
    Then 읽은 값은 PROTECTION_MODE=Both, AGENT_PROFILE=Dev이고 종류는 REG_SZ다
    And 키를 지운 뒤 시험용 키가 없다

  # 위치: purplex-agent/tests/Purplex.Agent.Integration.Tests/InstallSetup/ (설정 값 install.aclTests, 임시 폴더)
  @INS-003/S-33 @integration @csharp
  Scenario: 데이터 정리는 실제 정션을 따라가지 않고 숨김·읽기 전용 파일도 지운다
    Given 임시 데이터 폴더 안의 logs가 다른 임시 폴더 X를 가리키는 정션이고, 숨김·읽기 전용 파일 a.json이 있다
    When KEEP_DATA= 의 데이터 정리를 실행한다
    Then 정션과 a.json이 없다
    And X 안의 파일은 그대로다

  # 위치: purplex-agent/tests/Purplex.Agent.Integration.Tests/InstallSetup/ (설정 값 ldapChannels.objectPrefix)
  @INS-003/S-34 @integration @csharp
  Scenario: 빼기 신호는 열기만 하고 없으면 오류 2를 돌려준다
    Given 접두어로 만든 시험용 이름의 수동 리셋 이벤트(꺼짐)와, 만들지 않은 다른 이름
    When 두 이름으로 신호 열기·켜기를 부른다
    Then 만든 이름의 이벤트는 켜져 있다
    And 만들지 않은 이름은 오류 0x00000002를 돌려주고 그 이름의 객체가 새로 생기지 않는다
```

## 7. 패키지 정의 (PowerShell)

이 절은 `install/PurplexAgent.wxs`를 읽어 spec.md 4.3·4.4절 값을 확인합니다. 근거는 BR-3, BR-29, BR-45, BR-46, BR-49, BR-54입니다.

```gherkin
Feature: 패키지 정의는 제거 정리를 진짜 제거에서만 부르고 결과를 무시한다

  # 위치: tools/tests/Test-InstallBuild.ps1 (wxs 읽기)
  @INS-003/S-35 @unit @powershell
  Scenario: 속성은 19개이고 AGENT_PROFILE에 값이 없으며 KEEP_DATA가 Secure다
    Given install/PurplexAgent.wxs
    When Property 요소를 읽는다
    Then Id 목록은 설치 속성 9개, KEEP_DATA, REBOOT, MSIRESTARTMANAGERCONTROL, PX_LAST_PORTAL_URL, PX_LAST_PROFILE, PX_LAST_AGENT_ID, PX_LAST_PORTAL_TLS, PX_LAST_GRPC_TLS, PX_LAST_CERT_DIR다(INS-005 4.1절)
    And AGENT_PROFILE과 KEEP_DATA에는 Value가 없고 Secure="yes"다
    And RUN_OFFSET_EXTRACTION은 Value="0", PORTAL_TOKEN은 Hidden="yes" 그대로다

  # 위치: tools/tests/Test-InstallBuild.ps1 (wxs 읽기)
  @INS-003/S-36 @unit @powershell
  Scenario: 제거 Custom Action 셋은 SYSTEM으로 돌고 결과를 무시한다
    Given install/PurplexAgent.wxs와 install/PurplexAgentScreens.wxs
    When CustomAction 요소를 읽는다
    Then 5개이고(PxStartOldRemoval은 INS-005 S-09) RunAgentSetup은 INS-002 4.3절 값 그대로다
    And MarkAgentRemoval은 Execute="deferred", ExeCommand는 글자 uninstall prepare다
    And UnmarkAgentRemoval은 Execute="rollback", ExeCommand는 글자 uninstall cancel이다
    And RunAgentCleanup은 Execute="deferred", ExeCommand를 XML로 읽은 글자는 uninstall cleanup "KEEP_DATA=[KEEP_DATA]"다
    And 세 요소 모두 FileRef="AgentExe", Impersonate="no", Return="ignore"이고 HideTarget이 없다

  # 위치: tools/tests/Test-InstallBuild.ps1 (wxs 읽기)
  @INS-003/S-37 @unit @powershell
  Scenario: 제거 Custom Action은 업그레이드가 아닌 제거에서만 정해진 자리에 돈다
    Given install/PurplexAgent.wxs
    When InstallExecuteSequence의 Custom 요소를 읽는다
    Then UnmarkAgentRemoval은 Before="MarkAgentRemoval", MarkAgentRemoval은 Before="StopServices", RunAgentCleanup은 Before="RemoveFiles"다
    And 세 요소의 Condition을 XML로 읽은 글자는 모두 REMOVE~="ALL" AND NOT UPGRADINGPRODUCTCODE다

  # 위치: tools/tests/Test-InstallBuild.ps1 (wxs 읽기)
  @INS-003/S-38 @unit @powershell
  Scenario: setup은 서비스 등록 뒤에 돌고 MSI는 서비스 환경 값을 쓰지 않는다
    Given install/PurplexAgent.wxs
    When RunAgentSetup의 Custom 요소와 RegistryValue 요소를 읽는다
    Then RunAgentSetup은 After="InstallServices"이고 Condition을 XML로 읽은 글자는 NOT REMOVE~="ALL" AND NOT TOKEN_ONLY="1"이다
    And RegistryValue 요소가 없다

  # 위치: tools/tests/Test-InstallBuild.ps1 (wxs 읽기)
  @INS-003/S-39 @unit @powershell
  Scenario: 서비스 제어는 기다리지 않는 시작과 기다리는 멈춤 둘이다
    Given install/PurplexAgent.wxs
    When ServiceControl 요소를 읽는다
    Then 2개다
    And AgentServiceStart는 Name="PurplexAgent", Start="install", Wait="no"이고 Stop·Remove가 없다
    And AgentServiceStop은 Name="PurplexAgent", Stop="both", Remove="uninstall", Wait="yes"이고 Start가 없다
    And 둘 다 File Id="AgentExe"가 든 Component 안에 있다

  # 위치: tools/tests/Test-InstallBuild.ps1 (wxs·wixproj 읽기)
  @INS-003/S-40 @unit @powershell
  Scenario: 패키지는 새 허용 목록 그대로이고 금지 요소가 없으며 새 패키지는 UI 확장 하나다
    Given install/PurplexAgent.wxs, install/PurplexAgentScreens.wxs와 install/PurplexAgent.wixproj
    When 모든 요소·속성과 프로젝트 파일을 읽는다
    Then 허용 목록(INS-001 4.5절 + INS-002 4.4절 + INS-003 4.4절 + INS-005 4.4절) 밖의 요소·속성이 없다
    And Binary, RegistryKey, RegistryValue, ScheduleReboot, ForceReboot, Environment 요소가 없다
    And 이름공간은 WiX 기본과 ui(http://wixtoolset.org/schemas/v4/wxs/ui) 둘뿐이고, wixproj의 PackageReference는 WixToolset.UI.wixext 5.0.2 하나다
```

## 8. 실제 MSI 만들기 (개발 PC, 설치 없음)

이 절은 개발 PC에서 실제 WiX로 MSI를 만들고, 설치하지 않은 채 표를 읽어 확인합니다. 표 읽기는 INS-001 2장의 읽기 전용 열기를 씁니다.

```gherkin
Feature: 실제 WiX가 새 Custom Action과 서비스 제어를 받아들인다

  # 위치: docs/e2e-test-scenario.md (개발 PC 또는 quality-gate, 설치 없음)
  @INS-003/S-41 @manual @powershell
  Scenario: 실행기로 만든 MSI가 WiX 오류 없이 나온다
    Given 구현이 반영된 작업 트리
    When 저장소 밖의 폴더에서 전체 경로로 build-msi.cmd를 실행한다
    Then 종료 코드는 0이고 WiX 출력에 오류(error)가 없다
    And INS-002 S-37에 적은 경고 말고 새로 생긴 경고가 있으면 그 목록을 결과에 적는다

  # 위치: docs/e2e-test-scenario.md (개발 PC 또는 quality-gate, 읽기 전용 COM, 설치 없음)
  @INS-003/S-42 @manual @powershell
  Scenario Outline: 만든 MSI의 표를 읽기 전용으로 확인한다
    Given S-41로 만든 install\bin\Release\PurplexAgent-<버전>.msi
    When 읽기 전용으로 열어 <target>을 읽는다
    Then <expected>
    Examples:
      | target                                | expected                                                                                                                                                 |
      | CustomAction 표                       | MarkAgentRemoval·RunAgentCleanup의 Type=3154, UnmarkAgentRemoval의 Type=3410, RunAgentSetup의 Type=11282, 넷 모두 Source=AgentExe                        |
      | InstallExecuteSequence 표             | 순서 번호가 UnmarkAgentRemoval < MarkAgentRemoval < StopServices < RunAgentCleanup < RemoveFiles이고 InstallServices < RunAgentSetup < StartServices다 |
      | InstallExecuteSequence 표의 Condition | 제거 Custom Action 셋은 REMOVE~="ALL" AND NOT UPGRADINGPRODUCTCODE다                                                                                     |
      | ServiceControl 표                     | 2행. AgentServiceStart는 Event=1·Wait=0, AgentServiceStop은 Event=162·Wait=1이다                                                                        |
      | Registry 표                           | 키 SYSTEM\CurrentControlSet\Services\PurplexAgent의 행이 없다                                                                                            |
      | Property 표                           | AGENT_PROFILE 행이 없고 RUN_OFFSET_EXTRACTION=0이다                                                                                                      |
      | Property 표의 SecureCustomProperties  | 설치 속성 9개와 KEEP_DATA가 모두 있다                                                                                                                    |
```

## 9. 테스트 VM 시험

이 절은 사람이 테스트 VM(도메인 컨트롤러, 설치 전 스냅샷)에서 실제로 제거·업그레이드·복구해 확인합니다. 개발 PC에서는 하지 않습니다. 포털이 받은 메시지는 시험용 포털의 수신 기록으로 확인합니다.

```gherkin
Feature: 운영자는 제거 한 번으로 보호와 흔적을 정리하고, 업그레이드는 보호를 끊지 않는다

  # 위치: docs/e2e-test-scenario.md (테스트 VM, Both 모드, LDAP 보호가 돌고 우리 필터가 있는 상태)
  @INS-003/S-43 @manual @powershell
  Scenario: 기본 제거는 DLL을 빼고 필터·토큰·데이터·레지스트리·원본을 지우며 unregister를 보낸다
    Given PROTECTION_MODE=Both, SERVER_PORTAL_URL=<시험 포털>, PORTAL_TOKEN=<시험 토큰>으로 설치되어 lsass.exe에 purplex-ldap.dll이 있고 부록 B.3 필터가 걸린 VM
    And certs\client.crt를 넣어 두었다
    When 관리자 권한으로 msiexec /x PurplexAgent-<버전>.msi /qn /l*v uninstall.log를 실행한다
    Then 종료 코드는 0 또는 3010이고 VM이 재부팅되지 않는다
    And 시험용 포털이 이 에이전트의 unregister를 받았고 종료 heartbeat는 받지 않았다
    And 제거가 끝난 직후 lsass.exe의 모듈 목록에 purplex-ldap.dll이 없다
    And Windows 필터 도구(netsh wfp show filters 등)에서 우리 공급자의 필터·하위 계층·공급자가 보이지 않는다
    And C:\ProgramData\PurpleXAgent에는 certs\client.crt와 uninstall.log만 있고 uninstall.log의 마지막 줄은 "종료 코드 0"이다
    And HKLM\Software\PurpleXAgent 키와 Application 로그의 원본 PurplexAgent 등록이 없다
    And sc query PurplexAgent는 서비스가 없다고 답한다
    And uninstall.log(MSI 기록)와 C:\ProgramData\PurpleXAgent\uninstall.log 어디에도 <시험 토큰>이 없다

  # 위치: docs/e2e-test-scenario.md (테스트 VM)
  @INS-003/S-44 @manual @powershell
  Scenario: KEEP_DATA=1로 제거하면 데이터와 입력값이 남고 다시 설치할 때 이어진다
    Given S-43과 같이 설치되어 운영자 규칙을 넣은 VM
    When msiexec /x PurplexAgent-<버전>.msi /qn KEEP_DATA=1을 실행한 뒤 msiexec /i PurplexAgent-<버전>.msi /qn을 속성 없이 실행한다
    Then 제거 뒤 rules\ldap-rules.json, logs\, certs\, HKLM\Software\PurpleXAgent\Settings가 남아 있고 .portal-token은 없다
    And 다시 설치한 뒤 appsettings.override.json의 ServerPortalUrl과 ProtectionMode가 처음 설치 값이다
    And install-setup.log에 "완료: 이전 입력값 (가져온 값 2개: SERVER_PORTAL_URL, PROTECTION_MODE)"와 "경고: 포털 토큰 (속성이 비어 있어 기존 파일을 그대로 둡니다)"가 있다

  # 위치: docs/e2e-test-scenario.md (테스트 VM, LDAP 보호가 돌고 우리 필터가 있는 상태)
  @INS-003/S-45 @manual @powershell
  Scenario: 속성 없이 업그레이드해도 설정이 이어지고 DLL·필터·데이터가 그대로다
    Given S-43과 같이 AGENT_PROFILE=Dev로 설치된 VM과, version.props만 올려 만든 새 MSI(작업 트리에서 임시로 만들고 커밋하지 않음)
    When msiexec /i <새 MSI> /qn /l*v upgrade.log를 속성 없이 실행한다
    Then 종료 코드는 0 또는 3010이고 VM이 재부팅되지 않으며 upgrade.log에 오류 1072·1923이 없다
    And lsass.exe에 업그레이드 전의 purplex-ldap.dll이 그대로 있다
    And 시험용 포털은 종료 heartbeat와 새 register를 받았고 unregister는 받지 않았다
    And 우리 필터 수, rules\ldap-rules.json의 바이트, .portal-token의 해시가 업그레이드 전과 같다
    And appsettings.override.json의 ServerPortalUrl·ProtectionMode와 서비스 키의 Environment 값 PURPLEX_PROFILE=Dev가 처음 설치 값이다
    And C:\ProgramData\PurpleXAgent\uninstall.log가 없다

  # 위치: docs/e2e-test-scenario.md (테스트 VM)
  @INS-003/S-46 @manual @powershell
  Scenario: 복구는 이전 입력값과 토큰을 그대로 둔다
    Given S-43과 같이 설치된 VM에서 .portal-token의 해시를 기록했다
    When msiexec /fa PurplexAgent-<버전>.msi /qn을 실행한다
    Then .portal-token의 해시와 appsettings.override.json의 키·값이 복구 전과 같다
    And 서비스가 RUNNING이고 lsass.exe에 purplex-ldap.dll이 있다

  # 위치: docs/e2e-test-scenario.md (테스트 VM)
  @INS-003/S-47 @manual @powershell
  Scenario: 서비스를 먼저 멈춰 둔 채 제거해도 정리는 그대로 일어난다
    Given S-43과 같이 설치된 VM에서 sc stop PurplexAgent로 서비스를 멈췄다
    When msiexec /x PurplexAgent-<버전>.msi /qn을 실행한다
    Then 시험용 포털은 제거 때 아무 메시지도 받지 않았다
    And C:\ProgramData\PurpleXAgent\uninstall.log에 "완료: 서비스 멈춤 확인", "완료: 제거 표시 파일", "완료: LDAP DLL 빼기"가 있다
    And lsass.exe에 purplex-ldap.dll이 없다

  # 위치: docs/e2e-test-scenario.md (테스트 VM, Rpc 모드)
  @INS-003/S-48 @manual @powershell
  Scenario: Rpc 모드를 제거하면 필터는 곧바로 사라지고 RPC DLL 때문에 3010으로 끝난다
    Given PROTECTION_MODE=Rpc로 설치되어 RPC 서비스 프로세스에 purplex-rpc.dll이 있고 부록 B.3 필터가 걸린 VM
    When msiexec /x PurplexAgent-<버전>.msi /qn을 실행한다
    Then 종료 코드는 3010이다
    And 우리 공급자의 필터가 없다
    And 재부팅 전 C:\Program Files\PurpleXAgent\purplex-rpc.dll이 남아 있고, 재부팅 뒤 C:\Program Files\PurpleXAgent가 없다

  # 위치: docs/e2e-test-scenario.md (테스트 VM)
  @INS-003/S-49 @manual @powershell
  Scenario: 정리의 한 단계가 실패해도 제거는 끝난다
    Given S-43과 같이 설치된 VM에서 다른 관리자 창이 C:\ProgramData\PurpleXAgent\logs 안의 파일 하나를 공유 없이 열어 둔다
    When msiexec /x PurplexAgent-<버전>.msi /qn을 실행한다
    Then 종료 코드는 0 또는 3010이고 프로그램 목록에 Purplex Agent가 없다
    And C:\ProgramData\PurpleXAgent\uninstall.log에 "지우지 못함: logs\"로 시작하는 줄과 "경고: 데이터 정리 (지우지 못한 항목 1개)"가 있고 마지막 줄은 "종료 코드 1"이다

  # 위치: docs/e2e-test-scenario.md (테스트 VM, Sysinternals PsSuspend)
  @INS-003/S-50 @manual @powershell
  Scenario: 서비스가 30초 안에 멈추지 않을 때 MSI가 어떻게 끝나는지 기록한다
    Given S-43과 같이 설치된 VM에서 pssuspend로 purplex-agent.exe 프로세스를 일시 정지했다
    When msiexec /x PurplexAgent-<버전>.msi /qn /l*v slow.log를 실행한다
    Then 종료 코드와 slow.log의 StopServices 부분(오류 1921 여부)을 결과에 적는다
    And 제거가 실패로 끝나면 구현자는 멈추고 spec.md 3.13절을 고친다

  # 위치: docs/e2e-test-scenario.md (테스트 VM, 바탕 화면)
  # 기대값 변경 이력(2026-12-07): INS-005가 설치 화면을 더해 이 시나리오는 INS-005 S-13으로 대체됩니다. 시나리오 ID는 지우지 않습니다. 아래는 바뀌기 전의 내용입니다.
  @INS-003/S-51 @manual @powershell
  Scenario: MSI 파일을 두 번 눌러 설치하면 입력 화면 없이 이전 입력값으로 설치된다 (INS-005 S-13으로 대체)
    Given S-44의 KEEP_DATA=1 제거 뒤로 HKLM\Software\PurpleXAgent\Settings가 남은 VM
    When 탐색기에서 PurplexAgent-<버전>.msi를 두 번 눌러 설치한다
    Then 진행 표시 말고 입력을 받는 화면이 나오지 않는다
    And 설치가 끝난 뒤 appsettings.override.json의 ServerPortalUrl이 처음 설치 값이고 서비스가 RUNNING이다
```

## 변경 이력

| 날짜 | 변경 | 사유 |
| --- | --- | --- |
| 2026-12-03 | 초안 작성(51개: unit C# 25, feature 6, integration 3, unit PowerShell 6, manual 개발 PC 2, manual VM 9) | spec.md 초안과 같음 |
| 2026-12-07 | INS-005 승인에 따른 변경(시나리오 ID와 수는 그대로): S-35(속성 19개, 제목), S-36(`CustomAction` 5개), S-40(허용 목록·금지 요소·이름공간·`PackageReference`, 제목), S-51은 INS-005 S-13으로 대체 표시 | INS-005 10장, 4.4절 |
| 2026-12-07 | INS-005 리뷰 반영(BR-28): `Property` 19→20(`INSTALLFOLDER` 추가), `SetProperty` 10→12 | INS-005 4.1·4.4절 |
| 2026-12-07 | INS-005의 설치 폴더 고정: `Property` 20→18(S-35, 제목), `SetProperty` 12→10 | 사용자 결정(설치 폴더 선택 화면을 뺌), INS-005 BR-22 |
