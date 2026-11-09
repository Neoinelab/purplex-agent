# HAR-002 테스트 등급 unit·integration·functional

상태: implemented

**쉽게 말하면**: 이 스펙은 테스트를 unit, integration, functional 세 등급으로 나눕니다. 외부 서버가 있어야 도는 테스트가 빌드에 섞이면 서버가 없는 PC에서 빌드가 깨지기 때문입니다. 이 스펙이 구현되면 빌드 단계에서는 unit 등급만 돌고, integration은 별도 스크립트로 돌며 케이스별 결과를 Markdown 파일로 남깁니다. functional은 Collector와 포털이 생길 때 채울 수 있게 코드 구조만 만듭니다. 제품이 실행될 때의 동작은 바뀌지 않습니다.

- 배경: 사용자 지시(`artifacts/00-input.md`의 "테스트 등급", 2026-11-05)입니다. Phase 2부터 Collector 전송, Microsoft 심볼 서버처럼 외부 시스템과 맞닿는 코드가 생깁니다. 지금 하네스에는 "외부 시스템이 필요한 테스트"를 둘 자리가 없습니다.
- 크기: **중**입니다. 바뀌는 경계는 C# 테스트 프로젝트, 네이티브 테스트 공용 헤더, 게이트, 스펙 추적 검사입니다. 제품이 실행될 때의 경계(공유 메모리, 이벤트 파이프, C 내보내기)는 바뀌지 않습니다.
- 관련 기준 문서: `docs/harness-guide.md` 3.2·6.2·7·13.2·13.4·14.1절, 루트 `AGENTS.md`(Tests 표, 스펙과 게이트), `purplex-agent/AGENTS.md`(테스트 절), `.claude/skills/tdd/references/bdd-csharp.md`·`bdd-native.md`, `contracts/README.md`.
- clean-room: 이 스펙은 새로 설계한 하네스입니다. 기존 제품에서 옮긴 구조는 없습니다. 새 C# 코드의 이름은 금지어 목록(`tools/cleanroom/legacy-identifiers.txt`)에 걸리지 않게 짓습니다. 설정 파일 경로를 담는 변수 이름은 이 목록에 비슷한 이름이 있으니 특히 조심합니다.

## 1. 목표 / 범위 밖

### 목표

1. 세 등급의 뜻과 경계를 정합니다(3.1절).
2. 기본 `dotnet test`, 기본 ctest preset, 게이트가 integration·functional을 돌리지 않게 합니다. 그러면서 컴파일은 계속 확인합니다(3.2~3.4절).
3. integration test를 돌리는 별도 스크립트의 입력과 종료 코드를 정합니다(3.5절).
4. integration test 전용 설정 파일을 정합니다(3.6·3.7절).
5. C#과 C++ 결과를 합쳐 케이스별 Markdown 결과 파일을 만듭니다(3.8·3.9절).
6. functional test의 코드 구조를 만듭니다(3.10절).
7. 시나리오의 등급 표시와 게이트 `spec-trace`의 처리를 정합니다(3.11절).

### 범위 밖

| 항목 | 이유·처리 |
| --- | --- |
| 실제 integration 테스트 케이스 | 첫 외부 연동을 만드는 스펙이 씁니다(예: 심볼 서버는 Phase 2b). 이 스펙의 프로젝트는 비어 있습니다 |
| 실제 functional 테스트, Collector·포털 mock | Collector와 포털이 없습니다. 자리만 만듭니다 |
| functional을 실행하는 스크립트 | 실행할 케이스가 없습니다. 첫 functional 스펙이 정합니다(Q8) |
| 네이티브 integration 실행 파일 | 지금 외부 시스템과 맞닿는 네이티브 코드가 없습니다(BR-14) |
| preset 없이 부른 `ctest` | 라벨 `perf`와 같습니다. 기본 경로는 preset이고, preset 없는 호출은 모든 라벨을 돌립니다 |
| 성능 측정 라벨 `perf`와 `@manual` 시험 | 등급 밖입니다. 지금 방식 그대로 둡니다 |

## 2. 용어

- **등급**: 테스트를 언제 어떻게 돌리는지 나누는 단위입니다. unit, integration, functional 셋입니다.
- **수준 태그**: `scenarios.md`의 시나리오에 붙이는 `@unit` 같은 태그입니다. 어떤 종류의 테스트로 확인할지 정합니다. 등급은 수준 태그로 알 수 있습니다(BR-55).
- **빌드 단계**: 코드를 고칠 때 자동으로 또는 기본 명령으로 도는 검사입니다. BR-5에 목록이 있습니다.
- **외부 시스템**: 이 저장소가 만들지 않았고 테스트 프로세스 밖에서 따로 도는 시스템입니다(BR-2).
- **업무 사용 사례**: 사용자나 운영자가 제품으로 이루려는 일 하나입니다. 예: "관리자가 규칙을 배포하면 차단 이벤트가 Collector에 도착한다".
- **대상**: 스크립트가 한 번에 실행하는 묶음입니다. C#은 프로젝트 하나, 네이티브는 ctest 항목 하나입니다.
- **케이스**: 결과 표의 한 줄입니다. xUnit의 `[Theory]`는 데이터 행마다 케이스 하나입니다.
- **TRX**: `dotnet test`가 만드는 XML 결과 파일 형식입니다.
- **NDJSON**: 한 줄에 JSON 객체 하나를 쓰는 형식입니다.
- **건너뜀 표시**: 테스트가 "설정 값이 없어서 시험하지 않았다"고 알리는 메시지 앞머리 `[integration-skip] `입니다.
- **원본 결과 폴더**: 스크립트가 TRX와 네이티브 결과 파일을 모아 두는 폴더입니다.

## 3. 동작 규칙

### 3.1 세 등급

등급을 나누는 기준은 "외부 시스템이 필요한가"와 "무엇을 시험하는가"입니다.

- BR-1: 세 등급의 뜻은 아래 표와 같습니다.

  | 등급 | 무엇을 시험하는가 | 외부 시스템 | 언제 도는가 |
  | --- | --- | --- | --- |
  | unit | 코드 한 덩어리, 또는 실제 Core와 어댑터를 조립한 동작 | 쓰지 않음 | 빌드 단계 |
  | integration | 순수하게 외부 시스템 하나와의 연동 | 실제로 씀 | 별도 스크립트 |
  | functional | 업무 사용 사례 하나를 가능한 가장 높은 수준에서 끝까지 | integration을 포함 | 지금은 코드 구조만 |

- BR-2: 외부 시스템의 예는 Collector, 포털, Microsoft 심볼 서버, 테스트 DC의 Active Directory, 그리고 실제 운영체제 자원(Windows 공유 메모리·Named Pipe, OS 계정 조회, 파일 시스템 감시)입니다. 임시 파일과 이 저장소가 만드는 `purplex-rules.dll`은 외부 시스템이 아닙니다. 그래서 이 둘만 쓰는 테스트는 unit 등급입니다(Q2).
- BR-3: integration test는 시스템 하나와 주고받는 일만 시험합니다. 제품의 업무 흐름은 시험하지 않습니다.
  - 예: "Collector에 이벤트 한 건을 보내고 응답을 확인한다"는 integration입니다.
  - 예: "규칙을 배포하면 차단 이벤트가 Collector에 도착한다"는 functional입니다.
- BR-4: integration·functional 테스트는 서비스 등록, DLL 주입, LSASS 접근을 하지 않습니다. 이런 시험은 지금처럼 사람이 하는 `@manual`입니다.
- BR-5: 빌드 단계에서는 unit 등급만 돕니다. 빌드 단계는 아래 다섯 경로입니다.
  - `tools/run-gates.ps1`과 Stop hook
  - 기본 `dotnet test purplex-agent/Purplex.Agent.sln`
  - `ctest --preset debug`, `ctest --preset release`
  - VS Code 작업 `agent: test`, `native: test (Release, ctest)`
  - `build-msi.cmd`(지금도 테스트를 돌리지 않으므로 바꾸지 않습니다)

### 3.2 C# 프로젝트 나누기

C#은 프로젝트로 등급을 나눕니다. 테스트 필터는 쓰지 않습니다. 필터는 부르는 쪽이 잊으면 그대로 돌기 때문입니다.

- BR-6: 프로젝트 세 개를 새로 둡니다.

  | 경로 | 하는 일 |
  | --- | --- |
  | `purplex-agent/tests/Purplex.Agent.Integration.Tests/` | integration test |
  | `purplex-agent/tests/Purplex.Agent.Functional.Tests/` | functional test |
  | `purplex-agent/tests/Purplex.Agent.TestEnvironment/` | 두 등급이 함께 쓰는 설정 값 읽기(3.7절). 테스트가 없는 클래스 라이브러리입니다 |

- BR-7: 세 프로젝트는 모두 `purplex-agent/Purplex.Agent.sln`에 넣습니다. 그래서 `dotnet build`가 세 프로젝트를 컴파일하고, 코드가 낡아서 컴파일이 깨지면 바로 드러납니다(Q3).
- BR-8: `Integration.Tests`와 `Functional.Tests`의 csproj 본문은, MSBuild 속성 `PurplexRunTierTests`가 `true`가 아니면 `IsTestProject`를 `false`로 둡니다.
  - 근거: `Directory.Build.props`와 `Microsoft.NET.Test.Sdk.props`가 이 값을 `true`로 두지만, 둘 다 csproj 본문보다 먼저 읽힙니다.
  - 근거: SDK의 `VSTest` 대상은 `IsTestProject`가 `true`일 때만 테스트를 실행합니다(`Microsoft.TestPlatform.targets`).
- BR-9: 그래서 기본 `dotnet test`는 두 프로젝트의 테스트를 실행하지 않습니다. 스크립트만 `-p:PurplexRunTierTests=true`를 줍니다.
  - `IsTestProject`를 직접 넘기지 않는 이유가 있습니다. 명령줄 속성은 참조하는 프로젝트까지 전달됩니다. 제품 프로젝트가 테스트 프로젝트로 빌드되면 안 됩니다.
- BR-10: 참조는 아래로 제한합니다. 패키지는 기존 테스트 패키지 세 개(`Microsoft.NET.Test.Sdk`, `xunit`, `xunit.runner.visualstudio`)만 쓰고, 새 NuGet은 더하지 않습니다.
  - `Integration.Tests`: Core, Infrastructure, TestEnvironment. `Purplex.Agent.Communication`은 LDAP-001이 그 프로젝트를 만들 때 더합니다.
  - `Functional.Tests`: Core, Infrastructure, Service, TestEnvironment
  - `TestEnvironment`: 없음
- BR-11: `Purplex.Agent.Core.Tests`가 `TestEnvironment`를 참조합니다. 설정 값 읽기의 단위 테스트를 unit 등급에서 돌리기 위해서입니다. 제품 프로젝트는 이 세 프로젝트를 참조하지 않습니다.

### 3.3 네이티브 나누기

네이티브는 ctest 라벨로 등급을 나눕니다. 라벨 `perf`와 같은 방식입니다.

- BR-12: 네이티브 integration test는 아래 규칙을 따릅니다.
  - 소스 위치는 `purplex-<모듈>/tests/integration/`입니다.
  - 실행 파일과 ctest 이름은 둘 다 `purplex-<모듈>-integration-tests`입니다.
  - ctest 라벨은 `integration`입니다.
  - 실행 위치는 `PURPLEX_REPO_ROOT`입니다(기존 테스트와 같음).
- BR-13: `CMakePresets.json`의 test preset을 아래처럼 바꿉니다. `perf` preset은 바꾸지 않습니다.
  - `debug`와 `release`는 라벨 제외 값을 `^(perf|integration)$`로 바꿉니다.
  - `integration` preset을 새로 둡니다. 구성은 Release이고 라벨 포함 값은 `^integration$`입니다. 다른 항목은 `perf` preset과 같습니다.
- BR-14: 이 스펙은 네이티브 integration 실행 파일을 만들지 않습니다. `purplex_test::run_all()`은 등록된 테스트가 없으면 실패로 끝나므로, 빈 실행 파일을 둘 수 없습니다. 첫 네이티브 integration 테스트를 쓰는 스펙이 BR-12대로 실행 파일을 더합니다.
- BR-15: 게이트는 `<모듈>-tests`라는 이름의 ctest만 돌립니다. 이름이 다른 integration 실행 파일은 게이트가 돌리지 않습니다. 라벨과 이름, 두 가지가 함께 막는 셈입니다.

### 3.4 게이트

게이트는 integration·functional을 실행하지 않습니다. 대신 컴파일은 확인합니다. 지금 `tools/gates/AffectedTargets.ps1`의 정규식은 `Purplex.Agent.*.Tests`를 모두 테스트 대상으로 잡습니다. 그대로 두면 두 프로젝트에 `dotnet test`를 부릅니다. 이때 `IsTestProject`가 `false`라서 `VSTest` 대상이 **빌드도 실행도 하지 않고** 성공으로 끝납니다(`Microsoft.TestPlatform.targets`). 그래서 대상을 따로 나눕니다.

- BR-16: 게이트 `tests`의 C# 대상은 지금처럼 Communication, Core, Injection, Service 네 개입니다. `Integration.Tests`, `Functional.Tests`, `TestEnvironment`는 이 목록에 들어가지 않습니다.
- BR-17: 게이트 `build`가 영향 받는 프로젝트를 `dotnet build`로 컴파일합니다. 변경 파일과 대상의 관계는 아래 표와 같습니다.

  | 바뀐 파일 | C# 테스트 대상 | C# 빌드 대상 | 네이티브 빌드 대상 |
  | --- | --- | --- | --- |
  | `Purplex.Agent.Integration.Tests/` 아래 | 없음 | Integration.Tests | 없음 |
  | `Purplex.Agent.Functional.Tests/` 아래 | 없음 | Functional.Tests | 없음 |
  | `Purplex.Agent.TestEnvironment/` 아래 | Core.Tests | Integration.Tests, Functional.Tests | 없음 |
  | `purplex-agent/src/` 아래, `purplex-agent/*.props`, `*.sln`, `.editorconfig` | 지금과 같음 | Integration.Tests, Functional.Tests | 없음 |
  | `purplex-<모듈>/tests/integration/` 아래 | 없음 | 없음 | `purplex-<모듈>-integration-tests` |

- BR-18: `-All`은 위의 C# 빌드 대상 두 개와 네 모듈의 `purplex-<모듈>-integration-tests`를 빌드 대상에 더합니다. 아직 없는 네이티브 타깃은 기존 규칙대로 조용히 건너뜁니다.
- BR-19: 게이트 `build`의 C# 결과는 아래와 같습니다.
  - 프로젝트 폴더가 없으면 결과 없이 건너뜁니다.
  - 성공하면 요약은 `빌드만 (등급 테스트는 tools/run-integration-tests.ps1)`입니다.
  - 실패하면 요약은 `dotnet 빌드 실패`이고 담당은 `test-engineer`입니다.
- BR-20: 위 경로의 소스 변경은 기존처럼 `spec-trace`, `test-integrity`, `cleanroom` 대상입니다. 구조 제한(R1~R3) 대상이 아닌 것도 기존 테스트 코드와 같습니다.

### 3.5 실행 스크립트

사람이 integration test를 돌리는 진입점은 `tools/run-integration-tests.ps1` 하나입니다.

- BR-21: 입력은 아래와 같습니다.

  | 매개변수 | 기본값 | 뜻 |
  | --- | --- | --- |
  | `-Target` | `all` | `all`, `csharp`, `native` 중 하나 |
  | `-Scenario` | 없음 | 시나리오 ID 하나만 실행. `-Target csharp`와 함께만 씁니다 |
  | `-Config` | `tools/integration/integration-tests.local.json` | 설정 파일. 상대 경로는 저장소 최상위 기준입니다 |
  | `-Report` | `artifacts/integration/integration-<시각>.md` | 결과 파일. `<시각>`은 `yyyyMMdd-HHmmss`입니다 |
  | `-FailOnSkip` | 꺼짐 | 건너뜀이 하나라도 있으면 실패로 봅니다 |
  | `-Root` | 저장소 최상위 | 하네스 자체 테스트가 임시 폴더를 넘길 때 씁니다 |

- BR-22: 스크립트는 아래 순서로 일합니다.
  1. 매개변수를 검사합니다.
  2. 설정 파일을 읽고 검사합니다(3.6절).
  3. 자식 프로세스에 넘길 환경 변수를 준비합니다(BR-34).
  4. C# 대상을 실행합니다.
  5. 네이티브 대상을 실행합니다.
  6. 결과를 합칩니다(3.8절).
  7. Markdown 파일을 쓰고 마지막 줄에 `결과 파일: <경로>`를 출력합니다.
- BR-23: C# 대상은 `-Target`이 `all`이나 `csharp`이면 아래 명령 하나로 돕니다. `-Scenario`가 있으면 끝에 `--filter "Scenario=<ID>"`를 더합니다.

  ```text
  dotnet test purplex-agent/tests/Purplex.Agent.Integration.Tests/Purplex.Agent.Integration.Tests.csproj
    -c Release -p:PurplexRunTierTests=true --nologo
    --logger "trx;LogFileName=csharp.trx" --results-directory <원본 결과 폴더>
  ```

- BR-24: 네이티브 대상은 `-Target`이 `all`이나 `native`이면 아래 순서로 돕니다. `cmake`를 찾는 방법은 게이트와 같습니다.
  1. `cmake --preset msvc-x64`로 구성합니다.
  2. `ctest --preset integration -N`으로 항목 이름을 읽습니다.
  3. 항목이 0개면 네이티브 대상은 끝납니다. 오류가 아닙니다.
  4. 항목마다 `cmake --build --preset release --target <이름>`으로 빌드합니다.
  5. 항목마다 환경 변수 `PURPLEX_TEST_REPORT=<원본 결과 폴더>/<이름>.jsonl`을 주고 `ctest --preset integration -R ^<이름>$`를 실행합니다.
- BR-25: 스크립트는 대상마다 설정의 `timeoutSeconds`까지만 기다립니다. 시간을 넘기면 그 프로세스 트리를 끝내고, 대상 전체 실패 줄(BR-44)을 남긴 뒤 다음 대상으로 넘어갑니다. 메시지는 `시간 초과 (<초>초)`입니다.
- BR-26: 종료 코드는 아래 표와 같습니다. 위에서부터 먼저 맞는 줄을 씁니다. md의 `판정` 값도 이 표를 따릅니다.

  | 코드 | 판정 | 조건 |
  | --- | --- | --- |
  | 2 | `ERROR` | 시험을 끝까지 하지 못했습니다(BR-27) |
  | 1 | `FAIL` | 실패가 1건 이상이거나, `-FailOnSkip`이 켜졌고 건너뜀이 1건 이상입니다 |
  | 3 | `NO-RUN` | 성공이 0건입니다. 케이스가 없거나 전부 건너뛴 경우입니다 |
  | 0 | `PASS` | 성공이 1건 이상이고 실패가 0건입니다. 건너뜀은 있어도 되고 md에 드러납니다 |

  종료 코드 3을 따로 두는 이유가 있습니다. 아무것도 시험하지 않고 "통과"라고 보고하는 일을 막기 위해서입니다(Q7).
- BR-27: 종료 코드 2의 경우는 둘로 나뉩니다.
  - 실행 시작 전 오류: 매개변수 오류와 설정 오류입니다. 스크립트는 콘솔에 오류 한 줄을 쓰고 md를 만들지 않습니다.
  - 실행 시작 뒤 오류: `dotnet test`가 실패했는데 TRX가 없을 때(주로 빌드 실패), 네이티브 구성·빌드가 실패했을 때, `cmake`를 찾지 못했을 때입니다. 스크립트는 나머지 대상을 돌리지 않고 판정 `ERROR`와 `- 오류: <내용>` 줄이 든 md를 씁니다.
  - md를 쓸 수 없을 때도 종료 코드는 2이고, 콘솔에 `결과 파일을 쓸 수 없습니다: <경로>`를 씁니다.
- BR-28: 매개변수 오류 문구는 아래와 같습니다.
  - `-Target 값이 올바르지 않습니다: <값> (all, csharp, native 중 하나)`
  - `-Scenario는 -Target csharp와 함께 씁니다`
  - `-Scenario 형식이 올바르지 않습니다: <값>`(형식은 `check-spec-trace.ps1`의 시나리오 ID와 같습니다)

### 3.6 설정 파일

integration test의 환경 설정은 전용 파일 하나에 둡니다. 저장소에는 예시만 커밋하고, 실제 값은 Git에서 빠지는 로컬 파일에 둡니다.

- BR-29: 파일은 둘입니다.

  | 파일 | Git | 뜻 |
  | --- | --- | --- |
  | `tools/integration/integration-tests.example.json` | 커밋 | 어떤 키가 있는지 보여 주는 예시. 값은 빈 문자열이거나 공개된 주소입니다 |
  | `tools/integration/integration-tests.local.json` | 제외 | 사람이 예시를 복사해 만듭니다. 기존 `.gitignore`의 `*.local.json`이 제외합니다 |

- BR-30: 형식은 아래와 같습니다. 최상위 항목은 이 셋뿐입니다.

  ```json
  {
    "schemaVersion": 1,
    "timeoutSeconds": 600,
    "values": {
      "collector.url": "",
      "portal.url": ""
    }
  }
  ```

  - `schemaVersion`은 1입니다.
  - `timeoutSeconds`는 1 이상 7200 이하의 정수입니다.
  - `values`의 키는 정규식 `^[a-z][a-zA-Z0-9]*(\.[a-z][a-zA-Z0-9]*)*$`를 만족합니다.
  - `values`의 값은 문자열입니다.
- BR-31: 설정 파일에 문제가 있으면 스크립트는 종료 코드 2로 끝납니다. 사람이 고쳐야 하는 문제이기 때문입니다. 문구는 아래와 같습니다.

  | 경우 | 문구 |
  | --- | --- |
  | 파일 없음 | `설정 파일이 없습니다: <경로> (tools/integration/integration-tests.example.json을 복사해 만드세요)` |
  | JSON으로 읽을 수 없음 | `설정 파일을 읽을 수 없습니다: <경로>` |
  | `schemaVersion`이 다름 | `설정 파일 오류: schemaVersion은 1이어야 합니다` |
  | `timeoutSeconds`가 범위 밖 | `설정 파일 오류: timeoutSeconds는 1~7200의 정수여야 합니다` |
  | `values` 없음 | `설정 파일 오류: values가 없습니다` |
  | 모르는 최상위 항목 | `설정 파일 오류: 모르는 항목입니다: <이름>` |
  | 키 형식이 틀림 | `설정 파일 오류: 키 형식이 올바르지 않습니다: <키>` |
  | 값이 문자열이 아님 | `설정 파일 오류: 값은 문자열이어야 합니다: <키>` |
  | 두 키가 같은 환경 변수가 됨 | `설정 파일 오류: 같은 환경 변수가 됩니다: <키1>, <키2>` |

- BR-32: 설정 파일에는 비밀 값을 넣지 않습니다. 스크립트가 아래 두 경우를 막고 종료 코드 2로 끝납니다. 어느 경우에도 **값은 출력하지 않고 키만** 출력합니다.
  - 키에 `password`, `passwd`, `secret`, `token`, `apikey`, `credential`, `privatekey` 중 하나가 들어 있으면(대소문자 무시) `비밀 값을 설정 파일에 둘 수 없습니다: <키>`입니다.
  - 값이 `://<사용자 정보>@` 꼴이면 `값에 사용자 정보를 넣을 수 없습니다: <키>`입니다. 판정 정규식은 `://[^/\s@]+@`입니다.
- BR-33: 비밀이 꼭 필요한 시험은 실행하는 사람이 OS 환경 변수 `PURPLEX_IT_SECRET_<이름>`으로 줍니다. 스크립트는 이 값을 읽어 md에서 가리는 데만 씁니다(BR-52). 포털 토큰 파일은 스크립트도 테스트도 읽지 않습니다.
- BR-34: 스크립트는 설정 값을 자식 프로세스의 환경 변수로 넘깁니다. C#과 C++ 테스트가 같은 방법으로 읽게 하기 위해서입니다. 그래서 설정 파일을 읽는 곳은 스크립트 하나입니다.
  - 이름 규칙: 앞에 `PURPLEX_IT_`를 붙이고, `.`을 `_`로 바꾸고, 모두 대문자로 씁니다.
  - 예: `collector.url`은 `PURPLEX_IT_COLLECTOR_URL`이고, `symbolServer.url`은 `PURPLEX_IT_SYMBOLSERVER_URL`입니다.
  - 빈 문자열인 값은 넘기지 않습니다.
  - 스크립트를 부른 셸에 남아 있던 `PURPLEX_IT_`로 시작하는 값은 자식 환경에서 지웁니다. 예외는 `PURPLEX_IT_SECRET_`로 시작하는 값입니다. 시험 조건이 설정 파일 밖에서 몰래 바뀌지 않게 하려는 규칙입니다.
- BR-35: 새 integration 테스트가 설정 키를 쓰면 같은 변경에서 예시 파일에 그 키를 더합니다.

### 3.7 건너뜀과 실패 구분

"시험할 환경이 없음"과 "시험했는데 틀림"은 다릅니다. 연결 실패를 건너뜀으로 처리하면 진짜 장애가 가려지므로 둘을 분명히 나눕니다.

- BR-36: 판정은 아래 표와 같습니다.

  | 상황 | 판정 |
  | --- | --- |
  | 설정 파일이 없거나 깨짐 | 스크립트 오류, 종료 코드 2 |
  | 파일은 맞는데, 그 케이스가 요구한 키가 없거나 값이 빈 문자열 | 그 케이스만 건너뜀 |
  | 값이 있는데 연결이 안 되거나 응답이 틀림 | 실패 |
  | `[Fact(Skip = ...)]`, `PURPLEX_SKIP`으로 일부러 뺀 테스트 | 건너뜀 |

- BR-37: xUnit 2.9.3은 실행 중 건너뜀을 지원하지 않습니다(패키지 문서에 "v3 and later"라고 적혀 있습니다). 그래서 테스트는 건너뜀 표시로 시작하는 메시지의 예외를 던지고, 스크립트가 그 케이스를 건너뜀으로 분류합니다. 이 방법은 새 NuGet이 필요 없고 `[Fact]`도 그대로 쓰므로 `check-test-integrity`의 테스트 수 세기가 그대로 동작합니다(Q4).
- BR-38: `Purplex.Agent.TestEnvironment`는 값 이름을 받아 BR-34의 환경 변수를 읽는 기능을 하나 제공합니다.
  - 값이 있으면 그 값을 돌려줍니다.
  - 값이 없거나 빈 문자열이면 메시지가 `[integration-skip] 설정 값이 없습니다: <값 이름> (<환경 변수 이름>)`인 예외를 던집니다.
  - 네이티브 테스트는 같은 표시로 시작하는 메시지의 `std::exception`을 던집니다.
- BR-39: 스크립트는 실패 메시지의 첫 줄이 정규식 ``^(?:[\w.+`]+ : )?\[integration-skip\] (.*)$``에 맞을 때만 건너뜀으로 분류합니다. 앞의 선택 부분은 xUnit이 메시지 앞에 붙이는 `<예외 형식> : `입니다. md의 메시지 칸에는 표시를 뗀 이유만 씁니다. 표시가 문장 중간에 있으면 실패입니다.
- BR-40: 테스트를 스크립트 없이 직접 돌리면 환경 변수가 없어 그 테스트는 실패로 나옵니다. 이것은 의도한 동작입니다. 두 프로젝트의 README에 "스크립트로 돌린다"고 적습니다.

### 3.8 결과 합치기

C#과 네이티브 결과를 같은 모양의 케이스 목록으로 바꾼 뒤 합칩니다. 케이스의 항목은 결과(성공·실패·건너뜀), 시나리오 ID, 테스트 이름, 대상(`csharp`/`native`), 시간, 메시지입니다.

- BR-41: 스크립트는 TRX에서 `UnitTestResult` 요소를 케이스 하나로 읽습니다.

  | 읽는 것 | 뜻 |
  | --- | --- |
  | `testName` | 테스트 이름 |
  | `outcome` | `Passed`는 성공, `Failed`는 실패, `NotExecuted`는 건너뜀 |
  | `duration` | 시간 |
  | `Output/ErrorInfo/Message` | 메시지 |

  `outcome`이 그 밖의 값이면 실패로 봅니다. 알 수 없는 결과를 성공으로 보고하지 않기 위해서입니다.
- BR-42: 시나리오 ID는 TRX에서 읽지 않습니다. 기존 표시 `[Trait("Scenario", "<ID>/S-NN")]`을 그대로 쓰고, 스크립트가 테스트 소스를 읽어 메서드와 시나리오 ID를 잇습니다. TRX는 일반 Trait을 담는다고 보장하지 않습니다. 소스를 읽으면 그 보장이 필요 없고, 새 NuGet 로거도 필요 없습니다.
  - 짝을 짓는 열쇠는 `<클래스 이름>.<메서드 이름>`입니다. TRX 쪽에서는 `testName`의 `(` 앞부분에서 마지막 두 조각을 씁니다.
  - 클래스 이름은 그 메서드를 바로 감싸는 클래스입니다. 테스트 클래스 안에 도우미 클래스가 있어도, 도우미가 끝난 뒤의 메서드는 바깥 클래스의 메서드입니다. 소스를 읽을 때는 들여쓰기로 이 관계를 판단합니다.
  - 메서드에 Trait이 둘이면 시나리오 ID 칸에 `, `로 이어 씁니다(서수 정렬).
  - 찾지 못하면 시나리오 ID 칸은 `(없음)`입니다. 종료 코드는 바뀌지 않고, md 머리의 `시나리오 없는 케이스` 수가 늘어납니다.
- BR-43: 네이티브는 ctest의 JUnit 출력을 쓰지 않습니다. ctest는 실행 파일 하나를 케이스 하나로 보기 때문입니다. 대신 테스트 실행 파일이 케이스별 결과를 직접 씁니다(Q5). 규칙은 아래와 같습니다.
  - `purplex-hostkit/core/native_test.h`는 환경 변수 `PURPLEX_TEST_REPORT`가 있으면 그 파일에 케이스마다 NDJSON 한 줄을 씁니다.
  - 환경 변수가 없으면 파일을 만들지 않습니다. 콘솔 출력은 어느 쪽이든 지금과 같습니다. 그래서 기존 네이티브 테스트는 영향이 없습니다.
  - 파일을 열 수 없으면 콘솔에 `report file not writable: <경로>`를 쓰고 `run_all()`이 0이 아닌 값을 돌려줍니다.
  - 한 줄의 필드는 순서대로 아래 넷입니다. 파일은 UTF-8(BOM 없음)이고 줄 끝은 LF입니다.

  | 필드 | 형식 | 뜻 |
  | --- | --- | --- |
  | `name` | 문자열 | `PURPLEX_TEST`의 이름 |
  | `status` | `pass`/`fail`/`skip` | 결과 |
  | `elapsedMs` | 0 이상의 정수 | 케이스 시간(밀리초) |
  | `message` | 문자열 | 실패의 첫 원인 또는 건너뛴 이유(`[integration-skip] `로 시작). 성공은 빈 문자열 |

  - `message`는 `check_that` 실패면 `check failed: <파일>(<줄>): <식>`이고, 예외면 `what()` 값 그대로입니다. 앞에 다른 글자를 붙이지 않습니다. 그래야 BR-39의 분류가 네이티브에도 같게 적용됩니다.
  - 네이티브 시나리오 ID는 `PURPLEX_TEST(<이름>)` 바로 위의 `// Scenario: <ID>/S-NN` 주석에서 읽습니다. BR-42의 나머지 규칙은 같습니다.
- BR-44: 대상 전체가 비정상으로 끝나면 케이스 목록에 "대상 전체 실패" 줄을 더합니다. 프로세스가 죽어도 조용히 성공으로 보이지 않게 하려는 규칙입니다. 이 줄의 테스트 이름은 C#이 `Purplex.Agent.Integration.Tests`이고 네이티브가 ctest 항목 이름입니다. 시나리오 ID는 `(없음)`입니다. 아래 표의 조건을 따릅니다. 표의 "원본 실패"는 건너뜀으로 분류하기 전의 실패 건수입니다.

  | 조건 | 메시지 |
  | --- | --- |
  | 종료 코드가 0이 아닌데 원본 실패가 0건 | `실행 프로그램이 케이스 결과 없이 끝났습니다 (종료 코드 <N>)` |
  | 네이티브 종료 코드가 0인데 결과 파일이 없거나 비어 있음 | `케이스 결과 파일이 없습니다` |
  | 결과 파일에 읽을 수 없는 줄이 있음 | `케이스 결과 줄을 읽을 수 없습니다: <줄 번호>` |
  | 제한 시간 초과 | `시간 초과 (<초>초)` |

- BR-45: C# 대상이 종료 코드 0으로 끝났는데 TRX가 없으면 케이스 0건으로 봅니다. 프로젝트에 테스트가 없는 지금 상태입니다. 종료 코드가 0이 아닌데 TRX가 없으면 BR-27의 오류입니다.

### 3.9 결과 파일

결과 파일은 사람이 바로 읽는 Markdown입니다. 원본 결과는 같은 이름의 폴더에 둡니다.

- BR-46: 기본 위치는 `artifacts/integration/integration-<시각>.md`이고, 원본 결과 폴더는 `artifacts/integration/integration-<시각>/`입니다. `artifacts/`는 이미 Git에서 빠져 있습니다(Q9). `-Report`를 주면 md는 그 경로이고, 원본 결과 폴더는 md 경로에서 `.md`를 뗀 폴더입니다.
- BR-47: 파일은 UTF-8(BOM 없음)이고 아래 형식입니다. 머리의 합계를 맨 위에 둡니다.

  ```markdown
  # Integration test 결과

  - 판정: FAIL
  - 합계: 전체 3건, 성공 1건, 실패 1건, 건너뜀 1건
  - 걸린 시간: 12.40초
  - 시작 시각: 2026-11-05 14:03:21 +09:00
  - 명령: tools\run-integration-tests.ps1 -Target all
  - 설정 파일: tools/integration/integration-tests.local.json
  - 커밋: b4bd5f3 (작업 트리 변경 있음)
  - 시나리오 없는 케이스: 0건
  - 원본 결과: artifacts/integration/integration-20261105-140321/

  ## 케이스

  | 결과 | 시나리오 ID | 테스트 | 대상 | 시간(초) | 메시지 |
  | --- | --- | --- | --- | --- | --- |
  | 실패 | HAR-900/S-02 | Sample.PortalTests.Returns_Rules | csharp | 1.20 | Assert.Equal() Failure |
  | 건너뜀 | HAR-900/S-03 | Sample.CollectorTests.Accepts_Event | csharp | 0.00 | 설정 값이 없습니다: collector.url (PURPLEX_IT_COLLECTOR_URL) |
  | 성공 | HAR-900/S-01 | symbol_server_answers | native | 0.34 |  |
  ```

  예시의 ID는 형식을 보여 주는 값입니다.
- BR-48: 줄은 결과 순서(실패, 건너뜀, 성공), 시나리오 ID, 테스트 이름 순으로 서수 정렬합니다. 시간은 소수 둘째 자리까지 쓰고, 문화권과 관계없이 소수점은 `.`입니다.
- BR-49: `커밋` 줄은 `git rev-parse --short HEAD`의 값입니다. `git status --porcelain`이 비어 있지 않으면 뒤에 ` (작업 트리 변경 있음)`을 붙입니다. git을 쓸 수 없으면 값은 `알 수 없음`입니다.
- BR-50: 케이스가 0건이면 `## 케이스` 아래에 표 대신 `실행한 케이스가 없습니다.`를 씁니다. 판정 `ERROR`면 머리의 `판정` 줄 바로 아래에 `- 오류: <내용>`을 씁니다.
- BR-51: 메시지 칸은 아래 순서로 만듭니다. 표가 깨지지 않게 하려는 규칙입니다.
  1. 앞뒤 공백을 지웁니다.
  2. 비밀 값을 가립니다(BR-52).
  3. 500자를 넘으면 앞 500자만 남기고 ` … (잘림)`을 붙입니다.
  4. `|`를 `\|`로, 줄바꿈을 `<br>`로 바꿉니다.
- BR-52: 스크립트는 `PURPLEX_IT_SECRET_`로 시작하는 환경 변수의 값이 메시지에 있으면 `***`로 바꿉니다. 빈 값은 무시합니다. md에는 설정 값을 쓰지 않고 설정 파일 경로만 씁니다. 원본 결과 폴더의 TRX는 가리지 않습니다. 이 폴더는 `artifacts/` 아래에 있어 Git에서 빠지며, 테스트는 비밀 값을 메시지에 넣지 않습니다.

### 3.10 functional 뼈대

Collector와 포털이 없으므로 지금은 나중에 채울 구조만 만듭니다. 비어 있어도 빌드와 게이트가 깨지지 않아야 합니다.

- BR-53: `Purplex.Agent.Functional.Tests` 폴더 구조는 아래와 같습니다.

  ```text
  Purplex.Agent.Functional.Tests/
    Purplex.Agent.Functional.Tests.csproj
    README.md            사용 사례를 더하는 방법, 스크립트로 돌린다는 안내
    UseCases/.gitkeep    나중에 사용 사례 한 파일에 업무 사용 사례 하나를 둡니다
    Systems/             외부 시스템 창구를 두는 곳
      Collector/.gitkeep 나중에 Collector의 mock과 실제 연결을 둡니다
      Portal/.gitkeep    나중에 포털의 mock과 실제 연결을 둡니다
  ```

  - `Purplex.Agent.Integration.Tests`는 처음에 csproj와 README만 둡니다. 테스트는 외부 연동 스펙이 더합니다. 첫 스펙은 LDAP-001입니다. 그래서 "테스트가 없다"는 조건은 `Functional.Tests`에만 계속 적용합니다.
  - 소스가 없어도 컴파일됩니다. `Microsoft.NET.Test.Sdk`가 진입점 파일을 만들어 넣기 때문입니다.
- BR-54: `Systems/`에는 외부 시스템 창구 인터페이스 하나만 코드로 둡니다(Q10). 이 창구는 시스템 이름을 알려 주고, 시작하고, 정리하는 세 가지 일만 합니다. 나중에 mock과 실제 시스템이 같은 창구를 구현하므로, 사용 사례 테스트는 어느 쪽을 쓰는지 몰라도 됩니다. 구현 클래스와 `[Fact]`는 이 스펙에서 만들지 않습니다.

빈 뼈대가 게이트에 걸리지 않는 근거는 아래와 같습니다. 코드를 읽어 확인했습니다.

| 검사 | 결과 | 근거 |
| --- | --- | --- |
| `check-test-integrity` | 통과 | 새 파일은 이전 값이 0이고 테스트·Skip이 없어 줄거나 늘지 않습니다. `TestEnvironment`는 이름이 `.Tests`로 끝나지 않아 검사 대상이 아닙니다. 그곳에 `Skip =`을 쓸 일도 없습니다(BR-37) |
| `check-spec-trace` | 통과 | Trait이 없으면 참조도 없습니다. 이 스펙의 시나리오에 `@integration`·`@functional`은 없습니다 |
| 아키텍처 A1~A12 | 대상 아님 | 검사기는 `purplex-agent/src` 아래만 봅니다(HAR-001 BR-2). 세 프로젝트는 `tests/` 아래입니다 |
| 구조 제한 R1~R3 | 대상 아님 | `tests/` 아래 소스는 대상이 아닙니다(`AffectedTargets.ps1`) |
| `cleanroom` | 검사함 | `purplex-agent/` 아래 모든 경로와 코드를 봅니다. 금지어를 쓰지 않으면 통과합니다 |
| `TreatWarningsAsErrors` | 구현 때 확인 | 창구 인터페이스에 분석기 경고가 나면 코드를 고칩니다. 설정은 낮추지 않습니다 |

### 3.11 스펙 추적

등급은 기존 수준 태그로 표시합니다. 태그를 한 축 더 만들지 않습니다. 시나리오마다 수준 태그가 하나인 지금 규칙을 그대로 쓰기 위해서입니다.

- BR-55: 수준 태그는 아래 여섯 개입니다. 등급은 이 표로 정해집니다.

  | 수준 태그 | 등급 | 테스트 위치 |
  | --- | --- | --- |
  | `@unit` | unit | 기존 단위 테스트 |
  | `@feature`(이름 변경) | unit | C# `Features/`, 네이티브 `<feature>_scenarios.cpp` |
  | `@contract` | unit | 양쪽 테스트가 `contracts/`의 같은 파일을 읽음 |
  | `@integration`(새로 둠) | integration | `Purplex.Agent.Integration.Tests/`, `purplex-<모듈>/tests/integration/` |
  | `@functional`(뜻 변경) | functional | `Purplex.Agent.Functional.Tests/` |
  | `@manual` | 등급 밖 | `docs/e2e-test-scenario.md` |

- BR-56: 지금의 `@functional`은 이름을 `@feature`로 바꿉니다(Q1). 지금 이 태그는 "실제 Core와 어댑터를 조립하고 외부 경계만 Fake로 바꾼 테스트"를 뜻합니다. 빌드 단계에서 돌고 외부 시스템을 쓰지 않으므로 unit 등급입니다. 같은 이름을 두 뜻으로 쓰면 초보 개발자가 헷갈리고, BR-58의 검사도 할 수 없습니다.
  - 바꾸는 것은 태그 글자뿐입니다. `Scenario:` 문장, 테스트 코드, `Features/` 폴더 이름은 그대로입니다.
  - 2026-11-05 기준으로 이 스펙을 뺀 `docs/specs/` 안에 `@functional`이 든 줄은 45개입니다(AGT-001 23, RULE-001 9, RULE-002 7, HAR-001 3, `_template` 2, INS-001 1).
  - 문서에서 "기능 테스트"라고 부르던 말은 "feature 테스트"로 바꿉니다. functional test는 영어 그대로 씁니다.
- BR-57: `check-spec-trace.ps1`의 수준 목록에 `feature`와 `integration`을 더합니다. 시나리오와 테스트를 잇는 방법은 바뀌지 않습니다. C#은 `[Trait("Scenario", ...)]`, C++는 `// Scenario:`입니다. `@integration`·`@functional`도 `approved` 뒤에 테스트가 없으면 `[FAIL] <ID> 테스트 없음 (@<수준>)`입니다. 사람이 돌리는 테스트라고 해서 추적을 빼지 않습니다.
- BR-58: 게이트 `spec-trace`는 시나리오의 수준과 테스트 파일 위치가 맞는지 봅니다. 외부 시스템 테스트가 빌드 단계로 새어 들어가는 일과, 단위 테스트가 빌드에서 빠지는 일을 막습니다. 등급 폴더는 BR-55의 `Integration.Tests`, `tests/integration/`, `Functional.Tests` 세 곳입니다.

  | 시나리오 수준 | 파일 위치 | 결과 |
  | --- | --- | --- |
  | `@integration` | 그 등급의 폴더 밖 | `[FAIL] <ID> @integration 시나리오의 테스트가 등급 폴더 밖에 있음: <파일>` |
  | `@functional` | 그 등급의 폴더 밖 | `[FAIL] <ID> @functional 시나리오의 테스트가 등급 폴더 밖에 있음: <파일>` |
  | `@unit`, `@feature`, `@contract` | 등급 폴더 안 | `[FAIL] <ID> @<수준> 시나리오의 테스트가 등급 폴더 안에 있음: <파일>` |

  이 검사는 `approved`·`implemented` 스펙의 시나리오에만 적용됩니다. 그 전 상태의 스펙은 테스트가 참조할 수 없기 때문입니다.

## 4. 경계 계약

제품이 실행될 때의 경계(공유 메모리, 이벤트 NDJSON, `purplex-rules.dll` C 내보내기, `injection` 출력, 제품 설정 키)는 **바꾸지 않습니다**. 하네스 안의 형식 약속만 생깁니다.

| 계약 | 쓰는 쪽 | 읽는 쪽 | 변경 |
| --- | --- | --- | --- |
| 전용 설정 파일(BR-29~BR-33) | 사람(`tools/integration/integration-tests.local.json`), 예시 `tools/integration/integration-tests.example.json` | `tools/run-integration-tests.ps1` | 신설 |
| 설정 환경 변수 `PURPLEX_IT_*`(BR-34) | `tools/run-integration-tests.ps1` | `purplex-agent/tests/Purplex.Agent.TestEnvironment/`, 네이티브 integration 테스트 | 신설 |
| 비밀 환경 변수 `PURPLEX_IT_SECRET_*`(BR-33) | 실행하는 사람 | 테스트(값 사용), 스크립트(가리기만) | 신설 |
| 건너뜀 표시 `[integration-skip] `(BR-38·BR-39) | `Purplex.Agent.TestEnvironment`, 네이티브 테스트의 예외 | `tools/run-integration-tests.ps1` | 신설 |
| 네이티브 케이스 결과 NDJSON(BR-43) | `purplex-hostkit/core/native_test.h`. 예시 `contracts/test-report/cases.jsonl` | `tools/run-integration-tests.ps1` | 신설 |
| 환경 변수 `PURPLEX_TEST_REPORT`(BR-24·BR-43) | `tools/run-integration-tests.ps1` | `purplex-hostkit/core/native_test.h` | 신설 |
| TRX 필드(BR-41) | `dotnet test --logger trx` | `tools/run-integration-tests.ps1` | 없음(읽기만) |
| 결과 Markdown(BR-47) | `tools/run-integration-tests.ps1` | 사람, 메인 세션의 최종 보고 | 신설 |
| 라벨 `integration`, preset `integration`(BR-12·BR-13) | `CMakePresets.json`, `purplex-<모듈>/tests/CMakeLists.txt` | ctest, `tools/run-integration-tests.ps1` | 신설 |
| MSBuild 속성 `PurplexRunTierTests`(BR-8) | 두 csproj | `tools/run-integration-tests.ps1` | 신설 |
| 수준 태그와 등급 폴더(BR-55·BR-58) | `docs/specs/*/scenarios.md`, 테스트 파일 | `tools/check-spec-trace.ps1` | 변경(`@functional`의 뜻, `@feature`·`@integration` 추가) |
| 게이트 C# 빌드 대상(BR-17) | `tools/gates/AffectedTargets.ps1` | `tools/gates/GateRunner.ps1`, `.claude/hooks/run-affected-tests.ps1` | 신설 |

`contracts/test-report/`의 읽는 쪽은 C#이 아니라 PowerShell입니다. 쓰는 쪽 테스트(`purplex-hostkit-tests`)와 읽는 쪽 테스트(`tools/tests/Test-RunIntegrationTests.ps1`)가 같은 파일을 읽는다는 원칙은 같습니다. 그래서 시나리오 태그는 `@contract`가 아니라 `@unit @native`와 `@unit @powershell`입니다. `@contract`는 C# 테스트를 요구하기 때문입니다.

## 5. 비기능·안전

- **비밀**: 설정 파일에는 비밀 값을 넣지 못합니다(BR-32). 오류 문구에는 값을 쓰지 않습니다. md에서 비밀 값을 가립니다(BR-52). 포털 토큰 파일은 읽지 않습니다.
- **형식적으로 통과시키는 검사 방지**: 아무것도 시험하지 않으면 종료 코드 3입니다(BR-26). 알 수 없는 TRX 결과는 실패입니다(BR-41). 프로세스가 죽으면 실패 줄이 남습니다(BR-44).
- **서버 안전**: integration·functional 테스트는 서비스 등록, 주입, LSASS 접근을 하지 않습니다(BR-4). 개발 PC에서 에이전트를 서비스로 띄우지 않습니다.
- **외부 시스템 장애**: 시스템이 응답하지 않아도 스크립트는 `timeoutSeconds`를 넘겨 기다리지 않습니다(BR-25).
- **입력이 같으면 결과도 같음**: 설정 검사, TRX·NDJSON 읽기, 합치기, md 만들기, 종료 코드 판정은 입력만으로 결과가 정해지는 순수한 부분입니다. 시각은 입력으로 받습니다. 프로세스 실행과 분리해 파일 예시로 테스트할 수 있어야 합니다.
- **PowerShell 판**: 스크립트는 다른 도구처럼 Windows PowerShell 5.1에서 돕니다.
- **네이티브 빌드 주의**: `CMakeLists.txt`가 `/sdl`을 켜므로 MSVC에서 `std::getenv`는 경고 C4996이 오류로 바뀔 수 있습니다. `native_test.h`는 빌드가 깨지지 않는 방법으로 환경 변수를 읽습니다. 경고를 끄지 않습니다.
- **fail 방향**: 이 스펙은 제품의 fail-open/closed 동작(문제가 생겼을 때 요청을 허용할지 차단할지)과 무관합니다.

## 6. 수락 기준

수락 기준(AC)은 이 일이 끝났다고 말할 수 있는 조건입니다. 각 줄 끝의 화살표 뒤에는 그 기준을 확인하는 시나리오 번호를 적습니다.

기본 실행에서 빠지기

- AC-1: test preset `debug`·`release`의 라벨 제외 값이 `^(perf|integration)$`이고, preset `integration`은 Release에서 라벨 `^integration$`만 고릅니다 → S-01, S-02
- AC-2: 두 csproj는 `PurplexRunTierTests`가 없으면 `IsTestProject`가 `false`이고, 솔루션에 세 프로젝트가 들어 있습니다 → S-03, S-04
- AC-3: `Integration.Tests`에 일부러 실패하는 `[Fact]`를 넣어도 기본 `dotnet test`, `ctest --preset release`, `tools/run-gates.ps1 -All -Only tests`가 통과합니다 → S-05

게이트

- AC-4: 등급 프로젝트와 네이티브 integration 폴더의 변경은 테스트 대상이 아니라 빌드 대상이 됩니다. `-All`의 C# 테스트 대상은 4개 그대로입니다 → S-06, S-07, S-08
- AC-5: `tools/fault-injection.ps1`이 등급 위치 위반과 등급 프로젝트의 컴파일 오류를 잡습니다 → S-09

실행 스크립트

- AC-6: 잘못된 매개변수는 BR-28의 문구와 종료 코드 2로 끝나고 md를 만들지 않습니다 → S-10
- AC-7: 종료 코드와 판정이 BR-26의 표와 같습니다 → S-11
- AC-8: 시간 초과는 대상 전체 실패 줄이 되고, 결과 파일 없는 실패와 md 쓰기 실패는 종료 코드 2입니다 → S-12, S-13, S-14
- AC-9: C# 실행 인수가 BR-23과 같습니다 → S-15

설정

- AC-10: 올바른 설정은 BR-34의 환경 변수가 되고, 잘못된 설정은 BR-31의 문구로 거부합니다 → S-16, S-17
- AC-11: 비밀 키와 URL 사용자 정보는 거부하며 출력에 값이 나오지 않습니다 → S-18, S-19
- AC-12: 설정 파일 밖의 `PURPLEX_IT_` 값은 자식 환경에서 지워지고 `PURPLEX_IT_SECRET_` 값은 남습니다 → S-20
- AC-13: 예시 파일은 검사를 통과하고 로컬 파일은 Git에서 빠집니다 → S-21

건너뜀과 실패

- AC-14: 값이 없으면 건너뜀 표시 예외가 나오고, 값이 있는데 연결이 실패하면 실패로 분류됩니다 → S-22, S-23, S-24

결과 합치기

- AC-15: TRX의 케이스와 시간을 읽고, 시나리오 ID를 소스에서 잇습니다 → S-25, S-26
- AC-16: 네이티브 케이스 결과가 `contracts/test-report/cases.jsonl`과 같은 형식이고, 환경 변수가 없으면 기존 동작 그대로입니다 → S-27, S-28, S-29, S-30, S-45
- AC-17: 대상이 비정상으로 끝나면 대상 전체 실패 줄이 남고, 네이티브 항목 0개는 오류가 아닙니다 → S-31, S-32

결과 파일

- AC-18: md의 머리, 표, 정렬이 BR-47·BR-48과 같고 0건일 때는 BR-50과 같습니다 → S-33, S-34
- AC-19: 메시지 칸이 표를 깨지 않고 비밀 값은 `***`로 가려집니다 → S-35, S-36
- AC-20: 기본 위치가 BR-46과 같고 마지막 출력 줄이 결과 파일 경로입니다 → S-37

functional 뼈대

- AC-21: BR-53의 폴더와 파일이 있고 `Functional.Tests`에 `[Fact]`·`[Theory]`가 없습니다 → S-38
- AC-22: `check-test-integrity`가 빈 뼈대를 통과시키고, 등급 프로젝트의 테스트 감소는 잡습니다 → S-39
- AC-23: 빈 프로젝트로 `dotnet build`와 `tools/run-gates.ps1 -All`(아키텍처 포함)이 통과합니다 → S-40

스펙 추적

- AC-24: `@feature`·`@integration`을 수준 태그로 인정하고, `approved`인 `@integration`·`@functional`에 테스트가 없으면 실패합니다 → S-41, S-43
- AC-25: 수준과 테스트 위치가 어긋나면 BR-58의 문구로 실패합니다 → S-42
- AC-26: 저장소의 기존 시나리오 태그가 `@feature`로 바뀌고 `tools/check-spec-trace.ps1`이 통과합니다 → S-44

## 7. 영향 경계와 담당

아래 표는 바뀌는 파일과, 누가 고치고 무엇으로 확인하는지 보여 줍니다. `tools/`, `.claude/`, `AGENTS.md`, `CLAUDE.md`는 소유권 표(`docs/harness-guide.md` 9.3절)에 따라 메인 세션이 고칩니다. `tools/tests/`의 테스트도 test-engineer 범위 밖이라(`Test-InstallBuild.ps1` 제외) 메인 세션이 red부터 씁니다.

| 파일 | 바뀌는 내용 | 담당 | 확인 |
| --- | --- | --- | --- |
| `purplex-agent/tests/Purplex.Agent.Integration.Tests/`, `Functional.Tests/`, `TestEnvironment/` | 신설(BR-6, BR-8, BR-10, BR-38, BR-53, BR-54) | test-engineer | S-03, S-22, S-23, S-38, S-40 |
| `purplex-agent/tests/Purplex.Agent.Core.Tests/` | `TestEnvironment` 참조, S-22·S-23 테스트 | test-engineer | `Purplex.Agent.Core.Tests` |
| `purplex-agent/Purplex.Agent.sln` | 프로젝트 세 개 추가 | 메인 세션 | S-04 |
| `CMakePresets.json` | 라벨 제외 값 변경, `integration` preset | 메인 세션 | S-01, S-02 |
| `purplex-hostkit/core/native_test.h` | 케이스 결과 NDJSON 쓰기(BR-43) | native-engineer | `purplex-hostkit-tests`(S-27~S-29, S-45) |
| `purplex-hostkit/tests/` | S-27~S-29, S-45 테스트 | test-engineer | `purplex-hostkit-tests` |
| `contracts/test-report/cases.jsonl`, `contracts/README.md` | 예시 신설, 표에 한 줄 | test-engineer | S-27, S-30 |
| `tools/run-integration-tests.ps1`, `tools/integration/` | 신설(스크립트, 예시 설정, 순수 함수 모듈) | 메인 세션 | `tools/tests/Test-RunIntegrationTests.ps1` |
| `tools/tests/Test-RunIntegrationTests.ps1` | 신설 | 메인 세션 | S-10~S-20, S-24~S-26, S-30~S-37 |
| `tools/tests/Test-TestTiers.ps1` | 신설(preset, csproj, 솔루션, `.gitignore`, 뼈대를 파일로 확인) | 메인 세션 | S-01~S-04, S-21, S-38 |
| `tools/gates/AffectedTargets.ps1` | C# 빌드 대상 집합, 등급 프로젝트 분기, `Test-NoTargets`, 계약 표에 `test-report`(`purplex-hostkit-tests`). 도구 규칙 둘: `tools/run-integration-tests.ps1`·`tools/integration/`·`contracts/test-report/`는 `Test-RunIntegrationTests.ps1`로, `CMakePresets.json`·`.gitignore`·`purplex-agent/*.sln`·등급 프로젝트·`tools/integration/`은 `Test-TestTiers.ps1`로 | 메인 세션 | `Test-RunGates.ps1`(S-06~S-08) |
| `tools/gates/GateRunner.ps1` | 게이트 `build`의 C# 빌드 | 메인 세션 | S-09, S-40 |
| `tools/tests/Test-RunGates.ps1` | S-06~S-08 사례 추가. 기존 기대값은 그대로 | 메인 세션 | 게이트 `tools` |
| `tools/check-spec-trace.ps1` | 수준 목록, 등급 위치 검사(BR-57·BR-58) | 메인 세션 | `Test-CheckSpecTrace.ps1` |
| `tools/tests/Test-CheckSpecTrace.ps1` | S-41~S-43 사례 추가. 74번 줄의 `@functional @native`를 `@feature @native`로 바꿈(기대값 변경, BR-56) | 메인 세션 | 게이트 `tools` |
| `tools/tests/Test-CheckTestIntegrity.ps1` | S-39 사례 추가. `check-test-integrity.ps1`은 바꾸지 않습니다 | 메인 세션 | 게이트 `tools` |
| `tools/fault-injection.ps1` | 사례 `tier-placement`, `tier-build` 추가 | 메인 세션 | S-09 |
| `.vscode/tasks.json` | 작업 `integration: 전체`, `integration: C#만` 추가. `agent: test`와 `native: test`는 그대로 | 메인 세션 | 손으로 확인 |
| `docs/specs/*/scenarios.md`, `docs/specs/_template/` | `@functional`을 `@feature`로 변경, 각 스펙에 변경 이력 한 줄 | spec-writer | S-44 |
| `docs/specs/README.md` | 스펙 표에 HAR-002 한 줄 | 메인 세션 | 리뷰 |
| `AGENTS.md` | 빌드 절, 스펙과 게이트, Tests 표(세 프로젝트, `tests/integration/`, `tools/integration/`, `contracts/test-report/`) | 메인 세션 | 리뷰 |
| `purplex-agent/AGENTS.md` | 테스트 절의 `@functional`을 `@feature`로, 세 등급 안내 | 메인 세션 | 리뷰 |
| `docs/harness-guide.md` | 2.3, 3.2, 6.2(태그 표), 7장(새 절: 테스트 등급), 12장(`artifacts/integration/`), 14.1 | 메인 세션 | `doc-wording`, 리뷰 |
| `docs/glossary.md`, `docs/dev/build.md` | 등급 용어, 스크립트 명령 | 메인 세션 | `doc-wording` |
| `docs/e2e-test-scenario.md` | S-05, S-09, S-40, S-44 항목 | test-engineer | `tools/check-spec-trace.ps1` |
| `.claude/skills/spec-writing/SKILL.md`, `.claude/skills/tdd/`(본문, `references/`), `.claude/skills/feature-dev-orchestrator/SKILL.md`, `.claude/agents/test-engineer.md` | 태그 표와 "기능 테스트" 말, 등급 위치 | 메인 세션 | 리뷰 |
| `CLAUDE.md` | 하네스 변경 이력 한 줄 | 메인 세션 | 리뷰 |

바꾸지 않는 파일과 그 이유는 아래와 같습니다.

- `.gitignore`: `*.local.json`과 `artifacts/`가 이미 두 파일을 뺍니다.
- `install/build.ps1`, `build-msi.cmd`: 테스트를 돌리지 않습니다. `Service` 프로젝트만 게시하므로 솔루션 변경의 영향도 없습니다.
- `tools/check-test-integrity.ps1`: 새 경로를 이미 `Purplex.Agent.*.Tests`와 `purplex-<모듈>/tests`로 잡습니다.
- `tools/gates/GateOwners.ps1`: `purplex-agent/tests/`가 이미 test-engineer입니다.

구현 순서는 아래가 안전합니다.

1. 태그와 추적: `check-spec-trace.ps1`과 기존 시나리오의 태그를 한 변경에서 바꿉니다. 한쪽만 바꾸면 `spec-trace`가 실패합니다.
2. 프로젝트, preset, 게이트
3. 스크립트, 설정, 결과 파일
4. `native_test.h`와 예시
5. 문서와 결함 주입

## 8. 승인 지점

아래는 `docs/harness-guide.md` 13.4절의 결정 지점 중 이 스펙에 해당하는 항목입니다.

1. **스펙 승인**(이 문서와 `scenarios.md`). 승인 전에는 테스트와 구현을 시작하지 않습니다.
2. **하네스 규칙 변경**: `spec-trace`의 판정 기준(BR-57·BR-58), 게이트 `build`의 대상(BR-17), 결함 주입 사례가 바뀝니다. `CLAUDE.md` 변경 이력에 남기고, `tools/fault-injection.ps1`로 확인합니다.
3. **테스트 기대값 변경**: `tools/tests/Test-CheckSpecTrace.ps1` 74번 줄의 태그를 바꿉니다(BR-56). 이 스펙의 변경 이력이 근거입니다. 단언 수는 줄지 않으므로 테스트 약화 승인 목록은 쓰지 않습니다.
4. **이미 구현된 스펙의 시나리오 변경**: AGT-001, HAR-001, INS-001, RULE-001, RULE-002의 태그를 바꿉니다. 태그 글자만 바꾸고 동작과 테스트는 그대로이며, 각 스펙에 변경 이력을 남깁니다.
5. **새 경계 예시**: `contracts/test-report/`를 신설합니다. 제품 경계는 아니지만 C++와 PowerShell이 함께 지킬 형식입니다.
6. **새 NuGet**: 없습니다. Q4를 다른 안으로 정하면 이 지점이 생깁니다.
7. **fail-open/closed, hook 경로**: 해당 없음.
8. **실제 외부 시스템 연결**: 이 스펙을 구현할 때는 케이스가 0건이라 연결이 없습니다. 첫 integration 테스트를 쓰는 스펙이 어떤 시스템에 연결하는지 적습니다. LDAP-001이 첫 스펙입니다.
9. **git commit / push / PR**: 사용자가 요청할 때만 합니다. 이 스펙은 파일을 지우지 않습니다.

## 9. 확인 필요 질문

각 질문에 권장안을 적었습니다.

- **Q1. 기존 `@functional`을 어떻게 할까요?** 권장: 기존 태그를 `@feature`로 바꾸고, `@functional`은 사용자가 정의한 새 뜻으로 씁니다(BR-56). 지금 태그는 외부 시스템 없이 빌드에서 도는 테스트입니다. 사용자가 정의한 functional과 뜻이 다릅니다. 대안: 태그는 두고 `@tier-*` 태그를 더합니다. 기존 문서는 안 바뀌지만, 같은 말이 두 뜻으로 남고 시나리오 태그가 한 축 늡니다.
- **Q2. 같은 PC 안의 named pipe와 공유 메모리는 외부 시스템인가요?** 결정: 그렇습니다(BR-2). 실제 운영체제 자원을 쓰는 시험은 시간에 민감하고 권한에 따라 결과가 달라서 빌드에 두면 흔들립니다. 이 시험은 integration 등급이고 개발 PC에서 스크립트로 돕니다. 그래서 "2a는 개발 PC 자동 시험으로 끝남"도 그대로입니다. 처음 권장안(unit)은 LDAP-001 Q20과 맞춰 바꿨습니다.
- **Q3. 등급 프로젝트를 솔루션에 넣을까요?** 권장: 넣고 `IsTestProject`를 스위치로 끕니다(BR-7·BR-8). 기본 빌드가 컴파일을 확인합니다. 대안: 별도 솔루션을 둡니다. 실행 제외는 가장 확실하지만 기본 빌드가 컴파일하지 않아 코드가 낡기 쉽습니다.
- **Q4. 실행 중 건너뜀을 어떻게 만들까요?** 권장: 건너뜀 표시 문구를 스크립트가 분류합니다(BR-37·BR-39). 대안 1: NuGet `Xunit.SkippableFact`입니다. 표시는 깔끔하지만 새 패키지이고, `[SkippableFact]`는 `check-test-integrity`의 테스트 수에 잡히지 않아 도구도 고쳐야 합니다. 대안 2: xUnit v3로 올립니다. 범위가 너무 큽니다.
- **Q5. 네이티브 케이스별 결과를 지금 만들까요?** 권장: 지금 `native_test.h`에 NDJSON 쓰기를 더합니다(BR-43). ctest의 JUnit은 실행 파일 단위라 "케이스별"이라는 사용자 지시를 지키지 못합니다. 대안: 첫 네이티브 integration 스펙으로 미룹니다. 지금 변경은 줄지만, 스크립트의 네이티브 경로를 시험할 수 없습니다.
- **Q6. 설정 파일이 없으면 어떻게 할까요?** 권장: 종료 코드 2로 끝냅니다(BR-31). 파일이 없다는 것은 사람이 준비를 안 했다는 뜻입니다. 대안: 예시 파일로 대신해 전부 건너뜁니다. 이 경우 처음 실행은 편하지만 설정을 빠뜨려도 잘 드러나지 않습니다.
- **Q7. 전부 건너뛰거나 0건이면 어떻게 할까요?** 권장: 종료 코드 3과 판정 `NO-RUN`입니다(BR-26). 대안: 종료 코드 0입니다. 단순하지만 아무것도 시험하지 않은 실행이 통과로 보입니다. 지금은 케이스가 0건이므로 스크립트를 돌리면 3이 나옵니다.
- **Q8. 스크립트가 functional도 돌리게 할까요?** 권장: 지금은 아닙니다. 사용자 지시는 "코드 구조만"이고 돌릴 케이스가 없습니다. 첫 functional 스펙이 대상 표에 프로젝트 하나를 더합니다. 대안: 지금 `-Tier` 매개변수를 둡니다. 시험할 수 없는 경로가 생깁니다.
- **Q9. 결과 md를 커밋할까요?** 권장: 커밋하지 않고 `artifacts/integration/`에 둡니다(BR-46). 실행 기록은 `artifacts/`에 두는 규칙이고, 내부 서버 주소가 메시지에 섞일 수 있습니다. 대안: `docs/` 아래에 두고 커밋합니다.
- **Q10. functional 뼈대에 코드를 얼마나 둘까요?** 권장: 폴더와 README에 외부 시스템 창구 인터페이스 하나를 더합니다(BR-54). 사용자 지시의 "코드 구조"에 맞고, mock과 실제 시스템을 바꿔 끼울 자리가 코드로 남습니다. 대안: 폴더와 README만 둡니다. 쓰는 곳 없는 코드는 없어지지만 "코드 구조"라고 하기에는 비어 있습니다.
- **Q11. LDAP-001과 순서를 어떻게 맞출까요?** 결정: HAR-002를 LDAP-001의 테스트보다 먼저 구현합니다. LDAP-001은 `@integration`을 쓰고 `@functional`·`@feature`는 쓰지 않으므로 태그 일괄 변경 대상이 아닙니다. 다만 `check-spec-trace.ps1`이 `@integration`을 알아야 LDAP-001의 시나리오가 게이트를 통과합니다.

## 변경 이력

| 날짜 | 변경 | 사유 |
| --- | --- | --- |
| 2026-11-05 | 초안 작성(draft) | 사용자 지시: 테스트 등급 unit·integration·functional(`artifacts/00-input.md`) |
| 2026-11-05 | approved(사용자 위임으로 메인 세션 결정). Q1·Q3~Q10은 권장안대로. Q2는 권장안을 바꿔 실제 운영체제 자원을 외부 시스템으로 정함(BR-2). Q11은 HAR-002를 먼저 구현. BR-10에 Communication 참조 시점 추가. 승인 지점 2~5는 이 변경 이력을 근거로 진행 | LDAP-001 Q20과 등급 기준을 맞춤. 사용자의 integration 정의("외부 시스템과의 연동")와 빌드 안정성 |
| 2026-11-05 | S-45 추가(BR-43 "변수가 있으면 케이스마다 한 줄"에 시나리오가 없었음) | test-engineer 보고 |
| 2026-11-05 | BR-43 `message` 설명을 계약 예시(`contracts/test-report/cases.jsonl`)에 맞춤: 건너뜀은 이유를 적음. 기존 테스트 결함 2건(S-01 변수 가림, S-45 글자 수)을 기대값 변경 없이 고침 | 구현 보고. 예시 파일과 스크립트의 건너뜀 분류가 이 값을 씀 |
| 2026-11-05 | S-38·AC-21·BR-53 변경: "테스트가 없다"는 조건을 `Functional.Tests`로 좁힘. `Integration.Tests`의 테스트는 이제 있어야 하는 것이므로, 기대값을 "없다"로 두면 맞는 코드가 실패합니다. 보호 수준은 줄지 않습니다. 빌드에 섞이지 않는지는 S-05가 계속 확인합니다 | LDAP-001이 BR-53의 예고대로 첫 integration test를 더함. 메인 세션 결정, 최종 보고의 "사람 확인 권장"에 적음 |
| 2026-11-05 | BR-42에 "메서드를 바로 감싸는 클래스" 규칙 추가, S-26 예시 3줄 추가 | LDAP-001 integration 실행에서 `EventPipeIntegrationTests`의 4건이 `(없음)`으로 나옴. 파일 앞의 중첩 도우미 클래스 뒤 메서드가 도우미 클래스 이름으로 등록되는 결함. 기존 예시의 기대값은 그대로 |
| 2026-11-05 | implemented | 게이트 32/32, `tools/run-integration-tests.ps1` 실행 결과 27/27(케이스별 md 확인), 결함 주입 25/25 |
