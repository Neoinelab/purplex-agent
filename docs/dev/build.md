# 빌드 가이드

이 문서는 저장소를 빌드하는 방법의 기준 문서입니다(요약은 루트 `AGENTS.md`에 있습니다). 빌드 대상에 따라 쓰는 도구가 다릅니다.

- 네이티브 C++ 코드는 CMake preset `msvc-x64`로 빌드합니다. preset은 CMake 빌드 설정에 이름을 붙여 둔 묶음입니다.
- C# 에이전트는 `dotnet`으로 빌드합니다.
- 설치 파일(MSI)은 `install/`의 스크립트로 만듭니다.

처음이라면 "출력 폴더"에서 산출물 위치를 확인한 뒤, 설치 파일이 필요할 때 "MSI 만들기"를 봅니다.

> 초안 단계입니다. MSI는 파일을 복사하고, Custom Action(설치 중에 실행되는 코드)으로 `purplex-agent.exe setup`을 실행하며, 서비스를 등록합니다(INS-002). 제거 정리·설치 화면은 INS-003, 서명은 INS-004에서 채웁니다.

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

저장소 최상위의 `build-msi.cmd`가 `install/build.ps1`을 부릅니다. 이 실행기는 받은 인수를 그대로 넘기고, 스크립트의 종료 코드를 그대로 돌려줍니다. 어느 폴더에서 불러도 됩니다. cmd.exe가 UTF-8 한국어를 잘못 해석하지 않도록, 이 파일은 ASCII·CRLF로만 씁니다.

아래 첫 명령은 실제로 MSI를 만듭니다. 두 번째 명령은 어떤 단계가 돌지 보기만 합니다.

```bash
build-msi.cmd            # 전체 빌드 후 MSI 생성
build-msi.cmd -DryRun    # 단계 줄만 출력, 아무것도 실행하지 않음
```

## 제품 버전 바꾸기 `version.props`

제품 버전은 저장소 최상위 `version.props`의 `PurplexVersion` 한 곳에서만 바꿉니다. 형식은 `<숫자>.<숫자>.<숫자>`이고, 형식이 틀리면 빌드가 멈춥니다.

아래 표는 이 값이 어디에 쓰이는지 보여 줍니다. 오른쪽 칸은 값이 2.0.0일 때의 결과입니다.

| 값을 쓰는 곳 | 결과 (2.0.0일 때) |
| --- | --- |
| MSI 제품 버전 | 설치된 프로그램 목록의 버전 2.0.0 |
| MSI 파일 이름 | `PurplexAgent-2.0.0.msi` |
| `purplex-agent.exe` 파일·어셈블리 버전 | 2.0.0.0 |

네이티브 DLL(`purplex-rules.dll`, `purplex-ldap.dll`, `purplex-rpc.dll`)에는 아직 버전 리소스가 없습니다(Phase 8, FR-INSTALL-09). 정식 릴리스마다 값을 올립니다. 같은 버전으로 다시 만든 MSI는 시험용입니다.

## 설치 파일 빌드 스크립트 `install/build.ps1`

`build-msi.cmd`가 부르는 스크립트입니다. 직접 실행할 때는 아래 명령을 씁니다.

```bash
powershell -NoProfile -ExecutionPolicy Bypass -File install/build.ps1            # 실제 빌드
powershell -NoProfile -ExecutionPolicy Bypass -File install/build.ps1 -DryRun    # 단계 줄만 출력, 아무것도 실행하지 않음
```

스크립트는 아래 표의 순서대로 여덟 단계를 돕니다.

| 단계 | 이름 | Phase 0 동작 |
| --- | --- | --- |
| 1 | `purplex-rules 빌드` | CMake preset `msvc-x64` 구성 + `release` 빌드, 타깃 `purplex-rules` |
| 2 | `purplex-ldap 빌드` | 타깃 `purplex-ldap` |
| 3 | `purplex-rpc 빌드` | 타깃 `purplex-rpc` |
| 4 | `에이전트 게시` | `dotnet publish` Release, `win-x64`, 자체 포함 단일 파일 → `build/agent-publish/` |
| 5 | `설치 파일 모으기` | `install/publish/`를 비우고 파일 11개와 예시 규칙 19개(`publish\samples\`, 원본 `contracts/rules/appendix-b/`)를 모은 뒤 네이티브 DLL 3개의 정적 CRT 검사. 예시 규칙이 하나라도 없으면 5단계가 실패합니다 |
| 6 | `코드 서명` | 건너뜀(경고, Phase 8에서 구현) |
| 7 | `MSI 생성` | 이전 MSI 제거 → `dotnet build install/PurplexAgent.wixproj -c Release --no-incremental` → 새 MSI 존재 확인 |
| 8 | `MSI 서명` | 건너뜀(경고, Phase 8에서 구현) |

단계별로 알아 둘 내용은 아래와 같습니다.

- `cmake`는 PATH에서 먼저 찾습니다. PATH에 없으면 `vswhere`로 Visual Studio가 설치한 것을 찾습니다.
- 한 단계가 실패하면 스크립트는 `단계 실패: <이름> (종료 코드 <N>)`을 쓰고 뒤 단계를 실행하지 않습니다. 이때 종료 코드는 1입니다.
- 정적 CRT 검사는 C++ 런타임이 DLL 안에 들어 있는지 확인합니다. `purplex-rules.dll`·`purplex-ldap.dll`·`purplex-rpc.dll`이 `vcruntime140*`, `msvcp140*`, `ucrtbase*`, `api-ms-win-crt-*`를 가져오면 실패합니다. 스크립트가 PE 가져오기 표(DLL이 어떤 외부 DLL을 쓰는지 적힌 표)를 직접 읽으므로 dumpbin은 필요 없습니다.
- `install/publish/`는 `purplex-agent.exe`, `appsettings.json`, `appsettings.Local.json`, `appsettings.Dev.json`, `appsettings.Production.json`, `purplex-rules.dll`, `purplex-ldap.dll`, `purplex-rpc.dll`로 이루어집니다. `purplex-rules.dll`은 exe에 묶지 않고 exe 옆에 별도 파일로 둡니다. 두 hook DLL도 같은 파일을 쓰기 때문입니다.
- 7단계의 `--no-incremental`은 빼면 안 됩니다. WiX SDK는 MSI를 `obj`에 만들어 `bin`으로 복사합니다. 다시 만들지 판단할 때도 `obj`를 기준으로 삼습니다. 그래서 이 옵션을 빼면 오래된 MSI가 복사될 수 있습니다.
- 7단계는 첫 빌드 때 `WixToolset.Sdk` 5.0.2를 NuGet에서 복원합니다. 패키지 정의는 `install/PurplexAgent.wixproj`·`install/PurplexAgent.wxs`입니다. 이 파일들은 솔루션과 CMake에 넣지 않습니다. `dotnet test`와 게이트가 WiX 복원을 요구하지 않게 하려는 것입니다.
- MSI는 `install/publish/`의 파일 11개를 `C:\Program Files\PurpleXAgent`에, 예시 규칙 19개를 `C:\ProgramData\PurpleXAgent\rules\samples\`에 복사합니다. Windows SDK의 x64 `symsrv.dll`·`dbghelp.dll`과 Detours 라이선스 고지도 포함합니다. 서비스 등록과 `setup` 실행은 INS-002에서 더했습니다. 제거 정리(INS-003)와 서명(INS-004)이 아직 없으므로 테스트 VM 전용입니다.
- 빌드할 때 ICE61 경고가 하나 나오는데 정상입니다. 같은 버전으로 다시 빌드한 MSI가 이전 제품을 대체하도록 정한 결과입니다(INS-001 Q1).
- 스크립트는 서명 인수를 받지 않습니다(Phase 8에서 추가). 스크립트 테스트는 `tools/tests/Test-InstallBuild.ps1`입니다.
- 자체 포함 단일 파일 설정은 .NET 런타임까지 exe 하나에 넣는 설정입니다. `Purplex.Agent.Service.csproj`는 이 설정을 게시할 때만(`_IsPublishing`) 켭니다. 일반 빌드에서 켜면 테스트 프로젝트가 exe를 참조할 수 없습니다.
