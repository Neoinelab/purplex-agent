# INS-005 시나리오

이 문서는 설치 화면 스펙의 동작을 테스트할 수 있는 예로 적습니다. 처음 보는 개발자도 읽을 수 있게 씁니다(`docs/dev/writing-guide.md` 5.2절).

- 시나리오마다 첫 줄에 태그를 답니다. 태그는 ID 하나, 검증 수준 하나(`@unit` / `@manual`), 언어(`@powershell`)입니다.
- When은 하나만 씁니다. Then에는 확인할 수 있는 결과만 씁니다.
- 각 시나리오 위의 `# 위치:` 주석은 테스트를 둘 곳이고, 괄호 안은 준비 방법입니다.
- PowerShell 테스트에는 `# Scenario: INS-005/S-NN <시나리오 설명>`을 붙입니다.
- `@unit`은 `install/PurplexAgent.wxs`, `install/PurplexAgentScreens.wxs`, `install/PurplexAgent.wixproj`를 XML로 읽기만 합니다. WiX를 실행하지 않고 MSI를 만들지 않습니다. 요소는 이름공간을 뺀 이름으로 찾습니다(INS-002·INS-003과 같음).
- `@manual`은 사람이 시험합니다. 승인과 같은 변경에서 `docs/e2e-test-scenario.md`에 같은 ID 행을 둡니다. S-10~S-12는 개발 PC에서 설치 없이, S-13~S-20과 S-22는 테스트 VM(도메인 컨트롤러, 설치 전 스냅샷, 시험용 포털)에서 실행합니다.
- `Scenario Outline`은 `Examples` 표의 행마다 한 번씩 실행하는 시나리오입니다. `<이름>`처럼 꺾쇠로 쓴 말은 표의 같은 이름 칸 값으로 바뀝니다.

| 수준 | 수 | 시나리오 | 위치 |
| --- | --- | --- | --- |
| `@unit @powershell` | 10 | S-01~S-09, S-21 | `tools/tests/Test-InstallBuild.ps1` |
| `@manual @powershell`(개발 PC, 설치 없음) | 3 | S-10~S-12 | `docs/e2e-test-scenario.md` |
| `@manual @powershell`(테스트 VM, 화면 눈 확인) | 9 | S-13~S-20, S-22 | `docs/e2e-test-scenario.md` |
| 합계 | 22 | | |

## 공통 준비

- **두 화면·패키지 정의 파일과 문구 파일**: `install/PurplexAgent.wxs`(패키지)와 `install/PurplexAgentScreens.wxs`(화면)입니다. 화면·패키지 허용 목록은 두 wxs 파일을 봅니다. 파일 개수 검사에는 완료 안내 문구 파일 `install/PurplexAgent.wxl`도 포함합니다.
- **시험 토큰 T**: `tok-INS005-xyz`입니다. 기록 검사는 이 글자가 어디에도 없는지 봅니다.
- **VM 기록**: 화면 설치도 `msiexec /i <MSI> /l*v <기록 파일>`로 시작해 MSI 자세한 기록을 남깁니다(화면은 그대로 나옴).

## 1. 프로젝트와 패키지 정의 (소스 읽기)

이 절은 WiX UI 확장이 하나만 더해졌고, 두 정의 파일이 새 허용 목록을 지키며, 무인 설치에 쓰이는 부분은 그대로인지 확인합니다.

```gherkin
Feature: 설치 화면을 더해도 패키지 정의는 정해진 모양만 갖는다

  # 위치: tools/tests/Test-InstallBuild.ps1 (wixproj 읽기)
  @INS-005/S-01 @unit @powershell
  Scenario: WiX 프로젝트는 UI 확장 하나만 더한다
    Given install/PurplexAgent.wixproj
    When 프로젝트의 자식 요소와 PackageReference를 읽는다
    Then Project의 자식은 Import, PropertyGroup, ItemGroup 하나씩이다
    And PackageReference는 하나이고 Include="WixToolset.UI.wixext", Version="5.0.2"다
    And Sdk는 WixToolset.Sdk/5.0.2이고 PropertyGroup의 자식은 InstallerPlatform, OutputName, DefineConstants, Cultures 넷이다
    And Cultures는 neutral,en-US여서 공통 안내 문구와 영어 기본 문구를 함께 쓴다

  # 위치: tools/tests/Test-InstallBuild.ps1 (install 폴더 목록, 두 wxs 읽기)
  @INS-005/S-02 @unit @powershell
  Scenario: 정의 파일은 셋이고 이름공간과 WixUI 흐름이 정해져 있다
    Given install 폴더(publish, bin, obj 아래 제외)
    When .wxs, .wxl, .wxi 파일과 두 wxs 파일의 루트 이름공간을 읽는다
    Then 정의 파일은 PurplexAgent.wxs, PurplexAgentScreens.wxs, PurplexAgent.wxl 셋이다
    And 이름공간 선언은 http://wixtoolset.org/schemas/v4/wxs와 ui=http://wixtoolset.org/schemas/v4/wxs/ui뿐이다
    And WixUI 요소는 하나이고 Id="WixUI_InstallDir", InstallDirectory="INSTALLFOLDER"다
    And UIRef는 하나이고 Id="PurplexScreenFlow"이며, UI Id="PurplexScreenFlow"는 PurplexAgentScreens.wxs에 있다

  # 위치: tools/tests/Test-InstallBuild.ps1 (두 wxs 읽기)
  @INS-005/S-03 @unit @powershell
  Scenario: 두 정의 파일은 새 허용 목록 그대로이고 무인 설치에 쓰이는 부분은 바뀌지 않는다
    Given 두 정의 파일
    When 모든 요소·속성을 읽는다
    Then 허용 목록(INS-001 4.5절 + INS-002 4.4절 + INS-003 4.4절 + INS-005 4.4절) 밖의 요소·속성이 없다
    And Binary, RegistryKey, RegistryValue, ScheduleReboot, ForceReboot, Environment 요소가 없다
    And Property 19개, CustomAction 8개, SetProperty 11개, Dialog 4개, StandardDirectory 3개, Component 30개이고, Component에는 속성이 없다
    And RunAgentSetup의 ExeCommand와 제거 Custom Action 셋의 값·순서·조건은 INS-002 4.3절, INS-003 4.3절 그대로다
    And AGENT_PROFILE에는 Value가 없고, RUN_OFFSET_EXTRACTION은 Value="0", PORTAL_TOKEN은 Hidden="yes" 하나뿐이다
```

## 2. 미리 채우기 (소스 읽기)

이 절은 지난번 입력값을 어디서 읽고, 명령줄 값을 덮어쓰지 않는 순서로 화면 속성에 넣는지 확인합니다.

```gherkin
Feature: 다시 설치할 때 화면에 지난번 값이 나오되 명령줄 값이 이긴다

  # 위치: tools/tests/Test-InstallBuild.ps1 (PurplexAgent.wxs 읽기)
  @INS-005/S-04 @unit @powershell
  Scenario Outline: 지난번 값은 별도 속성으로만 읽는다
    Given install/PurplexAgent.wxs
    When Property <property>의 자식을 읽는다
    Then 자식은 <search> 하나이고 값은 <values>다
    And Property <property>에는 Value와 Secure가 없다
    Examples:
      | property           | search          | values                                                                                       |
      | PX_LAST_PORTAL_URL | RegistrySearch  | Root="HKLM", Key="Software\PurpleXAgent\Settings", Name="SERVER_PORTAL_URL", Type="raw", Bitness="always64" |
      | PX_LAST_PROFILE    | RegistrySearch  | 위와 같고 Name="AGENT_PROFILE"                                                                |
      | PX_LAST_AGENT_ID   | RegistrySearch  | 위와 같고 Name="AGENT_ID"                                                                     |
      | PX_LAST_PORTAL_TLS | RegistrySearch  | 위와 같고 Name="USE_TLS"                                                                      |
      | PX_LAST_GRPC_TLS   | RegistrySearch  | 위와 같고 Name="GRPC_TLS"                                                                     |
      | PX_LAST_CERT_DIR   | RegistrySearch  | 위와 같고 Name="TLS_CERT_DIR"                                                                 |

  # 위치: tools/tests/Test-InstallBuild.ps1 (PurplexAgentScreens.wxs 읽기)
  @INS-005/S-05 @unit @powershell
  Scenario: 미리 채우기 동작 9개는 화면 순서에만 정해진 차례로 있다
    Given install/PurplexAgentScreens.wxs
    When SetProperty 요소를 문서 순서대로 읽는다
    Then Action 이름과 Id(넣는 속성), Value가 spec.md BR-13 표의 1~9번과 같은 순서로 같다
    And 모두 Sequence="ui"이고, PxFillPortalUrl은 After="AppSearch", 나머지는 바로 앞 Action 뒤(After)다
    And PxFill* 넷의 Condition에는 넣는 속성의 NOT과 해당 PX_LAST_* 이름이 함께 있다
    And PxDefaultProfile의 Value는 Production, PxDefaultAgentId의 Value는 auto다
    And PORTAL_TOKEN, PROTECTION_MODE, RUN_OFFSET_EXTRACTION에 값을 넣는 SetProperty가 없다
```

```gherkin
Feature: 처음 설치하는 운영자는 포털 주소가 채워진 채로 시작한다

  # 위치: tools/tests/Test-InstallBuild.ps1 (소스 읽기와 조건 계산)
  @INS-005/S-23 @unit @powershell
  Scenario Outline: 포털 주소 기본값은 값이 없는 처음 설치에만 들어간다
    Given install/PurplexAgent.wxs의 SetProperty PxDefaultPortalUrl (Sequence="both", After="AppSearch")
    When 속성 <given>인 상태에서 조건을 계산한다
    Then SERVER_PORTAL_URL은 <result>다
    Examples:
      | given                                    | result                   |
      | (없음)                                   | https://172.22.9.12:8443 |
      | SERVER_PORTAL_URL=https://cli.example    | https://cli.example      |
      | PX_LAST_PORTAL_URL=https://old.example   | 빈칸                     |
      | Installed=1                              | 빈칸                     |
```

## 3. 화면, 체크 값, 흐름 (소스 읽기)

이 절은 화면의 항목과 문구, 체크 상자 값의 명시 전달, 화면 이동과 제거 갈래가 스펙과 같은지 확인합니다.

```gherkin
Feature: 화면은 정해진 항목과 흐름으로 MSI 속성을 채운다

  # 위치: tools/tests/Test-InstallBuild.ps1 (PurplexAgentScreens.wxs 읽기)
  @INS-005/S-06 @unit @powershell
  Scenario Outline: 입력 화면의 컨트롤은 정해진 속성과 글자를 갖는다
    Given install/PurplexAgentScreens.wxs의 Dialog <dialog>
    When Property 속성이 있는 Control을 위(Y가 작은 것)에서부터 읽는다
    Then (Type, Property) 목록은 <controls>다
    And 이 화면의 모든 Text·Title 글자는 spec.md BR-19 표와 같고 0x7F보다 큰 글자가 없다
    And PROTECTION_MODE, KEEP_DATA에 이어진 Control이 없다
    Examples:
      | dialog               | controls                                                                                                                               |
      | PurplexConnectionDlg | (Edit, SERVER_PORTAL_URL), (ComboBox ComboList="yes", AGENT_PROFILE: Local, Dev, Production), (Edit, AGENT_ID) |
      | PurplexTransportDlg  | (CheckBox CheckBoxValue="1", PxScreenPortalTls), (CheckBox CheckBoxValue="1", PxScreenGrpcTls), (Edit, TLS_CERT_DIR), (CheckBox CheckBoxValue="1", PxScreenOffsets) |

  # 위치: tools/tests/Test-InstallBuild.ps1 (PurplexAgentScreens.wxs 읽기)
  @INS-005/S-07 @unit @powershell
  Scenario: TLS·고급 화면의 Next는 체크 값 셋을 늘 1 또는 0으로 넘긴 뒤 화면을 옮긴다
    Given install/PurplexAgentScreens.wxs의 PurplexTransportDlg Next 단추
    When Publish 요소를 Order 순서로 읽는다
    Then USE_TLS, GRPC_TLS, RUN_OFFSET_EXTRACTION마다 Property Publish가 둘 있다: Value="1"은 Condition이 도움 속성 이름이고, Value="0"은 Condition이 NOT 도움 속성 이름이다
    And 이 여섯 Publish의 Order는 NewDialog, ReinstallMode, Reinstall, EndDialog Publish의 Order보다 작다
    And Installed 조건의 갈래는 ReinstallMode Value="ecmus", Reinstall Value="ALL", EndDialog Value="Return" 순서다
    And NOT Installed 조건의 갈래는 NewDialog Value="VerifyReadyDlg"다

  # 위치: tools/tests/Test-InstallBuild.ps1 (PurplexAgentScreens.wxs 읽기)
  @INS-005/S-08 @unit @powershell
  Scenario Outline: 화면 이동과 제거 갈래가 정해진 대로다
    Given install/PurplexAgentScreens.wxs
    When Dialog <from>의 Control <control>에 걸린 Publish를 읽는다
    Then <expected>
    Examples:
      | from                 | control   | expected                                                                                                                          |
      | WelcomeDlg           | Next      | NOT Installed AND NOT WIX_UPGRADE_DETECTED이면 PurplexConnectionDlg, NOT Installed AND WIX_UPGRADE_DETECTED이면 PurplexExistingDlg로 가는 NewDialog가 있고, LicenseAgreementDlg로 가는 Publish가 없다 |
      | MaintenanceWelcomeDlg | Next     | Installed 조건으로 PurplexExistingDlg로 가는 NewDialog가 있다                                                                       |
      | PurplexConnectionDlg | Next      | BR-20 표의 서버 연결 화면 조건마다 PxNoticeText에 표의 문구를 넣고 PurplexInputNoticeDlg를 띄우는 Publish가 있고, PurplexTransportDlg로 가는 NewDialog는 그 조건이 모두 거짓일 때만이다 |
      | PurplexConnectionDlg | Back      | Installed이거나 WIX_UPGRADE_DETECTED이면 PurplexExistingDlg, 둘 다 아니면 WelcomeDlg로 간다                                          |
      | PurplexTransportDlg  | Next      | 인증서 폴더 조건이 참이면 BR-20 표의 문구로 PurplexInputNoticeDlg를 띄우고 다음으로 가지 않는다                                     |
      | VerifyReadyDlg       | Back      | NOT Installed 조건으로 PurplexTransportDlg로 간다                                                                                    |
      | PurplexExistingDlg   | Reinstall | Installed 여부와 관계없이 PurplexConnectionDlg로 간다                                                                                |
      | PurplexExistingDlg   | Uninstall | Installed이면 Remove Value="ALL" 뒤 EndDialog Value="Return", NOT Installed이면 DoAction Value="PxStartOldRemoval" 뒤 EndDialog Value="Exit"이고, 단추의 DisableCondition에 WIX_UPGRADE_DETECTED와 ";"가 있다 |

  # 위치: tools/tests/Test-InstallBuild.ps1 (두 wxs 읽기)
  @INS-005/S-09 @unit @powershell
  Scenario: 옛 제품 제거 실행은 정해진 값이고 설치 폴더 권한 요소는 없다
    Given 두 정의 파일
    When CustomAction PxStartOldRemoval과 모든 요소를 읽는다
    Then PxStartOldRemoval은 Directory="System64Folder", ExeCommand를 XML로 읽은 글자 msiexec.exe /x [WIX_UPGRADE_DETECTED], Execute="immediate", Return="asyncNoWait"이고 FileRef·Impersonate가 없다
    And PxStartOldRemoval을 부르는 Custom 요소가 InstallExecuteSequence에 없다
    And CreateFolder, PermissionEx, ComponentSearch 요소가 없다
```

## 4. 실제 MSI 만들기와 표 읽기 (개발 PC, 설치 없음)

이 절은 개발 PC에서 실제 WiX로 MSI를 만들고, 설치하지 않은 채 표를 읽거나 세션으로 열어 미리 채우기를 확인합니다. 표 읽기는 INS-001 2장의 읽기 전용 열기(`OpenDatabase(<경로>, 0)`)를 씁니다.

```gherkin
Feature: 만든 MSI가 스펙의 표 값을 갖는다

  # 위치: docs/e2e-test-scenario.md (개발 PC 또는 quality-gate, 설치 없음)
  @INS-005/S-10 @manual @powershell
  Scenario: 실행기로 만든 MSI가 UI 확장을 받아 WiX 오류 없이 나온다
    Given 구현이 반영된 작업 트리와 NuGet에 닿는 빌드 PC
    When 저장소 밖의 폴더에서 전체 경로로 build-msi.cmd를 실행한다
    Then 종료 코드는 0이고 WiX 출력에 오류(error)가 없다
    And INS-002 S-37에 적은 경고 말고 새로 생긴 경고가 있으면 그 목록을 결과에 적는다

  # 위치: docs/e2e-test-scenario.md (개발 PC, 읽기 전용 COM, 설치 없음)
  @INS-005/S-11 @manual @powershell
  Scenario Outline: 만든 MSI의 표를 읽기 전용으로 확인한다
    Given S-10으로 만든 install\bin\Release\PurplexAgent-<버전>.msi
    When 읽기 전용으로 열어 <target>을 읽는다
    Then <expected>
    Examples:
      | target                                | expected                                                                                                       |
      | Dialog 표                             | PurplexConnectionDlg, PurplexTransportDlg, PurplexExistingDlg, PurplexInputNoticeDlg가 있다                    |
      | Control 표                            | Property가 PROTECTION_MODE·KEEP_DATA·PORTAL_TOKEN인 행이 없으며, 우리 대화 상자의 Text에 0x7F보다 큰 글자가 없다 |
      | ControlEvent 표                       | PurplexTransportDlg Next에 [USE_TLS]·[GRPC_TLS]·[RUN_OFFSET_EXTRACTION] 행이 값 1과 0으로 2개씩 있다           |
      | AppSearch·RegLocator·CompLocator 표   | RegLocator 6행은 Root=2, Type=18이고 CompLocator 표는 없거나 행이 없다                                          |
      | CustomAction 표                       | PxFill*·PxDefault*·PxShow* 9행과 PxFixFolder는 Type=51, PxStartOldRemoval은 Type=226, INS-003 4.3절의 4행은 그대로다 |
      | InstallUISequence 표                  | BR-13의 9개가 AppSearch보다 크고 CostFinalize보다 작은 순서 번호로 표 순서대로 있고, PxFixFolder가 CostFinalize보다 작다 |
      | InstallExecuteSequence 표             | BR-13의 9개와 PxStartOldRemoval이 없고, PxFixFolder가 CostFinalize보다 작은 번호로 있으며, INS-003 S-42의 순서 조건이 그대로 참이다 |
      | Property·MsiHiddenProperties 표       | AGENT_PROFILE 행이 없고 RUN_OFFSET_EXTRACTION=0이며 MsiHiddenProperties에 PORTAL_TOKEN이 있다                   |
      | MsiLockPermissionsEx 표               | 표가 없거나 행이 없다                                                                                          |

  # 위치: docs/e2e-test-scenario.md (개발 PC, Installer.UILevel=2로 OpenPackage, 설치 없음, AppSearch는 돌리지 않음)
  @INS-005/S-12 @manual @powershell
  Scenario Outline: 설치 없이 연 세션에서 미리 채우기 우선순위를 확인한다
    Given S-10의 MSI를 화면 없이 세션으로 열고 속성 <given>을 넣었다
    When BR-13 표의 Custom Action 1~9번을 차례로 DoAction으로 실행한다
    Then 속성 값은 <result>다
    Examples:
      | given                                                         | result                                                                  |
      | 아무것도 없음                                                 | AGENT_PROFILE=Production, AGENT_ID=auto, PxScreenPortalTls=1, PxScreenGrpcTls·PxScreenOffsets 비어 있음, SERVER_PORTAL_URL·TLS_CERT_DIR 비어 있음 |
      | PX_LAST_PROFILE=Dev, PX_LAST_PORTAL_URL=https://p1.example    | AGENT_PROFILE=Dev, SERVER_PORTAL_URL=https://p1.example                 |
      | PX_LAST_PROFILE=Dev, AGENT_PROFILE=Local                      | AGENT_PROFILE=Local                                                     |
      | PX_LAST_PORTAL_TLS=0                                          | PxScreenPortalTls 비어 있음                                             |
      | PX_LAST_PORTAL_TLS=0, USE_TLS=TRUE                            | PxScreenPortalTls=1                                                     |
      | PX_LAST_GRPC_TLS=1                                            | PxScreenGrpcTls=1                                                       |
      | PX_LAST_GRPC_TLS=1, GRPC_TLS=0                                | PxScreenGrpcTls 비어 있음                                               |
      | RUN_OFFSET_EXTRACTION=1                                       | PxScreenOffsets=1                                                       |
      | PX_LAST_CERT_DIR=D:\certs, TLS_CERT_DIR=E:\pki                | TLS_CERT_DIR=E:\pki                                                     |
```

## 5. 테스트 VM에서 화면 확인

이 절은 사람이 실제 화면을 눈으로 보며 흐름, 미리 채우기, 체크 값, 토큰 가림, 제거 정리, 입력 알림, 무인 설치를 확인합니다. 재부팅이 일어나지 않는 것도 함께 봅니다.

```gherkin
Feature: 운영자가 설치 화면으로 에이전트를 설치·다시 설치·제거한다

  # 위치: docs/e2e-test-scenario.md (테스트 VM, 제품 없음, HKLM\Software\PurpleXAgent 없음)
  @INS-005/S-13 @manual @powershell
  Scenario: 처음 화면 설치는 정해진 순서와 기본값으로 나오고 토큰이 기록에 없다
    Given 제품이 없는 VM
    When MSI를 /l*v first.log로 시작해 포털 주소 <시험 포털>을 넣고 나머지는 그대로 둔 채 설치한다
    Then 화면은 환영, 서버 연결, TLS·고급, 설치 확인, 진행, 완료 순서로 나오고 설치 폴더 선택 화면과 라이선스 화면이 없다
    And 서버 연결 화면의 기본값은 프로필 Production, 에이전트 ID auto이고 토큰 칸이 없다
    And TLS·고급 화면은 포털 TLS 켜짐, gRPC TLS 꺼짐, 함수 위치 확인 꺼짐이고 문구가 spec.md BR-19 표와 같다
    And 종료 코드는 0 또는 3010이고 VM이 재부팅되지 않았으며 재부팅을 묻는 창이 없었다
    And 서비스가 RUNNING이고 lsass.exe가 C:\Program Files\PurpleXAgent\purplex-ldap.dll을 불러왔다
    And HKLM\Software\PurpleXAgent\Settings에 AGENT_PROFILE=Production, AGENT_ID=auto, USE_TLS=1, GRPC_TLS=0이 있다
    And first.log, C:\ProgramData\PurpleXAgent\install-setup.log 어디에도 T가 없다

  # 위치: docs/e2e-test-scenario.md (테스트 VM, S-13 상태에서 레지스트리를 SERVER_PORTAL_URL=<시험 포털>, AGENT_PROFILE=Dev, USE_TLS=1로 맞춤, version.props만 올린 새 MSI는 작업 트리에서 임시로 만들고 커밋하지 않음)
  @INS-005/S-14 @manual @powershell
  Scenario: 업그레이드 화면은 지난번 값을 채우고 끈 체크는 0으로 저장된다
    Given 업그레이드 전 .portal-token의 해시를 기록한 VM
    When 새 MSI를 두 번 눌러 기존 설치 화면에서 Reinstall을 고르고, 포털 TLS 체크만 끄고 설치한다
    Then 기존 설치 화면에 Reinstall·Uninstall 단추와 재부팅 안내문이 있다
    And 설치 폴더 선택 화면 없이 서버 연결 화면은 <시험 포털>·Dev·auto, TLS·고급 화면은 포털 TLS 켜짐으로 나온다
    And 업그레이드 뒤 purplex-agent.exe는 C:\Program Files\PurpleXAgent에 있다
    And 종료 코드는 0 또는 3010이고 재부팅을 묻는 창이 없다
    And appsettings.override.json의 PortalTls가 false이고 레지스트리 USE_TLS가 0이다
    And install-setup.log에 "완료: 포털 토큰 (내장 값)"이 있다

  # 위치: docs/e2e-test-scenario.md (테스트 VM, S-14 상태)
  @INS-005/S-15 @manual @powershell
  Scenario: 화면 설치에서도 명령줄 속성이 지난번 값을 이긴다
    Given 레지스트리 AGENT_PROFILE=Dev인 VM
    When msiexec /i <같은 판 다른 빌드 MSI> AGENT_PROFILE=Local GRPC_TLS=1로 화면을 열어 Reinstall까지 가서 서버 연결·TLS·고급 화면을 본다
    Then 프로필 목록 상자는 Local, gRPC TLS 체크는 켜짐이다
    And 그대로 설치하면 서비스 키 Environment 값이 PURPLEX_PROFILE=Local이다

  # 위치: docs/e2e-test-scenario.md (테스트 VM, 같은 MSI 파일을 다시 실행)
  @INS-005/S-16 @manual @powershell
  Scenario: 같은 MSI의 Reinstall은 확인 화면 없이 setup을 다시 돌린다
    Given 지금 설치된 것과 같은 MSI 파일과, install-setup.log의 수정 시각을 기록한 VM
    When MSI를 두 번 눌러 유지관리 환영 화면, 기존 설치 화면, Reinstall, 서버 연결, TLS·고급 순서로 가서 에이전트 ID를 dc-ui-01로 바꾸고 Next를 누른다
    Then 설치 폴더 화면과 설치 확인 화면 없이 진행 화면으로 간다
    And 끝난 뒤 install-setup.log의 수정 시각이 바뀌었고 appsettings.override.json의 AgentId가 dc-ui-01이다
    And 서비스가 RUNNING이다

  # 위치: docs/e2e-test-scenario.md (테스트 VM, LDAP 보호가 돌고 우리 필터가 있는 상태, 시험용 포털)
  @INS-005/S-17 @manual @powershell
  Scenario: 같은 MSI의 Uninstall은 우리 제거 정리를 거친다
    Given 같은 MSI 파일로 설치되어 lsass.exe에 purplex-ldap.dll이 있는 VM
    When MSI를 두 번 눌러 기존 설치 화면에서 Uninstall을 누른다
    Then 종료 코드는 0 또는 3010이고 재부팅을 묻는 창이 없다
    And 시험용 포털이 unregister를 받았다
    And C:\ProgramData\PurpleXAgent\uninstall.log가 있고 "완료: LDAP DLL 빼기"와 "완료: Windows 필터 지우기"로 시작하는 줄이 있다
    And .portal-token과 HKLM\Software\PurpleXAgent가 없다

  # 위치: docs/e2e-test-scenario.md (테스트 VM, S-14와 같은 낮은 판이 설치된 상태)
  @INS-005/S-18 @manual @powershell
  Scenario: 다른 판의 Uninstall은 옛 제품의 진짜 제거를 따로 띄운다
    Given 낮은 판이 설치되어 lsass.exe에 purplex-ldap.dll이 있는 VM
    When 새 판 MSI를 두 번 눌러 기존 설치 화면에서 Uninstall을 누르고, 새로 뜬 제거 창에서 제거를 확인한다
    Then Uninstall 설명 글자는 "Opens the removal of the installed version in a new window and closes this setup."이다
    And 새 판 설치는 아무것도 설치하지 않고 끝난다
    And 옛 판 제거가 끝난 뒤 uninstall.log에 "완료: LDAP DLL 빼기"가 있고 프로그램 목록에 Purplex Agent가 없다

  # 위치: docs/e2e-test-scenario.md (테스트 VM, 제품 없음)
  @INS-005/S-19 @manual @powershell
  Scenario Outline: 명령줄을 깨뜨리는 입력은 화면이 알림으로 막는다
    Given 처음 설치의 <screen> 화면
    When <field> 칸에 <value>를 넣고 Next를 누른다
    Then 입력 알림 창에 <message>가 나오고 OK를 누르면 같은 화면에 머문다
    Examples:
      | screen   | field         | value          | message                                                                                               |
      | 서버 연결 | 포털 주소     | portal.example | The management portal URL must start with http:// or https://.                                         |
      | 서버 연결 | 포털 주소     | https://a"b    | The management portal URL must not contain a double quotation mark (") or end with a backslash (\).     |
      | 서버 연결 | 에이전트 ID   | dc01\          | The agent ID must not contain a double quotation mark (") or end with a backslash (\).                 |
      | TLS·고급  | 인증서 폴더   | D:\certs\      | The TLS certificate folder must not contain a double quotation mark (") or end with a backslash (\).   |

  # 위치: docs/e2e-test-scenario.md (테스트 VM, 제품 없음)
  @INS-005/S-20 @manual @powershell
  Scenario: 무인 설치는 화면 없이 INS-002·INS-003과 같은 결과를 낸다
    Given 제품이 없는 VM
    When msiexec /i <MSI> /qn SERVER_PORTAL_URL=<시험 포털> PROTECTION_MODE=Ldap AGENT_PROFILE=Dev PORTAL_TOKEN=T /l*v qn.log를 실행한다
    Then 종료 코드는 0 또는 3010이고 어떤 창도 뜨지 않는다
    And appsettings.override.json의 키는 ServerPortalUrl, ProtectionMode와 인증서 경로 셋뿐이고 PortalTls·GrpcTls·AgentId 키가 없다
    And 레지스트리에는 SERVER_PORTAL_URL, PROTECTION_MODE, AGENT_PROFILE만 있고 USE_TLS·GRPC_TLS·AGENT_ID 값이 없다
    And purplex-agent.exe는 C:\Program Files\PurpleXAgent에 있다
    And qn.log에 T가 없다

  # 위치: tools/tests/Test-InstallBuild.ps1
  @INS-005/S-21 @unit @powershell
  Scenario: 설치 폴더는 항상 기본 폴더로 고정된다
    Given install 아래의 두 정의 파일
    When SetProperty, Property, Publish 요소를 읽는다
    Then Id="INSTALLFOLDER"인 SetProperty는 하나이고 Action="PxFixFolder", Value="[ProgramFiles64Folder]PurpleXAgent\", Sequence="both", Before="CostFinalize"이며 Condition이 없다
    And Id="INSTALLFOLDER"인 Property 요소가 없다
    And Dialog="InstallDirDlg"인 Publish와 InstallDirDlg로 가는 NewDialog가 없다
    And Property="INSTALLFOLDER"인 Publish가 없다

  # 위치: docs/e2e-test-scenario.md (테스트 VM, 제품 없음. D:\Apps에 다른 파일이 있음)
  @INS-005/S-22 @manual @powershell
  Scenario: 명령줄에 INSTALLFOLDER=D:\Apps를 줘도 기본 폴더에 설치되고 D:\Apps는 그대로다
    Given D:\Apps의 파일 목록과 icacls 결과를 적어 둔 VM
    When msiexec /i <MSI> /qn INSTALLFOLDER=D:\Apps를 실행한다
    Then purplex-agent.exe는 C:\Program Files\PurpleXAgent에 있다
    And D:\Apps의 파일 목록과 icacls 결과는 설치 전과 같고 D:\Apps\PurpleXAgent는 없다
```

## 변경 이력

| 날짜 | 변경 | 사유 |
| --- | --- | --- |
| 2026-12-07 | 초안 작성(20개: unit PowerShell 9, manual 개발 PC 3, manual VM 8) | spec.md 초안과 같음 |
| 2026-12-07 | S-21(unit)·S-22(manual VM) 추가, S-19에 포털 주소의 큰따옴표 행 추가 | 리뷰 반영(spec.md BR-20·BR-28) |
| 2026-12-07 | 사용자 결정: 설치 폴더 선택 화면을 빼고 항상 기본 폴더에 설치. S-03·S-04·S-05·S-08·S-09·S-11·S-13·S-14·S-20의 폴더 관련 기대값을 바꾸고 S-21·S-22를 새 동작으로 다시 씀(ID와 수는 그대로). 머리말 표의 개수를 22개로 바로잡음 | 사용자 결정(spec.md BR-22). 배경은 재리뷰 Major: 일반 사용자가 미리 만든 폴더에는 DLL을 심을 수 있음 |
