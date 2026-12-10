# INS-001 시나리오

이 문서는 `spec.md`의 동작을 Given(준비), When(행동), Then(결과) 형식의 예로 적습니다. 테스트는 이 시나리오를 코드로 옮긴 것입니다.

표기 약속은 다음과 같습니다(`docs/harness-guide.md` 6장, `.claude/skills/tdd/references/`).

- 시나리오마다 첫 줄에 태그를 답니다. 태그는 ID 하나, 검증 수준 하나(`@unit` / `@feature` / `@contract` / `@manual`), 언어(`@powershell`)입니다.
- When은 하나만 씁니다. Then에는 확인할 수 있는 결과만 씁니다.
- 각 시나리오 위의 `# 위치:` 주석은 테스트를 둘 곳입니다. 주석의 괄호 안은 테스트를 준비하는 방법입니다.
- PowerShell 테스트에는 `# Scenario: INS-001/S-NN <시나리오 설명>`이라고 표시합니다.
- `@unit`은 실제 WiX(MSI를 만드는 도구)와 설치 없이 수 초 안에 끝납니다. 가짜 단계, 임시 폴더, 파일 내용 읽기만 씁니다.
- `@manual`은 사람이 직접 시험하는 시나리오입니다. 승인과 같은 변경에서 `docs/e2e-test-scenario.md`에 같은 ID 행을 둡니다. S-28~S-32와 S-42는 개발 PC에서 설치 없이 사람 또는 quality-gate가 실행합니다. S-33~S-35는 테스트 VM에서 사람이 실행합니다.
- `Scenario Outline`은 `Examples` 표의 행마다 한 번씩 실행하는 시나리오입니다. 블록 안의 `<code>`처럼 꺾쇠로 쓴 말은 그 표의 같은 이름 칸 값으로 바뀝니다.
- 다만 `<버전>`은 `version.props`의 제품 버전입니다. `Msi`와 `WixProject`는 `Get-BuildPaths`가 돌려주는 경로입니다(spec 4.1절). `<Msi 경로>`는 `Msi` 값을 뜻합니다.

아래 표는 시나리오를 검증 수준과 테스트 위치에 따라 나눈 것입니다.

| 수준 | 수 | 시나리오 | 위치 |
| --- | --- | --- | --- |
| `@unit @powershell` | 31 | S-01~S-22, S-36~S-41, S-43~S-45 | `tools/tests/Test-InstallBuild.ps1` |
| `@unit @powershell` | 3 | S-23~S-25 | `tools/tests/Test-CheckCleanroom.ps1` |
| `@unit @powershell` | 2 | S-26, S-27 | `tools/tests/Test-RunGates.ps1` |
| `@manual @powershell` (개발 PC, 설치 없음) | 6 | S-28~S-32, S-42 | `docs/e2e-test-scenario.md` |
| `@manual @powershell` (테스트 VM) | 3 | S-33~S-35 | `docs/e2e-test-scenario.md` |
| 합계 | 45 | | |

## 공통 준비

여러 시나리오가 함께 쓰는 준비 방법입니다. `# 위치:` 주석의 괄호에 이 이름이 나옵니다.

- **가짜 저장소**(S-01~S-04, S-39, S-43~S-45): 이름에 공백이 있는 임시 폴더에 실제 `build-msi.cmd`를 복사하고, 그 아래 `install\build.ps1`에 가짜 스크립트를 둡니다. 가짜 스크립트는 받은 `$args`를 한 줄에 하나씩 기록 파일에 쓰고, 줄 `fake-build-ran`을 출력한 뒤, 정해진 코드로 끝납니다. 저장소에는 `version.props`(버전 `9.8.7`)를 두고, 가짜 스크립트는 따로 말하지 않으면 `install\bin\Release\PurplexAgent-9.8.7.msi`도 만듭니다.
- **7단계 대체**(S-09~S-16): 실제 `install\build.ps1`을 점(.)으로 불러온 뒤 아래처럼 함수를 대체합니다. 실행은 `Invoke-Build`입니다.
  - `Get-BuildPaths`가 임시 폴더의 `Msi`·`WixProject`를 돌려주게 합니다.
  - `Invoke-Tool`을 호출을 기록하는 가짜 WiX 빌드로 대체합니다.
  - 1~5단계 함수(`Invoke-NativeTargetBuild`, `Invoke-AgentPublish`, `Invoke-PublishCollect`)는 0을 돌려주게 합니다(spec 4.1절).
- **패키지 정의 읽기**(S-17~S-22, S-36, S-37): `install/PurplexAgent.wixproj`와 `install/PurplexAgent.wxs`, `install/PurplexAgentScreens.wxs`(INS-005)를 XML로 읽고, 요소는 이름공간을 뺀 이름으로 찾습니다. WiX를 실행하지 않습니다.
- **표 확인**(S-30): spec 2장의 읽기 전용 COM 열기를 씁니다. 표가 있는지는 `` SELECT `Name` FROM `_Tables` ``로 봅니다. 없는 표를 바로 조회하면 오류가 나기 때문입니다.

## 1. 실행기 build-msi.cmd

이 절은 `build-msi.cmd`가 어느 폴더에서 불려도 빌드 스크립트를 실행하고, 인수와 종료 코드를 그대로 전달하는지 확인합니다. S-05의 "0x7F보다 큰 바이트가 없다"는 파일이 ASCII만 쓴다는 뜻입니다.

```gherkin
Feature: 운영자는 어느 폴더에서든 명령 하나로 빌드 스크립트를 실행한다

  # 위치: tools/tests/Test-InstallBuild.ps1 (가짜 저장소)
  @INS-001/S-01 @unit @powershell
  Scenario: 공백이 있는 경로의 실행기를 다른 폴더에서 부른다
    Given 이름에 공백이 있는 가짜 저장소와, 그 밖의 다른 현재 폴더
    When 전체 경로로 build-msi.cmd를 실행한다
    Then 가짜 저장소의 install\build.ps1이 한 번 실행된다
    And 종료 코드는 0이다
    And 출력에 "fake-build-ran"이 있다

  # 위치: tools/tests/Test-InstallBuild.ps1 (가짜 저장소)
  @INS-001/S-02 @unit @powershell
  Scenario Outline: 인수를 순서와 따옴표 묶음 그대로 넘긴다
    Given 가짜 저장소
    When build-msi.cmd를 인수 <args>로 실행한다
    Then 가짜 스크립트가 받은 값은 <received>다
    Examples:
      | args            | received              |
      | (없음)          | (없음)                |
      | -DryRun         | "-DryRun"             |
      | -Label "a b" -X | "-Label", "a b", "-X" |

  # 위치: tools/tests/Test-InstallBuild.ps1 (가짜 저장소)
  @INS-001/S-03 @unit @powershell
  Scenario Outline: 빌드 스크립트의 종료 코드를 그대로 돌려준다
    Given 종료 코드 <code>로 끝나는 가짜 스크립트
    When build-msi.cmd를 실행한다
    Then 종료 코드는 <code>다
    Examples:
      | code |
      | 0    |
      | 1    |
      | 7    |

  # 위치: tools/tests/Test-InstallBuild.ps1 (가짜 저장소에서 install\build.ps1을 뺌)
  @INS-001/S-04 @unit @powershell
  Scenario: 빌드 스크립트가 없으면 실패로 끝난다
    Given install\build.ps1이 없는 가짜 저장소
    When build-msi.cmd를 실행한다
    Then 종료 코드는 0이 아니다

  # 위치: tools/tests/Test-InstallBuild.ps1 (파일 바이트 읽기)
  @INS-001/S-05 @unit @powershell
  Scenario: 실행기 파일은 ASCII·CRLF이고 빌드 스크립트를 실행한다
    Given 저장소 최상위 build-msi.cmd의 바이트
    When 내용을 검사한다
    Then 0x7F보다 큰 바이트가 없다
    And 모든 LF 앞에 CR이 있고 CR 뒤에는 항상 LF가 있다
    And 내용에 "powershell -NoProfile -ExecutionPolicy Bypass -File"과 "install\build.ps1"이 있다

  # 위치: tools/tests/Test-InstallBuild.ps1 (실제 실행기 + 실제 build.ps1, 자식 프로세스)
  @INS-001/S-06 @unit @powershell
  Scenario: 실행기로 부른 DryRun이 실제 스크립트까지 닿는다
    Given 저장소의 build-msi.cmd와 install\build.ps1
    When build-msi.cmd -DryRun을 실행한다
    Then 종료 코드는 0이다
    And 단계 줄은 차례로 "[1/8] purplex-rules 빌드", "[2/8] purplex-ldap 빌드", "[3/8] purplex-rpc 빌드", "[4/8] 에이전트 게시", "[5/8] 설치 파일 모으기", "[6/8] 코드 서명: 건너뜀 (서명 인수 없음)", "[7/8] MSI 생성", "[8/8] MSI 서명: 건너뜀 (서명 인수 없음)"이다

  # 위치: tools/tests/Test-InstallBuild.ps1 (실제 실행기 + 실제 build.ps1, 자식 프로세스)
  @INS-001/S-07 @unit @powershell
  Scenario: 모르는 인수는 빌드 없이 실패한다
    Given 저장소의 build-msi.cmd와 install\build.ps1
    When build-msi.cmd -NoSuchOption을 실행한다
    Then 종료 코드는 0이 아니다
    And 출력에 "[1/8]"이 없다

  # 위치: tools/tests/Test-InstallBuild.ps1 (가짜 저장소, 자식 프로세스 환경에 ERRORLEVEL=0)
  @INS-001/S-39 @unit @powershell
  Scenario: 환경 변수 ERRORLEVEL이 있어도 실제 종료 코드를 돌려준다
    Given 종료 코드 7로 끝나는 가짜 스크립트
    And 환경 변수 ERRORLEVEL의 값이 0이다
    When build-msi.cmd를 실행한다
    Then 종료 코드는 7이다

  # 위치: tools/tests/Test-InstallBuild.ps1 (가짜 저장소)
  @INS-001/S-43 @unit @powershell
  Scenario: 성공하면 시작 안내와 MSI 경로를 알린다
    Given MSI 파일을 만들어 두고 0으로 끝나는 가짜 스크립트
    When build-msi.cmd를 실행한다
    Then 출력은 차례로 "=== Building Purplex Agent MSI ===", "fake-build-ran", "[SUCCESS] MSI created:", MSI 전체 경로다

  # 위치: tools/tests/Test-InstallBuild.ps1 (가짜 저장소)
  @INS-001/S-44 @unit @powershell
  Scenario: 성공했는데 MSI가 없으면 실패한다
    Given MSI를 만들지 않고 0으로 끝나는 가짜 스크립트
    When build-msi.cmd를 실행한다
    Then 종료 코드는 1이다
    And 출력에 "[ERROR] Build completed, but the expected MSI was not found:"가 있다

  # 위치: tools/tests/Test-InstallBuild.ps1 (가짜 저장소)
  @INS-001/S-45 @unit @powershell
  Scenario: DryRun은 MSI를 확인하지 않는다
    Given MSI를 만들지 않고 0으로 끝나는 가짜 스크립트
    When build-msi.cmd -DryRun을 실행한다
    Then 종료 코드는 0이다
    And 출력에 "[SUCCESS]"가 없다
```

## 2. build.ps1 7단계

이 절은 7단계가 이전 MSI를 지우고 WiX 빌드를 한 뒤 새 MSI를 확인하는지, 그리고 이번 빌드가 만든 MSI가 없으면 성공으로 끝나지 않는지 확인합니다. 내용이 "OLD"와 "NEW"인 파일은 이전 MSI와 새 MSI를 구분하려고 쓰는 가짜 파일입니다. S-13처럼 `build.ps1` 전체의 종료 코드(1)와 실패 줄에 적는 단계 종료 코드(3)는 다를 수 있습니다.

```gherkin
Feature: 빌드 스크립트는 이번 빌드가 만든 MSI가 있을 때만 성공한다

  # 위치: tools/tests/Test-InstallBuild.ps1 (실제 Get-BuildSteps 읽기)
  @INS-001/S-08 @unit @powershell
  Scenario: 8단계 구조를 유지하고 6·8단계만 건너뛴다
    Given install\build.ps1을 점으로 불러온 상태
    When Get-BuildSteps로 단계 목록을 읽는다
    Then 이름은 차례로 "purplex-rules 빌드", "purplex-ldap 빌드", "purplex-rpc 빌드", "에이전트 게시", "설치 파일 모으기", "코드 서명", "MSI 생성", "MSI 서명"이다
    And Skip이 참인 단계는 "코드 서명"과 "MSI 서명" 둘뿐이다

  # 위치: tools/tests/Test-InstallBuild.ps1 (7단계 대체)
  @INS-001/S-09 @unit @powershell
  Scenario: 이전 MSI를 지운 뒤 WiX 빌드를 하고 새 MSI를 확인한다
    Given 내용이 "OLD"인 이전 MSI
    And 호출될 때 Msi 경로의 존재 여부를 기록하고 내용이 "NEW"인 MSI를 쓴 뒤 0을 돌려주는 가짜 WiX 빌드
    When 빌드를 실행한다
    Then 종료 코드는 0이다
    And 가짜 WiX 빌드가 호출된 시점에 Msi 경로에 파일이 없었다
    And Msi 경로의 내용은 "NEW"다

  # 위치: tools/tests/Test-InstallBuild.ps1 (7단계 대체)
  @INS-001/S-10 @unit @powershell
  Scenario: 첫 빌드에는 지울 MSI가 없어도 통과한다
    Given Msi 경로의 폴더가 아직 없다
    And 폴더를 만들어 MSI를 쓰고 0을 돌려주는 가짜 WiX 빌드
    When 빌드를 실행한다
    Then 종료 코드는 0이다
    And 출력에 "이전 MSI를 지울 수 없습니다"가 없다

  # 위치: tools/tests/Test-InstallBuild.ps1 (7단계 대체)
  @INS-001/S-11 @unit @powershell
  Scenario: WiX 빌드는 증분 없이 정해진 명령으로 한 번 실행한다
    Given MSI를 쓰고 0을 돌려주며 호출 인수를 기록하는 가짜 WiX 빌드
    When 빌드를 실행한다
    Then 가짜 WiX 빌드는 한 번 호출된다
    And FilePath는 "dotnet"이다
    And Arguments는 차례로 "build", WixProject 경로, "-c", "Release", "--no-incremental"이다

  # 위치: tools/tests/Test-InstallBuild.ps1 (7단계 대체)
  @INS-001/S-12 @unit @powershell
  Scenario: WiX 빌드가 성공을 말해도 새 MSI가 없으면 실패한다
    Given 내용이 "OLD"인 이전 MSI
    And 아무 파일도 쓰지 않고 0을 돌려주는 가짜 WiX 빌드
    When 빌드를 실행한다
    Then 종료 코드는 1이다
    And "MSI가 만들어지지 않았습니다: <Msi 경로>"를 쓴다
    And "단계 실패: MSI 생성 (종료 코드 1)"을 쓴다
    And "빌드 완료"로 시작하는 줄을 쓰지 않는다
    And Msi 경로에 파일이 없다

  # 위치: tools/tests/Test-InstallBuild.ps1 (7단계 대체)
  @INS-001/S-13 @unit @powershell
  Scenario Outline: WiX 빌드가 실패하면 파일이 있어도 실패한다
    Given 내용이 "OLD"인 이전 MSI
    And <written> 3을 돌려주는 가짜 WiX 빌드
    When 빌드를 실행한다
    Then 종료 코드는 1이다
    And "단계 실패: MSI 생성 (종료 코드 3)"을 쓴다
    And "[8/8]"로 시작하는 줄과 "빌드 완료"로 시작하는 줄을 쓰지 않는다
    And "MSI가 만들어지지 않았습니다"를 쓰지 않는다
    Examples:
      | written               |
      | 아무 파일도 쓰지 않고 |
      | MSI 파일을 쓰고       |

  # 위치: tools/tests/Test-InstallBuild.ps1 (7단계 대체, 이전 MSI를 FileShare None으로 열어 둠)
  @INS-001/S-14 @unit @powershell
  Scenario: 이전 MSI를 지울 수 없으면 WiX 빌드를 하지 않는다
    Given 다른 핸들이 공유 없이 열어 둔 이전 MSI
    When 빌드를 실행한다
    Then 종료 코드는 1이다
    And "이전 MSI를 지울 수 없습니다: <Msi 경로> ("로 시작하는 줄을 쓴다
    And "단계 실패: MSI 생성 (종료 코드 1)"을 쓴다
    And 가짜 WiX 빌드는 호출되지 않는다

  # 위치: tools/tests/Test-InstallBuild.ps1 (7단계 대체, -DryRun)
  @INS-001/S-15 @unit @powershell
  Scenario: DryRun은 이전 MSI를 건드리지 않는다
    Given 내용이 "OLD"인 이전 MSI
    When 빌드를 -DryRun으로 실행한다
    Then 종료 코드는 0이다
    And "[7/8] MSI 생성"을 쓴다
    And Msi 경로의 내용은 그대로 "OLD"다
    And 가짜 WiX 빌드는 호출되지 않는다
    And "빌드 완료"로 시작하는 줄을 쓰지 않는다

  # 위치: tools/tests/Test-InstallBuild.ps1 (7단계 대체)
  @INS-001/S-16 @unit @powershell
  Scenario: 성공하면 끝 줄에 MSI 경로와 건너뛴 단계 수를 쓴다
    Given 파일 이름이 "PurplexAgent-9.8.7.msi"인 Msi 경로
    And MSI를 쓰고 0을 돌려주는 가짜 WiX 빌드
    When 빌드를 실행한다
    Then 종료 코드는 0이다
    And 마지막 줄은 "빌드 완료: install/bin/Release/<Msi 파일 이름> (건너뛴 단계 2개)"다
```

## 3. 패키지 정의

이 절은 WiX를 실행하지 않고 `.wixproj`와 `.wxs`를 읽어, 패키지 구성이 스펙에 정한 값과 같은지 확인합니다. S-21은 5단계가 모으는 파일과 패키지의 파일 목록이 같은지 보고, S-40과 S-41은 제품 버전을 `version.props` 한 곳에서 올바른 형식으로 읽는지 봅니다.

```gherkin
Feature: 패키지 정의 파일만 읽어도 MSI의 구성을 확인할 수 있다

  # 위치: tools/tests/Test-InstallBuild.ps1 (패키지 정의 읽기)
  @INS-001/S-17 @unit @powershell
  Scenario: WiX 프로젝트는 SDK 판과 플랫폼을 고정한다
    Given install/PurplexAgent.wixproj
    When XML로 읽는다
    Then Project의 Sdk는 "WixToolset.Sdk/5.0.2"다
    And InstallerPlatform 값은 "x64"다
    And PackageReference는 하나이고 Include="WixToolset.UI.wixext", Version="5.0.2"다(INS-005 4.3절)
    And HarvestDirectory, SuppressValidation 요소가 없다
    And Get-BuildPaths의 Msi는 저장소 기준 "install\bin\Release\PurplexAgent-<버전>.msi"로 끝나고 WixProject는 "install\PurplexAgent.wixproj"로 끝난다

  # 위치: tools/tests/Test-InstallBuild.ps1 (패키지 정의 읽기)
  @INS-001/S-18 @unit @powershell
  Scenario Outline: Package 요소의 값이 정해진 값과 같다
    Given install/PurplexAgent.wxs
    When Package 요소의 속성 "<attribute>"를 읽는다
    Then 값은 "<value>"다
    Examples:
      | attribute    | value                                |
      | Name         | Purplex Agent                        |
      | Manufacturer | Purplex                              |
      | Version      | $(var.ProductVersion)                |
      | UpgradeCode  | 176BF79E-2964-4F88-B701-31F5E140411D |
      | Scope        | perMachine                           |
      | Language     | 1033                                 |
      | Codepage     | 1252                                 |

  # 위치: tools/tests/Test-InstallBuild.ps1 (패키지 정의 읽기)
  @INS-001/S-19 @unit @powershell
  Scenario: 설치 폴더, 미디어, 업그레이드, 재부팅 억제가 정의되어 있다
    Given install/PurplexAgent.wxs
    When XML로 읽는다
    Then Id가 "ProgramFiles64Folder"인 StandardDirectory 아래에 Id "INSTALLFOLDER", Name "PurpleXAgent"인 Directory가 있다
    And MediaTemplate의 EmbedCab은 "yes"다
    And MajorUpgrade의 AllowSameVersionUpgrades는 "yes"이고 DowngradeErrorMessage는 "A newer version of Purplex Agent is already installed."다
    And MajorUpgrade에 Schedule 속성이 없다(기본값이 설치 시작 전 제거이며 BR-21을 따른다)
    And Id "REBOOT", Value "ReallySuppress"인 Property가 있다
    And Package의 Name, Manufacturer와 DowngradeErrorMessage에 0x7F보다 큰 문자가 없다

  # 위치: tools/tests/Test-InstallBuild.ps1 (패키지 정의 읽기)
  @INS-001/S-20 @unit @powershell
  Scenario: 설치 파일은 명시 목록이다
    Given install/PurplexAgent.wxs
    When File 요소를 모두 읽는다
    Then 설치 폴더의 Source는 정확히 "publish\purplex-agent.exe", "publish\appsettings.json", "publish\appsettings.Local.json", "publish\appsettings.Dev.json", "publish\appsettings.Production.json", "publish\purplex-rules.dll", "publish\purplex-ldap.dll", "publish\purplex-rpc.dll", "publish\symsrv.dll", "publish\dbghelp.dll", "publish\THIRD-PARTY-NOTICES.txt"의 11개(설치 폴더)와 "publish\samples\<이름>"의 19개(예시 규칙, INS-002 BR-46)를 합친 30개다
    And 어느 Source에도 "*"와 "?"가 없다
    And Files 요소가 없다

  # 위치: tools/tests/Test-InstallBuild.ps1 (Get-BuildPaths를 임시 폴더로, Get-PeImportNames를 빈 목록으로 대체하고 실제 Invoke-PublishCollect 실행)
  @INS-001/S-21 @unit @powershell
  Scenario: 5단계가 모으는 파일과 패키지의 파일 목록이 같다
    Given 임시 폴더에 5단계 원본 파일이 모두 있다
    When 설치 파일 모으기를 실행한다
    Then 종료 코드는 0이다
    And 임시 Publish 폴더의 파일 경로 집합(설치 폴더 11개 + samples\<이름> 19개)은 install/PurplexAgent.wxs의 File Source 경로 집합과 같다

  # 위치: tools/tests/Test-InstallBuild.ps1 (패키지 정의 읽기)
  @INS-001/S-22 @unit @powershell
  Scenario: 패키지에 금지 요소와 UI 밖의 확장 이름공간이 없다 (INS-005 승인으로 설치 화면 금지를 뺌)
    Given install/PurplexAgent.wxs와 install/PurplexAgentScreens.wxs
    When XML로 읽는다
    Then Binary, RegistryKey, RegistryValue, ScheduleReboot, ForceReboot, Environment 요소가 없다
    And 이름공간 선언은 "http://wixtoolset.org/schemas/v4/wxs"와 ui="http://wixtoolset.org/schemas/v4/wxs/ui"뿐이다

  # 위치: tools/tests/Test-InstallBuild.ps1 (패키지 정의 읽기)
  @INS-001/S-36 @unit @powershell
  Scenario: 패키지 정의의 요소와 속성은 허용 목록 그대로다
    Given install/PurplexAgent.wxs와 install/PurplexAgentScreens.wxs
    When 모든 요소와 그 속성을 읽는다
    Then 요소 이름과 속성 이름은 허용 목록(spec 4.5절 + INS-002 4.4절 + INS-003 4.4절 + INS-005 4.4절) 밖의 것이 없다
    And StandardDirectory의 Id는 "ProgramFiles64Folder", "CommonAppDataFolder", 자식 없는 "System64Folder"다
    And Feature의 Level은 "1"이고 ComponentGroup "AgentFiles"의 Directory는 "INSTALLFOLDER"다
    And 요소별 개수와 값은 INS-002 4.4절 표와 INS-003 4.4절, INS-005 4.4절의 변경을 따른다(Property 19개, CustomAction 8개, SetProperty 10개, Dialog 4개, StandardDirectory 3개, Directory 4개, Component 30개 등)

  # 위치: tools/tests/Test-InstallBuild.ps1 (패키지 정의 읽기)
  @INS-001/S-37 @unit @powershell
  Scenario: WiX 프로젝트의 속성은 정해진 셋뿐이다
    Given install/PurplexAgent.wixproj
    When XML로 읽는다
    Then PropertyGroup은 하나이고 자식 요소는 InstallerPlatform, OutputName, DefineConstants 셋뿐이다
    And Project의 자식 요소는 Import, PropertyGroup, ItemGroup 하나씩이고 Import의 Project는 "..\version.props"다
    And ItemGroup의 자식은 PackageReference Include="WixToolset.UI.wixext" Version="5.0.2" 하나다(INS-005 4.3절)
    And OutputName은 "PurplexAgent-$(PurplexVersion)"이고 DefineConstants는 "ProductVersion=$(PurplexVersion)"이다

  # 위치: tools/tests/Test-InstallBuild.ps1 (폴더 목록 읽기)
  @INS-001/S-38 @unit @powershell
  Scenario: WiX가 자동으로 넣는 정의 파일은 PurplexAgent.wxs와 PurplexAgentScreens.wxs 둘뿐이다
    Given install 폴더
    When publish, bin, obj를 뺀 아래 모든 .wxs, .wxl, .wxi를 찾는다
    Then 결과는 install/PurplexAgent.wxs와 install/PurplexAgentScreens.wxs 둘이다

  # 위치: tools/tests/Test-InstallBuild.ps1 (파일 내용 읽기)
  @INS-001/S-40 @unit @powershell
  Scenario: 제품 버전의 원본은 version.props 하나다
    Given 저장소 최상위 version.props
    When XML로 읽는다
    Then PropertyGroup의 자식은 PurplexVersion 하나이고 값은 "<숫자>.<숫자>.<숫자>" 형식이다
    And purplex-agent/Directory.Build.props는 version.props를 Import하고 Version 값이 "$(PurplexVersion)"이다
    And install/PurplexAgent.wxs와 install/PurplexAgent.wixproj에 "<숫자>.<숫자>.<숫자>" 형식의 제품 버전이 적혀 있지 않다(IP 주소처럼 점으로 나눈 네 자리 숫자는 빼고 본다)

  # 위치: tools/tests/Test-InstallBuild.ps1 (임시 폴더의 버전 파일로 Get-ProductVersion 호출)
  @INS-001/S-41 @unit @powershell
  Scenario Outline: 버전 값을 읽고 형식이 틀리면 멈춘다
    Given PurplexVersion 값이 "<value>"인 버전 파일
    When Get-ProductVersion으로 읽는다
    Then 결과는 <result>다
    Examples:
      | value              | result                                               |
      | 2.0.0              | "2.0.0"                                              |
      | 10.3.25            | "10.3.25"                                            |
      | 255.255.65535      | "255.255.65535"                                      |
      | 2.0                | 예외 "버전 값이 올바르지 않습니다: 2.0"로 시작       |
      | 2.0.0.1            | 예외 "버전 값이 올바르지 않습니다: 2.0.0.1"로 시작   |
      | v2.0.0             | 예외 "버전 값이 올바르지 않습니다: v2.0.0"로 시작    |
      | (빈 값)            | 예외 "버전 값이 올바르지 않습니다: "로 시작          |
      | 2.0.0(뒤에 줄바꿈) | 예외 "버전 값이 올바르지 않습니다: 2.0.0"로 시작     |
      | 256.0.0            | 예외 "버전 값이 올바르지 않습니다: 256.0.0"로 시작   |
      | 1.256.0            | 예외 "버전 값이 올바르지 않습니다: 1.256.0"로 시작   |
      | 1.0.65536          | 예외 "버전 값이 올바르지 않습니다: 1.0.65536"로 시작 |

  # 위치: tools/tests/Test-InstallBuild.ps1 (같은 시나리오 ID, 파일 자체가 문제인 경우와 경로 연결)
  # 파일이 없거나 XML이 깨졌으면 예외 "버전 값이 올바르지 않습니다: <파일 경로>"이고,
  # Get-BuildPaths는 <RepoRoot>\version.props를 읽어 그 값을 Msi 이름에 쓴다.
```

## 4. 게이트

이 절은 새 파일 종류에 든 금지어를 clean-room(기존 제품의 이름을 쓰지 못하게 막는) 게이트가 잡는지, 바뀐 파일이 `tools/tests/Test-InstallBuild.ps1`과 clean-room 검사에 연결되는지 확인합니다. "ldapfw"는 금지어의 예입니다. S-28의 결함 주입은 일부러 결함을 넣어 게이트가 실제로 잡는지 보는 시험입니다.

```gherkin
Feature: 새 파일 종류도 clean-room과 영향 영역 게이트가 검사한다

  # 위치: tools/tests/Test-CheckCleanroom.ps1 (임시 폴더, 전체 검사)
  @INS-001/S-23 @unit @powershell
  Scenario Outline: 금지어가 든 패키지 정의와 실행기는 위반이다
    Given 첫 줄에 금지어 "ldapfw"가 든 "<file>"
    When clean-room 전체 검사를 한다
    Then 위반은 1개이고 "<file>:1"을 가리킨다
    Examples:
      | file                         |
      | install/PurplexAgent.wxs     |
      | install/PurplexAgent.wixproj |
      | install/strings.wxl         |
      | install/common.wxi          |
      | install/fragments/extra.wxs  |
      | build-msi.cmd                |
      | version.props                |

  # 위치: tools/tests/Test-CheckCleanroom.ps1 (임시 폴더, 전체 검사)
  @INS-001/S-24 @unit @powershell
  Scenario Outline: 깨끗한 파일과 대상 밖 파일은 위반이 아니다
    Given 내용이 "<content>"인 "<file>"
    When clean-room 전체 검사를 한다
    Then 위반은 0개다
    Examples:
      | file                     | content     |
      | install/PurplexAgent.wxs | <Package /> |
      | build-msi.cmd            | @echo off   |
      | other.cmd                | rem ldapfw  |
      | install/helper.cmd       | rem ldapfw  |

  # 위치: tools/tests/Test-CheckCleanroom.ps1 (임시 폴더, -Only 지정)
  @INS-001/S-25 @unit @powershell
  Scenario: 바뀐 파일만 검사할 때도 build-msi.cmd의 내용을 본다
    Given 금지어 "ldapfw"가 든 build-msi.cmd
    When 대상을 build-msi.cmd 하나로 지정해 clean-room 검사를 한다
    Then 위반은 1개이고 "build-msi.cmd:1"을 가리킨다

  # 위치: tools/tests/Test-RunGates.ps1 (영향 영역 매핑)
  @INS-001/S-26 @unit @powershell
  Scenario Outline: 패키지 파일과 실행기는 빌드 테스트와 clean-room에 연결된다
    Given 바뀐 파일 "<file>"
    When 영향 대상을 계산한다
    Then ScriptChecks는 "tools/tests/Test-InstallBuild.ps1" 하나다
    And CleanroomFiles는 "<file>" 하나다
    Examples:
      | file                         |
      | install/PurplexAgent.wxs     |
      | install/PurplexAgent.wixproj |
      | install/strings.wxl         |
      | install/common.wxi          |
      | install/fragments/extra.wxs  |
      | build-msi.cmd                |
      | version.props                |

  # 위치: tools/tests/Test-RunGates.ps1 (영향 영역 매핑)
  @INS-001/S-27 @unit @powershell
  Scenario Outline: 산출물과 다른 cmd는 대상이 아니다
    Given 바뀐 파일 "<file>"
    When 영향 대상을 계산한다
    Then 실행할 대상이 없다
    Examples:
      | file                          |
      | install/publish/x.wxs         |
      | install/bin/Release/x.wixproj |
      | install/obj/Release/x.wxs     |
      | other.cmd                     |

  # 위치: docs/e2e-test-scenario.md (개발 PC 또는 quality-gate, 시스템 전역 변경 없음)
  @INS-001/S-28 @manual @powershell
  Scenario: 결함 주입으로 게이트가 전 구간에서 잡는지 확인한다
    Given 구현이 반영된 작업 트리
    When powershell -NoProfile -ExecutionPolicy Bypass -File tools\fault-injection.ps1 -Case cleanroom,cleanroom-path,cleanroom-wxs,cleanroom-cmd,cleanroom-version를 실행한다
    Then 다섯 사례가 모두 잡히고 종료 코드는 0이다
    And 실행 전과 비교해 작업 트리에 결함 파일이 남아 있지 않다
```

## 5. 실제 MSI 생성 (개발 PC, 설치 없음)

이 절은 개발 PC에서 실제 MSI를 만들고, 설치하지 않은 채 내용을 확인합니다. S-30의 File, Property 같은 이름은 MSI 안에 든 데이터베이스 표의 이름입니다. S-31은 `obj`에 남은 오래된 MSI가 쓰이지 않는지 보고, S-32는 설치 파일이 빠지면 빌드가 실패하는지 봅니다.

```gherkin
Feature: 빌드 담당자는 설치하지 않고 실제 MSI의 내용을 확인한다

  # 위치: docs/e2e-test-scenario.md (개발 PC 또는 quality-gate, 시스템 전역 변경 없음)
  @INS-001/S-29 @manual @powershell
  Scenario: 깨끗한 작업 트리에서 실행기로 MSI를 만든다
    Given build\, install\publish\, install\bin\, install\obj\가 없는 작업 트리
    When 저장소 밖의 폴더에서 전체 경로로 build-msi.cmd를 실행한다
    Then 종료 코드는 0이고 마지막 줄은 "빌드 완료: install/bin/Release/PurplexAgent-<버전>.msi (건너뛴 단계 2개)"다
    And install\bin\Release\PurplexAgent-<버전>.msi가 있고 그 폴더에 *.cab이 없다
    And git status에 install\bin\, install\obj\, install\publish\ 아래 파일이 나오지 않는다

  # 위치: docs/e2e-test-scenario.md (개발 PC 또는 quality-gate, 읽기 전용 COM, 설치 없음)
  @INS-001/S-30 @manual @powershell
  Scenario Outline: 만든 MSI의 표를 읽기 전용으로 확인한다
    Given S-29로 만든 install\bin\Release\PurplexAgent-<버전>.msi
    When 읽기 전용으로 열어 <target>을 읽는다
    Then <expected>
    Examples:
      | target                           | expected                                                                                                   |
      | File 표 | 30행이고 FileName의 긴 이름(세로줄 뒤, 없으면 전체)이 spec 4.4절의 11개와 INS-002 BR-46의 19개와 같다 |
      | Component 표 | 30행이고 30행 모두 Attributes에 64비트 비트(256)가 켜져 있다 |
      | Directory 표                     | 부모가 ProgramFiles64Folder인 행의 DefaultDir 긴 이름이 PurpleXAgent이고 Directory가 INSTALLFOLDER다       |
      | Property 표 | 값은 INS-002 S-38이 정한다(ProductName, Manufacturer, ProductVersion, ALLUSERS, REBOOT와 속성 9개) |
      | Property 표의 UpgradeCode        | {176BF79E-2964-4F88-B701-31F5E140411D}다                                                                   |
      | Upgrade 표                       | 같은 UpgradeCode의 행이 있다                                                                               |
      | InstallExecuteSequence 표        | RemoveExistingProducts의 Sequence가 InstallInitialize의 Sequence보다 작다                                  |
      | Media 표                         | 1행이고 Cabinet이 "#"으로 시작한다                                                                         |
      | 요약 정보 7번(Template)          | x64;1033이다                                                                                               |
      | ServiceInstall·ServiceControl 표 | INS-002 S-38이 정한다(서비스를 등록하므로 1행) |
      | CustomAction 표 | INS-002 S-38, INS-003 S-42, INS-005 S-11이 정한다 |

  # 위치: docs/e2e-test-scenario.md (개발 PC 또는 quality-gate, 시스템 전역 변경 없음)
  @INS-001/S-31 @manual @powershell
  Scenario: 입력 시각이 옛것이어도 다시 빌드하면 obj의 MSI를 쓰지 않는다
    Given S-29 뒤의 작업 트리에서 install\publish\appsettings.json의 내용을 바꾸고 마지막 쓰기 시각을 install\obj\Release\PurplexAgent-<버전>.msi보다 이전으로 되돌렸다
    And 시각 T를 기록했다
    When install\PurplexAgent.wixproj를 spec 4.2절 명령으로 빌드한다
    Then 종료 코드는 0이다
    And install\bin\Release\PurplexAgent-<버전>.msi의 마지막 쓰기 시각은 T보다 뒤다

  # 위치: docs/e2e-test-scenario.md (개발 PC 또는 quality-gate, 시스템 전역 변경 없음. 확인 뒤 파일 이름을 되돌림)
  @INS-001/S-32 @manual @powershell
  Scenario: 설치 파일 하나가 빠지면 실제 WiX 빌드가 실패한다
    Given S-29 뒤의 작업 트리에서 install\publish\purplex-rpc.dll을 다른 이름으로 바꿨다
    When install\PurplexAgent.wixproj를 spec 4.2절 명령으로 빌드한다
    Then 종료 코드는 0이 아니다
    And 출력에 purplex-rpc.dll을 찾을 수 없다는 WiX 오류가 있다
```

아래 시나리오는 `version.props`의 값만 바꿔도 MSI 이름, MSI의 제품 버전, `purplex-agent.exe`의 파일 버전이 함께 바뀌는지 확인합니다.

```gherkin
Feature: 버전 파일 한 곳을 고치면 산출물의 버전이 함께 바뀐다

  # 위치: docs/e2e-test-scenario.md (개발 PC 또는 quality-gate, 시스템 전역 변경 없음. 임시 트리에서 함)
  @INS-001/S-42 @manual @powershell
  Scenario: version.props만 바꿔 다시 빌드하면 모든 산출물의 버전이 바뀐다
    Given 임시 트리에서 version.props의 값만 "3.4.5"로 바꿨다
    When 임시 트리의 build-msi.cmd를 실행한다
    Then 마지막 줄은 "빌드 완료: install/bin/Release/PurplexAgent-3.4.5.msi (건너뛴 단계 2개)"다
    And 그 MSI의 ProductVersion은 3.4.5다
    And install\publish\purplex-agent.exe의 파일 버전은 3.4.5.0이다
```

## 6. 테스트 VM 설치

이 절은 사람이 테스트 VM에서 MSI를 설치, 교체, 제거해 파일만 복사되는지 확인합니다. `msiexec`는 MSI를 다루는 Windows 명령이고, `/i`는 설치, `/x`는 제거, `/qn`은 화면 없이 실행하는 옵션입니다. 종료 코드 3010은 성공했지만 재부팅이 필요하다는 뜻이고, 1603은 설치가 실패했다는 뜻입니다.

```gherkin
Feature: 시험 담당자는 파일만 복사하는 MSI를 테스트 VM에서 설치·교체·제거한다

  # 위치: docs/e2e-test-scenario.md (테스트 VM, 개발 PC에서 하지 않음)
  # 기대값 변경 이력(2026-12-03): INS-002가 서비스 등록·Custom Action을 더해 이 시나리오는 INS-002 S-39로 대체됩니다. 시나리오 ID는 테스트가 가리켜 지우지 않습니다.
  @INS-001/S-33 @manual @powershell
  Scenario: 설치하면 파일만 복사되고 서비스·주입·재부팅이 없다 (INS-002 S-39로 대체)
    Given Purplex Agent가 설치되지 않은 테스트 VM
    When 관리자 권한으로 msiexec /i PurplexAgent-<버전>.msi /qn /l*v install.log를 실행한다
    Then 종료 코드는 0 또는 3010이다
    And C:\Program Files\PurpleXAgent에 spec 4.4절 파일 11개만 있다
    And sc query PurplexAgent는 서비스가 없다고 답한다
    And lsass.exe의 모듈 목록에 purplex-ldap.dll이 없고 어느 프로세스에도 purplex-rpc.dll이 없다
    And VM이 재부팅되지 않는다
    And 설치된 프로그램 목록에 "Purplex Agent" <버전> 항목이 하나 있고 게시자는 Purplex다

  # 위치: docs/e2e-test-scenario.md (테스트 VM, 개발 PC에서 하지 않음. 버전을 바꾼 MSI는 작업 트리에서 임시로 만들고 커밋하지 않음)
  @INS-001/S-34 @manual @powershell
  Scenario Outline: 다른 판의 MSI를 설치하면 정해진 대로 교체하거나 거부한다
    Given 버전 <installed>이 설치된 테스트 VM
    When 버전 <new>로 빌드한 MSI를 msiexec /i ... /qn으로 설치한다
    Then 종료 코드는 <code>다
    And 설치된 프로그램 목록의 "Purplex Agent" 항목은 하나이고 버전은 <listed>다
    And C:\Program Files\PurpleXAgent의 파일은 <listed> MSI의 파일이다
    Examples:
      | installed | new            | code        | listed |
      | 2.0.0     | 2.0.1          | 0 또는 3010 | 2.0.1  |
      | 2.0.0     | 2.0.0 (재빌드) | 0 또는 3010 | 2.0.0  |
      | 2.0.1     | 2.0.0          | 1603        | 2.0.1  |

  # 위치: docs/e2e-test-scenario.md (테스트 VM, 개발 PC에서 하지 않음)
  @INS-001/S-35 @manual @powershell
  Scenario: 제거하면 설치 폴더가 사라진다
    Given Purplex Agent가 설치된 테스트 VM
    When msiexec /x PurplexAgent-<버전>.msi /qn을 실행한다
    Then 종료 코드는 0 또는 3010이다
    And C:\Program Files\PurpleXAgent 폴더가 없다
    And 설치된 프로그램 목록에 "Purplex Agent" 항목이 없다
    And VM이 재부팅되지 않는다
```
| 2026-12-07 | INS-005 리뷰 반영(BR-28): `Property` 19→20(`INSTALLFOLDER` 추가), `SetProperty` 10→12 | INS-005 4.1·4.4절 |
| 2026-12-07 | INS-005의 설치 폴더 고정: `Property` 20→18, `SetProperty` 12→10(S-36) | 사용자 결정(설치 폴더 선택 화면을 뺌), INS-005 BR-22 |
