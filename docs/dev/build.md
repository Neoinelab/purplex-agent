# 빌드 가이드

이 문서는 저장소를 빌드하는 방법의 기준 문서입니다(요약은 루트 `AGENTS.md`에 있습니다). 빌드 대상에 따라 쓰는 도구가 다릅니다.

- 네이티브 C++ 코드는 CMake preset `msvc-x64`로 빌드합니다. preset은 CMake 빌드 설정에 이름을 붙여 둔 묶음입니다.
- C# 에이전트는 `dotnet`으로 빌드합니다.
- 설치 파일(MSI)은 `install/`의 스크립트로 만듭니다.

처음이라면 "출력 폴더"에서 산출물 위치를 확인한 뒤, 설치 파일이 필요할 때 "MSI 만들기"를 봅니다.

MSI는 파일을 복사하고, Custom Action(설치 중에 실행되는 코드)으로 `purplex-agent.exe setup`을 실행하며, 서비스를 등록합니다(INS-002). 제거할 때는 `purplex-agent.exe uninstall`이 정리하고, 설치 화면은 만들지 않습니다(INS-003). 코드 서명은 서명 인수를 줄 때만 합니다(INS-004, "코드 서명" 절). 진짜 인증서로 서명한 빌드와 서명된 MSI의 테스트 VM 확인은 아직 하지 않았습니다. 사람이 해야 합니다.

## 출력 폴더

빌드 결과가 어디에 쌓이고 누가 가져가는지 정리합니다.

- 네이티브 DLL과 네이티브 테스트 exe는 `build/msvc-x64/bin/<구성>/`(예 `Release`)에 모입니다. C# 테스트와 Service 프로젝트, `install/build.ps1`이 여기서 `purplex-rules.dll`을 가져갑니다.
- C# 테스트와 Service 프로젝트는 `build/msvc-x64/bin/Release/purplex-rules.dll`이 있으면 자기 출력 폴더로 복사합니다. 이 파일이 없으면 DLL이 필요한 테스트가 `purplex-rules.dll을 불러올 수 없습니다`로 실패합니다. 그래서 C# 테스트 전에 `cmake --build --preset release --target purplex-rules`를 먼저 돌립니다.
- 아래 세 산출물은 모두 Git에서 제외합니다.
  - 에이전트를 게시(publish)할 때 나오는 중간 산출물: `build/agent-publish/`
  - 설치 파일 모음: `install/publish/`
  - MSI: `install/bin/Release/PurplexAgent-<버전>.msi`

## integration test 돌리기 `tools/run-integration-tests.ps1`

기본 빌드와 게이트는 unit 등급만 돌립니다. 외부 시스템과 연동하는 integration test는 사람이 이 스크립트로 돌립니다. 등급의 뜻은 `docs/harness-guide.md` 7.2절에 있습니다.

처음 한 번은 설정 파일을 만듭니다. `tools/integration/integration-tests.example.json`을 같은 폴더의 `integration-tests.local.json`으로 복사하고 값을 채웁니다. 이 파일은 Git에서 빠집니다. 비밀 값은 넣지 않습니다.

```bash
powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-integration-tests.ps1                  # C#과 네이티브 전부
powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-integration-tests.ps1 -Target csharp   # C#만
powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-integration-tests.ps1 -Target csharp -Scenario <ID>/S-NN
```

아래 표는 스크립트의 매개변수입니다.

| 매개변수 | 기본값 | 뜻 |
| --- | --- | --- |
| `-Target` | `all` | `all`, `csharp`, `native` 중 하나 |
| `-Scenario` | 없음 | 시나리오 ID 하나만 실행. `-Target csharp`와 함께만 씁니다 |
| `-Config` | `tools/integration/integration-tests.local.json` | 설정 파일 |
| `-Report` | `artifacts/integration/integration-<시각>.md` | 결과 파일 |
| `-FailOnSkip` | 꺼짐 | 건너뜀이 하나라도 있으면 실패로 봅니다 |

결과 파일에는 케이스마다 결과, 시나리오 ID, 테스트 이름, 대상, 시간, 메시지가 한 줄씩 있습니다. 마지막 출력 줄이 결과 파일 경로입니다. 원본 결과는 결과 파일과 같은 이름의 폴더에 있습니다. 빌드가 실패해 판정이 `ERROR`이면 그 폴더의 `dotnet-test.log`나 `cmake-build.log`에서 원인을 봅니다.

종료 코드는 0(`PASS`), 1(`FAIL`), 2(`ERROR`), 3(`NO-RUN`, 성공이 0건)입니다. 지금은 테스트가 없어서 3이 나옵니다.

## MSI 만들기 `build-msi.cmd`

저장소 최상위의 `build-msi.cmd`가 `install/build.ps1`을 부릅니다. 이 실행기는 받은 인수를 그대로 넘기고, 스크립트의 종료 코드를 그대로 돌려줍니다. 빌드가 끝나면 만들어진 MSI의 전체 경로를 알려 줍니다. 빌드가 성공했는데 MSI가 없으면 종료 코드 1로 끝납니다(`-DryRun`은 MSI를 확인하지 않습니다). 어느 폴더에서 불러도 됩니다. cmd.exe가 UTF-8 한국어를 잘못 해석하지 않도록, 이 파일은 ASCII·CRLF로만 씁니다.

아래 첫 명령은 실제로 MSI를 만듭니다. 두 번째 명령은 어떤 단계가 돌지 보기만 합니다.

```bash
build-msi.cmd            # 전체 빌드 후 서명 없는 MSI 생성
build-msi.cmd -DryRun    # 단계 줄만 출력, 아무것도 실행하지 않음
```

서명하지 않은 빌드가 성공하면 끝 줄 앞에 `서명하지 않은 MSI입니다. 테스트 VM에서만 쓰세요` 경고가 나옵니다. 서명하는 방법은 아래 "코드 서명" 절에 있습니다.

## 제품 버전 바꾸기 `version.props`

제품 버전은 저장소 최상위 `version.props`의 `PurplexVersion` 한 곳에서만 바꿉니다. 형식은 `<숫자>.<숫자>.<숫자>`입니다. 첫째 자리는 0~255, 둘째 자리는 0~255, 셋째 자리는 0~65535여야 합니다. Windows Installer가 제품 버전을 이 범위로만 다루기 때문입니다. 예를 들어 `255.255.65535`는 되고 `256.0.0`은 안 됩니다. 형식이나 범위가 틀리면 빌드가 멈춥니다.

아래 표는 이 값이 어디에 쓰이는지 보여 줍니다. 오른쪽 칸은 값이 2.0.0일 때의 결과입니다.

| 값을 쓰는 곳 | 결과 (2.0.0일 때) |
| --- | --- |
| MSI 제품 버전 | 설치된 프로그램 목록의 버전 2.0.0 |
| MSI 파일 이름 | `PurplexAgent-2.0.0.msi` |
| `purplex-agent.exe` 파일·어셈블리 버전 | 2.0.0.0 |
| 네이티브 DLL 3개(`purplex-rules.dll`, `purplex-ldap.dll`, `purplex-rpc.dll`)의 버전 리소스 | 파일 버전 2.0.0.0, 제품 버전 2.0.0 |

버전 리소스는 파일 속성의 "자세히" 탭에 보이는 버전 정보입니다. CMake가 빌드할 때 `version.props`를 읽어 만듭니다. 값만 바꾸고 `cmake --build --preset release`를 다시 실행해도 새 버전이 들어갑니다. CMake가 값을 읽지 못하면 구성이 `version.props의 PurplexVersion을 읽을 수 없습니다: <경로>`로 실패합니다.

정식 릴리스마다 값을 올립니다. 같은 버전으로 다시 만든 MSI는 시험용입니다.

## 설치 파일 빌드 스크립트 `install/build.ps1`

`build-msi.cmd`가 부르는 스크립트입니다. 직접 실행할 때는 아래 명령을 씁니다.

```bash
powershell -NoProfile -ExecutionPolicy Bypass -File install/build.ps1            # 실제 빌드
powershell -NoProfile -ExecutionPolicy Bypass -File install/build.ps1 -DryRun    # 단계 줄만 출력, 아무것도 실행하지 않음
```

스크립트는 아래 표의 순서대로 여덟 단계를 돕니다.

| 단계 | 이름 | 동작 |
| --- | --- | --- |
| 1 | `purplex-rules 빌드` | CMake preset `msvc-x64` 구성 + `release` 빌드, 타깃 `purplex-rules` |
| 2 | `purplex-ldap 빌드` | 타깃 `purplex-ldap` |
| 3 | `purplex-rpc 빌드` | 타깃 `purplex-rpc` |
| 4 | `에이전트 게시` | `dotnet publish` Release, `win-x64`, 자체 포함 단일 파일 → `build/agent-publish/` |
| 5 | `설치 파일 모으기` | `install/publish/`를 비우고 파일 11개와 예시 규칙 19개(`publish\samples\`, 원본 `contracts/rules/appendix-b/`)를 모은 뒤 네이티브 DLL 3개의 정적 CRT 검사와 우리 파일 4개의 버전 검사. 예시 규칙이 하나라도 없으면 5단계가 실패합니다 |
| 6 | `코드 서명` | 서명 인수가 있으면 우리 파일 4개를 서명하고 확인. 없으면 `건너뜀 (서명 인수 없음)` 경고 |
| 7 | `MSI 생성` | 이전 MSI 제거 → `dotnet build install/PurplexAgent.wixproj -c Release --no-incremental` → 새 MSI 존재 확인 |
| 8 | `MSI 서명` | 서명 인수가 있으면 MSI를 서명하고 확인. 없으면 `건너뜀 (서명 인수 없음)` 경고 |

단계별로 알아 둘 내용은 아래와 같습니다.

- `cmake`는 PATH에서 먼저 찾습니다. PATH에 없으면 `vswhere`로 Visual Studio가 설치한 것을 찾습니다.
- 한 단계가 실패하면 스크립트는 `단계 실패: <이름> (종료 코드 <N>)`을 쓰고 뒤 단계를 실행하지 않습니다. 이때 종료 코드는 1입니다.
- 정적 CRT 검사는 C++ 런타임이 DLL 안에 들어 있는지 확인합니다. `purplex-rules.dll`·`purplex-ldap.dll`·`purplex-rpc.dll`이 `vcruntime140*`, `msvcp140*`, `ucrtbase*`, `api-ms-win-crt-*`를 가져오면 실패합니다. 스크립트가 PE 가져오기 표(DLL이 어떤 외부 DLL을 쓰는지 적힌 표)를 직접 읽으므로 dumpbin은 필요 없습니다.
- 버전 검사는 `purplex-agent.exe`, `purplex-ldap.dll`, `purplex-rpc.dll`, `purplex-rules.dll`의 버전이 `version.props`와 같은지 봅니다. 다르면 `버전 검사 실패: `로 시작하는 줄을 쓰고 5단계가 실패합니다. `symsrv.dll`·`dbghelp.dll`은 보지 않습니다.
- `install/publish/`는 `purplex-agent.exe`, `appsettings.json`, `appsettings.Local.json`, `appsettings.Dev.json`, `appsettings.Production.json`, `purplex-rules.dll`, `purplex-ldap.dll`, `purplex-rpc.dll`로 이루어집니다. `purplex-rules.dll`은 exe에 묶지 않고 exe 옆에 별도 파일로 둡니다. 두 hook DLL도 같은 파일을 쓰기 때문입니다.
- 7단계의 `--no-incremental`은 빼면 안 됩니다. WiX SDK는 MSI를 `obj`에 만들어 `bin`으로 복사합니다. 다시 만들지 판단할 때도 `obj`를 기준으로 삼습니다. 그래서 이 옵션을 빼면 오래된 MSI가 복사될 수 있습니다.
- 7단계는 첫 빌드 때 `WixToolset.Sdk` 5.0.2를 NuGet에서 복원합니다. 설치 화면에 쓰는 `WixToolset.UI.wixext` 5.0.2도 빌드 PC가 NuGet에서 받습니다(INS-005). 패키지 정의는 `install/PurplexAgent.wixproj`·`install/PurplexAgent.wxs`·`install/PurplexAgentScreens.wxs`(설치 화면)입니다. 이 파일들은 솔루션과 CMake에 넣지 않습니다. `dotnet test`와 게이트가 WiX 복원을 요구하지 않게 하려는 것입니다.
- MSI는 `install/publish/`의 파일 11개를 `C:\Program Files\PurpleXAgent`에, 예시 규칙 19개를 `C:\ProgramData\PurpleXAgent\rules\samples\`에 복사합니다. Windows SDK의 x64 `symsrv.dll`·`dbghelp.dll`과 Detours 라이선스 고지도 포함합니다. 서비스 등록과 `setup` 실행은 INS-002에서, 제거 정리는 INS-003에서 더했습니다. 서명 없이 만든 MSI는 테스트 VM 전용입니다.
- 빌드할 때 ICE61 경고가 하나 나오는데 정상입니다. 같은 버전으로 다시 빌드한 MSI가 이전 제품을 대체하도록 정한 결과입니다(INS-001 Q1).
- 스크립트 테스트는 `tools/tests/Test-InstallBuild.ps1`입니다. 진짜 인증서와 signtool 없이 돕니다.
- 자체 포함 단일 파일 설정은 .NET 런타임까지 exe 하나에 넣는 설정입니다. `Purplex.Agent.Service.csproj`는 이 설정을 게시할 때만(`_IsPublishing`) 켭니다. 일반 빌드에서 켜면 테스트 프로젝트가 exe를 참조할 수 없습니다.

## 코드 서명

허용된 프로그램만 실행하게 하는 서버(WDAC)에서는 서명 없는 파일이 막힙니다. 그래서 운영 DC에 배포할 MSI는 서명해서 만듭니다. 코드 서명(Authenticode)은 "누가 만들었고 그 뒤로 바뀌지 않았다"를 증명하는 Windows 표준 전자 서명입니다.

서명은 서명 PC(출시 담당이 인증서를 준비해 둔 빌드용 PC)에서 사람이 합니다. 개발 PC에는 인증서를 만들거나 넣지 않습니다.

### 필요한 것

서명하는 빌드에는 아래 두 도구가 더 필요합니다. 서명하지 않는 빌드와 게이트에는 필요 없습니다.

- Windows SDK의 `signtool.exe`. 스크립트는 `-SignToolPath`, PATH, `Windows Kits\10\bin\<버전>\x64`(버전이 높은 폴더부터) 순서로 찾습니다. `-SignToolPath`의 파일이 없으면 다른 곳을 찾지 않고 실패합니다.
- `git`. 이미 출시한 버전을 다시 쓰지 않았는지 태그로 확인합니다.

### 인수와 환경 변수

인수는 네 개이고 모두 생략할 수 있습니다. 넷 다 없으면 서명하지 않습니다. 서명하려면 인증서(`-SignThumbprint`와 `-SignPfx` 중 하나)와 `-TimestampUrl`을 함께 줍니다.

| 인수 | 뜻 |
| --- | --- |
| `-SignThumbprint <지문>` | 현재 사용자 인증서 저장소(`My`)에 있는 인증서의 지문(16진수 40자) |
| `-SignPfx <경로>` | PFX 파일(인증서와 개인 키를 담은 파일) 경로 |
| `-TimestampUrl <주소>` | RFC 3161 타임스탬프 서버 주소. `http://` 또는 `https://`로 시작 |
| `-SignToolPath <경로>` | `signtool.exe` 경로 |

PFX 비밀번호는 인수로 받지 않습니다. 환경 변수 `PURPLEX_SIGN_PFX_PASSWORD`로만 받습니다. 값이 없거나 비어 있으면 비밀번호 없이 서명합니다.

타임스탬프(서명한 시각을 제3자 서버가 증명한 것)가 없는 서명은 인증서가 만료되면 무효가 됩니다. 그래서 타임스탬프 없이 서명하는 길은 없습니다. 서명할 때마다 서버에 접속하며(파일 5개면 5번), 서버가 응답하지 않으면 빌드가 실패합니다. 재시도는 하지 않습니다.

### 지문으로 서명(권장)

출시 서명은 지문 방식을 권장합니다. 비밀번호가 필요 없기 때문입니다. 아래 `<지문>`과 `<타임스탬프 주소>`는 실제 값으로 바꿉니다.

```bash
build-msi.cmd -SignThumbprint <지문> -TimestampUrl <타임스탬프 주소>
```

인증서 관리 화면에서 복사한 지문 앞에는 보이지 않는 글자가 붙을 수 있습니다. 그러면 `서명 인수 오류: 인증서 지문은 16진수 40자여야 합니다 (받은 글자 수 41)`이 나옵니다. 지문을 직접 다시 입력합니다. 스크립트는 공백이나 콜론을 대신 지워 주지 않습니다.

### PFX 파일로 서명

아래 PowerShell 명령은 비밀번호를 화면에 가려서 입력받습니다. 명령 기록에 비밀번호가 남지 않습니다. 빌드가 끝나면 마지막 줄로 환경 값을 지웁니다.

```powershell
$secure = Read-Host 'PFX 비밀번호' -AsSecureString
$env:PURPLEX_SIGN_PFX_PASSWORD = [Net.NetworkCredential]::new('', $secure).Password
.\build-msi.cmd -SignPfx <PFX 경로> -TimestampUrl <타임스탬프 주소>
Remove-Item Env:PURPLEX_SIGN_PFX_PASSWORD -ErrorAction SilentlyContinue
```

- **남는 위험**: 스크립트는 비밀번호를 signtool의 `/p` 인수로 넘깁니다. signtool이 도는 동안에는 명령줄에 비밀번호가 실립니다. 같은 PC의 관리자나 프로세스 생성 감사(이벤트 4688의 명령줄 기록)에 보일 수 있습니다.
- 스크립트는 화면에 쓰는 줄에서 비밀번호 글자를 `***`로 바꿉니다. cmake, dotnet, WiX, git에는 이 환경 값을 물려주지 않습니다.
- 스크립트는 자기 PowerShell 프로세스에서 `PURPLEX_SIGN_PFX_PASSWORD`를 지웁니다. `build-msi.cmd`는 새 PowerShell을 띄우므로 사용자 창의 값은 남습니다. PowerShell 창에서 `install\build.ps1`을 직접 부르면 **그 창의 값도 지워집니다**. 다시 빌드하려면 값을 다시 넣습니다.
- 아래 비밀번호는 빌드를 시작하기 전에 거부합니다. Windows PowerShell 5.1이 signtool에 한 인수로 넘기지 못하기 때문입니다.
  - 큰따옴표(`"`)가 있는 값
  - 공백이나 탭이 있으면서 `\`로 끝나는 값

  이때 나오는 줄은 `서명 인수 오류: PURPLEX_SIGN_PFX_PASSWORD의 값은 signtool에 넘길 수 없습니다 (큰따옴표가 있거나, 공백이 있으면서 \로 끝남)`입니다. 예를 들어 `pass word`와 `password\`는 받지만 `pass word\`는 거부합니다.

### 서명 빌드가 하는 일

1. 1단계 전에 인수를 검사하고 signtool을 찾습니다.
2. 이어서 출시 버전을 확인합니다. `v<숫자>.<숫자>.<숫자>` 모양의 git 태그만 봅니다. `version.props`의 버전이 다른 커밋에서 이미 태그되었거나, 이미 태그한 버전보다 낮으면 멈춥니다. git 태그를 읽지 못해도 멈춥니다.
3. 6단계에서 `purplex-agent.exe`, `purplex-ldap.dll`, `purplex-rpc.dll`, `purplex-rules.dll`을 차례로 서명하고 `signtool verify /pa`로 확인합니다. Microsoft가 서명한 `symsrv.dll`·`dbghelp.dll`은 다시 서명하지 않습니다.
4. 8단계에서 MSI를 서명하고 확인합니다. 실패하면 서명 없는 MSI가 출시물로 오해받지 않게 MSI를 지웁니다.

인증서 체인을 서명 PC가 신뢰하지 않으면 확인 단계가 실패합니다. 서명 빌드가 모두 성공하면 끝 줄이 `(건너뛴 단계 0개)`입니다.

`-DryRun`에 서명 인수를 함께 주면 1번과 2번의 검사만 하고 단계 줄을 씁니다. signtool은 실행하지 않습니다.

### 종료 코드

| 종료 코드 | 뜻 |
| --- | --- |
| 0 | 성공(서명하지 않은 빌드는 경고 포함) |
| 1 | 단계 실패, signtool 없음, 출시 버전 확인 실패 |
| 2 | 서명 인수 오류(`서명 인수 오류: `로 시작하는 줄) |

모르는 인수는 PowerShell이 빌드 없이 거부하며, 이때 종료 코드는 0이 아닙니다.

## 출시하기

출시 담당이 서명된 MSI를 내보내기 전에 아래 10개를 차례로 확인합니다(INS-004 BR-46). `S-NN`은 INS-004의 시나리오 번호입니다. 사람이 하는 시험의 절차는 `docs/e2e-test-scenario.md`에 있습니다.

| # | 확인할 것 | 확인 방법 |
| --- | --- | --- |
| 1 | `version.props`를 직전 출시 태그보다 올렸다 | 서명 빌드가 출시 버전 확인을 통과(S-21) |
| 2 | 작업 트리에 커밋하지 않은 변경이 없다 | `git status --porcelain`이 빈 출력 |
| 3 | 게이트 전체 통과 | `tools/run-gates.ps1 -All` 종료 코드 0 |
| 4 | 서명 빌드 성공, 끝 줄 `(건너뛴 단계 0개)` | S-30 |
| 5 | 5개 파일의 서명·타임스탬프 유효, Microsoft DLL 2개는 그대로 | S-30 |
| 6 | 비밀번호가 출력·산출물에 없다 | S-30 |
| 7 | 테스트 VM에 설치·업그레이드해 서명과 버전이 보인다 | S-33, S-36 |
| 8 | WDAC 서버에서 막히지 않는다 | S-34 |
| 9 | WS2016·WS2019·WS2022 DC에서 재부팅 5회 동안 LSASS 크래시 0 | S-35 |
| 10 | 출시 커밋에 태그 `v<버전>`을 만들었다(push는 사용자 요청 때) | `git tag --points-at HEAD`에 `v<버전>`이 있음 |

태그는 사람이 만듭니다. 빌드 스크립트는 태그를 만들거나 push하지 않습니다.
