# AGT-001 Phase 0 기반과 뼈대

상태: implemented

- 배경: 사용자 요청 "phase0를 시작해줘"(`artifacts/00-input.md`). PRD 16.2 Phase 0 완료 기준은 "빈 서비스가 실행·로그·설정 읽기. `purplex-rules`가 빌드되고 C#에서 P/Invoke로 불린다"입니다. 지금 저장소에는 하네스와 문서만 있고 소스 모듈은 없습니다.
- 크기: **대**. C#↔C++ 경계(`purplex-rules.dll` C 내보내기)를 새로 만들고, 모듈 다섯 개와 빌드 스크립트를 새로 둡니다. 승인 지점마다 멈춥니다.
- 관련 정본: PRD 4.1·4.2(산출물·의존), 5.3.2 FR-RULE-12(1MB 상한)·FR-RULE-16(오류 형식), 5.3.8(검증 분담), 5.8 FR-LOG-01·04·05, 5.9 FR-CONFIG-01~04, 5.10 FR-INSTALL-02·10·11·13, 8장(파일 위치), 14장(이름), 16.2·16.4. 하네스 정본: `AGENTS.md`, `purplex-agent/AGENTS.md`, `docs/dev/native-rules.md`, `contracts/README.md`.
- clean-room: 기존 제품의 소스 구조와 이름은 옮기지 않습니다. 이 스펙의 이름은 모두 PRD 14장의 새 이름이거나 여기서 새로 정한 것입니다.

## 1. 목표 / 범위 밖

### 목표 (Phase 0 한 PR)

1. **모듈 골격**: `purplex-rules`(DLL), `purplex-hostkit`(헤더 전용), `purplex-ldap`·`purplex-rpc`(빈 DLL), `purplex-agent`(C# 프로젝트 3개 + 테스트 2개), `install`(빌드 스크립트 초안).
2. **`purplex-rules` 최소 구현**: C 내보내기 ABI를 정하고(4.1절), 빈 규칙 문서를 통과시키는 최소 검증과 크기 상한(1MB)을 구현합니다.
3. **C# P/Invoke 래퍼**: 에이전트가 같은 DLL을 불러 검증 결과를 받습니다. 운영자 명령 `purplex-agent validate <파일>`이 이 래퍼를 끝까지 씁니다.
4. **설정 계층**(FR-CONFIG-01~04, `PURPLEX_PROFILE`): 키 10개(4.3절)를 읽고 검증합니다.
5. **로깅 뼈대**(FR-LOG-01 일부, 04, 05): 날짜별 파일 로그, 수준 필터, 비밀 값을 남기지 않음.
6. **실행 형태 구분**(FR-INSTALL-13 뼈대): 인수가 없으면 호스트(서비스) 실행, `validate`면 명령 실행.
7. **빌드 스크립트 초안**(FR-INSTALL-10): 한 스크립트가 정해진 순서로 빌드하고 설치 파일을 모읍니다. 서명·MSI는 건너뛰고 그 사실을 알립니다.
8. **contracts 초안**: `contracts/rules/`에 빈 규칙 문서 fixture 2개. 양쪽 fixture 리더 규칙을 고정합니다.

### 범위 밖 (이 스펙에서 만들지 않음)

| 항목 | 들어갈 Phase |
| --- | --- |
| JSON 파싱, 엄격 읽기, 정책 검증, 정규화, 요약, 판정, 해시, 퍼징(FR-RULE-01~32) | 1 |
| JSON 라이브러리 선택(FR-RULE-29)·vendored 의존성 추가 | 1 |
| 함수 주소 계산, LSASS 주입, hook, `DllMain` 로직, 공유 메모리, 변경 알림, 이벤트 파이프, `config_updated`/`config_rejected` | 2·3 |
| `symsrv.dll` 수집 | 2 |
| WMI 주입, 주입 가시성(`injection` 명령), WFP 필터(`filters` 명령) | 3·4 |
| 포털 WebSocket·REST, 토큰 읽기(DPAPI), `log_level_change`로 실행 중 수준 바꾸기 | 5 |
| 메모리 큐·WAL, Collector gRPC | 6 |
| 상태 판정, Prometheus 수신 포트 열기(`MetricsPort`는 읽고 검증만), 로그 보관·압축(FR-LOG-02), `status`·`offsets` 명령 | 7 |
| MSI(WiX), Custom Action, 코드 서명, 서비스 등록 자동화, 버전 올리기(FR-INSTALL-01~09·11·12) | 8 |
| 5.9절 표의 나머지 키(포털·Collector·큐·WAL·TLS·주기 등) | 그 키를 쓰는 Phase |
| `Purplex.Agent.Communication`·`Purplex.Agent.Injection` 프로젝트 | 3·5 |
| 원격 CI 설정 파일(저장소 원격과 CI 플랫폼이 미정) | 원격 결정 후 |

## 2. 용어

- **호스트 실행**: 인수 없이(또는 설정 인수만 주고) `purplex-agent.exe`를 실행한 형태. SCM이 띄우면 Windows 서비스로, 콘솔에서 띄우면 콘솔 호스트로 돕니다. Phase 0에서는 시작·종료 로그만 남기는 "빈 서비스"입니다.
- **명령 실행**: 첫 인수가 하위 명령(`validate`)이거나 도움말(`-h`, `--help`)인 형태. 결과를 표준 출력·오류로 내고 종료 코드로 끝납니다.
- **ABI**: `purplex-rules.dll`이 C로 내보내는 함수·구조체·상수의 이진 약속(4.1절).
- **결과 개체**: `purplex_rules_validate`가 만들어 돌려주는 불투명 개체. DLL이 할당하고 DLL 함수로만 해제합니다.
- **`<ProgramData>`**: `%ProgramData%\PurpleXAgent`(보통 `C:\ProgramData\PurpleXAgent`).
- **`<ProgramFiles>`**: 실행 중인 `purplex-agent.exe`가 있는 폴더(설치 시 `C:\Program Files\PurpleXAgent`). 확인 질문 Q8.
- **프레임워크 범주**: 로그 범주 이름이 `Microsoft` 또는 `System`으로 시작하는 로그(예 `Microsoft.Hosting.Lifetime`, `Microsoft.Extensions.Hosting.Internal.Host`, `System.Net.Http.HttpClient`). 호스트·.NET 라이브러리가 남기며 에이전트가 문구를 정하지 않습니다.

## 3. 동작 규칙

### 3.1 purplex-rules (네이티브)

- BR-1: `purplex_rules_abi_version()`은 상수 `1`을 돌려준다.
- BR-2: `purplex_rules_validate`는 호출 인수가 잘못되면(`input`이 NULL, `result`가 NULL, `bytes`가 NULL인데 `length`가 0보다 큼, `expected_kind`가 0~3 밖) 상태 `-1`을 돌려주고 `result`가 NULL이 아니면 `*result`를 NULL로 둔다.
- BR-3: 호출이 정상이면 상태 `0`을 돌려주고 `*result`에 결과 개체를 둔다. 문서가 거부돼도 상태는 `0`이다(문서 판정과 호출 실패를 구분).
- BR-4: `length`가 0이면 판정은 거부, 오류는 `offset 0: 문서가 비어 있습니다` 하나다.
- BR-5: `length`가 1,048,576보다 크면 판정은 거부, 오류는 `offset 1048576: 문서 크기가 상한 1048576바이트를 넘었습니다 (<length>바이트)` 하나다. 1,048,576바이트 이하에는 이 오류가 없다.
- BR-6: **(Phase 0 임시)** BR-4·BR-5에 걸리지 않은 문서는 내용과 `expected_kind`에 관계없이 판정 통과, 오류 0개다. Phase 1 RULE 스펙이 이 규칙을 대체한다. 그래서 Phase 0 테스트는 `contracts/rules/`의 빈 규칙 문서만 "통과"로 단언하고, 그 밖의 내용이 통과한다는 단언은 두지 않는다.
- BR-7: 결과 조회 함수는 NULL 결과 개체에 안전하다: 판정 `0`(거부), 오류 수 `0`, 오류 문자열 NULL. 범위 밖 오류 번호도 NULL. `purplex_rules_result_free(NULL)`은 아무 일도 하지 않는다.
- BR-8: 내보낸 함수 본문에서 C++ 예외가 나면 함수 밖으로 나가지 않는다. 메모리 부족(`std::bad_alloc`)은 상태 `-2`, 그 밖의 C++ 예외는 상태 `-3`이며 `*result`는 NULL, 할당한 것은 해제된다. 상태를 돌려주지 않는 함수는 BR-7의 안전한 값을 돌려준다.
- BR-9: 오류 문자열은 UTF-8, NUL 종료이며 결과 개체를 해제할 때까지 유효하다. 형식은 FR-RULE-16의 `<위치>: <이유>`를 따른다.
- BR-10: 내보낸 함수는 바꿀 수 있는 전역 상태를 두지 않는다(같은 DLL을 에이전트·LSASS·RPC 프로세스가 함께 씀).

### 3.2 C# 래퍼 (에이전트)

- BR-11: 에이전트는 `purplex-rules.dll`을 **자기 실행 파일 폴더에서만** 찾는다(PATH·System32·현재 폴더를 찾지 않음, DLL 심기 방지). 없거나 불러올 수 없으면 4.4절 `purplex-rules.dll을 불러올 수 없습니다: <경로> (<이유>)` 오류다.
- BR-12: 에이전트는 처음 쓸 때 ABI 버전을 확인하고, `1`이 아니면 `purplex-rules.dll ABI 버전이 맞지 않습니다 (기대 1, 실제 <N>)` 오류로 멈춘다. 여러 버전을 받아 주는 분기는 두지 않는다.
- BR-13: 래퍼는 판정(통과/거부)과 오류 문자열 목록을 돌려주며, DLL이 만든 UTF-8 문자열을 바꾸지 않고 그대로 옮긴다.
- BR-14: 상태가 0이 아니면 래퍼는 `규칙 해석 DLL 호출에 실패했습니다 (상태 <code>)` 오류를 낸다.
- BR-15: 래퍼는 결과 개체를 반드시 `purplex_rules_result_free`로 해제한다(DLL과 에이전트의 힙이 다르므로 다른 해제 함수를 쓰지 않음).

### 3.3 실행 형태와 `validate` 명령

- BR-16: 인수 해석(대소문자 구분):
  - 인수 없음 → 호스트 실행.
  - 모든 인수가 `--<키>=<값>` 형태 → 호스트 실행, 인수는 설정의 명령줄 계층이 된다.
  - 첫 인수 `-h` 또는 `--help` → 도움말(종료 코드 0).
  - 첫 인수 `validate` → 명령 실행. 뒤에 파일 경로가 정확히 하나 있어야 한다.
  - 그 밖(`Validate`, `bogus`, `--Agent:LogLevel Debug`처럼 `=` 없는 형태, 설정 인수와 명령을 섞은 형태) → 사용 오류 또는 알 수 없는 명령(종료 코드 2).
- BR-17: 도움말은 표준 출력 첫 줄이 `사용법:`으로 시작하고 `validate <파일>`을 포함한다. Phase 0에 없는 명령(`injection`, `filters`, `offsets`, `status`)은 적지 않는다.
- BR-18: 첫 인수가 `-`로 시작하지 않고 `validate`도 아니면 표준 오류에 `알 수 없는 명령입니다: <첫 인수>`와 도움말을 쓰고 종료 코드 2로 끝난다.
- BR-19: `validate`의 출력과 종료 코드(4.4절 표)는 운영자 계약이다. `<파일>`은 받은 그대로 적는다.
- BR-20: 명령 실행은 설정 파일을 읽지 않고 로그 파일을 만들지 않는다. 출력은 표준 출력·오류(UTF-8)뿐이다(관리자 아닌 운영자도 실행할 수 있게).

### 3.4 설정

- BR-21: 설정 출처와 순서(뒤가 앞을 덮음): `appsettings.json` → `appsettings.<프로필>.json` → `appsettings.override.json` → 환경 변수(접두어 `PURPLEX_`, 예 `PURPLEX_Agent__LogLevel`) → 명령줄(`--Agent:LogLevel=Debug`). 파일은 모두 `<ProgramFiles>`(실행 파일 폴더)에서 읽으며 없으면 그 계층을 건너뛴다. 파일이 있으면 파일 속성(숨김·시스템)과 관계없이 읽는다.
- BR-22: 위 다섯 출처 밖의 설정은 읽지 않는다(`DOTNET_ENVIRONMENT`/`ASPNETCORE_ENVIRONMENT` 기반 `appsettings.<환경>.json`, 사용자 비밀, 접두어 없는 환경 변수).
- BR-23: 프로필은 환경 변수 `PURPLEX_PROFILE`로 정하며 없거나 빈 값이면 `Local`이다. `Local`/`Dev`/`Production`을 대소문자 구분 없이 받고 정규 이름으로 바꾼다. 그 밖의 값은 설정 오류다.
- BR-24: 키 10개의 기본값은 4.3절 표다. 기본값의 정본은 코드 한 곳이고, 배포하는 `appsettings.json`은 `Agent` 구역만 두고 값을 넣지 않는다. 프로필 파일은 `Agent:MetricsPort`만 담는다(Local·Dev 9101, Production 0).
- BR-25: 배포하는 `appsettings*.json`에는 URL(`://`)과 인증서·키 파일 이름(`.crt`, `.key`, `.pfx`, `.pem`)이 없다(FR-CONFIG-03).
- BR-26: 값이 잘못되면(4.3절 "허용") 설정 오류다. 메시지는 `설정 오류: Agent:<키> 값 '<값>'이(가) 올바르지 않습니다 (허용: <허용>)`, 프로필이면 `설정 오류: PURPLEX_PROFILE 값 '<값>'이(가) 올바르지 않습니다 (허용: Local, Dev, Production)`.
- BR-27: 호스트 실행에서 설정 오류가 나면 시작하지 않고 종료 코드 1로 끝난다. 메시지는 `LogPath`가 유효하면 그 로그 파일에 `ERR` 수준으로, 아니면 표준 오류에만 쓴다. 확인 질문 Q7.
- BR-28: `Agent` 구역의 모르는 키는 무시하고 `알 수 없는 설정 키를 무시합니다: Agent:<키>` 경고를 남긴다. 이 경고에는 값을 적지 않는다.
- BR-29: `AgentId`가 `auto`(대소문자 무관)면 컴퓨터 이름을 쓴다.
- BR-30: 경로 키는 절대 경로여야 한다. 기본값은 `<ProgramData>`·`<ProgramFiles>`를 실제 경로로 바꾼 값이다.

### 3.5 로그와 호스트 실행

- BR-31: 호스트 실행은 `LogPath`(기본 `<ProgramData>\logs\agent-.log`)를 날짜별 파일 `agent-YYYYMMDD.log`로 쓴다. 폴더가 없으면 만든다.
- BR-32: 로그 한 줄 형식은 `yyyy-MM-dd HH:mm:ss.fff zzz [LVL] 메시지`이고 `LVL`은 `DBG`/`INF`/`WRN`/`ERR`이다.
- BR-33: `LogLevel`보다 낮은 수준의 줄은 범주와 관계없이 쓰지 않는다. 프레임워크 범주의 최소 수준은 `LogLevel`과 `Warning` 중 높은 쪽이다(`Debug`·`Information`·`Warning`이면 `Warning`, `Error`면 `Error`).
- BR-33a: 호스트 실행에서 프레임워크 범주의 로그도 BR-33을 통과하면 에이전트 로그 파일(BR-31)에 BR-32 형식으로 쓴다. 그 줄의 메시지는 프레임워크가 만든 문구 그대로다(BR-38은 에이전트가 만든 문구에 적용).
- BR-34: 시작하면 `INF` `에이전트를 시작합니다 (에이전트 ID <AgentId>, 프로필 <프로필>, 보호 모드 <ProtectionMode>)`, 정상 종료(서비스 중지·Ctrl+C) 때 `INF` `에이전트를 멈춥니다`를 쓰고 종료 코드 0으로 끝난다.
- BR-35: 에이전트는 설정 전체를 로그에 덤프하지 않는다. 로그에 값을 적는 설정은 BR-34의 세 가지와 BR-26의 잘못된 값(4.3절 키에 한함)뿐이다(FR-LOG-05).
- BR-36: 로그 파일을 열 수 없으면 호스트는 계속 돌고, 표준 오류에 `로그 파일을 열 수 없습니다: <LogPath> (<이유>)`를 한 번 쓴다. 확인 질문 Q7.
- BR-37: Phase 0 호스트 실행은 주입, 공유 메모리, 파이프, 네트워크 수신 포트, 규칙 파일 읽기·쓰기를 하지 않는다. `purplex-rules.dll`도 부르지 않는다.
- BR-38: 사람이 읽는 출력·로그 문구는 한국어다(FR-LOG-04).

### 3.6 빌드 스크립트 (`install/build.ps1`)

- BR-39: 스크립트는 아래 8단계를 이 순서로 실행하고, 각 단계 시작에 `[n/8] <단계 이름>`을 쓴다.

  | n | 단계 이름 | Phase 0 동작 |
  | --- | --- | --- |
  | 1 | `purplex-rules 빌드` | CMake preset `msvc-x64` 구성 + `release` 빌드, 타깃 `purplex-rules` |
  | 2 | `purplex-ldap 빌드` | 타깃 `purplex-ldap` |
  | 3 | `purplex-rpc 빌드` | 타깃 `purplex-rpc` |
  | 4 | `에이전트 게시` | `Purplex.Agent.Service` Release, `win-x64` 게시(형태는 Q9) |
  | 5 | `설치 파일 모으기` | `install/publish/`를 비우고 4.6절 파일을 모은 뒤 정적 CRT 검사(BR-41) |
  | 6 | `코드 서명` | 건너뜀 |
  | 7 | `MSI 생성` | 이전 MSI 제거 → WiX 프로젝트 빌드 → 새 MSI 존재 확인(INS-001 BR-8~BR-12) |
  | 8 | `MSI 서명` | 건너뜀 |

- BR-40: 건너뛰는 단계는 경고 `[n/8] <단계 이름>: 건너뜀 (Phase 8에서 구현)`을 쓴다. 모두 끝나면 `빌드 완료: install/bin/Release/PurplexAgent-<버전>.msi (건너뛴 단계 2개)`를 쓰고 종료 코드 0으로 끝난다.
- BR-41: 5단계는 모은 네이티브 DLL 3개 중 하나라도 VC++ 런타임 DLL(`vcruntime140*.dll`, `msvcp140*.dll`, `ucrtbase*.dll`, `api-ms-win-crt-*.dll`, 대소문자 무관)을 가져오면 실패한다. 메시지는 `정적 CRT 검사 실패: <파일>이(가) <가져오는 DLL>을(를) 가져옵니다`(NFR-05, FR-INSTALL-02).
- BR-42: 한 단계가 실패하면 `단계 실패: <단계 이름> (종료 코드 <N>)`를 쓰고 뒤 단계를 실행하지 않으며 종료 코드 1로 끝난다.
- BR-43: `-DryRun`이면 명령을 실행하지 않고, BR-39·BR-40의 단계 줄만 같은 순서로 쓰고 종료 코드 0으로 끝난다.
- BR-44: Phase 0 스크립트는 서명 인수를 받지 않는다(서명은 Phase 8에서 FR-INSTALL-11대로 추가).

### 3.7 네이티브 모듈 골격

- BR-45: `purplex-ldap.dll`·`purplex-rpc.dll`은 Phase 0에서 내보내는 함수, `DllMain` 로직, 스레드가 없는 빈 x64 DLL이다. CMake 타깃은 `purplex-rules`·`purplex-hostkit`에 의존을 선언해 빌드 순서를 고정한다.
- BR-46: CMake는 네이티브 DLL과 테스트 exe를 `build/msvc-x64/bin/<구성>/`(예 `build/msvc-x64/bin/Release/`)에 둔다. C# 테스트·Service 프로젝트와 빌드 스크립트는 이 폴더에서 `purplex-rules.dll`을 가져간다.
- BR-47: fixture 리더(C++ `purplex-hostkit/core/contract_samples.h`, C# Core.Tests)는 실행 위치에서 위로 올라가며 `contracts/`를 찾고, 읽은 내용의 CRLF를 LF로 바꾸고 끝의 줄바꿈을 지운다(`contracts/README.md`). 찾지 못하면 `contracts/ 폴더를 찾지 못했습니다 (시작: <폴더>)`로 테스트를 실패시킨다.

## 4. 경계 계약

| 계약 | 쓰는 쪽 | 읽는 쪽 | 변경 |
| --- | --- | --- | --- |
| `purplex-rules.dll` C ABI (4.1절) | `purplex-rules/core/purplex_rules.h`(공개 C 헤더) + 같은 폴더의 내보내기 구현 | 에이전트 `purplex-agent/src/Purplex.Agent.Infrastructure/`의 `*NativeMethods.cs`와 래퍼. Phase 2·3부터 `purplex-ldap/host`·`purplex-rpc/host`(가져오기 라이브러리 링크) | 신설 |
| 규칙 문서 fixture (4.2절) | `contracts/rules/ldap-empty.json`, `contracts/rules/rpc-empty.json` | `purplex-rules-tests`(ABI로 검증), `Purplex.Agent.Core.Tests`(래퍼로 검증) | 신설 |
| 설정 키·프로필·환경 변수 (4.3절) | 운영자, Phase 8 설치 프로그램(`appsettings.override.json`, 시스템 환경 변수 `PURPLEX_PROFILE`) | `Purplex.Agent.Service`의 `Bootstrap/`(계층 조립) → `Purplex.Agent.Core`(모델·기본값·검증) | 신설 |
| 명령줄 출력·종료 코드 (4.4절) | `Purplex.Agent.Service` | 운영자, 운영 스크립트 | 신설 |
| 로그 파일 이름·줄 형식 (4.5절) | `Purplex.Agent.Service`(Serilog) | 운영자, Phase 7 로그 정리 | 신설 |
| 네이티브 출력 폴더 `build/msvc-x64/bin/<구성>/` | 루트 `CMakeLists.txt` | C# csproj(테스트·Service의 DLL 복사), `install/build.ps1` | 신설 |
| 설치 파일 모음 `install/publish/` (4.6절) | `install/build.ps1` | `install/PurplexAgent.wxs`(INS-001) | 신설 |
| fixture 리더 규칙 (BR-47) | `purplex-hostkit/core/contract_samples.h`, Core.Tests의 C# fixture 리더 | 모든 계약 테스트 | 신설 |

공유 메모리, 이벤트 파이프 NDJSON, `config_updated`/`config_rejected`, `injection` 출력, DLL 빼기 신호는 이 스펙에서 바꾸지 않습니다(범위 밖).

### 4.1 `purplex-rules.dll` C ABI (Phase 1이 이어 씀) — 승인 지점

결정 요약 (각 항목에서 권장안을 택함):

| 결정 | 대안 A | 대안 B | 권장 | 이유 |
| --- | --- | --- | --- | --- |
| 결과 메모리 소유권 | **DLL이 결과 개체 할당, 호출자는 `purplex_rules_result_free`로만 해제** | 호출자 버퍼 + "필요 크기" 두 번 호출 | A | 정적 CRT라 DLL과 각 호출자의 힙이 서로 다릅니다. 해제 함수를 DLL에 두면 힙이 섞이지 않습니다. 오류 목록·Phase 1의 정규화 JSON(최대 1MB 이상)처럼 길이가 변하는 결과를 한 번 호출로 받고, C#은 `SafeHandle` 하나로 감쌉니다. B는 오류 여러 개·두 번 호출 사이 경합이 번거롭습니다 |
| 오류 표현 | **상태 코드(호출 실패) + 결과 개체 안 판정·오류 문자열(문서 거부)** | 결과 전체를 JSON 문자열 하나로 반환 | A | B는 C#·C++ 양쪽에 결과 파서를 하나 더 만들고 새 계약 형식이 생깁니다. LSASS 쪽(Phase 2)은 거부 사유 문자열 하나만 필요해 조회 함수가 더 가볍습니다 |
| 입력 전달 | **입력 구조체 포인터 하나** | 인수 4개 | A | 구조 제한 R2(파라미터 3개). 구조체 배치가 ABI의 일부가 됩니다 |
| ABI 버전 | **`purplex_rules_abi_version()` = 1, 에이전트는 같음만 확인** | 없음 | A | 설치 폴더에 다른 빌드의 DLL이 남은 경우를 바로 드러냅니다. 여러 버전 호환 분기는 두지 않습니다(`cross-boundary-contracts` "하지 않는 것") |

헤더(C, `extern "C"`, 경로 `purplex-rules/core/purplex_rules.h` 제안):

```c
#include <stddef.h>
#include <stdint.h>

/* 상태 코드 (int32_t) */
#define PURPLEX_RULES_OK                0
#define PURPLEX_RULES_INVALID_ARGUMENT -1
#define PURPLEX_RULES_OUT_OF_MEMORY    -2
#define PURPLEX_RULES_INTERNAL_ERROR   -3

/* 기대 kind (int32_t). 0 = 문서가 적은 kind를 그대로 받음(validate 명령용) */
#define PURPLEX_RULES_KIND_ANY                       0
#define PURPLEX_RULES_KIND_LDAP_RULE_SET             1
#define PURPLEX_RULES_KIND_RPC_RULE_SET              2
#define PURPLEX_RULES_KIND_RPC_PLATFORM_FILTER_SET   3

/* 판정 (int32_t) */
#define PURPLEX_RULES_VERDICT_REJECTED 0
#define PURPLEX_RULES_VERDICT_ACCEPTED 1

typedef struct PurplexRulesInput {
    const uint8_t* bytes;   /* UTF-8 문서. NUL 종료 불필요 */
    size_t length;          /* 바이트 수 */
    int32_t expected_kind;  /* PURPLEX_RULES_KIND_* */
} PurplexRulesInput;        /* x64: 24바이트(끝 4바이트 채움) */

typedef struct PurplexRulesResult PurplexRulesResult;   /* 불투명 */

uint32_t    PURPLEX_RULES_CALL purplex_rules_abi_version(void);
int32_t     PURPLEX_RULES_CALL purplex_rules_validate(const PurplexRulesInput* input, PurplexRulesResult** result);
int32_t     PURPLEX_RULES_CALL purplex_rules_result_verdict(const PurplexRulesResult* result);
size_t      PURPLEX_RULES_CALL purplex_rules_result_error_count(const PurplexRulesResult* result);
const char* PURPLEX_RULES_CALL purplex_rules_result_error(const PurplexRulesResult* result, size_t index);
void        PURPLEX_RULES_CALL purplex_rules_result_free(PurplexRulesResult* result);
```

ABI 규칙:

- **호출 규약**: `extern "C"`, `__cdecl`(`PURPLEX_RULES_CALL`, x64에서는 규약이 하나지만 의도를 적음). 내보내기는 `PURPLEX_RULES_API`(빌드 시 `__declspec(dllexport)`, 링크하는 쪽 `dllimport`). C#은 `CallingConvention.Cdecl`이고 포인터·정수만 주고받습니다(`bool`·문자열 마샬링 없음, 문자열은 C#이 UTF-8 바이트를 직접 읽음).
- **인코딩**: 입력·출력 모두 UTF-8. 출력 문자열은 NUL 종료. BOM 처리는 Phase 1(FR-RULE-12).
- **수명**: 오류 문자열 포인터는 같은 결과 개체를 해제할 때까지 유효합니다. 해제 뒤 접근은 정의하지 않습니다.
- **예외**: 모든 내보낸 함수는 본문 전체를 C++ 예외 울타리로 감쌉니다(BR-8). SEH(접근 위반 등)는 잡지 않습니다(`/EHsc`). 확인 질문 Q10·승인 지점.
- **할당 위치**: LSASS·RPC 프로세스 안에서는 규칙 수신 스레드에서만 부릅니다(hook 경로에서 부르지 않음, FR-RULE-28). Phase 0에는 이런 호출자가 없습니다.
- **스레드**: 전역 가변 상태가 없으므로 서로 다른 결과 개체는 서로 다른 스레드에서 써도 됩니다. 한 결과 개체를 동시에 해제·조회하지 않는 것은 호출자 책임입니다.
- **Phase 1 예고(이 스펙에서 확정하지 않음)**: 같은 결과 개체에 경고 목록, 정규화 JSON(`const uint8_t*` + 길이), 요약(kind·`metadata.version`·규칙 수) 조회 함수를 **추가**합니다. 기존 함수의 시그니처와 의미는 바꾸지 않고, 바꿔야 하면 ABI 버전을 올리고 세 쪽을 한 변경에서 고칩니다.

### 4.2 규칙 문서 fixture (`contracts/rules/`)

UTF-8(BOM 없음), 줄 끝 LF, 마지막 줄바꿈 하나. `contracts/rules/README.md`에 설명을 둡니다.

`ldap-empty.json`:

```json
{
  "apiVersion": "purplex/v1",
  "kind": "LdapRuleSet",
  "rules": []
}
```

`rpc-empty.json`: 위와 같고 `"kind": "RpcRuleSet"`. (FR-INSTALL-04가 설치 때 만드는 빈 규칙 파일과 같은 모양입니다. Phase 1에서 정규화 결과 fixture가 따로 생기며, 이 두 파일은 입력 예시로 남습니다.)

### 4.3 설정 키 (Phase 0, `Agent` 구역)

| 키 | 기본값 | 허용 (BR-26 메시지의 `<허용>`) | Phase 0에서 쓰는 곳 |
| --- | --- | --- | --- |
| `AgentId` | `auto` → 컴퓨터 이름 | `auto 또는 비어 있지 않은 이름` | 시작 로그 |
| `ProtectionMode` | `Both` | `Ldap, Rpc, Both` (대소문자 무관) | 시작 로그 |
| `LdapRulesPath` | `<ProgramData>\rules\ldap-rules.json` | `절대 경로` | 읽고 검증만 |
| `RpcRulesPath` | `<ProgramData>\rules\rpc-rules.json` | `절대 경로` | 읽고 검증만 |
| `RpcPlatformFiltersPath` | `<ProgramData>\rules\rpc-platform-filters.json` | `절대 경로` | 읽고 검증만 |
| `LdapHookDllPath` | `<ProgramFiles>\purplex-ldap.dll` | `절대 경로` | 읽고 검증만 |
| `RpcHookDllPath` | `<ProgramFiles>\purplex-rpc.dll` | `절대 경로` | 읽고 검증만 |
| `LogLevel` | `Information` | `Debug, Information, Warning, Error` (대소문자 무관) | 로그 수준 |
| `LogPath` | `<ProgramData>\logs\agent-.log` | `절대 경로` | 로그 파일 |
| `MetricsPort` | `9101` (프로필 Production은 `0`) | `0~65535` | 읽고 검증만(포트는 열지 않음) |

- 프로필 환경 변수: `PURPLEX_PROFILE` (`Local` 기본 / `Dev` / `Production`).
- 환경 변수 계층 접두어: `PURPLEX_` (확인 질문 Q8). 예 `PURPLEX_Agent__MetricsPort=0`.
- 이 표는 구현 PR에서 `docs/operations.md` 설정 표로 옮기고 기본값 테스트와 함께 유지합니다(FR-CONFIG-04).

### 4.4 명령줄 출력과 종료 코드

| 상황 | 출력 | 종료 코드 |
| --- | --- | --- |
| `validate` 통과 | 표준 출력 `통과: <파일>` | 0 |
| `validate` 거부 | 표준 출력 `거부: <파일>` 다음에 오류마다 `  - <오류>`(공백 2칸, `-`, 공백) | 1 |
| 파일 인수 없음·여분 인수 | 표준 오류 `사용법: purplex-agent validate <파일>` | 2 |
| 파일을 읽을 수 없음 | 표준 오류 `파일을 읽을 수 없습니다: <파일> (<이유>)` | 2 |
| 알 수 없는 명령 | 표준 오류 `알 수 없는 명령입니다: <첫 인수>` + 도움말 | 2 |
| 호스트 실행 인수 형식 오류(BR-16) | 표준 오류 도움말 | 2 |
| 도움말 | 표준 출력 `사용법:`으로 시작, `validate <파일>` 포함 | 0 |
| `purplex-rules.dll` 없음·못 불러옴 | 표준 오류 `purplex-rules.dll을 불러올 수 없습니다: <경로> (<이유>)` | 3 |
| ABI 버전 불일치 | 표준 오류 `purplex-rules.dll ABI 버전이 맞지 않습니다 (기대 1, 실제 <N>)` | 3 |
| DLL 호출 상태 ≠ 0 | 표준 오류 `규칙 해석 DLL 호출에 실패했습니다 (상태 <code>)` | 3 |
| 호스트 정상 종료 | (로그) | 0 |
| 호스트 설정 오류 | (로그 또는 표준 오류, BR-27) | 1 |

### 4.5 로그

- 파일: `LogPath`의 `agent-.log` → `agent-YYYYMMDD.log`(현지 날짜, 하루 단위로 새 파일).
- 줄: `2026-11-03 09:00:00.123 +09:00 [INF] 에이전트를 시작합니다 (에이전트 ID DC01, 프로필 Local, 보호 모드 Both)`.
- 예외가 있으면 다음 줄부터 예외 문자열. 토큰·개인키·이벤트 내용·모르는 설정 키의 값은 어떤 수준에서도 쓰지 않습니다.
- 프레임워크 범주의 줄도 같은 파일·같은 형식이며 수준은 BR-33, 문구는 BR-33a를 따릅니다.

### 4.6 `install/publish/` 구성 (Phase 0)

`purplex-agent.exe`, `appsettings.json`, `appsettings.Local.json`, `appsettings.Dev.json`, `appsettings.Production.json`, `purplex-rules.dll`, `purplex-ldap.dll`, `purplex-rpc.dll`. `purplex-rules.dll`은 단일 파일 안에 묶지 않고 `purplex-agent.exe` 옆의 별도 파일입니다(두 hook DLL이 같은 파일을 씀). 테스트 exe와 VC++ 런타임 DLL은 없습니다. `symsrv.dll`은 Phase 2에서 더합니다.

## 5. 비기능·안전

- **LSASS 안 DLL**: `purplex-rules.dll`은 Phase 2부터 LSASS에 로드됩니다. 그래서 Phase 0부터 내보낸 함수에서 예외가 나가지 않고(BR-8), 전역 가변 상태가 없으며(BR-10), DLL 힙과 호출자 힙을 섞지 않습니다(BR-15). CRT는 정적 링크이고 빌드 스크립트가 검사합니다(BR-41).
- **fail 방향**: Phase 0에는 규칙을 적용하는 경로가 없으므로 fail-open/closed 동작을 새로 정하거나 바꾸지 않습니다. 다만 결과 개체가 없을 때의 판정 조회는 "거부"(BR-7)로 정해 Phase 1 이후 호출자가 실수로 통과로 읽지 않게 합니다.
- **BR-6의 위험**: Phase 0 `validate`는 크기만 보고 나머지를 통과시킵니다. Phase 0 빌드는 배포하지 않고, 규칙을 적용하는 경로도 없으므로 보호가 넓어지는 일은 없습니다. Phase 1 스펙이 반드시 대체합니다.
- **DLL 심기**: 에이전트는 `purplex-rules.dll`을 실행 파일 폴더에서만 찾습니다(BR-11).
- **비밀**: Phase 0은 포털 토큰을 읽지 않습니다. 설정 덤프를 하지 않고(BR-35), 모르는 키는 이름만 경고합니다(BR-28).
- **개발 PC**: 자동 테스트는 호스트를 프로세스 안에서(임시 폴더, 대체한 환경 변수) 시작·종료하며 서비스 등록·`purplex-agent.exe` 호스트 실행을 하지 않습니다. 서비스 등록은 테스트 VM에서 사람이 합니다(S-30).
- **테스트 격리**: 설정 계층의 환경 변수·실행 파일 폴더·컴퓨터 이름은 테스트에서 프로세스 전역 상태를 바꾸지 않고 대체할 수 있어야 합니다(병렬 테스트).
- **성능**: Phase 0 한도 없음. 1MB+1바이트 입력 검증이 테스트에서 1초 안에 끝나야 합니다(크기 검사는 내용을 읽지 않음).

## 6. 수락 기준

purplex-rules ABI (네이티브)

- AC-1: `purplex_rules_abi_version()`이 1을 돌려준다 → S-01
- AC-2: `contracts/rules/ldap-empty.json`·`rpc-empty.json`을 네이티브 ABI와 C# 래퍼로 각각 검증하면 둘 다 통과, 오류 0개다 → S-02
- AC-3: 길이 0 문서는 상태 0, 거부, 오류 `offset 0: 문서가 비어 있습니다` 하나이고, C# 래퍼가 같은 한국어 문자열을 바이트 그대로 받는다 → S-03, S-04
- AC-4: 1,048,577바이트 문서는 거부되고 오류가 `offset 1048576: 문서 크기가 상한 1048576바이트를 넘었습니다 (1048577바이트)` 하나다. 1,048,576바이트 문서에는 이 오류가 없다 → S-05
- AC-5: BR-2의 잘못된 호출 인수는 모두 상태 -1이고 `*result`가 NULL이다 → S-06
- AC-6: NULL 결과 개체·범위 밖 번호에 조회 함수가 거부/0/NULL을 돌려주고 `free(NULL)`이 안전하다 → S-07
- AC-7: 내보내기 울타리가 `std::bad_alloc`을 -2로, 그 밖의 C++ 예외를 -3으로 바꾸고 예외가 밖으로 나가지 않는다 → S-08

C# 래퍼

- AC-8: C#이 P/Invoke로 ABI 버전 1을 얻고, 다른 값이면 BR-12 메시지를 낸다 → S-09, S-10
- AC-9: 상태 -1/-2/-3이 BR-14 메시지로 바뀌고, 실제 DLL이 돌려준 실패 상태는 문서 거부가 아니라 이 오류가 된다 → S-11, S-37
- AC-10: 실행 파일 폴더에 `purplex-rules.dll`이 없으면 `validate`가 종료 코드 3과 4.4절 `purplex-rules.dll을 불러올 수 없습니다` 메시지를 내고, PATH·현재 폴더의 DLL을 쓰지 않는다 → S-12

실행 형태와 명령

- AC-11: 인수가 BR-16 표대로 호스트/도움말/validate/사용 오류/알 수 없는 명령으로 해석된다 → S-13
- AC-12: 빈 규칙 fixture를 `validate`하면 종료 코드 0, 출력 `통과: <파일>`이고 로그 파일이 생기지 않는다 → S-14
- AC-13: 빈 파일을 `validate`하면 종료 코드 1, `거부:` 줄과 오류 줄이 나온다 → S-15
- AC-14: 파일 인수 없음·여분 인수·없는 파일은 종료 코드 2와 4.4절 메시지다 → S-16
- AC-15: 도움말은 종료 코드 0이고 `validate <파일>`을 담으며, 알 수 없는 명령은 종료 코드 2다 → S-17

설정

- AC-16: 아무 설정도 없을 때 10개 키가 4.3절 기본값이다 → S-18
- AC-17: 다섯 계층이 BR-21 순서로 덮고, 위 파일 계층의 빈 값·null도 아래 계층 값을 덮는다 → S-19, S-39
- AC-18: `appsettings.Development.json`·접두어 없는 환경 변수 같은 다른 출처는 반영되지 않는다 → S-20
- AC-19: 프로필이 `MetricsPort`를 Local·Dev 9101, Production 0으로 정하고, 대소문자를 가리지 않으며, 모르는 프로필은 설정 오류다 → S-21
- AC-20: 잘못된 값은 BR-26 메시지의 설정 오류이고, 호스트 실행은 종료 코드 1로 끝나며 로그에 `ERR` 줄을 남긴다 → S-22, S-23, S-39
- AC-21: 모르는 키는 이름만 담은 경고를 남기고 값은 로그·표준 출력·오류 어디에도 없다 → S-24
- AC-22: 배포하는 `appsettings*.json`에 URL·인증서 파일 이름이 없고, 프로필 파일의 키는 `Agent:MetricsPort` 하나다 → S-25
- AC-23: `AgentId`가 `auto`/`AUTO`면 컴퓨터 이름, 그 밖의 값이면 그 값이다 → S-26
- AC-33: 있는 설정 파일을 읽거나 해석할 수 없으면(깨진 JSON, 읽기 거부) 설정 오류 `설정 오류: 설정 파일을 읽을 수 없습니다: <전체 경로>` 하나이고 메시지에 파일 내용이 없다 → S-38

로그와 호스트

- AC-24: 호스트를 시작·종료하면 `agent-YYYYMMDD.log`에 BR-32 형식의 시작·종료 줄이 생기고 종료 코드 0이다 → S-27
- AC-25: `LogLevel=Warning`이면 `INF`·`DBG` 줄이 파일에 없고, `LogLevel=Error`이면 프레임워크 범주의 `WRN` 줄도 파일에 없다(BR-33) → S-28, S-41
- AC-26: 로그 파일을 열 수 없어도 호스트는 시작·종료하고 종료 코드 0이며 표준 오류에 BR-36 메시지가 한 번 나온다 → S-29
- AC-27: 테스트 VM에서 서비스로 등록·시작·중지하면 `C:\ProgramData\PurpleXAgent\logs\`에 시작·종료 줄이 생기고, 실행 파일 폴더의 override 설정(`AgentId`)이 반영되며, 수신 포트를 열지 않는다 → S-30
- AC-34: 프레임워크 범주의 Warning 미만 줄은 `LogLevel=Debug`에서도 파일에 없고, 프레임워크 범주의 Error 줄은 에이전트 로그 파일에 BR-32 형식으로 남는다(BR-33a) → S-40, S-42

fixture 리더

- AC-28: C++·C# fixture 리더가 CRLF·끝 줄바꿈을 같은 방식으로 정리하고, `contracts/`가 없으면 BR-47 메시지로 실패한다 → S-31, S-32

빌드 스크립트

- AC-29: `-DryRun`이 8단계 줄을 BR-39 순서로, 6·8단계는 건너뜀 경고로, 7단계는 다른 단계와 같은 줄로 쓰고 종료 코드 0이다 → S-33
- AC-30: 한 단계가 실패하면 뒤 단계를 실행하지 않고 종료 코드 1과 `단계 실패:` 줄을 낸다 → S-34
- AC-31: 정적 CRT 검사가 BR-41의 DLL 이름을 대소문자 무관하게 잡고 그 밖의 시스템 DLL은 통과시킨다 → S-35
- AC-32: 깨끗한 작업 트리에서 실제로 실행하면 종료 코드 0이고, `install/publish/`가 4.6절 구성이며, 네이티브 DLL 3개가 VC++ 런타임을 가져오지 않고, `purplex-ldap.dll`·`purplex-rpc.dll`의 내보내기가 0개다 → S-36

## 7. 영향 경계와 담당

| 경계 | 담당 | 테스트 프로젝트 |
| --- | --- | --- |
| `purplex-rules/core`(ABI 헤더·내보내기·크기 검사·예외 울타리), `purplex-rules/CMakeLists.txt` | native-engineer | `purplex-rules-tests` |
| `purplex-hostkit/core`(`contract_samples.h`, 네이티브 테스트 표기 헤더 — Q2), CMake INTERFACE 타깃 | native-engineer | `purplex-hostkit-tests` |
| `purplex-ldap/host`, `purplex-rpc/host`(빈 DLL), 각 `CMakeLists.txt` | native-engineer | 자동 테스트 없음 → 빌드(게이트 `build`) + S-36 |
| 루트 `CMakeLists.txt`(출력 폴더 BR-46) | native-engineer | 모든 ctest 대상 |
| `purplex-agent/src/Purplex.Agent.Core`(설정 모델·기본값·검증, 인수 해석, 규칙 검증 포트와 결과 모델, 상태→메시지) | core-engineer | `Purplex.Agent.Core.Tests` + Architecture |
| `purplex-agent/src/Purplex.Agent.Infrastructure`(P/Invoke 선언 `*NativeMethods.cs`, 래퍼, DLL 폴더 고정) | adapter-engineer | `Purplex.Agent.Core.Tests` + Architecture |
| `purplex-agent/src/Purplex.Agent.Service`(exe `purplex-agent`, `Bootstrap/`, 호스트·명령 실행, `appsettings*.json`, 로그 수준·프레임워크 범주 연결 BR-33·BR-33a) | adapter-engineer | `Purplex.Agent.Service.Tests` + Architecture |
| `contracts/rules/`(fixture 2개 + README), 양쪽 테스트 | test-engineer | `purplex-rules-tests` + `Purplex.Agent.Core.Tests` |
| `install/build.ps1` | adapter-engineer | `tools/tests/Test-InstallBuild.ps1`(PowerShell) + S-36 |
| 하네스 후속(아래) | 메인 세션(사람 승인) | 각 도구의 `tools/tests/Test-*.ps1`, `tools/fault-injection.ps1` |

C# 프로젝트 분할 제안 (`purplex-agent/AGENTS.md` 의존 방향 준수):

```text
purplex-agent/
  src/Purplex.Agent.Core/            NuGet 런타임 패키지 없음. 다른 agent 프로젝트 참조 없음
  src/Purplex.Agent.Infrastructure/  → Core
  src/Purplex.Agent.Service/         → Core, Infrastructure. AssemblyName purplex-agent (.vscode/launch.json과 일치)
  tests/Purplex.Agent.Core.Tests/    → Core, Infrastructure (Infrastructure 테스트도 여기, Tests 표)
  tests/Purplex.Agent.Service.Tests/ → Service
  tests/Purplex.Agent.Architecture.Tests/  (Q11, 메인 세션)
```

- Communication·Injection 프로젝트는 만들지 않습니다(쓸 코드가 없음). 게이트는 없는 테스트 프로젝트를 건너뜁니다.
- 래퍼가 쓰는 DLL: Core.Tests·Service csproj가 `build/msvc-x64/bin/Release/purplex-rules.dll`을 출력 폴더로 복사합니다. 없으면 DLL이 필요한 테스트는 4.4절 `purplex-rules.dll을 불러올 수 없습니다` 메시지로 실패합니다(건너뛰지 않음).
- `PURPLEX_TEST`/`check_that`가 아직 어디에도 정의되어 있지 않으므로 Phase 0에서 처음 만듭니다(Q2).

하네스 후속 (이 스펙 범위 밖, 메인 세션이 같은 PR에서 처리하길 권장 — 승인 지점 5):

1. `tools/run-gates.ps1`/`GateRunner.ps1`: Core.Tests·Service.Tests를 돌리기 전에 CMake 타깃 `purplex-rules`를 먼저 빌드합니다(지금은 C# 테스트가 네이티브 빌드보다 먼저 돌아 깨끗한 트리에서 실패).
2. `tools/gates/AffectedTargets.ps1`: `install/*.ps1` → `tools/tests/Test-InstallBuild.ps1`, `purplex-hostkit` → `purplex-rules-tests` 추가(rules 테스트가 hostkit 테스트 헤더를 include하므로).
3. `.gitignore`: `*.local.json` 규칙이 Windows(대소문자 무시)에서 `appsettings.Local.json`을 무시합니다. `!purplex-agent/src/Purplex.Agent.Service/appsettings.Local.json` 예외가 필요합니다.
4. `docs/e2e-test-scenario.md`: S-12·S-30·S-36 행 추가(스펙 승인 뒤, spec-trace가 요구).
5. 구현 PR에서 갱신할 정본: `docs/dev/build.md`(스크립트·출력 폴더), `docs/operations.md`(4.3·4.4절 표), 새 `docs/dev/rules-abi.md`(4.1절, ABI 정본), PRD 7장 "규칙 해석 DLL" 행(함수 목록).

## 8. 승인 지점

1. **스펙 승인**(이 문서와 `scenarios.md`). 승인 전 테스트·구현 착수 금지.
2. **새 NuGet 런타임 패키지** (`Directory.Packages.props`, 버전은 승인 시 최신 패치로 확인):

   | 패키지 | 버전(제안) | 쓰는 프로젝트 | 이유 |
   | --- | --- | --- | --- |
   | `Microsoft.Extensions.Hosting` | 8.0.1 | Service | 일반 호스트, DI, 설정 계층(JSON·환경 변수·명령줄 공급자 포함), 수명 |
   | `Microsoft.Extensions.Hosting.WindowsServices` | 8.0.1 | Service | SCM 연동(서비스 시작·중지 신호). 콘솔에서는 아무 일도 하지 않음 |
   | `Serilog.Extensions.Hosting` | 8.0.0 | Service | Serilog를 호스트 로깅에 연결(PRD FR-LOG-01이 Serilog 지정). `Serilog` 본체는 전이 의존 |
   | `Serilog.Sinks.File` | 6.0.0 | Service | 날짜별 파일(`agent-.log` → `agent-YYYYMMDD.log`) |

   넣지 않는 것: `System.CommandLine`(프리뷰, 명령이 하나뿐이라 직접 해석), `Serilog.Settings.Configuration`(키 두 개만 직접 연결), 아키텍처 검사 라이브러리(리플렉션으로 충분), 목 라이브러리(규칙상 수작업 Fake). Core·Infrastructure는 런타임 패키지를 쓰지 않습니다.
3. **경계 계약 신설**: 4.1절 C ABI(시그니처·소유권·오류 표현·구조체 배치), 4.2절 fixture, 4.3절 설정 키·`PURPLEX_` 접두어, 4.4절 종료 코드·출력 문구, 4.5절 로그 형식.
4. **안전 방향**: 내보낸 함수가 C++ 예외만 잡고 SEH는 잡지 않는 것(Q10). LSASS 안에서의 장애 방향에 직결됩니다.
5. **하네스 변경**(7절 후속 1~3, Architecture.Tests 신설 Q11): 판정 기준을 완화하지는 않지만 게이트 동작을 바꾸므로 사람이 승인하고 `tools/fault-injection.ps1`로 확인합니다.
6. **게시 형태**(Q9): 자체 포함 여부가 MSI 크기·.NET 보안 패치 경로를 정합니다.
7. **서비스 등록 시험**(S-30): 개발 PC가 아니라 테스트 VM에서 사람이 실행합니다.
8. git commit / push / PR: 사용자 요청 때만.

## 9. 확인 필요 질문

각 질문에 권장 기본값을 적었습니다. 답이 없으면 권장안으로 진행하자고 제안합니다.

- **Q1. Phase 0 C 내보내기 범위와 결과 소유권** — 권장: 4.1절 함수 6개(버전, 검증, 판정·오류 수·오류 조회, 해제). 소유권은 DLL 할당 + 전용 해제 함수. Phase 0 판정은 빈 문서·1MB 상한만 거부하고 나머지는 통과(BR-6). 근거: 정적 CRT로 힙이 모듈마다 다름, 길이가 변하는 결과, R2. 대안 "빈 규칙 fixture와 바이트가 같은 문서만 통과"는 JSON 파서 없이 공백·키 순서에 민감해 Phase 1에서 버릴 코드라 권장하지 않습니다.
- **Q2. `purplex-hostkit`을 Phase 0에 만들지** — 권장: 만듦(헤더 전용 INTERFACE 타깃). 내용은 `contract_samples.h`(`contracts/README.md`가 이미 이 경로를 지정)와 네이티브 테스트 표기(`PURPLEX_TEST`/`check_that`/`PURPLEX_SKIP`) 헤더뿐, 공유 메모리 머리말·`fault_barrier`는 Phase 2. 근거: Phase 0의 `@contract`(S-02)에 네이티브 fixture 리더가 필요합니다.
- **Q3. `purplex-ldap`·`purplex-rpc`는 빈 DLL만** — 권장: 예. `host/`에 빈 DLL 타깃만 두고 `core/`·`tests/`·`DllMain` 로직·내보내기는 Phase 2·3. `purplex-rules`·`purplex-hostkit` 링크 의존만 선언(BR-45).
- **Q4. `install` 스크립트 범위** — 권장: BR-39의 8단계. 1~5단계 실제 실행, 6~8단계(서명·MSI·MSI 서명)는 "건너뜀 (Phase 8에서 구현)" 경고. 정적 CRT 검사는 5단계에 포함. 서명 인수는 Phase 8에서 추가.
- **Q5. CI** — 권장: Phase 0의 "CI"는 로컬 `tools/run-gates.ps1 -All` + `install/build.ps1`로 대신하고, 원격 CI 파일은 원격·플랫폼이 정해진 뒤 별도 HAR 스펙으로.
- **Q6. 설정 키 범위** — 권장: 4.3절 10개만(경로 5, 로그 2, `AgentId`, `ProtectionMode`, `MetricsPort`). 나머지 키는 그 키를 쓰는 Phase가 검증 규칙·기본값 테스트와 함께 추가합니다. 근거: 쓰지 않는 키의 검증 규칙을 지금 정하면 추측이 됩니다.
- **Q7. 설정·로그 실패 정책** — 권장: 잘못된 값·모르는 프로필 = 시작 실패(종료 코드 1, BR-27), 모르는 키 = 경고만(BR-28), 로그 파일 실패 = 계속 실행(BR-36). 근거: 잘못된 값을 추측해 바꾸면(예 `ProtectionMode` 오타를 `Both`로) 의도와 다른 주입이 일어날 수 있고, 로그 실패로 보호를 멈출 이유는 없습니다. 대안 "잘못된 `LogLevel`만 `Information`으로 대체"는 규칙이 둘로 갈려 권장하지 않습니다.
- **Q8. 환경 변수 접두어와 `<ProgramFiles>` 기준** — 권장: 접두어 `PURPLEX_`(접두어 없는 `Agent__*` 환경 변수가 우연히 끼어드는 것을 막음). `<ProgramFiles>` = 실행 파일 폴더(설치 위치에서는 PRD 값과 같고, 개발·테스트에서는 빌드 출력을 가리킴). 대안: PRD 글자 그대로 `C:\Program Files\PurpleXAgent` 고정.
- **Q9. 에이전트 게시 형태** — 권장: 자체 포함(self-contained) 단일 파일 `win-x64`, `purplex-rules.dll`은 별도 파일. 근거: DC에 .NET 런타임 설치를 요구하지 않고, PRD 8장 Program Files 목록(실행 파일 하나)과 맞습니다. 대가: 파일 크기가 커지고(수십 MB), .NET 보안 패치를 우리 릴리스로 내야 합니다. 대안: 프레임워크 종속(.NET 8 런타임을 MSI 선행 조건으로).
- **Q10. 내보내기 울타리가 SEH(접근 위반)도 잡을지** — 권장: 잡지 않음(C++ 예외만). 근거: LSASS에서 메모리 손상을 삼키면 손상된 상태로 계속 돌 수 있습니다. FR-RULE-28 "모두 잡아"가 SEH를 포함하는지는 Phase 1 퍼징 결과와 함께 다시 정합니다. 안전 방향이므로 사람 승인이 필요합니다.
- **Q11. `Purplex.Agent.Architecture.Tests`(A1~A12, `KnownDebt.cs`)를 Phase 0에 만들지** — 권장: 만듦. C# 프로젝트가 처음 생기는 지금이 부채 0에서 시작할 수 있는 때입니다. 다만 A1~A12의 정확한 정의가 문서에 없으므로(`docs/harness-guide.md` 8.3절은 목록만), 메인 세션이 별도 HAR 스펙으로 정의하고 같은 PR에 넣기를 권장합니다.
- **Q12. 하네스 후속(7절 1~3)을 같은 PR에서 메인 세션이 처리할지** — 권장: 예. 특히 1(게이트 순서)이 없으면 C# P/Invoke 테스트가 깨끗한 트리에서 실패하고, 3(`.gitignore`)이 없으면 `appsettings.Local.json`이 커밋되지 않습니다.
- **Q13. 호스팅 서비스가 시작 중 예외를 던질 때의 종료 코드·로그** — 지금 스펙에 규칙이 없습니다(4.4절 표에 행 없음). 권장: Phase 0에서는 정하지 않고, 호스팅 서비스가 실제로 늘어나는 Phase(5 포털 연결 또는 7 상태 판정)의 스펙에서 정합니다. 근거: Phase 0의 유일한 호스팅 서비스는 시작·종료 로그만 쓰므로 실패 경로를 시험할 실제 입력이 없고, 시험하려면 테스트 전용 주입 지점을 제품 코드에 더해야 합니다. 그래서 S-42는 시작 실패 대신 호스트의 로거 팩터리로 연결을 확인합니다.

## 변경 이력

| 날짜 | 변경 | 사유 |
| --- | --- | --- |
| 2026-11-03 | 초안 작성(draft) | Phase 0 시작 요청, `artifacts/00-input.md` |
| 2026-11-04 | approved. Q1~Q12 모두 권장안, 승인 지점 2(NuGet 4종)·3(계약)·4(SEH 미포착)·5(하네스 후속)·6(자체 포함 게시) 승인 | 사용자 "권장안대로 승인" |
| 2026-11-04 | 설정 키 `LdapHookDllPath`·`RpcHookDllPath`가 clean-room 금지어 `HookDllPath`를 포함 → 이름은 PRD 5.8대로 두고 `tools/cleanroom/allowed-identifiers.txt`에 추가(검사기가 금지어를 감싼 허용 이름을 인정하도록 함께 수정) | 사용자 승인("승인함"). 기존 키는 접두어 없는 단일 키이고 새 키는 모듈별로 나뉘어 구조가 다름 |
| 2026-11-04 | 리뷰 1회차 반영: S-37 추가(래퍼가 DLL 실패 상태를 거부로 바꾸지 않음, BR-14), clean-room 이름 변경(`AdapterWiring`·`StageWiring`·`ContractSamples`·`contract_samples.h`, 기존 이름 금지어 등록), 호스트 로깅을 Serilog에 연결(승인 지점 2의 목적), 설정 파일 접근 거부도 설정 오류(BR-27)로 처리. S-38 추가(깨진 JSON·읽기 거부 → "설정 오류: 설정 파일을 읽을 수 없습니다: <경로>", 내용 비노출) | code-reviewer Major 2·3, Minor. 사용자 승인 위임으로 메인 세션이 결정 |
| 2026-11-04 | 리뷰 2회차 반영: S-39 추가(파일 계층의 빈 값·null도 아래 계층을 덮음 — BR-21을 모든 계층에 같게, BR-26 설정 오류), S-40 추가(호스트 로그에 Serilog를 연결하되 `Microsoft.*` 범주는 Warning 이상만, 에이전트 로그 줄은 한국어 고정 문구 유지) | code-reviewer 재확인 Major 1·Minor 1. 사용자 승인 위임으로 메인 세션이 결정 |
| 2026-11-04 | 리뷰 3회차 반영: (1) BR-33에 "범주와 관계없이"와 프레임워크 범주 최소 수준 = `LogLevel`과 `Warning` 중 높은 쪽 규칙 추가, BR-33a 신설(프레임워크 범주 줄도 에이전트 로그 파일에 BR-32 형식, 문구는 프레임워크 그대로), 용어 "프레임워크 범주", 4.5절 한 줄. (2) S-41 추가(`LogLevel=Error`면 `Microsoft.*`·`System.*` 범주의 Warning 줄이 없고 Error 줄은 있음), S-42 추가(호스트 로거 팩터리의 `Microsoft.Hosting.Lifetime` 범주 Error 줄이 로그 파일에 남음 — Serilog 연결 고정). (3) AC↔시나리오 연결 정리: AC-9에 S-37, AC-17·AC-20에 S-39, AC-25에 S-41, 신설 AC-33(S-38)·AC-34(S-40, S-42). Q13 추가(호스팅 서비스 시작 실패는 Phase 0에서 정하지 않음). (4) 변경 이력 표 1·2회차 행의 칸 어긋남 정리(2회차 행 끝에 붙어 있던 1회차 사유를 1회차 행으로 옮김). (5) 동작 변화 기록: 1회차의 설정 파일 읽기 변경(파일을 직접 `FileStream`으로 열어 해석, `ConfigurationFlattener`)의 부수 효과로 숨김·시스템 속성의 `appsettings*.json`도 읽는다. 전에는 프레임워크 파일 공급자(`AddJsonFile`, 기본 제외 필터 Sensitive)가 이런 파일을 없는 파일로 봤다. BR-21 "없으면 건너뛴다"에 맞는 쪽이므로 결함이 아닌 규칙으로 BR-21에 적음(시나리오는 두지 않음) | code-reviewer 재확인 2회차 Minor 1(BR-33 역전)·Minor 3(Serilog 연결을 지키는 테스트 없음)·Nit 1(이력 표 칸, 숨김 파일 동작 변화). 사용자 승인 위임으로 메인 세션이 결정 |
| 2026-11-04 | implemented. 게이트 24/24 PASS(`artifacts/30-review/gate.md`, 결함 주입 18/0/0), code-reviewer 재확인 3회차 통과(Blocker·Major 0). 남은 Minor(S-41에 Warning 이하 수준 행이 없어 위쪽 경계가 테스트되지 않음)는 후속으로 둠 | 리뷰 수정 3회 상한 도달, 사용자 승인 위임으로 메인 세션이 결정 |
| 2026-11-04 | S-36 기대값 갱신: purplex-rules.dll 내보내기 6개 → 29개(RULE-001 12개·RULE-002 11개 추가). BR-6(Phase 0 임시 규칙: 크기만 보고 통과)은 RULE-001이 대체(RULE-001 BR-1~63, S-40) | RULE-001·RULE-002 승인(사용자 위임), RULE-001 7절 1 |
| 2026-11-05 | 7단계 `MSI 생성` 구현 반영: BR-39 표 7행, BR-40 끝 줄, AC-29, S-33, S-36 기대값 변경(건너뛴 단계 3개 → 2개, 끝 줄이 MSI 경로) | INS-001 승인(사용자 위임), INS-001 10장 |
| 2026-11-05 | 4.4절 표 `install/publish/` 행의 읽는 쪽을 `Phase 8 MSI`에서 `install/PurplexAgent.wxs`(INS-001)로 고침 | INS-001 리뷰 Nit |
| 2026-11-05 | BR-40·S-36 끝 줄의 MSI 이름에 버전 포함 | INS-001 BR-14 변경(사용자 지시) |
