# AGT-001 Phase 0 기반과 뼈대

상태: implemented

**쉽게 말하면**: 이 스펙은 앞으로 모든 기능이 올라갈 빈 뼈대를 만듭니다. 에이전트 서비스가 실행되어 설정을 읽고 로그를 남기고, C# 에이전트가 C++ DLL `purplex-rules.dll`을 불러 규칙 문서를 검사할 수 있으면 됩니다. 실제 보호 기능은 아직 없지만, 여기서 정한 DLL 함수 약속, 설정, 로그, 빌드 순서를 뒤의 개발 단계(Phase)가 그대로 이어 씁니다.

- 배경: 사용자가 "phase0를 시작해줘"라고 요청했습니다(`artifacts/00-input.md`). PRD(제품 요구사항 문서) 16.2절의 Phase 0 완료 기준은 "빈 서비스가 실행·로그·설정 읽기. `purplex-rules`가 빌드되고 C#에서 P/Invoke로 불린다"입니다. P/Invoke는 C#에서 네이티브 DLL 함수를 부르는 .NET 기능입니다. 이 스펙을 쓸 때 저장소에는 하네스(코드 규칙을 기계가 먼저 확인하는 장치)와 문서만 있고 소스 모듈은 없습니다.
- 크기: **대**. C#과 C++가 만나는 경계(`purplex-rules.dll` C 내보내기)를 새로 만들고, 모듈 다섯 개와 빌드 스크립트를 새로 두기 때문입니다. C 내보내기는 DLL 밖에서 부를 수 있게 공개한 C 함수입니다. 작업은 승인 지점마다 멈춥니다.
- 관련 기준 문서: PRD 4.1·4.2(산출물·의존), 5.3.2 FR-RULE-12(1MB 상한)·FR-RULE-16(오류 형식), 5.3.8(검증 분담), 5.8 FR-LOG-01·04·05, 5.9 FR-CONFIG-01~04, 5.10 FR-INSTALL-02·10·11·13, 8장(파일 위치), 14장(이름), 16.2·16.4. 하네스 기준 문서: `AGENTS.md`, `purplex-agent/AGENTS.md`, `docs/dev/native-rules.md`, `contracts/README.md`.
- clean-room: 기존 제품을 참고하되 베끼지 않고 새로 설계합니다. 그래서 기존 제품의 소스 구조와 이름은 옮기지 않습니다. 이 스펙의 이름은 모두 PRD 14장의 새 이름이거나 여기서 새로 정한 것입니다.

## 1. 목표 / 범위 밖

이 장은 Phase 0에서 만드는 것과 만들지 않는 것을 나눕니다.

### 목표 (Phase 0 한 PR)

아래 여덟 가지를 PR 하나로 만듭니다.

1. **모듈 골격**: 앞으로 코드가 들어갈 틀을 만듭니다. `purplex-rules`(DLL), `purplex-hostkit`(헤더 전용), `purplex-ldap`·`purplex-rpc`(빈 DLL), `purplex-agent`(C# 프로젝트 3개 + 테스트 3개), `install`(빌드 스크립트 초안)입니다.
2. **`purplex-rules` 최소 구현**: C 내보내기 ABI를 정합니다(4.1절). ABI는 컴파일이 끝난 프로그램끼리 함수를 부를 때 지키는 약속입니다. 빈 규칙 문서를 통과시키는 최소 검증과 크기 상한(1MB)도 구현합니다.
3. **C# P/Invoke 래퍼**: 에이전트가 이 래퍼로 같은 DLL을 불러 검증 결과를 받습니다. 운영자 명령 `purplex-agent validate <파일>`은 처음부터 끝까지 이 래퍼를 씁니다.
4. **설정 계층**(FR-CONFIG-01~04, `PURPLEX_PROFILE`): 에이전트는 여러 출처의 설정을 겹쳐 읽습니다. 겹치는 출처 하나하나가 계층입니다. 에이전트는 키 10개(4.3절)를 읽고 검증합니다.
5. **로깅 뼈대**(FR-LOG-01 일부, 04, 05): 날짜별 파일 로그와 수준 필터를 만듭니다. 비밀 값은 로그에 남기지 않습니다.
6. **실행 형태 구분**(FR-INSTALL-13 뼈대): 인수가 없으면 호스트(서비스)로 실행하고, `validate`이면 명령으로 실행합니다.
7. **빌드 스크립트 초안**(FR-INSTALL-10): 스크립트 하나가 정해진 순서로 빌드하고 설치 파일을 모읍니다. 서명과 MSI(Windows 설치 패키지)는 건너뛰고 그 사실을 알립니다. 뒤에 INS-001이 MSI 생성을 구현해서, 지금 건너뛰는 단계는 서명 둘입니다.
8. **contracts 초안**: `contracts/rules/`에 빈 규칙 문서 fixture 2개를 둡니다. fixture는 테스트가 읽는 예시 파일입니다. C#과 C++ 양쪽의 fixture 리더(fixture를 읽는 테스트 코드)가 따를 규칙도 고정합니다.

### 범위 밖 (이 스펙에서 만들지 않음)

아래 항목은 이 스펙에서 만들지 않습니다. 오른쪽 열은 그 항목이 들어갈 Phase입니다.

| 항목 | 들어갈 Phase |
| --- | --- |
| JSON 파싱, 엄격 읽기(모르는 키 등이 있으면 문서 전체를 거부), 정책 검증, 정규화(표기만 다른 문서를 같은 바이트로 맞추는 일), 요약, 판정(요청을 허용할지 차단할지 정하는 일), 해시, 퍼징(무작위 입력으로 결함을 찾는 시험)(FR-RULE-01~32) | 1 |
| JSON 라이브러리 선택(FR-RULE-29)·vendored 의존성(저장소 안에 복사해 둔 외부 코드) 추가 | 1 |
| 함수 주소 계산, LSASS(Windows 로그인을 처리하는 프로세스) 주입(실행 중인 프로세스에 DLL을 불러들이는 일), hook(함수 호출을 가로채는 기술), `DllMain` 로직, 공유 메모리, 변경 알림, 이벤트 파이프, `config_updated`/`config_rejected` | 2·3 |
| `symsrv.dll` 수집 | 2 |
| WMI 주입, 주입 가시성(`injection` 명령), WFP 필터(`filters` 명령). WMI는 새 프로세스 알림을 주는 Windows 기능이고, WFP는 Windows 내장 필터 기능입니다 | 3·4 |
| 포털 WebSocket·REST, 토큰 읽기(DPAPI, 이 컴퓨터에서만 풀 수 있는 암호화), `log_level_change`로 실행 중 수준 바꾸기 | 5 |
| 메모리 큐·WAL(보내지 못한 이벤트를 디스크에 쌓는 로그), Collector(이벤트 수집 서버) gRPC | 6 |
| 상태 판정, Prometheus 수신 포트 열기(`MetricsPort`는 읽고 검증만), 로그 보관·압축(FR-LOG-02), `status`·`offsets` 명령 | 7 |
| Custom Action, 코드 서명, 서비스 등록 자동화, 버전 올리기(FR-INSTALL-01~09·11·12). 파일만 복사하는 최소 MSI(WiX)는 INS-001이 먼저 만들었습니다 | 8 |
| 5.9절 표의 나머지 키(포털·Collector·큐·WAL·TLS·주기 등) | 그 키를 쓰는 Phase |
| `Purplex.Agent.Communication`·`Purplex.Agent.Injection` 프로젝트 | 3·5 |
| 원격 CI 설정 파일(저장소 원격과 CI 플랫폼이 미정) | 원격 결정 후 |

## 2. 용어

이 스펙에서 특별한 뜻으로 쓰는 말입니다.

- **호스트 실행**: 인수 없이(또는 설정 인수만 주고) `purplex-agent.exe`를 실행한 형태입니다. SCM(Windows 서비스를 시작하고 멈추는 관리자)이 띄우면 Windows 서비스로 돌고, 콘솔에서 띄우면 콘솔 호스트로 돕니다. Phase 0에서는 시작·종료 로그만 남기는 "빈 서비스"입니다.
- **명령 실행**: 첫 인수가 하위 명령(`validate`)이거나 도움말(`-h`, `--help`)인 형태입니다. 결과를 표준 출력·표준 오류로 내고 종료 코드와 함께 끝납니다.
- **ABI**: 이 스펙에서는 `purplex-rules.dll`이 C로 내보내는 함수·구조체·상수의 이진 약속을 말합니다(4.1절). 이름뿐 아니라 메모리 배치와 호출 방식까지 양쪽이 같아야 합니다.
- **결과 개체**: `purplex_rules_validate`가 만들어 돌려주는 개체입니다. 호출자는 안을 들여다볼 수 없습니다. DLL이 할당하고, DLL 함수로만 해제합니다.
- **`<ProgramData>`**: `%ProgramData%\PurpleXAgent`입니다(보통 `C:\ProgramData\PurpleXAgent`).
- **`<ProgramFiles>`**: 실행 중인 `purplex-agent.exe`가 있는 폴더입니다(설치 시 `C:\Program Files\PurpleXAgent`). 확인 질문 Q8에서 정했습니다.
- **프레임워크 범주**: 로그 범주 이름이 `Microsoft` 또는 `System`으로 시작하는 로그입니다(예 `Microsoft.Hosting.Lifetime`, `Microsoft.Extensions.Hosting.Internal.Host`, `System.Net.Http.HttpClient`). 로그 범주는 로그를 남긴 코드를 구분하는 이름입니다. 이런 로그는 호스트와 .NET 라이브러리가 남기며, 에이전트가 문구를 정하지 않습니다.

## 3. 동작 규칙

동작 규칙(BR)은 동작 하나를 정한 규칙입니다. 테스트와 다른 스펙이 이 번호를 가리킵니다.

### 3.1 purplex-rules (네이티브)

`purplex-rules.dll`이 지키는 규칙입니다. 이 절의 **상태**는 함수 호출 자체가 성공했는지를 나타내는 코드이고, **판정**은 문서를 통과시킬지 거부할지 정한 결과입니다. 둘은 다른 값입니다.

- BR-1: `purplex_rules_abi_version()`은 상수 `1`을 돌려줍니다.
- BR-2: `purplex_rules_validate`는 호출 인수가 잘못되면 상태 `-1`을 돌려주고, `result`가 NULL이 아니면 `*result`를 NULL로 둡니다. 아래 중 하나라도 해당하면 호출 인수가 잘못된 것입니다.
  - `input`이 NULL
  - `result`가 NULL
  - `bytes`가 NULL인데 `length`가 0보다 큼
  - `expected_kind`가 0~3 밖
- BR-3: 호출이 정상이면 함수는 상태 `0`을 돌려주고 `*result`에 결과 개체를 둡니다. 문서가 거부돼도 상태는 `0`입니다. 문서 판정과 호출 실패를 구분하기 위해서입니다.
- BR-4: `length`가 0이면 판정은 거부이고, 오류는 `offset 0: 문서가 비어 있습니다` 하나입니다.
- BR-5: `length`가 1,048,576보다 크면 판정은 거부이고, 오류는 `offset 1048576: 문서 크기가 상한 1048576바이트를 넘었습니다 (<length>바이트)` 하나입니다. 1,048,576바이트 이하에는 이 오류가 없습니다.
- BR-6: **(Phase 0 임시)** BR-4·BR-5에 걸리지 않은 문서는 내용과 `expected_kind`에 관계없이 판정 통과이고 오류는 0개입니다. Phase 1 RULE 스펙이 이 규칙을 대체합니다. 그래서 Phase 0 테스트는 `contracts/rules/`의 빈 규칙 문서만 "통과"로 단언합니다. 그 밖의 내용이 통과한다는 단언은 두지 않습니다. 단언은 테스트가 결과를 확정해 검사하는 것입니다.
- BR-7: 결과 조회 함수는 NULL 결과 개체를 받아도 안전합니다. 판정은 `0`(거부), 오류 수는 `0`, 오류 문자열은 NULL을 돌려줍니다. 범위 밖 오류 번호를 받아도 NULL을 돌려줍니다. `purplex_rules_result_free(NULL)`은 아무 일도 하지 않습니다.
- BR-8: 내보낸 함수 본문에서 C++ 예외가 나도 예외는 함수 밖으로 나가지 않습니다.
  - 메모리 부족(`std::bad_alloc`)은 상태 `-2`입니다.
  - 그 밖의 C++ 예외는 상태 `-3`입니다.
  - 두 경우 모두 `*result`는 NULL이고, 할당한 것은 해제됩니다.
  - 상태를 돌려주지 않는 함수는 BR-7의 안전한 값을 돌려줍니다.
- BR-9: 오류 문자열은 UTF-8이고 NUL 문자로 끝나며(NUL 종료), 결과 개체를 해제할 때까지 유효합니다. 형식은 FR-RULE-16의 `<위치>: <이유>`를 따릅니다.
- BR-10: 내보낸 함수는 바꿀 수 있는 전역 상태를 두지 않습니다. 같은 DLL을 에이전트, LSASS, RPC 프로세스가 함께 쓰기 때문입니다.

### 3.2 C# 래퍼 (에이전트)

에이전트가 `purplex-rules.dll`을 부를 때 쓰는 C# 코드(래퍼)가 지키는 규칙입니다.

- BR-11: 에이전트는 `purplex-rules.dll`을 **자기 실행 파일 폴더에서만** 찾습니다. PATH, System32, 현재 폴더는 찾지 않습니다. 같은 이름의 가짜 DLL을 다른 폴더에 두는 공격(DLL 심기)을 막기 위해서입니다. DLL이 없거나 불러올 수 없으면 4.4절의 `purplex-rules.dll을 불러올 수 없습니다: <경로> (<이유>)` 오류입니다.
- BR-12: 에이전트는 처음 쓸 때 ABI 버전을 확인합니다. 버전이 `1`이 아니면 `purplex-rules.dll ABI 버전이 맞지 않습니다 (기대 1, 실제 <N>)` 오류로 멈춥니다. 여러 버전을 받아 주는 분기는 두지 않습니다.
- BR-13: 래퍼는 판정(통과/거부)과 오류 문자열 목록을 돌려줍니다. DLL이 만든 UTF-8 문자열은 바꾸지 않고 그대로 옮깁니다.
- BR-14: 상태가 0이 아니면 래퍼는 `규칙 해석 DLL 호출에 실패했습니다 (상태 <code>)` 오류를 냅니다.
- BR-15: 래퍼는 결과 개체를 반드시 `purplex_rules_result_free`로 해제합니다. DLL과 에이전트의 힙이 다르므로 다른 해제 함수를 쓰지 않습니다.

### 3.3 실행 형태와 `validate` 명령

`purplex-agent.exe`는 인수를 보고 서비스처럼 계속 돌지, 명령을 실행하고 끝낼지 정합니다.

- BR-16: 에이전트는 인수를 대소문자를 구분해 아래처럼 해석합니다.
  - 인수가 없으면 호스트 실행입니다.
  - 모든 인수가 `--<키>=<값>` 형태이면 호스트 실행이고, 인수는 설정의 명령줄 계층이 됩니다.
  - 첫 인수가 `-h` 또는 `--help`이면 도움말입니다(종료 코드 0).
  - 첫 인수가 `validate`이면 명령 실행입니다. 뒤에 파일 경로가 정확히 하나 있어야 합니다.
  - 그 밖의 경우(`Validate`, `bogus`, `--Agent:LogLevel Debug`처럼 `=` 없는 형태, 설정 인수와 명령을 섞은 형태)는 사용 오류 또는 알 수 없는 명령입니다(종료 코드 2).
- BR-17: 도움말은 표준 출력 첫 줄이 `사용법:`으로 시작하고 `validate <파일>`을 포함합니다. Phase 0에 없는 명령(`injection`, `filters`, `offsets`, `status`)은 적지 않습니다.
- BR-18: 첫 인수가 `-`로 시작하지 않고 `validate`도 아니면, 에이전트는 표준 오류에 `알 수 없는 명령입니다: <첫 인수>`와 도움말을 쓰고 종료 코드 2로 끝납니다.
- BR-19: `validate`의 출력과 종료 코드(4.4절 표)는 운영자와 맺은 계약입니다. `<파일>`은 받은 그대로 적습니다.
- BR-20: 명령 실행은 설정 파일을 읽지 않고 로그 파일을 만들지 않습니다. 출력은 표준 출력과 표준 오류(UTF-8)뿐입니다. 관리자가 아닌 운영자도 실행할 수 있게 하기 위해서입니다.

### 3.4 설정

에이전트가 설정을 어디서 어떤 순서로 읽고, 잘못된 값을 어떻게 다루는지 정합니다.

- BR-21: 설정 출처와 순서는 아래와 같습니다. 뒤 출처의 값이 앞 출처의 값을 덮습니다.
  1. `appsettings.json`
  2. `appsettings.<프로필>.json`
  3. `appsettings.override.json`
  4. 환경 변수(접두어 `PURPLEX_`, 예 `PURPLEX_Agent__LogLevel`)
  5. 명령줄(`--Agent:LogLevel=Debug`)

  파일은 모두 `<ProgramFiles>`(실행 파일 폴더)에서 읽습니다. 파일이 없으면 그 계층을 건너뜁니다. 파일이 있으면 파일 속성(숨김·시스템)과 관계없이 읽습니다.
- BR-22: 위 다섯 출처 밖의 설정은 읽지 않습니다. `DOTNET_ENVIRONMENT`/`ASPNETCORE_ENVIRONMENT` 기반 `appsettings.<환경>.json`, 사용자 비밀, 접두어 없는 환경 변수도 읽지 않습니다.
- BR-23: 프로필은 환경 변수 `PURPLEX_PROFILE`로 정합니다. 값이 없거나 비어 있으면 `Local`입니다. `Local`/`Dev`/`Production`을 대소문자 구분 없이 받아 정규 이름으로 바꿉니다. 그 밖의 값은 설정 오류입니다.
  - 예: `production`은 `Production`이 되고, `Staging`은 설정 오류입니다.
- BR-24: 키 10개의 기본값은 4.3절 표와 같습니다. 기본값의 기준은 코드 한 곳이고, 배포하는 `appsettings.json`은 `Agent` 구역만 두고 값을 넣지 않습니다. 프로필 파일은 `Agent:MetricsPort`만 담습니다(Local·Dev 9101, Production 0).
- BR-25: 배포하는 `appsettings*.json`에는 URL(`://`)과 인증서·키 파일 이름(`.crt`, `.key`, `.pfx`, `.pem`)이 없습니다(FR-CONFIG-03).
- BR-26: 값이 잘못되면(4.3절 "허용") 설정 오류입니다.
  - 키의 메시지는 `설정 오류: Agent:<키> 값 '<값>'이(가) 올바르지 않습니다 (허용: <허용>)`입니다.
  - 프로필의 메시지는 `설정 오류: PURPLEX_PROFILE 값 '<값>'이(가) 올바르지 않습니다 (허용: Local, Dev, Production)`입니다.
  - 있는 설정 파일을 읽거나 해석할 수 없을 때의 메시지는 `설정 오류: 설정 파일을 읽을 수 없습니다: <전체 경로>`입니다. 메시지에 파일 내용을 넣지 않습니다.
- BR-27: 호스트 실행에서 설정 오류가 나면 에이전트는 시작하지 않고 종료 코드 1로 끝납니다. 메시지는 `LogPath`가 유효하면 그 로그 파일에 `ERR` 수준으로 쓰고, 아니면 표준 오류에만 씁니다. 확인 질문 Q7에서 정했습니다.
- BR-28: 에이전트는 `Agent` 구역의 모르는 키를 무시하고 `알 수 없는 설정 키를 무시합니다: Agent:<키>` 경고를 남깁니다. 이 경고에는 값을 적지 않습니다.
- BR-29: `AgentId`가 `auto`(대소문자 무관)이면 에이전트는 컴퓨터 이름을 씁니다.
- BR-30: 경로 키는 절대 경로여야 합니다. 기본값은 `<ProgramData>`·`<ProgramFiles>`를 실제 경로로 바꾼 값입니다.

### 3.5 로그와 호스트 실행

호스트 실행이 남기는 로그의 모양과, Phase 0의 호스트 실행이 하지 않는 일을 정합니다.

- BR-31: 호스트 실행은 `LogPath`(기본 `<ProgramData>\logs\agent-.log`)를 날짜별 파일 `agent-YYYYMMDD.log`로 씁니다. 폴더가 없으면 만듭니다.
- BR-32: 로그 한 줄의 형식은 `yyyy-MM-dd HH:mm:ss.fff zzz [LVL] 메시지`입니다. `LVL`은 `DBG`/`INF`/`WRN`/`ERR`입니다.
- BR-33: `LogLevel`보다 낮은 수준의 줄은 범주와 관계없이 쓰지 않습니다. 프레임워크 범주의 최소 수준은 `LogLevel`과 `Warning` 중 높은 쪽입니다(`Debug`·`Information`·`Warning`이면 `Warning`, `Error`면 `Error`).
  - 예: `LogLevel`이 `Debug`여도 프레임워크 범주의 `Information` 줄은 쓰지 않습니다.
- BR-33a: 호스트 실행에서 프레임워크 범주의 로그도 BR-33을 통과하면 에이전트 로그 파일(BR-31)에 BR-32 형식으로 씁니다. 그 줄의 메시지는 프레임워크가 만든 문구 그대로입니다. 문구를 한국어로 쓰는 규칙(BR-38)은 에이전트가 만든 문구에 적용합니다.
- BR-34: 에이전트는 시작하면 `INF` 수준으로 `에이전트를 시작합니다 (에이전트 ID <AgentId>, 프로필 <프로필>, 보호 모드 <ProtectionMode>)`를 씁니다. 정상 종료(서비스 중지·Ctrl+C) 때는 `INF` 수준으로 `에이전트를 멈춥니다`를 쓰고 종료 코드 0으로 끝납니다.
- BR-35: 에이전트는 설정 전체를 로그에 통째로 쓰지(덤프하지) 않습니다. 로그에 값을 적는 설정은 시작 줄의 세 가지(BR-34)와 잘못된 값(BR-26, 4.3절 키에 한함)뿐입니다(FR-LOG-05).
- BR-36: 로그 파일을 열 수 없으면 호스트는 계속 돌고, 표준 오류에 `로그 파일을 열 수 없습니다: <LogPath> (<이유>)`를 한 번 씁니다. 확인 질문 Q7에서 정했습니다.
- BR-37: Phase 0 호스트 실행은 주입, 공유 메모리, 파이프, 네트워크 수신 포트, 규칙 파일 읽기·쓰기를 하지 않습니다. `purplex-rules.dll`도 부르지 않습니다.
- BR-38: 사람이 읽는 출력과 로그 문구는 한국어입니다(FR-LOG-04).

### 3.6 빌드 스크립트 (`install/build.ps1`)

이 스크립트는 모든 모듈을 정해진 순서로 빌드하고 설치 파일을 모읍니다.

- BR-39: 스크립트는 아래 8단계를 이 순서로 실행하고, 각 단계를 시작할 때 `[n/8] <단계 이름>`을 씁니다. 표의 게시는 `dotnet publish`로 실행에 필요한 파일을 만들어 내는 작업입니다.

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

- BR-40: 건너뛰는 단계는 경고 `[n/8] <단계 이름>: 건너뜀 (<사유>)`을 씁니다. 사유는 단계마다 정합니다(INS-004 BR-25). 모두 끝나면 `빌드 완료: install/bin/Release/PurplexAgent-<버전>.msi (건너뛴 단계 2개)`를 쓰고 종료 코드 0으로 끝납니다. 이 끝 줄의 개수는 서명 안 함 빌드의 값이고, 서명하면 0개입니다. 서명 안 함이면 끝 줄 바로 앞에 경고가 하나 더 있습니다(INS-004 BR-26·BR-27).
- BR-41: 5단계는 모은 네이티브 DLL 3개 중 하나라도 VC++ 런타임 DLL을 가져오면 실패합니다. 메시지는 `정적 CRT 검사 실패: <파일>이(가) <가져오는 DLL>을(를) 가져옵니다`입니다(NFR-05, FR-INSTALL-02).
  - VC++ 런타임 DLL은 `vcruntime140*.dll`, `msvcp140*.dll`, `ucrtbase*.dll`, `api-ms-win-crt-*.dll`이고, 이름의 대소문자는 가리지 않습니다.
  - CRT는 C·C++ 런타임 라이브러리입니다. 정적 CRT는 이 라이브러리를 DLL 안에 넣어 빌드하는 방식이므로, 런타임 DLL을 가져오면(실행할 때 그 DLL에 의존하면) 안 됩니다.
- BR-42: 한 단계가 실패하면 스크립트는 `단계 실패: <단계 이름> (종료 코드 <N>)`를 쓰고, 뒤 단계를 실행하지 않으며, 종료 코드 1로 끝납니다.
- BR-43: `-DryRun`이면 스크립트는 명령을 실행하지 않고, BR-39·BR-40의 단계 줄만 같은 순서로 쓴 뒤 종료 코드 0으로 끝납니다.
- BR-44: Phase 0 스크립트는 서명 인수를 받지 않았습니다. INS-004 BR-1·BR-2가 FR-INSTALL-11대로 서명 인수 4개(`-SignThumbprint`, `-SignPfx`, `-TimestampUrl`, `-SignToolPath`)와 PFX 비밀번호 환경 변수 `PURPLEX_SIGN_PFX_PASSWORD`를 더합니다.

### 3.7 네이티브 모듈 골격

C++ 모듈의 빈 틀과 빌드 결과물의 위치를 정합니다.

- BR-45: `purplex-ldap.dll`·`purplex-rpc.dll`은 Phase 0에서 내보내는 함수, `DllMain` 로직, 스레드가 없는 빈 x64 DLL입니다. CMake 타깃은 `purplex-rules`·`purplex-hostkit`에 의존을 선언해 빌드 순서를 고정합니다.
- BR-46: CMake는 네이티브 DLL과 테스트 exe를 `build/msvc-x64/bin/<구성>/`(예 `build/msvc-x64/bin/Release/`)에 둡니다. C# 테스트, Service 프로젝트, 빌드 스크립트는 이 폴더에서 `purplex-rules.dll`을 가져갑니다.
- BR-47: fixture 리더(C++ `purplex-hostkit/core/contract_samples.h`, C# Core.Tests)는 실행 위치에서 위로 올라가며 `contracts/`를 찾습니다. 읽은 내용의 CRLF를 LF로 바꾸고 끝의 줄바꿈을 지웁니다(`contracts/README.md`). 찾지 못하면 `contracts/ 폴더를 찾지 못했습니다 (시작: <폴더>)`로 테스트를 실패시킵니다.

## 4. 경계 계약

경계는 코드가 서로 다른 언어나 프로세스로 나뉘는 지점이고, 계약은 양쪽이 함께 지켜야 하는 형식 약속입니다. 한쪽만 바꾸면 빌드는 되어도 실행할 때 깨지므로, 아래 표에 쓰는 쪽과 읽는 쪽을 함께 적습니다.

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

이 절은 `purplex-rules.dll`이 내보내는 C 함수의 약속을 정합니다. 아래 표는 결정을 요약한 것이고, 각 항목에서 권장안을 택했습니다.

| 결정 | 대안 A | 대안 B | 권장 | 이유 |
| --- | --- | --- | --- | --- |
| 결과 메모리 소유권 | **DLL이 결과 개체 할당, 호출자는 `purplex_rules_result_free`로만 해제** | 호출자 버퍼 + "필요 크기" 두 번 호출 | A | 정적 CRT라 DLL과 각 호출자의 힙이 서로 다릅니다. 해제 함수를 DLL에 두면 힙이 섞이지 않습니다. 오류 목록이나 Phase 1의 정규화 JSON(최대 1MB 이상)처럼 길이가 변하는 결과를 한 번 호출로 받고, C#은 `SafeHandle` 하나로 감쌉니다. B는 오류가 여러 개일 때와 두 번 호출 사이의 경합이 번거롭습니다 |
| 오류 표현 | **상태 코드(호출 실패) + 결과 개체 안 판정·오류 문자열(문서 거부)** | 결과 전체를 JSON 문자열 하나로 반환 | A | B는 C#과 C++ 양쪽에 결과 파서를 하나 더 만들어야 하고 새 계약 형식이 생깁니다. LSASS 쪽(Phase 2)은 거부 사유 문자열 하나만 필요해서 조회 함수가 더 가볍습니다 |
| 입력 전달 | **입력 구조체 포인터 하나** | 인수 4개 | A | 구조 제한 R2(파라미터 3개)를 지키기 위해서입니다. 구조체 배치가 ABI의 일부가 됩니다 |
| ABI 버전 | **`purplex_rules_abi_version()` = 1, 에이전트는 같음만 확인** | 없음 | A | 설치 폴더에 다른 빌드의 DLL이 남은 경우를 바로 드러냅니다. 여러 버전 호환 분기는 두지 않습니다(`cross-boundary-contracts` "하지 않는 것") |

헤더는 아래와 같습니다(C, `extern "C"`, 경로 `purplex-rules/core/purplex_rules.h` 제안).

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

- **호출 규약**: `extern "C"`, `__cdecl`입니다(`PURPLEX_RULES_CALL`). x64에서는 규약이 하나지만 의도를 적어 둡니다. 내보내기는 `PURPLEX_RULES_API`를 쓰며, 빌드할 때 `__declspec(dllexport)`, 링크하는 쪽에서 `dllimport`가 됩니다. C#은 `CallingConvention.Cdecl`을 쓰고 포인터와 정수만 주고받습니다. `bool`과 문자열의 자동 변환(마샬링)은 쓰지 않고, 문자열은 C#이 UTF-8 바이트를 직접 읽습니다.
- **인코딩**: 입력과 출력은 모두 UTF-8입니다. 출력 문자열은 NUL 종료입니다. BOM(파일 맨 앞의 인코딩 표시) 처리는 Phase 1에서 합니다(FR-RULE-12).
- **수명**: 오류 문자열 포인터는 같은 결과 개체를 해제할 때까지 유효합니다. 해제 뒤 접근은 정의하지 않습니다.
- **예외**: 모든 내보낸 함수는 본문 전체를 C++ 예외 울타리로 감쌉니다(BR-8). 예외 울타리는 C++ 예외가 밖으로 나가지 못하게 감싸는 코드입니다. SEH(접근 위반 같은 Windows 구조적 예외)는 잡지 않습니다(`/EHsc`). 확인 질문 Q10·승인 지점에서 다룹니다.
- **할당 위치**: LSASS·RPC 프로세스 안에서는 규칙 수신 스레드에서만 부릅니다. hook 경로(요청마다 hook 안에서 실행되는 코드)에서는 부르지 않습니다(FR-RULE-28). Phase 0에는 이런 호출자가 없습니다.
- **스레드**: 전역 가변 상태가 없으므로 서로 다른 결과 개체는 서로 다른 스레드에서 써도 됩니다. 한 결과 개체를 동시에 해제·조회하지 않는 것은 호출자 책임입니다.
- **Phase 1 예고(이 스펙에서 확정하지 않음)**: 같은 결과 개체에 조회 함수를 **추가**합니다. 경고 목록, 정규화 JSON(`const uint8_t*` + 길이), 요약(kind·`metadata.version`·규칙 수)을 조회하는 함수입니다. 기존 함수의 시그니처와 의미는 바꾸지 않습니다. 바꿔야 하면 ABI 버전을 올리고, 이 DLL을 쓰는 세 쪽(에이전트와 두 hook DLL)을 한 변경에서 고칩니다.

### 4.2 규칙 문서 fixture (`contracts/rules/`)

fixture 파일은 UTF-8(BOM 없음)이고, 줄 끝은 LF이며, 마지막 줄바꿈이 하나 있습니다. `contracts/rules/README.md`에 설명을 둡니다.

`ldap-empty.json`:

```json
{
  "apiVersion": "purplex/v1",
  "kind": "LdapRuleSet",
  "rules": []
}
```

`rpc-empty.json`은 위와 같고 `"kind": "RpcRuleSet"`만 다릅니다. FR-INSTALL-04가 설치 때 만드는 빈 규칙 파일과 같은 모양입니다. Phase 1에서 정규화 결과 fixture가 따로 생기며, 이 두 파일은 입력 예시로 남습니다.

### 4.3 설정 키 (Phase 0, `Agent` 구역)

에이전트가 Phase 0에서 읽는 설정 키 10개입니다. 설정 파일에서는 `Agent` 구역 아래에 둡니다.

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

- 프로필 환경 변수는 `PURPLEX_PROFILE`입니다(`Local` 기본 / `Dev` / `Production`).
- 환경 변수 계층의 접두어는 `PURPLEX_`입니다(확인 질문 Q8). 예를 들어 `PURPLEX_Agent__MetricsPort=0`은 `Agent:MetricsPort`를 0으로 정합니다.
- 이 표는 구현 PR에서 `docs/operations.md` 설정 표로 옮기고 기본값 테스트와 함께 유지합니다(FR-CONFIG-04).

### 4.4 명령줄 출력과 종료 코드

`purplex-agent.exe`가 상황마다 내는 출력과 종료 코드입니다.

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

호스트 실행이 쓰는 로그 파일의 이름과 줄 모양입니다.

- 파일: `LogPath`의 `agent-.log`는 `agent-YYYYMMDD.log`가 됩니다. 현지 날짜를 쓰고, 하루 단위로 새 파일을 만듭니다.
- 줄: `2026-11-03 09:00:00.123 +09:00 [INF] 에이전트를 시작합니다 (에이전트 ID DC01, 프로필 Local, 보호 모드 Both)`.
- 예외가 있으면 다음 줄부터 예외 문자열을 씁니다. 토큰, 개인키, 이벤트 내용, 모르는 설정 키의 값은 어떤 수준에서도 쓰지 않습니다.
- 프레임워크 범주의 줄도 같은 파일에 같은 형식으로 씁니다. 수준은 BR-33, 문구는 BR-33a를 따릅니다.

### 4.6 `install/publish/` 구성 (Phase 0)

빌드 스크립트가 이 폴더에 모으는 파일은 `purplex-agent.exe`, `appsettings.json`, `appsettings.Local.json`, `appsettings.Dev.json`, `appsettings.Production.json`, `purplex-rules.dll`, `purplex-ldap.dll`, `purplex-rpc.dll`입니다.

`purplex-rules.dll`은 단일 파일 안에 묶지 않고 `purplex-agent.exe` 옆의 별도 파일로 둡니다. 두 hook DLL이 같은 파일을 쓰기 때문입니다. 테스트 exe와 VC++ 런타임 DLL은 없습니다. `symsrv.dll`은 Phase 2에서 더합니다.

## 5. 비기능·안전

기능과 별도로 지켜야 할 안전, 테스트, 성능 조건입니다.

- **LSASS 안 DLL**: `purplex-rules.dll`은 Phase 2부터 LSASS에 로드됩니다. 그래서 Phase 0부터 내보낸 함수에서 예외가 나가지 않고(BR-8), 전역 가변 상태가 없으며(BR-10), DLL 힙과 호출자 힙을 섞지 않습니다(BR-15). CRT는 정적 링크이고 빌드 스크립트가 검사합니다(BR-41).
- **fail 방향**: 문제가 생겼을 때 요청을 허용할지(fail-open) 차단할지(fail-closed)를 뜻합니다. Phase 0에는 규칙을 적용하는 경로가 없으므로 fail-open/closed 동작을 새로 정하거나 바꾸지 않습니다. 다만 결과 개체가 없을 때의 판정 조회는 "거부"(BR-7)로 정합니다. Phase 1 이후 호출자가 실수로 통과로 읽지 않게 하기 위해서입니다.
- **BR-6의 위험**: Phase 0 `validate`는 크기만 보고 나머지를 통과시킵니다. Phase 0 빌드는 배포하지 않고 규칙을 적용하는 경로도 없으므로 보호가 넓어지는 일은 없습니다. Phase 1 스펙이 반드시 대체합니다.
- **DLL 심기**: 에이전트는 `purplex-rules.dll`을 실행 파일 폴더에서만 찾습니다(BR-11).
- **비밀**: Phase 0은 포털 토큰을 읽지 않습니다. 에이전트는 설정 덤프를 하지 않고(BR-35), 모르는 키는 이름만 경고합니다(BR-28).
- **개발 PC**: 자동 테스트는 호스트를 프로세스 안에서(임시 폴더, 대체한 환경 변수) 시작·종료합니다. 서비스 등록과 `purplex-agent.exe` 호스트 실행은 하지 않습니다. 서비스 등록은 테스트 VM에서 사람이 합니다(S-30).
- **테스트 격리**: 설정 계층의 환경 변수, 실행 파일 폴더, 컴퓨터 이름은 테스트에서 프로세스 전역 상태를 바꾸지 않고 대체할 수 있어야 합니다. 테스트가 병렬로 돌기 때문입니다.
- **성능**: Phase 0에는 한도가 없습니다. 다만 1MB+1바이트 입력 검증은 테스트에서 1초 안에 끝나야 합니다. 크기 검사는 내용을 읽지 않습니다.

## 6. 수락 기준

수락 기준(AC)은 일이 끝났다고 말할 수 있는 조건입니다. 각 줄의 화살표(→) 뒤는 그 기준을 확인하는 시나리오 번호입니다.

purplex-rules ABI (네이티브)

- AC-1: `purplex_rules_abi_version()`이 1을 돌려줍니다 → S-01
- AC-2: `contracts/rules/ldap-empty.json`·`rpc-empty.json`을 네이티브 ABI와 C# 래퍼로 각각 검증하면 둘 다 통과이고 오류는 0개입니다 → S-02
- AC-3: 길이 0 문서는 상태 0, 판정 거부, 오류 `offset 0: 문서가 비어 있습니다` 하나입니다. C# 래퍼는 같은 한국어 문자열을 바이트 그대로 받습니다 → S-03, S-04
- AC-4: 1,048,577바이트 문서는 거부되고 오류가 `offset 1048576: 문서 크기가 상한 1048576바이트를 넘었습니다 (1048577바이트)` 하나입니다. 1,048,576바이트 문서에는 이 오류가 없습니다 → S-05
- AC-5: BR-2의 잘못된 호출 인수는 모두 상태 -1이고 `*result`가 NULL입니다 → S-06
- AC-6: NULL 결과 개체나 범위 밖 번호를 받으면 조회 함수가 거부/0/NULL을 돌려주고, `free(NULL)`이 안전합니다 → S-07
- AC-7: 내보내기 울타리(내보낸 함수를 감싸는 예외 울타리)가 `std::bad_alloc`을 -2로, 그 밖의 C++ 예외를 -3으로 바꾸고, 예외가 밖으로 나가지 않습니다 → S-08

C# 래퍼

- AC-8: C#이 P/Invoke로 ABI 버전 1을 얻고, 다른 값이면 BR-12 메시지를 냅니다 → S-09, S-10
- AC-9: 상태 -1/-2/-3이 BR-14 메시지로 바뀌고, 실제 DLL이 돌려준 실패 상태는 문서 거부가 아니라 이 오류가 됩니다 → S-11, S-37
- AC-10: 실행 파일 폴더에 `purplex-rules.dll`이 없으면 `validate`가 종료 코드 3과 4.4절 `purplex-rules.dll을 불러올 수 없습니다` 메시지를 내고, PATH나 현재 폴더의 DLL을 쓰지 않습니다 → S-12

실행 형태와 명령

- AC-11: 인수가 BR-16대로 호스트/도움말/validate/사용 오류/알 수 없는 명령으로 해석됩니다 → S-13
- AC-12: 빈 규칙 fixture를 `validate`하면 종료 코드 0, 출력 `통과: <파일>`이고 로그 파일이 생기지 않습니다 → S-14
- AC-13: 빈 파일을 `validate`하면 종료 코드 1이고 `거부:` 줄과 오류 줄이 나옵니다 → S-15
- AC-14: 파일 인수 없음, 여분 인수, 없는 파일은 종료 코드 2와 4.4절 메시지입니다 → S-16
- AC-15: 도움말은 종료 코드 0이고 `validate <파일>`을 담으며, 알 수 없는 명령은 종료 코드 2입니다 → S-17

설정

- AC-16: 아무 설정도 없을 때 10개 키가 4.3절 기본값입니다 → S-18
- AC-17: 다섯 계층이 BR-21 순서로 덮고, 위 파일 계층(순서가 뒤인 파일)의 빈 값·null도 아래 계층 값을 덮습니다 → S-19, S-39
- AC-18: `appsettings.Development.json`이나 접두어 없는 환경 변수 같은 다른 출처는 반영되지 않습니다 → S-20
- AC-19: 프로필이 `MetricsPort`를 Local·Dev 9101, Production 0으로 정하고, 대소문자를 가리지 않으며, 모르는 프로필은 설정 오류입니다 → S-21
- AC-20: 잘못된 값은 BR-26 메시지의 설정 오류입니다. 호스트 실행은 종료 코드 1로 끝나며 로그에 `ERR` 줄을 남깁니다 → S-22, S-23, S-39
- AC-21: 모르는 키는 이름만 담은 경고를 남기고, 값은 로그, 표준 출력, 표준 오류 어디에도 없습니다 → S-24
- AC-22: 배포하는 `appsettings*.json`에 URL과 인증서 파일 이름이 없고, 프로필 파일의 키는 `Agent:MetricsPort` 하나입니다 → S-25
- AC-23: `AgentId`가 `auto`/`AUTO`이면 컴퓨터 이름, 그 밖의 값이면 그 값입니다 → S-26
- AC-33: 있는 설정 파일을 읽거나 해석할 수 없으면(깨진 JSON, 읽기 거부) 설정 오류 `설정 오류: 설정 파일을 읽을 수 없습니다: <전체 경로>` 하나이고, 메시지에 파일 내용이 없습니다 → S-38

로그와 호스트

- AC-24: 호스트를 시작·종료하면 `agent-YYYYMMDD.log`에 BR-32 형식의 시작·종료 줄이 생기고 종료 코드는 0입니다 → S-27
- AC-25: `LogLevel=Warning`이면 `INF`·`DBG` 줄이 파일에 없고, `LogLevel=Error`이면 프레임워크 범주의 `WRN` 줄도 파일에 없습니다(BR-33) → S-28, S-41
- AC-26: 로그 파일을 열 수 없어도 호스트는 시작·종료하고 종료 코드는 0이며, 표준 오류에 BR-36 메시지가 한 번 나옵니다 → S-29
- AC-27: 테스트 VM에서 서비스로 등록·시작·중지하면 `C:\ProgramData\PurpleXAgent\logs\`에 시작·종료 줄이 생깁니다. 실행 파일 폴더의 override 설정(`AgentId`)이 반영되고, 수신 포트를 열지 않습니다 → S-30
- AC-34: 프레임워크 범주의 Warning 미만 줄은 `LogLevel=Debug`에서도 파일에 없고, 프레임워크 범주의 Error 줄은 에이전트 로그 파일에 BR-32 형식으로 남습니다(BR-33a) → S-40, S-42

fixture 리더

- AC-28: C++와 C#의 fixture 리더가 CRLF와 끝 줄바꿈을 같은 방식으로 정리하고, `contracts/`가 없으면 BR-47 메시지로 실패합니다 → S-31, S-32

빌드 스크립트

- AC-29: `-DryRun`이 8단계 줄을 BR-39 순서로 씁니다. 6·8단계는 건너뜀 경고로, 7단계는 다른 단계와 같은 줄로 쓰고 종료 코드는 0입니다 → S-33
- AC-30: 한 단계가 실패하면 뒤 단계를 실행하지 않고 종료 코드 1과 `단계 실패:` 줄을 냅니다 → S-34
- AC-31: 정적 CRT 검사가 BR-41의 DLL 이름을 대소문자 무관하게 잡고, 그 밖의 시스템 DLL은 통과시킵니다 → S-35
- AC-32: 깨끗한 작업 트리에서 실제로 실행하면 종료 코드는 0이고 `install/publish/`는 4.6절 구성입니다. 네이티브 DLL 3개는 VC++ 런타임을 가져오지 않고, `purplex-ldap.dll`·`purplex-rpc.dll`의 내보내기는 0개입니다 → S-36

## 7. 영향 경계와 담당

이 변경이 닿는 코드 영역과 담당 역할, 그 영역을 확인하는 테스트입니다.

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

C# 프로젝트는 아래처럼 나누기를 제안합니다(`purplex-agent/AGENTS.md` 의존 방향 준수). 화살표(→) 뒤는 그 프로젝트가 참조하는 프로젝트입니다.

```text
purplex-agent/
  src/Purplex.Agent.Core/            NuGet 런타임 패키지 없음. 다른 agent 프로젝트 참조 없음
  src/Purplex.Agent.Infrastructure/  → Core
  src/Purplex.Agent.Service/         → Core, Infrastructure. AssemblyName purplex-agent (.vscode/launch.json과 일치)
  tests/Purplex.Agent.Core.Tests/    → Core, Infrastructure (Infrastructure 테스트도 여기, Tests 표)
  tests/Purplex.Agent.Service.Tests/ → Service
  tests/Purplex.Agent.Architecture.Tests/  (Q11, 메인 세션)
```

- Communication·Injection 프로젝트는 쓸 코드가 없으므로 만들지 않습니다. 게이트는 없는 테스트 프로젝트를 건너뜁니다.
- 래퍼가 쓰는 DLL은 Core.Tests·Service csproj가 `build/msvc-x64/bin/Release/purplex-rules.dll`을 출력 폴더로 복사해 마련합니다. DLL이 없으면 DLL이 필요한 테스트는 건너뛰지 않고 4.4절 `purplex-rules.dll을 불러올 수 없습니다` 메시지로 실패합니다.
- 네이티브 테스트를 적는 표기 `PURPLEX_TEST`/`check_that`가 아직 어디에도 정의되어 있지 않으므로 Phase 0에서 처음 만듭니다(Q2).

하네스 후속 작업은 이 스펙의 범위 밖입니다. 메인 세션(역할별 Agent를 조율하는 세션)이 같은 PR에서 처리하기를 권장합니다(승인 지점 5).

1. `tools/run-gates.ps1`/`GateRunner.ps1`: Core.Tests·Service.Tests를 돌리기 전에 CMake 타깃 `purplex-rules`를 먼저 빌드합니다. 지금은 C# 테스트가 네이티브 빌드보다 먼저 돌아 깨끗한 트리에서 실패합니다.
2. `tools/gates/AffectedTargets.ps1`: 바뀐 파일과 테스트의 연결을 두 개 더합니다. `install/*.ps1`은 `tools/tests/Test-InstallBuild.ps1`에, `purplex-hostkit`은 `purplex-rules-tests`에 연결합니다. rules 테스트가 hostkit 테스트 헤더를 include하기 때문입니다.
3. `.gitignore`: `*.local.json` 규칙이 Windows(대소문자 무시)에서 `appsettings.Local.json`을 무시합니다. `!purplex-agent/src/Purplex.Agent.Service/appsettings.Local.json` 예외가 필요합니다.
4. `docs/e2e-test-scenario.md`: S-12·S-30·S-36 행을 추가합니다. 스펙 승인 뒤에 하며, 게이트 spec-trace가 이 행을 요구합니다.
5. 구현 PR에서 갱신할 기준 문서: `docs/dev/build.md`(스크립트·출력 폴더), `docs/operations.md`(4.3·4.4절 표), 새 `docs/dev/rules-abi.md`(4.1절, ABI 기준 문서), PRD 7장 "규칙 해석 DLL" 행(함수 목록).

## 8. 승인 지점

사람이 승인해야 다음으로 넘어가는 지점입니다.

1. **스펙 승인**(이 문서와 `scenarios.md`). 승인 전에는 테스트와 구현을 시작하지 않습니다.
2. **새 NuGet 런타임 패키지** (`Directory.Packages.props`, 버전은 승인 시 최신 패치로 확인):

   | 패키지 | 버전(제안) | 쓰는 프로젝트 | 이유 |
   | --- | --- | --- | --- |
   | `Microsoft.Extensions.Hosting` | 8.0.1 | Service | 일반 호스트, DI(의존성 주입), 설정 계층(JSON·환경 변수·명령줄 공급자 포함), 수명 |
   | `Microsoft.Extensions.Hosting.WindowsServices` | 8.0.1 | Service | SCM 연동(서비스 시작·중지 신호). 콘솔에서는 아무 일도 하지 않음 |
   | `Serilog.Extensions.Hosting` | 8.0.0 | Service | Serilog를 호스트 로깅에 연결(PRD FR-LOG-01이 Serilog 지정). `Serilog` 본체는 이 패키지를 따라 함께 들어옴(전이 의존) |
   | `Serilog.Sinks.File` | 6.0.0 | Service | 날짜별 파일(`agent-.log` → `agent-YYYYMMDD.log`) |

   넣지 않는 것은 아래와 같습니다. Core·Infrastructure는 런타임 패키지를 쓰지 않습니다.

   - `System.CommandLine`: 프리뷰이고 명령이 하나뿐이라 직접 해석합니다.
   - `Serilog.Settings.Configuration`: 키 두 개만 직접 연결합니다.
   - 아키텍처 검사 라이브러리: 리플렉션으로 충분합니다.
   - 목 라이브러리: 규칙상 수작업 Fake를 씁니다.
3. **경계 계약 신설**: 4.1절 C ABI(시그니처·소유권·오류 표현·구조체 배치), 4.2절 fixture, 4.3절 설정 키·`PURPLEX_` 접두어, 4.4절 종료 코드·출력 문구, 4.5절 로그 형식을 새로 정합니다.
4. **안전 방향**: 내보낸 함수가 C++ 예외만 잡고 SEH는 잡지 않는 것입니다(Q10). 이 결정은 LSASS 안에서의 장애 방향에 직결됩니다.
5. **하네스 변경**(7절 후속 1~3, Architecture.Tests 신설 Q11): 판정 기준을 완화하지는 않지만 게이트 동작을 바꿉니다. 그래서 사람이 승인하고 `tools/fault-injection.ps1`로 확인합니다.
6. **게시 형태**(Q9): 자체 포함 여부가 MSI 크기와 .NET 보안 패치 경로를 정합니다.
7. **서비스 등록 시험**(S-30): 개발 PC가 아니라 테스트 VM에서 사람이 실행합니다.
8. git commit / push / PR: 사용자가 요청할 때만 합니다.

## 9. 확인 필요 질문

스펙을 쓸 때 정해야 했던 질문입니다. 각 질문에 권장 기본값을 적었습니다. 답이 없으면 권장안으로 진행하자고 제안합니다.

- **Q1. Phase 0 C 내보내기 범위와 결과 소유권** — 권장: 4.1절 함수 6개(버전, 검증, 판정·오류 수·오류 조회, 해제)를 둡니다. 소유권은 DLL이 할당하고 전용 해제 함수로 푸는 방식입니다. Phase 0 판정은 빈 문서와 1MB 상한만 거부하고 나머지는 통과시킵니다(BR-6). 근거는 정적 CRT로 힙이 모듈마다 다른 점, 결과의 길이가 변하는 점, R2입니다. 대안 "빈 규칙 fixture와 바이트가 같은 문서만 통과"는 JSON 파서 없이 공백과 키 순서에 민감해서, Phase 1에서 버릴 코드라 권장하지 않습니다.
- **Q2. `purplex-hostkit`을 Phase 0에 만들지** — 권장: 만듭니다(헤더 전용 INTERFACE 타깃). 내용은 `contract_samples.h`(`contracts/README.md`가 이미 이 경로를 지정)와 네이티브 테스트 표기(`PURPLEX_TEST`/`check_that`/`PURPLEX_SKIP`) 헤더뿐입니다. 공유 메모리 머리말과 `fault_barrier`는 Phase 2에서 만듭니다. 근거: Phase 0의 `@contract`(S-02)에 네이티브 fixture 리더가 필요합니다.
- **Q3. `purplex-ldap`·`purplex-rpc`는 빈 DLL만** — 권장: 예. `host/`에 빈 DLL 타깃만 둡니다. `core/`·`tests/`·`DllMain` 로직·내보내기는 Phase 2·3에서 만듭니다. `purplex-rules`·`purplex-hostkit` 링크 의존만 선언합니다(BR-45).
- **Q4. `install` 스크립트 범위** — 권장: BR-39의 8단계입니다. 1~5단계는 실제로 실행하고, 6~8단계(서명·MSI·MSI 서명)는 "건너뜀 (Phase 8에서 구현)" 경고를 냅니다(뒤에 7단계 MSI 생성은 INS-001이 구현했습니다). 정적 CRT 검사는 5단계에 포함합니다. 서명 인수는 Phase 8에서 추가합니다.
- **Q5. CI** — 권장: Phase 0의 "CI"는 로컬 `tools/run-gates.ps1 -All`과 `install/build.ps1`로 대신합니다. 원격 CI 파일은 원격과 플랫폼이 정해진 뒤 별도 HAR 스펙으로 만듭니다.
- **Q6. 설정 키 범위** — 권장: 4.3절 10개만 둡니다(경로 5, 로그 2, `AgentId`, `ProtectionMode`, `MetricsPort`). 나머지 키는 그 키를 쓰는 Phase가 검증 규칙·기본값 테스트와 함께 추가합니다. 근거: 쓰지 않는 키의 검증 규칙을 지금 정하면 추측이 됩니다.
- **Q7. 설정·로그 실패 정책** — 권장: 잘못된 값과 모르는 프로필은 시작 실패입니다(종료 코드 1, BR-27). 모르는 키는 경고만 남기고(BR-28), 로그 파일 실패는 계속 실행합니다(BR-36). 근거: 잘못된 값을 추측해 바꾸면(예 `ProtectionMode` 오타를 `Both`로) 의도와 다른 주입이 일어날 수 있고, 로그 실패로 보호를 멈출 이유는 없습니다. 대안 "잘못된 `LogLevel`만 `Information`으로 대체"는 규칙이 둘로 갈려 권장하지 않습니다.
- **Q8. 환경 변수 접두어와 `<ProgramFiles>` 기준** — 권장: 접두어는 `PURPLEX_`입니다. 접두어 없는 `Agent__*` 환경 변수가 우연히 끼어드는 것을 막습니다. `<ProgramFiles>`는 실행 파일 폴더입니다. 설치 위치에서는 PRD 값과 같고, 개발·테스트에서는 빌드 출력을 가리킵니다. 대안: PRD 글자 그대로 `C:\Program Files\PurpleXAgent`로 고정합니다.
- **Q9. 에이전트 게시 형태** — 권장: 자체 포함(self-contained) 단일 파일 `win-x64`로 게시하고, `purplex-rules.dll`은 별도 파일로 둡니다. 자체 포함은 .NET 런타임을 함께 묶어 내보내는 방식입니다. 근거: DC(도메인 컨트롤러)에 .NET 런타임 설치를 요구하지 않고, PRD 8장 Program Files 목록(실행 파일 하나)과 맞습니다. 대가: 파일 크기가 커지고(수십 MB), .NET 보안 패치를 우리 릴리스로 내야 합니다. 대안: 프레임워크 종속입니다(.NET 8 런타임을 MSI 선행 조건으로).
- **Q10. 내보내기 울타리가 SEH(접근 위반)도 잡을지** — 권장: 잡지 않습니다(C++ 예외만). 근거: LSASS에서 메모리 손상을 삼키면 손상된 상태로 계속 돌 수 있습니다. FR-RULE-28 "모두 잡아"가 SEH를 포함하는지는 Phase 1 퍼징 결과와 함께 다시 정합니다. 안전 방향이므로 사람 승인이 필요합니다.
- **Q11. `Purplex.Agent.Architecture.Tests`(A1~A12, `KnownDebt.cs`)를 Phase 0에 만들지** — 권장: 만듭니다. C# 프로젝트가 처음 생기는 지금이 부채(일단 인정해 둔 규칙 위반) 0에서 시작할 수 있는 때입니다. 다만 A1~A12의 정확한 정의가 문서에 없습니다(`docs/harness-guide.md` 8.3절은 목록만). 그래서 메인 세션이 별도 HAR 스펙으로 정의하고 같은 PR에 넣기를 권장합니다.
- **Q12. 하네스 후속(7절 1~3)을 같은 PR에서 메인 세션이 처리할지** — 권장: 예. 특히 1(게이트 순서)이 없으면 C# P/Invoke 테스트가 깨끗한 트리에서 실패하고, 3(`.gitignore`)이 없으면 `appsettings.Local.json`이 커밋되지 않습니다.
- **Q13. 호스팅 서비스가 시작 중 예외를 던질 때의 종료 코드·로그** — 지금 스펙에 규칙이 없습니다(4.4절 표에 행 없음). 권장: Phase 0에서는 정하지 않고, 호스팅 서비스가 실제로 늘어나는 Phase(5 포털 연결 또는 7 상태 판정)의 스펙에서 정합니다. 근거: Phase 0의 유일한 호스팅 서비스는 시작·종료 로그만 쓰므로 실패 경로를 시험할 실제 입력이 없습니다. 시험하려면 테스트 전용 주입 지점을 제품 코드에 더해야 합니다. 그래서 S-42는 시작 실패 대신 호스트의 로거 팩터리로 연결을 확인합니다.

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
| 2026-11-05 | 문장만 쉽게 고침(동작·값·시나리오 변경 없음). "쉽게 말하면" 문단 추가, "정본"을 "기준 문서"로 통일 | 사용자 지시: 초보 개발자도 이해할 수 있게 풀어서 설명 |
| 2026-11-05 | 문장만 고침(동작·테스트 변경 없음): 목표 7·범위 밖·Q4의 MSI 설명, 배경의 시점, 테스트 프로젝트 3개, AC-11 "BR-16 표", AC-33 오류 문구를 BR-26에 추가(코드·S-38에 이미 있는 문구) | 문서 대조에서 찾은 낡은 값 |
| 2026-11-05 | S-36의 내보내기 수를 29개에서 36개로 변경 | LDAP-001 4.2절이 함수 7개를 더함(승인 지점 5) |
| 2026-11-05 | 태그 이름만 바꿈: `@functional`을 `@feature`로 바꿨습니다(23줄). 시나리오 문장, 테스트, 동작은 그대로입니다 | HAR-002 BR-56: `@functional`이 새 등급 이름이 되어 지금 태그의 이름을 바꿈 |
| 2026-11-05 | S-36의 내보내기 수를 36개에서 37개로 변경 | LDAP-001 BR-99가 함수 `purplex_rules_result_updated_at`을 더함(승인 지점 5). 시나리오는 이미 37개였고 이력만 빠져 있어 Phase 2a 코드 리뷰 때 적음 |
| 2026-11-30 | S-36의 내보내기 수를 37개에서 36개로 변경(RULE-002 11개 → 10개) | COLL-001 BR-6이 `purplex_rules_policy_rule_json`을 없앰(COLL-001 승인 지점 2) |
| 2026-12-05 | BR-40의 건너뜀 사유를 단계마다 정하는 `<사유>`로 바꾸고 서명 빌드의 끝 줄을 적음, BR-44에 서명 인수를 반영, S-33의 6·8단계 줄을 `건너뜀 (서명 인수 없음)`으로 변경 | INS-004 승인, 서명·버전 리소스(INS-004 10장) |
