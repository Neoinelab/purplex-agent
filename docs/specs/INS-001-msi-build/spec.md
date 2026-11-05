# INS-001 MSI 빌드 (build-msi.cmd, build.ps1 7단계, 파일 복사 전용 WiX 패키지, 게이트 연결)

상태: implemented

- 배경: 사용자 요청 "빌드하고 msi 파일을 만들어주는 스크립트를 하나 만들어줘". `install/build.ps1`의 7단계 `MSI 생성`이 건너뜀이고 저장소에 WiX 프로젝트가 없어, 실행기만 만들면 MSI가 나오지 않습니다. 그래서 실행기·7단계·최소 패키지·게이트를 한 변경으로 묶습니다.
- 크기: **대**. 설치 영역이고, 빌드 스크립트의 단계 동작과 AGT-001 기대값이 바뀌며, 저장소에 MSI 패키지 정의가 처음 들어옵니다.
- 이번 MSI는 **파일만 복사**합니다. 서비스를 등록하지 않으므로 DC에 설치해도 주입이 일어나지 않습니다.
- 관련 정본: PRD 5.10절(FR-INSTALL-01·02·06·09·10), 14장 "MSI 파일" 행, `docs/dev/build.md`, AGT-001 3.6절(BR-39~BR-44)·4.6절, `docs/harness-guide.md` 8.5절.
- 의존: AGT-001의 8단계 구조와 `install/publish/` 파일 8개를 그대로 씁니다. 바뀌는 기대값은 10장에 적습니다.
- clean-room: 기존 제품의 WiX 파일을 열지 않고 정했습니다. 기존 실행기의 여러 단계 구조를 옮기지 않으며, MSI 존재 확인은 `build.ps1` 7단계가 맡습니다. 파일 이름 `build-msi.cmd`만 사용자가 지정해 같습니다(8장).

## 1. 목표 / 범위 밖

### 목표

1. 저장소 최상위 `build-msi.cmd`: `install\build.ps1`을 부르고 인수를 넘기고 종료 코드를 그대로 돌려주는 얇은 실행기.
2. `install/build.ps1` 7단계 `MSI 생성` 구현: 이전 MSI 제거 → WiX 프로젝트 빌드 → 새 MSI 존재 확인. 이전 빌드의 MSI가 남아 성공으로 보이면 안 됩니다.
3. 최소 WiX 패키지: 64비트, per-machine, `C:\Program Files\PurpleXAgent`에 `install/publish/` 파일 8개를 복사, major upgrade, 새 UpgradeCode, `REBOOT=ReallySuppress`.
4. 게이트 연결: `AffectedTargets.ps1`과 `check-cleanroom.ps1`이 `.wxs`·`.wxl`·`.wxi`·`.wixproj`·`build-msi.cmd`를 검사합니다.

### 범위 밖

| 항목 | 들어갈 곳 |
| --- | --- |
| 서비스 등록·시작(FR-INSTALL-05), Custom Action(FR-INSTALL-04·08) | Phase 8 |
| 설치 화면·MSI 속성(FR-INSTALL-03·07) | Phase 8 |
| 코드 서명·MSI 서명(FR-INSTALL-11). 6·8단계는 지금처럼 건너뜀 | Phase 8 |
| `symsrv.dll`, 인증서 샘플, 규칙 예시 파일(FR-INSTALL-01 일부), ProgramData 폴더 생성 | Phase 2·8 |
| 버전 올리기 자동화(FR-INSTALL-09) | Phase 8 |
| `install/*.ps1`과 `build-msi.cmd` 밖 `.cmd`의 clean-room 내용 검사, `GateOwners.ps1` 담당 표시 | 9장 Q6 |
| 읽기 전용 MSI 표 확인 도구를 저장소에 두기(지금은 e2e S-30 행의 절차) | Phase 8. 도구를 넣으면 자체 테스트까지 필요함. 허용 목록은 `.wxs`·`.wixproj`에 요소·속성을 더하는 결함만 빌드 없이 잡음 |
| 허용 목록이 보지 않는 경로: `.wxs`의 처리 명령(`<?include?>`), `install/Directory.Build.props`·`.targets`, `PropertyGroup Condition`, `publish`라는 이름의 하위 폴더. 지금 이런 파일·구문은 없고 일부러 넣어야 생김 | Phase 8(패키지가 커질 때 함께 재검토) |

## 2. 용어

- **이전 MSI**: 7단계가 시작할 때 `install/bin/Release/PurplexAgent-<버전>.msi`에 이미 있는 파일.
- **WiX 빌드**: 4.2절의 `dotnet build` 명령 한 번.
- **표 확인**: Windows Installer COM(`WindowsInstaller.Installer`)의 `OpenDatabase(<경로>, 0)`으로 MSI를 읽기 전용으로 열어 표를 읽는 일. 아무것도 설치하지 않습니다. 0은 `msiOpenDatabaseModeReadOnly`입니다.

## 3. 동작 규칙

### 3.1 실행기 `build-msi.cmd`

- BR-1: `build-msi.cmd`는 자기 파일이 있는 폴더의 `install\build.ps1`을 `powershell -NoProfile -ExecutionPolicy Bypass -File`로 실행한다.
- BR-2: 받은 인수를 순서와 따옴표 묶음을 바꾸지 않고 `install\build.ps1`에 넘긴다.
- BR-3: `build-msi.cmd`의 종료 코드는 PowerShell 프로세스의 종료 코드와 같다. 환경 변수 `ERRORLEVEL`이 있어도 같다. 그래서 `%ERRORLEVEL%`을 펼치지 않고 PowerShell 호출을 파일의 마지막 명령으로 둔다(인수 없는 `exit /b`는 0을 돌려주므로 쓰지 않는다).
- BR-4: 현재 폴더가 어디든, 저장소 경로에 공백이 있어도 BR-1~BR-3대로 동작한다.
- BR-5: `build-msi.cmd`는 BR-1~BR-3 밖의 일을 하지 않는다. 스크립트 존재 확인, MSI 존재 확인, 자체 성공·실패 문구 출력, 명령 에코가 없다.
- BR-6: 파일 내용은 ASCII 바이트만 쓰고 모든 줄 끝은 CRLF다. 주석이 있으면 영어다(cmd.exe가 UTF-8 한국어를 잘못 해석해 줄이 깨질 수 있어서입니다).

### 3.2 `install/build.ps1` 7단계

- BR-7: 8단계의 이름·순서·`[n/8]` 표기를 유지한다. 6단계 `코드 서명`과 8단계 `MSI 서명`은 AGT-001 BR-40의 건너뜀 경고를 그대로 쓰고, 7단계 `MSI 생성`은 건너뛰지 않는다.
- BR-8: 7단계는 (1) 이전 MSI 제거, (2) WiX 빌드, (3) 새 MSI 존재 확인을 이 순서로 한다. 이전 MSI가 없으면 (1)은 아무 일도 하지 않고 성공이다.
- BR-9: (1)이 실패하면 `이전 MSI를 지울 수 없습니다: <경로> (<이유>)`를 쓰고 WiX 빌드를 하지 않으며 단계 종료 코드는 1이다.
- BR-10: (2)가 0이 아닌 코드 N으로 끝나면 단계 종료 코드는 N이고 새 MSI 존재를 확인하지 않는다. 별도 문구 없이 AGT-001 BR-42의 `단계 실패: MSI 생성 (종료 코드 N)`으로 알린다.
- BR-11: (2)가 0으로 끝났는데 파일이 없으면 `MSI가 만들어지지 않았습니다: <경로>`를 쓰고 단계 종료 코드는 1이다. 확인은 파일 존재만 보며 크기와 내용은 보지 않는다.
- BR-12: BR-9·BR-11의 `<경로>`는 4.1절 `Msi` 값(전체 경로), `<이유>`는 예외 메시지다.
- BR-13: `-DryRun`이면 7단계는 줄만 쓴다. 이전 MSI를 지우지 않고 WiX 빌드를 하지 않으며 끝 줄을 쓰지 않는다.
- BR-14: 모든 단계가 끝나면 `빌드 완료: install/bin/Release/PurplexAgent-<버전>.msi (건너뛴 단계 N개)`를 쓰고 종료 코드 0으로 끝난다. N은 Skip 단계 수이며 이 스펙에서 2다. 경로는 슬래시로 쓴 저장소 기준이고 파일 이름은 4.1절 `Msi`의 이름이다.
- BR-15: 새 명령줄 인수를 더하지 않는다. `build.ps1`의 인수는 `-DryRun` 하나 그대로다(AGT-001 BR-44).

### 3.3 WiX 패키지

- BR-16: 패키지는 `install/PurplexAgent.wixproj`와 `install/PurplexAgent.wxs` 두 파일로 정의한다. 산출물은 `install/bin/Release/PurplexAgent-<버전>.msi`다. 프로젝트는 `Purplex.Agent.sln`과 CMake에 넣지 않으며 7단계만 빌드한다(`dotnet test`와 게이트 `build`가 WiX 복원을 요구하지 않게 하기 위해서입니다).
- BR-17: 프로젝트는 `<Project Sdk="WixToolset.Sdk/5.0.2">`로 SDK를 고정하고 `InstallerPlatform`을 `x64`로 둔다. WiX 확장 패키지와 `PackageReference`는 쓰지 않는다.
- BR-18: 패키지 값은 4.3절 표와 같다.
- BR-19: 설치 파일은 4.4절의 8개를 `File` 요소로 하나씩 적는다. `Files` 요소, `HarvestDirectory`, `Source`의 `*`·`?`로 파일을 모으지 않는다.
- BR-20: 4.4절 파일이 `install/publish/`에 하나라도 없으면 WiX 빌드가 0이 아닌 코드로 끝난다.
- BR-21: 더 낮은 버전과 같은 버전의 설치 제품은 새 MSI가 먼저 제거한 뒤 설치한다(major upgrade, `AllowSameVersionUpgrades="yes"`, 제거 시점은 설치 시작 전이라 `Schedule`을 적지 않음). 더 높은 버전이 설치되어 있으면 `A newer version of Purplex Agent is already installed.`로 설치를 거부한다. 확인 질문 Q1.
- BR-22: `Property` 표에 `REBOOT=ReallySuppress`를 둔다(FR-INSTALL-06).
- BR-23: 패키지에 서비스 설치·제어, Custom Action, 설치 화면, 레지스트리 값, ProgramData 폴더가 없다.
- BR-24: cabinet을 MSI 안에 넣어 산출물은 MSI 파일 하나로 설치할 수 있다. `install/bin/Release/`에 `*.cab`이 없다.
- BR-25: MSI에 들어가는 문자열(제품 이름, 제조사, BR-21 문구)은 ASCII다. 패키지의 언어·코드 페이지에 표시가 좌우되지 않게 하기 위해서입니다. 확인 질문 Q4. `.wxs` 주석은 한국어를 쓴다(MSI에 들어가지 않습니다).
- BR-26: Windows Installer 검증(ICE)을 끄지 않는다. `SuppressValidation`을 두지 않고, `AllowSameVersionUpgrades`가 내는 ICE61 경고는 허용한다. 확인 질문 Q5.
- BR-26a: `.wxs`의 요소·속성은 4.5절 허용 목록 그대로다. 목록 밖의 요소나 속성은 쓰지 않으며, 값이 정해진 항목은 그 값이다. 패키지에 새 요소·속성을 더하려면 이 스펙을 먼저 고친다.
- BR-26b: 프로젝트의 자식은 `Import`와 `PropertyGroup` 하나씩이다. `Import`는 `..\version.props`이고, `PropertyGroup` 자식은 `InstallerPlatform`·`OutputName`·`DefineConstants` 셋뿐이다. `OutputName`은 `PurplexAgent-$(PurplexVersion)`, `DefineConstants`는 `ProductVersion=$(PurplexVersion)`이다.
- BR-26c: WiX SDK가 `**/*.wxs`와 `**/*.wxl`을 자동으로 넣으므로, `install/` 아래(`publish`·`bin`·`obj` 제외) `.wxs`는 `PurplexAgent.wxs` 하나뿐이고 `.wxl`·`.wxi`는 없다.

### 3.3a 제품 버전

- BR-33: 제품 버전의 원본은 저장소 최상위 `version.props`의 `PurplexVersion` 하나다. MSI 제품 버전, MSI 파일 이름, `purplex-agent.exe`의 파일·어셈블리 버전이 이 값을 쓴다. 다른 파일에 버전 숫자를 적지 않는다.
- BR-34: 값 형식은 `<숫자>.<숫자>.<숫자>`다. Windows Installer가 네 번째 자리를 업그레이드 판단에 쓰지 않으므로 네 자리를 받지 않는다.
- BR-35: `build.ps1`은 `Get-ProductVersion -Path <파일>`로 값을 읽는다. 파일이 없거나 형식이 맞지 않으면 `버전 값이 올바르지 않습니다: <값>`으로 시작하는 예외를 던지고, 그 단계가 실패해 빌드가 멈춘다. 파일이 없거나 XML로 읽을 수 없을 때 `<값>`은 파일 경로다.
- BR-36: `purplex-agent/Directory.Build.props`는 `version.props`를 가져와 `Version`을 `$(PurplexVersion)`으로 둔다. 네이티브 DLL에는 버전 리소스가 없어 이번 범위에 넣지 않는다(FR-INSTALL-09, Phase 8).

### 3.4 게이트

- BR-27: `check-cleanroom.ps1`은 `.wxs`, `.wxl`, `.wxi`, `.wixproj`, 저장소 최상위 `build-msi.cmd`·`version.props`의 내용을 검사한다. `install/` 아래 어느 깊이의 같은 파일도 해당한다.
- BR-28: 전체 검사(`-Files` 없음)는 저장소 최상위 파일 목록에 `build-msi.cmd`를 포함한다. `-Files build-msi.cmd`로 불러도 내용을 검사한다.
- BR-29: 최상위의 다른 `.cmd`와 `install/` 아래 `.cmd`의 내용은 검사 대상이 아니다(지금과 같음. 경로 검사는 `install/` 아래에 그대로 적용됩니다).
- BR-30: `AffectedTargets.ps1`은 `install/` 아래 어느 깊이의 `.wxs`·`.wxl`·`.wxi`·`.wixproj`와 최상위 `build-msi.cmd`·`version.props`를 `ScriptChecks`의 `tools/tests/Test-InstallBuild.ps1`과 `CleanroomFiles`에 연결한다.
- BR-31: `install/publish/`, `bin/`, `obj/` 아래 파일과 최상위의 다른 `.cmd`는 BR-30 대상이 아니다.
- BR-32: `tools/fault-injection.ps1`에 사례 `cleanroom-wxs`(금지어가 든 새 `.wxs`), `cleanroom-cmd`(`build-msi.cmd`에 금지어를 더함), `cleanroom-version`(`version.props`에 금지어를 더함)을 추가한다. 세 사례 모두 게이트 `cleanroom`이 잡는다.

## 4. 경계 계약

| 계약 | 쓰는 쪽 | 읽는 쪽 | 변경 |
| --- | --- | --- | --- |
| 실행기 → 빌드 스크립트(인수, 종료 코드) | `build-msi.cmd` | `install/build.ps1` | 신설 |
| 빌드 스크립트 → WiX 프로젝트(4.2절 명령) | `install/build.ps1` | `install/PurplexAgent.wixproj` | 신설 |
| 설치 파일 8개(4.4절) | `install/build.ps1`의 5단계 | `install/PurplexAgent.wxs` | 신설. 양쪽 목록이 같아야 함(S-21) |
| 빌드 끝 줄(명령줄 출력) | `install/build.ps1` | 사람, AGT-001 S-36 | 변경(10장) |
| 게이트 매핑 | `tools/gates/AffectedTargets.ps1` | `tools/run-gates.ps1`, Stop hook, `tools/check-cleanroom.ps1` | 변경 |

C#↔C++ 계약(공유 메모리, 이벤트 파이프, `purplex-rules.dll` ABI, `injection` 출력, 설정 키)은 바뀌지 않습니다.

### 4.1 `Get-BuildPaths` 키와 테스트 경계

`Get-BuildPaths`에 키 둘을 더합니다.

| 키 | 값 |
| --- | --- |
| `Msi` | `<RepoRoot>\install\bin\Release\PurplexAgent-<버전>.msi`(`<버전>`은 `version.props`의 값) |
| `WixProject` | `<RepoRoot>\install\PurplexAgent.wixproj` |

테스트는 `build.ps1`을 점(.)으로 불러온 뒤 같은 이름의 함수를 정의해 대체합니다. 그래서 7단계는 경로를 `Get-BuildPaths`로만, 외부 명령을 기존 `Invoke-Tool -FilePath -Arguments`로만 얻습니다. 1~5단계는 기존 함수 `Invoke-NativeTargetBuild`·`Invoke-AgentPublish`·`Invoke-PublishCollect`를 그대로 부르고, `Invoke-Build`는 `Get-BuildSteps`를 그대로 씁니다. 파일 제거와 존재 확인은 `Invoke-Tool`을 거치지 않습니다.

### 4.2 WiX 빌드 명령

```text
dotnet build <WixProject> -c Release --no-incremental
```

- `Invoke-Tool`의 `FilePath`는 `dotnet`, `Arguments`는 위 순서의 다섯 값입니다.
- `--no-incremental`은 필수입니다. WiX SDK 5.0.2는 MSI를 `obj`에 만들어 `bin`으로 복사하고, 다시 만들지 판단할 때도 `obj`의 산출물을 봅니다(`tools/wix.targets`의 `CoreCompile` Outputs와 출력 폴더 복사 단계). 따라서 `bin`의 MSI만 지우면 `obj`의 오래된 MSI가 그대로 복사될 수 있습니다. 5단계의 `Copy-Item`이 원본 파일 시각을 유지하므로 입력이 더 새것으로 보이지 않는 경우가 실제로 있습니다.
- `-p:Platform`을 넘기지 않습니다. `Platform`이 비어 있으면 `AnyCPU`가 되어 출력이 `bin\Release\`이고, 다른 값이면 `bin\<Platform>\Release\`로 바뀌기 때문입니다. 64비트 지정은 `InstallerPlatform`이 맡습니다. 환경 변수 `Platform`이 있어 출력이 달라지면 BR-11이 실패로 잡습니다.

### 4.3 패키지 값

| 항목 | 값 | 근거 |
| --- | --- | --- |
| 제품 이름 `Name` | `Purplex Agent` | PRD 14장 표시 이름 |
| 제조사 `Manufacturer` | `Purplex` | Q2 |
| 버전 `Version` | `$(var.ProductVersion)`(값은 `version.props`, 현재 `2.0.0`) | BR-33, 사용자 지시 |
| `UpgradeCode` | `176BF79E-2964-4F88-B701-31F5E140411D` | PRD 14장 "새로 발급", Q7 |
| `Scope` | `perMachine` | 00-input 범위 결정 |
| `Language` / `Codepage` | `1033` / `1252` | BR-25, Q4 |
| 플랫폼 | `x64`(`InstallerPlatform`), 요약 정보 Template `x64;1033` | FR-INSTALL-01 |
| 설치 폴더 | `StandardDirectory Id="ProgramFiles64Folder"` 아래 `Directory Id="INSTALLFOLDER" Name="PurpleXAgent"` | FR-INSTALL-02 |
| 미디어 | `MediaTemplate EmbedCab="yes"` | BR-24 |
| `ProductCode` | 적지 않음(빌드마다 WiX가 생성) | major upgrade |

`UpgradeCode`는 한 번 배포하면 바꾸지 않습니다. `.wxs`에는 중괄호 없이 대문자로 적습니다.

### 4.4 설치 파일 (AGT-001 4.6절과 같음)

`File/@Source`는 프로젝트 기준 `publish\<파일 이름>`입니다. `symsrv.dll`은 Phase 2에서 더합니다.

```text
purplex-agent.exe
appsettings.json
appsettings.Local.json
appsettings.Dev.json
appsettings.Production.json
purplex-rules.dll
purplex-ldap.dll
purplex-rpc.dll
```

### 4.5 패키지 정의 허용 목록 (BR-26a)

| 요소 | 속성 | 정해진 값 |
| --- | --- | --- |
| `Wix` | (이름공간 선언만) | |
| `Package` | `Name`, `Manufacturer`, `Version`, `UpgradeCode`, `Scope`, `Language`, `Codepage` | 4.3절 |
| `MajorUpgrade` | `AllowSameVersionUpgrades`, `DowngradeErrorMessage` | BR-21 |
| `MediaTemplate` | `EmbedCab` | `yes` |
| `Property` | `Id`, `Value` | 한 개만, `REBOOT`=`ReallySuppress` |
| `StandardDirectory` | `Id` | 한 개만, `ProgramFiles64Folder` |
| `Directory` | `Id`, `Name` | 한 개만, 4.3절 |
| `ComponentGroup` | `Id`, `Directory` | `Directory`=`INSTALLFOLDER` |
| `Component` | (없음) | 8개 |
| `File` | `Source` | 4.4절 |
| `Feature` | `Id`, `Level` | `Level`=`1` |
| `ComponentGroupRef` | `Id` | |

속성을 적지 않는 것이 계약인 항목이 있습니다. `ProductCode`는 빌드마다 새로 생겨야 하고, `Schedule`은 기본값이 설치 시작 전 제거이며, `Component`의 `Permanent`·`Bitness`는 제거와 64비트 조건을 바꿉니다. 허용 목록은 이런 항목이 들어오는 것을 빌드 없이 막습니다.

## 5. 비기능·안전

- **fail 방향**: 규칙 적용·hook 경로가 없어 fail-open/closed를 새로 정하거나 바꾸지 않습니다. 파일만 복사하므로 설치만으로 LSASS·RPC 프로세스에 DLL이 들어가지 않습니다.
- **배포 금지**: 이 MSI는 서명되지 않았고 서비스도 등록하지 않으며 `symsrv.dll`이 없습니다. 테스트 VM 전용이며 Phase 8 전에 운영 DC에 배포하지 않습니다.
- **재부팅**: `REBOOT=ReallySuppress`로 자동 재부팅이 없습니다. 파일 잠금이 있으면 3010이 나올 수 있고 성공으로 봅니다(FR-INSTALL-06).
- **거짓 성공**: 7단계 전에 실패하면 이전 MSI는 남지만 종료 코드는 1이고 끝 줄을 쓰지 않습니다. 성공 판단은 종료 코드로 합니다. 7단계에 들어간 뒤 실패하면 이전 MSI는 사라진 상태입니다.
- **빌드 환경**: 첫 빌드는 WiX SDK를 NuGet에서 복원합니다(개발 PC 캐시에 5.0.2가 있음). SDK의 `tools/net6.0/wix.dll`은 `rollForward: Major`라 설치된 .NET 8·10 런타임에서 돕니다. `purplex-agent/Directory.Build.props`와 `Directory.Packages.props`는 `install/` 위 경로가 아니라서 적용되지 않으며 `TreatWarningsAsErrors`도 상속되지 않습니다.
- **실측 결과**: 승인 때 임시 폴더의 최소 WiX 프로젝트로 WiX 5.0.2와 dotnet SDK 10.0.400-preview의 조합, 비관리자 셸에서의 ICE 실행(ICE61 경고 확인), `publish\<이름>` 상대 경로 해석, `bin\Release` 출력을 확인했습니다. MajorUpgrade 제거 시점은 S-30에서 `RemoveExistingProducts`(1401)가 `InstallInitialize`(1500)보다 앞임을 확인했습니다. 다르면 스펙을 고치고 이력에 남깁니다.
- **줄 끝·제외 규칙**: `.gitattributes`(`*.cmd text eol=crlf`), `.gitignore`(`install/**/bin/`, `install/**/obj/`), `.editorconfig`(`wxs`·`wixproj` 들여쓰기 2)는 이미 맞아 바꾸지 않습니다. 다만 `.gitattributes`는 체크아웃 때만 적용되므로 작업 트리의 `build-msi.cmd`는 처음부터 CRLF로 저장합니다(S-05가 바이트로 봅니다).
- **개발 PC**: 자동 테스트는 설치하지 않고 실제 WiX를 돌리지 않습니다. 표 확인은 읽기 전용입니다. `msiexec` 실행은 사람이 테스트 VM에서 합니다.
- **비밀**: 포털 토큰을 패키지에 넣지 않습니다.
- **성능**: 한도 없음. `Test-InstallBuild.ps1`은 실제 빌드·WiX 복원을 하지 않아 지금처럼 수 초 안에 끝나야 합니다.

## 6. 수락 기준

- AC-1: 공백이 있는 경로의 `build-msi.cmd`를 다른 폴더에서 불러도 같은 폴더의 `install\build.ps1`이 실행된다 → S-01, S-29
- AC-2: 인수가 순서·따옴표 묶음 그대로 넘어가고, `-DryRun`이 실제 스크립트까지 닿으며, 모르는 인수는 빌드 없이 실패한다 → S-02, S-06, S-07
- AC-3: 종료 코드 0·1·7이 그대로 돌아오고, 스크립트가 없으면 0이 아니다 → S-03, S-04, S-07
- AC-4: `build-msi.cmd`는 ASCII·CRLF이고 `.msi` 문자열이 없으며 자체 출력이 없다 → S-01, S-05
- AC-5: 8단계 구조가 유지되고 6·8단계만 건너뛴다 → S-06, S-08
- AC-6: 7단계가 이전 MSI 제거 → `dotnet build <WixProject> -c Release --no-incremental` → 존재 확인 순서로 돈다 → S-09, S-10, S-11
- AC-7: 이전 MSI가 있어도 WiX 빌드가 실패하거나 새 파일을 만들지 않으면 종료 코드 1이고 `빌드 완료` 줄이 없으며, `obj`의 오래된 MSI가 쓰이지 않는다 → S-12, S-13, S-31
- AC-8: 이전 MSI를 지울 수 없으면 `이전 MSI를 지울 수 없습니다:`를 쓰고 WiX 빌드를 하지 않는다 → S-14
- AC-9: `-DryRun`은 이전 MSI를 건드리지 않고 WiX 빌드를 하지 않는다 → S-15
- AC-10: 성공의 끝 줄은 `빌드 완료: install/bin/Release/PurplexAgent-<버전>.msi (건너뛴 단계 2개)`다 → S-16, S-29
- AC-11: 프로젝트와 패키지 값이 BR-16~BR-18·BR-21·BR-22·BR-24·BR-26, 4.3절과 같다 → S-17, S-18, S-19, S-29, S-30
- AC-12: 설치 파일 8개가 명시 목록이고 5단계가 모으는 목록과 같으며, 하나라도 없으면 빌드가 실패한다 → S-20, S-21, S-30, S-32
- AC-13: 패키지에 서비스·Custom Action·확장이 없다 → S-22, S-30
- AC-14: 금지어가 든 `.wxs`·`.wxl`·`.wxi`·`.wixproj`·`build-msi.cmd`가 게이트 `cleanroom`에 걸리고, 대상 밖 파일은 전과 같다 → S-23, S-24, S-25, S-28
- AC-15: 새 파일 종류가 `Test-InstallBuild.ps1`과 clean-room에 연결되고 산출물은 제외된다 → S-26, S-27
- AC-16: 테스트 VM에 설치하면 파일 8개가 복사되고 서비스·주입·재부팅이 없다 → S-33
- AC-17: 높은 버전과 같은 버전 MSI는 이전 제품을 대체해 설치 항목이 하나이고, 낮은 버전은 거부된다 → S-34
- AC-18: 제거하면 설치 폴더가 사라진다 → S-35
- AC-19: 패키지 정의의 요소·속성이 4.5절 허용 목록 그대로이고, 프로젝트 속성과 정의 파일 수가 정해진 값과 같다 → S-36, S-37, S-38
- AC-20: 환경 변수 `ERRORLEVEL`이 있어도 실행기는 실제 종료 코드를 돌려준다 → S-39
- AC-21: `version.props` 한 곳이 MSI 제품 버전·파일 이름·에이전트 버전을 정한다 → S-17, S-18, S-37, S-40, S-30, S-42
- AC-22: 형식이 맞지 않는 버전은 빌드를 멈춘다 → S-41

## 7. 영향 경계와 담당

| 경계 | 담당 | 테스트 프로젝트 |
| --- | --- | --- |
| `build-msi.cmd`, `version.props`, `install/build.ps1`, `install/PurplexAgent.wixproj`, `install/PurplexAgent.wxs`, `purplex-agent/Directory.Build.props` | adapter-engineer | `tools/tests/Test-InstallBuild.ps1` + `@manual` |
| `tools/check-cleanroom.ps1`, `tools/gates/AffectedTargets.ps1`, `tools/fault-injection.ps1` | 메인 세션(`GateOwners.ps1`의 `tools/` 규칙). 00-input T04는 adapter-engineer만 적고 있어 위임 때 경로를 명시해야 함 | `tools/tests/Test-CheckCleanroom.ps1`, `tools/tests/Test-RunGates.ps1` + S-28 |
| `tools/tests/*.ps1` 기대값·새 사례 | test-engineer | 위 세 파일 |
| 문서(11장), `docs/specs/AGT-001-phase0-skeleton/*`(10장) | 메인 세션 | `tools/check-spec-trace.ps1` |

Core(C#)·네이티브 변경은 없습니다(core-engineer·native-engineer 없음).

## 8. 승인 지점

`docs/harness-guide.md` 13.4절 기준입니다.

**기록하고 진행하는 결정 지점**

| 결정 지점 | 내용 |
| --- | --- |
| 스펙 승인 | `상태: approved`와 "사용자 위임으로 승인" 이력. 9장 질문을 권장안으로 결정하고 근거를 적음 |
| 테스트 기대값 변경 | AGT-001 S-33·S-36과 BR-39·BR-40(10장). 스펙·시나리오를 먼저 고치고 이력에 남김 |
| 새 NuGet 의존성 | `WixToolset.Sdk` 5.0.2(공급망·라이선스·MSI 크기) |

`fail-open/closed`·hook 경로·경계 계약(공유 메모리·NDJSON·규칙 의미론) 변경은 없습니다. 게이트 변경은 검사 대상을 넓히는 강화이며 clean-room 금지어·허용 목록은 바꾸지 않습니다. `Test-InstallBuild.ps1`의 단언 수가 줄지 않으므로 `artifacts/test-integrity-approved.txt`는 쓰지 않습니다.

**멈추고 묻는 관문**

| 관문 | 내용 |
| --- | --- |
| 설치·실제 서버 시험 | S-33~S-35의 `msiexec`는 사람이 테스트 VM에서 실행. 개발 PC에서 설치하지 않음 |
| 파일 삭제, git commit·push·PR | 사람이 함. `build.ps1`이 지우는 이전 MSI는 빌드 산출물 |

**최종 보고의 "사람 확인 권장"에 적을 것**: WiX 라이선스 MS-RL, 파일 이름이 기존 제품과 같은 `build-msi.cmd`(사용자 지정), Phase 8 전에 파일만 복사하는 불완전한 MSI를 만듦, `symsrv.dll` 미포함, 제품 버전 초기값, 제조사 표기, UpgradeCode 출처(Q7).

## 9. 확인 필요 질문

BR과 4장은 권장안으로 적혀 있습니다. 권장안을 받아들이면 Q7 값 교체 말고는 스펙을 고칠 필요가 없습니다.

- **Q1. 같은 버전으로 다시 만든 MSI** — 버전이 `0.1.0`으로 고정이고 `ProductCode`는 빌드마다 새로 생깁니다. 막아 두면 재빌드 MSI를 설치할 때 이전 제품이 제거되지 않아 설치 항목이 둘이 됩니다.
  - 권장 A: `AllowSameVersionUpgrades="yes"`. 시험 때 같은 버전 재빌드가 이전 제품을 대체합니다. 대가는 ICE61 경고입니다. 제거 뒤 설치 순서라 PRD FR-INSTALL-09가 걱정하는 "파일이 교체되지 않음"도 생기지 않습니다. 정식 릴리스마다 버전을 올리는 규칙은 그대로이고 Phase 8의 자동화가 맡습니다.
  - B: 막아 둠(기본값). PRD 문구에 가장 가깝지만 시험 때마다 수동 제거가 필요하고 잊으면 두 항목이 남습니다. S-34 표를 바꿔야 합니다.
- **Q2. 제조사 표기** — PRD 14장은 회사 키 포함 여부를 "결정 필요"로 두고 있습니다.
  - 권장 A: `Purplex`. 제품 이름과 맞고 기존 제품의 회사 이름을 들이지 않습니다. 설치 목록의 게시자로만 보이고 Phase 8에서 바꿔도 업그레이드에 영향이 없습니다.
  - B: 법인명. 값을 사람이 정해야 합니다.
- **Q3. 제품 버전 초기값**
  - 권장 A: `0.1.0`. Phase 8 전 불완전한 패키지임을 드러내고 `1.0.0`을 첫 정식 릴리스에 남깁니다. `Purplex.Agent.Service.csproj`에 `Version`이 없어 exe 파일 버전은 기본값이고 MSI 버전과 다릅니다. 맞추는 일은 FR-INSTALL-09(Phase 8)입니다.
  - B: `1.0.0`. exe 기본 버전과 비슷하지만 완성본으로 오해할 수 있습니다.
- **Q4. MSI 안 문자열의 언어** — 표시되는 것은 제품 이름·제조사·다운그레이드 거부 문구뿐이고 다운그레이드 문구는 무인 설치에서 화면에 보이지 않습니다.
  - 권장 A: ASCII 영어, `1033`/`1252`. DC의 OS 언어에 상관없이 깨지지 않습니다. 사용자 대상 문구는 한국어라는 저장소 규칙의 예외이며 설치 화면을 만드는 Phase 8에서 다시 정합니다.
  - B: 한국어, `1042`/`949`. 영어 OS DC에서 문구가 깨질 수 있습니다.
- **Q5. ICE 검증**
  - 권장 A: 켜 둠. 패키지 결함을 빌드에서 잡습니다. 실행 환경에서 ICE 자체가 돌지 않으면 그때 스펙을 고칩니다.
  - B: `SuppressValidation`. 빌드는 안정되지만 검증이 사라집니다.
- **Q6. 이번에 넓히지 않는 게이트 빈틈** — `install/*.ps1`과 `build-msi.cmd` 밖 `.cmd`는 clean-room 내용 검사 대상이 아니고, `Get-GateOwner`는 `install/build.ps1`·`.wxs`·`build-msi.cmd`에 `-`를 돌려줍니다.
  - 권장 A: 이번 범위 밖으로 둠. 00-input 범위 결정을 넓히지 않습니다. 담당 표시는 게이트 판정에 영향이 없습니다. 별도 HAR 스펙이나 Phase 8에서 다룹니다.
  - B: 함께 고침. `install/build.ps1` 내용 검사로 새 위반이 드러나면 이 변경이 커집니다.
- **Q7. UpgradeCode 출처** — 스펙 담당은 명령을 실행하지 않아 4.3절 값을 난수 생성기로 만들지 못했습니다. 형식은 GUID v4지만 손으로 적은 값입니다.
  - 권장 A: 승인 때 메인 세션이 `[guid]::NewGuid()`로 새로 발급해 `spec.md`(4.3절)·`scenarios.md`(S-18, S-30)의 값을 함께 바꾸고 이력에 남깁니다. 배포 뒤에는 바꿀 수 없어서 지금이 유일한 시점입니다.
  - B: 적힌 값을 그대로 씁니다. 충돌 가능성은 사실상 없지만 "새로 발급"의 근거가 약합니다.

## 10. AGT-001 변경 목록

AGT-001 문서는 이 스펙 범위가 아닙니다. 승인 뒤 메인 세션이 아래를 고치고 AGT-001 변경 이력에 "INS-001 승인, 7단계 구현"을 남깁니다.

| 위치 | 현재 | 변경 후 |
| --- | --- | --- |
| `spec.md` BR-39 표 7행의 동작 칸 | `건너뜀` | `이전 MSI 제거 → WiX 프로젝트 빌드 → 새 MSI 존재 확인(INS-001 BR-8~BR-12)` |
| `spec.md` BR-40 | `빌드 완료: install/publish (건너뛴 단계 3개)` | `빌드 완료: install/bin/Release/PurplexAgent-<버전>.msi (건너뛴 단계 2개)` |
| `spec.md` AC-29 | `6~8단계는 건너뜀 경고로` | `6·8단계는 건너뜀 경고로, 7단계는 다른 단계와 같은 줄로` |
| `scenarios.md` S-33 Then | `"[7/8] MSI 생성: 건너뜀 (Phase 8에서 구현)"` | `"[7/8] MSI 생성"` |
| `scenarios.md` S-36 Then | `마지막 줄은 "빌드 완료: install/publish (건너뛴 단계 3개)"다` | `마지막 줄은 "빌드 완료: install/bin/Release/PurplexAgent-<버전>.msi (건너뛴 단계 2개)"다` |
| `docs/e2e-test-scenario.md` AGT-001/S-36 행 | `빌드 완료: install/publish (건너뛴 단계 3개)` | `빌드 완료: install/bin/Release/PurplexAgent-<버전>.msi (건너뛴 단계 2개)` |
| `tools/tests/Test-InstallBuild.ps1` 60행 기대값 | `'[7/8] MSI 생성: 건너뜀 (Phase 8에서 구현)'` | `'[7/8] MSI 생성'` (test-engineer) |

BR-41~BR-44, S-34, S-35, AGT-001 4.6절은 바뀌지 않습니다. AGT-001 9장 Q4는 당시 결정 기록이므로 고치지 않습니다.

## 11. 같은 변경에서 고칠 문서

| 문서 | 내용 | 시점 |
| --- | --- | --- |
| `docs/e2e-test-scenario.md` | S-28~S-35 행 추가 | **승인과 같은 변경**(`approved`가 되면 `spec-trace`가 요구) |
| `docs/specs/README.md` | INS-001 상태 갱신 | 승인·구현 때 |
| `docs/dev/build.md` | `build-msi.cmd` 사용법, 단계 표 7행, 머리말의 "MSI는 Phase 8", `install/bin/Release/` 출력 | 구현 |
| `AGENTS.md` | "설치 (MSI)" 절의 Phase 8 문구, Tests 표 `install/*.ps1` 행에 `.wxs`·`.wixproj`·`build-msi.cmd` | 구현 |
| `docs/harness-guide.md` 8.5절 | clean-room 경로·내용 대상에 `build-msi.cmd`, `.wxs`, `.wixproj` | 구현 |
| `CLAUDE.md` 하네스 변경 이력 | 게이트 대상 확대와 결함 주입 사례 | 구현 |
| `install/build.ps1` 머리 주석 | "6~8단계"를 "6·8단계"로 | 구현 |

## 변경 이력

| 날짜 | 변경 | 사유 |
| --- | --- | --- |
| 2026-11-05 | 초안 작성 | 사용자 요청(build-msi.cmd로 빌드하고 MSI 만들기), `artifacts/00-input.md` 범위 결정 |
| 2026-11-05 | approved. Q1~Q6 모두 권장 A. Q7은 권장 A대로 `[guid]::NewGuid()`로 UpgradeCode를 새로 발급해 4.3절·S-18·S-30을 바꿈(`176BF79E-2964-4F88-B701-31F5E140411D`). 5장 "실측 전 항목"을 임시 프로젝트 실측 결과로 교체. 승인 지점: 테스트 기대값 변경(10장 목록을 AGT-001에 반영), 새 NuGet 의존성 `WixToolset.Sdk` 5.0.2(개발 PC 캐시에 있음. nuspec 기준 라이선스 MS-RL, 빌드 도구로만 쓰고 저장소에 소스를 넣지 않음. 사람 확인 권장). e2e 문서에 S-28~S-35 행 추가 | 사용자 승인 위임(2026-11-04)으로 메인 세션이 결정. Q1은 재빌드 시험에서 설치 항목이 둘로 남는 것을 막으려고, Q4는 DC의 OS 언어와 무관하게 깨지지 않게, Q5는 패키지 결함을 빌드에서 잡으려고, Q6은 범위를 00-input 결정 안에 두려고 |
| 2026-11-05 | S-19에 "MajorUpgrade에 Schedule 속성이 없다" 추가, BR-21에 같은 내용 명시 | 구현이 스펙에 없던 `Schedule="afterInstallInitialize"`를 넣어 `RemoveExistingProducts`(1501)가 `InstallInitialize`(1500) 뒤로 감. S-30 표 확인으로 재현했으나 단위 테스트가 이 속성을 보지 않아 통과했음. 사용자 위임으로 메인 세션이 결정 |
| 2026-11-05 | 리뷰 1회차 반영: BR-3에 환경 변수 `ERRORLEVEL` 조건, BR-26a~c와 4.5절 허용 목록 신설, BR-27·BR-30에 `.wxl`·`.wxi`, AC-19·AC-20, S-23·S-26 사례, S-36~S-39 추가. S-30 도구는 범위 밖으로 기록 | code-reviewer Major 1(금지 목록만 봐서 `ProductCode`·`SuppressIces`·`IgnoreRemoveFailure` 등 변이 8개가 105/0으로 통과), Minor 2. 사용자 위임으로 메인 세션이 결정 |
| 2026-11-05 | implemented. 게이트 24/24, 결함 주입 13/13, S-28~S-32 PASS, code-reviewer 재확인 1회차 통과(Blocker·Major 0). 재확인 Minor 2건(처리 명령, `Directory.Build.props`·`PropertyGroup Condition`)은 범위 밖 표에 기록하고 S-30 도구의 근거 문구를 좁힘. S-33~S-35는 사람이 테스트 VM에서 실행 | 사용자 위임으로 메인 세션이 결정. 지금 없는 파일을 일부러 넣어야 생기는 경로라 테스트를 늘리지 않음 |
| 2026-11-05 | 제품 버전을 `2.0.0`으로 바꾸고 MSI 파일 이름에 버전을 넣음(`PurplexAgent-<버전>.msi`). 버전 원본을 최상위 `version.props` 하나로 모음(BR-33~BR-36, BR-14·BR-16·BR-26b·BR-27·BR-30, 4.1·4.3절, AC-10·AC-21·AC-22, S-16~S-18·S-26·S-29~S-31·S-33~S-35·S-37, S-40~S-42 추가). Q3의 `0.1.0` 결정을 대체. 네이티브 DLL 버전 리소스는 범위 밖 | 사용자 지시("버전을 2.0.0으로 변경", "msi 파일 생성시 버전도 넣어주도록", "버전정보는 어디서 변경하는가"). "버전을 넣는다"는 MSI 안의 제품 버전이 이미 있어 파일 이름으로 해석 |
