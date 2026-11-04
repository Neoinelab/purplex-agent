# 빌드 가이드

빌드 방법의 정본입니다(요약은 루트 `AGENTS.md`). 네이티브는 CMake preset `msvc-x64`, 에이전트는 `dotnet`, 설치는 `install/`의 스크립트.

> 초안 단계입니다. MSI·서명은 Phase 8에서 채웁니다.

## 출력 폴더

- 네이티브 DLL과 네이티브 테스트 exe는 `build/msvc-x64/bin/<구성>/`(예 `Release`)에 모입니다. C# 테스트와 Service 프로젝트, `install/build.ps1`이 여기서 `purplex-rules.dll`을 가져갑니다.
- C# 테스트·Service 프로젝트는 `build/msvc-x64/bin/Release/purplex-rules.dll`이 있으면 출력 폴더로 복사합니다. 없으면 DLL이 필요한 테스트가 `purplex-rules.dll을 불러올 수 없습니다`로 실패합니다. C# 테스트 전에 `cmake --build --preset release --target purplex-rules`를 먼저 돌립니다.
- 에이전트 게시 중간 산출물은 `build/agent-publish/`, 설치 파일 모음은 `install/publish/`(둘 다 Git 제외)입니다.

## 설치 파일 빌드 스크립트 `install/build.ps1`

```bash
powershell -NoProfile -ExecutionPolicy Bypass -File install/build.ps1            # 실제 빌드
powershell -NoProfile -ExecutionPolicy Bypass -File install/build.ps1 -DryRun    # 단계 줄만 출력, 아무것도 실행하지 않음
```

| 단계 | 이름 | Phase 0 동작 |
| --- | --- | --- |
| 1 | `purplex-rules 빌드` | CMake preset `msvc-x64` 구성 + `release` 빌드, 타깃 `purplex-rules` |
| 2 | `purplex-ldap 빌드` | 타깃 `purplex-ldap` |
| 3 | `purplex-rpc 빌드` | 타깃 `purplex-rpc` |
| 4 | `에이전트 게시` | `dotnet publish` Release, `win-x64`, 자체 포함 단일 파일 → `build/agent-publish/` |
| 5 | `설치 파일 모으기` | `install/publish/`를 비우고 파일 8개를 모은 뒤 네이티브 DLL 3개의 정적 CRT 검사 |
| 6~8 | `코드 서명`, `MSI 생성`, `MSI 서명` | 건너뜀(경고, Phase 8에서 구현) |

- `cmake`는 PATH에서 먼저 찾고, 없으면 `vswhere`로 Visual Studio가 설치한 것을 찾습니다.
- 한 단계가 실패하면 `단계 실패: <이름> (종료 코드 <N>)`을 쓰고 뒤 단계를 실행하지 않으며 종료 코드 1입니다.
- 정적 CRT 검사: `purplex-rules.dll`·`purplex-ldap.dll`·`purplex-rpc.dll`이 `vcruntime140*`, `msvcp140*`, `ucrtbase*`, `api-ms-win-crt-*`를 가져오면 실패합니다(PE 가져오기 표를 직접 읽음, dumpbin 불필요).
- `install/publish/` 구성: `purplex-agent.exe`, `appsettings.json`, `appsettings.Local.json`, `appsettings.Dev.json`, `appsettings.Production.json`, `purplex-rules.dll`, `purplex-ldap.dll`, `purplex-rpc.dll`. `purplex-rules.dll`은 exe에 묶지 않고 옆의 별도 파일입니다(두 hook DLL도 같은 파일을 씀).
- 서명 인수는 받지 않습니다(Phase 8에서 추가). 스크립트 테스트: `tools/tests/Test-InstallBuild.ps1`.
- 자체 포함 단일 파일 설정은 `Purplex.Agent.Service.csproj`가 게시할 때만(`_IsPublishing`) 켭니다. 빌드에서 켜면 테스트 프로젝트가 exe를 참조할 수 없습니다.
