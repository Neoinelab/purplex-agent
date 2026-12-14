# INS-002 설치 때 하는 일 (MSI 속성, `setup` 명령, 예시 규칙, 서비스 등록, 재부팅 억제)

상태: implemented

**쉽게 말하면**: 지금 MSI(Windows 설치 파일)는 파일만 복사해서, 설치해도 에이전트가 서비스로 등록되지 않고 설정·토큰·규칙 파일도 생기지 않습니다. 이 스펙은 MSI가 설치 옵션을 받아 설정 파일과 포털 토큰 파일, 빈 규칙 파일, 데이터 폴더 권한, 심볼 캐시 폴더 권한을 준비하고, 예시 규칙을 넣고, 서비스를 등록해 시작하게 만듭니다. 판단하는 부분은 `purplex-agent.exe`의 새 하위 명령 `setup` 안의 순수 로직으로 두어 개발 PC에서 설치 없이 C# 테스트로 확인하고, 제거·업그레이드 정리와 코드 서명은 뒤 조각(INS-003, INS-004)에서 합니다.

- 배경: PRD 16.2절 Phase 8(설치와 출시)이 크므로 16.4절 "단계 크기 조절"에 따라 셋으로 나눕니다(1.3절). 이 스펙은 그 첫 조각입니다. 요청은 `artifacts/00-input.md`("continue", Phase 7 다음 단계)입니다.
- 크기: **대**입니다. 설치 영역이고, 설치 프로그램과 에이전트 사이에 새 경계(명령줄, 설정 덮어쓰기 파일, 토큰 파일 쓰는 쪽, 서비스 환경 값)가 생기며, INS-001의 기대값이 바뀝니다.
- 관련 기준 문서: PRD 5.10절(FR-INSTALL-01~07·12), FR-RULE-22, FR-LDAP-18, 4.2절, 5.9절 설정 표, 8장, 313줄 "폐쇄망 주의"(심볼 캐시 폴더), D-41·D-45; INS-001(패키지 정의·허용 목록), AGT-001(설정 겹쳐 읽기 순서), PORTAL-001 4.5절(토큰 파일), HEALTH-001 BR-38~BR-43(`offsets`), LDAP-002 BR-41·BR-45(표시 파일 권한 방식).
- clean-room(기존 제품을 베끼지 않고 새로 설계하는 규칙): 기존 제품의 설치 프로젝트와 Custom Action 소스를 열지 않고 정했습니다. Custom Action을 별도 프로젝트로 두지 않고 에이전트 실행 파일의 하위 명령 하나로 다시 설계합니다(Q1).

## 1. 목표 / 범위 밖

### 1.1 목표

1. MSI가 설치 옵션 9개를 MSI 속성으로 받습니다(FR-INSTALL-03의 8개와 `PORTAL_TOKEN`).
2. MSI가 파일을 복사한 직후 `purplex-agent.exe setup`을 한 번 실행합니다. 이 명령이 속성을 검증하고, 아래를 순서대로 준비합니다(FR-INSTALL-04).
   - 데이터 폴더 `C:\ProgramData\PurpleXAgent`와 그 권한
   - 설정 덮어쓰기 파일 `appsettings.override.json`
   - 포털 토큰 파일 `.portal-token`
   - 빈 규칙 파일 `ldap-rules.json`·`rpc-rules.json`(없을 때만)
   - 인증서 폴더 `certs\`
   - 심볼 캐시 폴더 `C:\Symbols`와 그 권한
   - (선택) 함수 주소 계산
3. MSI가 예시 규칙 19개를 `C:\ProgramData\PurpleXAgent\rules\samples\`에 설치합니다(FR-RULE-22, D-45).
4. MSI가 Windows 서비스 `PurplexAgent`를 등록·시작합니다. 자동(지연) 시작이고, 실패하면 5초 뒤 재시작합니다(FR-INSTALL-05).
5. MSI가 DC를 재부팅하지 않고, 잠긴 파일이 있으면 종료 코드 3010으로 끝납니다. Restart Manager가 다른 프로그램을 멈추지 않게 합니다(FR-INSTALL-06, FR-LDAP-18).

### 1.2 범위 밖

| 항목 | 들어갈 곳 |
| --- | --- |
| 제거 때의 정리: 제거 표시 파일, LDAP DLL 빼기 신호 켜기, `filters remove`, `unregister`, 데이터 폴더·토큰 삭제 정책(FR-INSTALL-08, FR-LDAP-17의 켜는 쪽, PORTAL-001 BR-58의 "제거 중" 입력) | [INS-003](../INS-003-uninstall-upgrade/spec.md) |
| 설치 화면, 이전 입력값 저장(`HKLM\Software\PurpleXAgent\Settings`)과 미리 채우기(FR-INSTALL-03의 화면 부분, FR-INSTALL-07) | [INS-003](../INS-003-uninstall-upgrade/spec.md): 이전 입력값은 `setup`이 저장하고 씀(INS-003 BR-38~BR-44), 설치 화면과 화면의 미리 채우기는 [INS-005](../INS-005-install-screens/spec.md)(2026-12-07, INS-003 Q12의 결정을 바꿈) |
| 코드 서명·MSI 서명(FR-INSTALL-11), 네이티브 DLL 버전 리소스와 릴리스마다 버전 올리기 확인(FR-INSTALL-09), 재부팅 5회 수용 시험 정리(FR-INSTALL-12) | INS-004 |
| 인증서 파일(샘플 포함)을 MSI에 넣는 일 | 넣지 않음(Q3) |
| `NtdsaiOffsets` 설정 키 | 만들지 않음(Q11). 계산 결과는 설치 기록에만 남김 |
| `rpc-platform-filters.json` 빈 파일 만들기 | 만들지 않음. PRD FR-INSTALL-04가 두 파일만 적고, 파일이 없을 때의 동작은 RPC-005가 정함 |

이 조각을 마친 MSI도 **테스트 VM 전용**입니다. 제거할 때 LDAP DLL이 LSASS에 남고 데이터 폴더가 남기 때문입니다. 이 제거 정리는 [INS-003](../INS-003-uninstall-upgrade/spec.md)이 더합니다. INS-003을 마친 MSI도 서명이 없으므로 테스트 VM 전용입니다(서명은 INS-004).

### 1.3 Phase 8 나눔 (권장안)

| 조각 | 범위 | 자동 시험 | 사람이 할 일 | 순서 |
| --- | --- | --- | --- | --- |
| INS-002(이 스펙) | 1.1절 | C# unit·feature, `Test-InstallBuild.ps1`, integration(실제 DPAPI·폴더 권한) | 테스트 VM 설치 시험, 보안 결정 확인(8장) | 1 |
| INS-003 제거·업그레이드·설치 화면 | 1.2절 첫 두 행 | 제거 순서 계획·표시 파일·"제거 중" 입력·이전 입력값 C# 시험, 패키지 정의 시험 | 테스트 VM 제거·업그레이드 시험, 데이터 남김 정책 확인 | 2 |
| INS-004 서명·출시 | 1.2절 셋째 행 | `build.ps1` 6·8단계 인수·건너뜀 시험, 버전 리소스 시험 | 서명 인증서·타임스탬프 주소 준비, 서명된 MSI의 DC 시험, 재부팅 5회 | 3 |

INS-003과 INS-004는 서로 다른 파일을 주로 건드리지만 둘 다 `PurplexAgent.wxs` 허용 목록 시험을 바꾸므로 차례로 진행하기를 권합니다.

## 2. 용어

- **MSI 속성**: MSI에 넘기는 이름=값 쌍입니다. 예: `msiexec /i PurplexAgent-2.0.0.msi /qn PROTECTION_MODE=Ldap`. 대문자 이름은 명령줄에서 바꿀 수 있는 공개 속성입니다.
- **Custom Action**: MSI가 설치 도중 실행하는 추가 작업입니다. 이 스펙은 설치된 `purplex-agent.exe`를 실행하는 Custom Action 하나만 씁니다. 제거용 Custom Action 셋은 INS-003이 더합니다.
- **지연 실행(deferred)**: Custom Action이 설치 계획을 다 세운 뒤 실제로 파일을 바꾸는 단계에서 도는 방식입니다. `Impersonate="no"`이면 설치하는 사용자가 아니라 SYSTEM 계정으로 돕니다.
- **롤백**: 설치 중 실패가 나면 MSI가 그때까지 한 파일 복사·서비스 등록을 되돌리는 일입니다. `setup`이 데이터 폴더에 쓴 파일은 MSI가 모르므로 되돌리지 않습니다.
- **Restart Manager**: 바꿀 파일을 쓰고 있는 프로그램을 MSI가 멈췄다가 다시 띄우게 해 주는 Windows 기능입니다.
- **설정 덮어쓰기 파일**: `appsettings.override.json`입니다. 에이전트는 `appsettings.json` → `appsettings.{프로필}.json` → 이 파일 → 환경 변수 → 명령줄 순으로 설정을 겹쳐 읽습니다(FR-CONFIG-01, AGT-001).
- **연결 지점(reparse point)**: 폴더처럼 보이지만 실제로는 다른 위치를 가리키는 파일 시스템 항목입니다. 정션(junction)과 심볼릭 링크가 여기에 듭니다.
- **보호된 DACL**: 부모 폴더의 권한을 물려받지 않도록 상속을 끊은 권한 목록입니다. DACL은 `docs/glossary.md`에 있습니다.
- **`<ProgramData>`**: `C:\ProgramData\PurpleXAgent`입니다(PRD 5.9절과 같은 뜻). 실제 값은 Windows의 공용 데이터 폴더(`%ProgramData%`) 아래 `PurpleXAgent`입니다.
- **설치 폴더**: `purplex-agent.exe`가 있는 폴더, 곧 `C:\Program Files\PurpleXAgent`입니다.

## 3. 동작 규칙

### 3.1 MSI 속성

이 절은 MSI가 받는 설치 옵션과 그 기본값을 정합니다.

- BR-1: MSI는 공개 속성 9개를 받습니다. `SERVER_PORTAL_URL`, `PROTECTION_MODE`, `AGENT_PROFILE`, `AGENT_ID`, `USE_TLS`, `GRPC_TLS`, `TLS_CERT_DIR`, `RUN_OFFSET_EXTRACTION`, `PORTAL_TOKEN`입니다. `REBOOT`는 INS-001 BR-22 그대로입니다. 제거 때 쓰는 속성 `KEEP_DATA`는 INS-003 BR-17이 정하며 `setup`에는 넘기지 않습니다.
- BR-2: 9개 속성은 모두 `Secure="yes"`입니다. 그래야 UAC가 켜진 서버나 관리 배포에서도 명령줄 값이 지연 실행 단계까지 전달됩니다.
- BR-3: `Property` 표에 기본값이 있는 속성은 `RUN_OFFSET_EXTRACTION`(`0`) 하나뿐입니다. 나머지 8개는 `Property` 표에 값을 두지 않으며, 비어 있으면 BR-14 표대로 처리합니다. 그중 저장하는 설치 입력값은 먼저 이전 입력값을 씁니다(INS-003 BR-38·BR-39). `AGENT_PROFILE`의 기본값 `Production`은 `Property` 표가 아니라 `setup`의 합치기가 채웁니다(INS-003 BR-39).
- BR-4: `PORTAL_TOKEN`은 `Hidden="yes"`입니다. MSI의 자세한 기록(`/l*v`)에 값 대신 별표가 남습니다.
- BR-5: 설치 화면은 [INS-005](../INS-005-install-screens/spec.md)가 정합니다. 화면 설치는 사용자가 고른 값을 같은 MSI 속성에 넣고, 화면 없는 설치(`/qn`)와 기본 진행 표시만 있는 설치(`/qb`, `/passive`)는 명령줄 속성을 그대로 씁니다. 어느 쪽이든 `setup`이 받는 속성은 같습니다.

### 3.2 `setup` 명령과 MSI의 호출

이 절은 MSI가 에이전트 실행 파일을 어떻게 부르고, 명령이 인수를 어떻게 읽는지 정합니다.

- BR-6: `purplex-agent.exe`는 새 하위 명령 `setup`을 갖습니다. 형식은 `purplex-agent setup <이름>=<값> ...`이고, BR-1의 9개 이름이 각각 정확히 한 번 나와야 합니다. 이름은 대소문자를 구분하고, 순서는 상관없습니다. 값은 첫 `=` 뒤의 글자 전체이며 비어 있어도 됩니다.
- BR-7: 인수가 BR-6을 어기면 `setup`은 아무것도 만들거나 쓰지 않고 표준 오류에 한 줄을 쓴 뒤 종료 코드 2로 끝납니다. 문구는 아래와 같습니다. 여러 개가 어긋나면 처음 만난 하나만 씁니다.
  - 모르는 이름, `=`이 없는 인수, 같은 이름이 두 번, 값에 큰따옴표가 있거나 값이 역슬래시로 끝나는 인수(BR-12): `사용 오류: <n>번째 인수의 형식이 올바르지 않습니다`. `<n>`은 어긋난 인수의 순서이고 1부터 셉니다.
  - 빠진 이름(BR-1 순서로 처음 빠진 것): `setup 인수가 없습니다: <이름>`. 이 줄에는 정해진 속성 이름만 있고 받은 값은 없습니다.
  - 오류 줄에는 받은 인수의 **값을 어떤 경우에도 싣지 않습니다**. 인수의 이름도 싣지 않고 순서만 씁니다. 까닭은 BR-12에 있습니다: 앞 인수가 `\`로 끝나거나 `"`를 담으면 Windows가 뒤 인수들을 한 인수로 붙이므로, 어긋난 인수 하나 안에 `PORTAL_TOKEN` 값이 섞여 들어올 수 있어 "토큰으로 시작하는 인수만 가린다"는 방식으로는 토큰을 지킬 수 없기 때문입니다.
  - 인수를 앞에서부터 보며 어긋난 첫 인수를 찾고, 어긋난 인수가 없을 때만 빠진 이름을 봅니다.
- BR-8: `setup`은 `--help`의 도움말에 나오지 않습니다. 설치 프로그램 전용이기 때문입니다(Q10). 다른 명령(`validate`, `injection`, `filters`, `status`, `offsets`)과 설정 인수만 있는 실행의 해석은 바뀌지 않습니다.
- BR-9: MSI는 `setup`을 Custom Action 하나로 부릅니다. 값은 4.3절 표와 같습니다. 핵심은 다음과 같습니다.
  - 설치된 `purplex-agent.exe`(`File` Id `AgentExe`)를 실행합니다.
  - 지연 실행이고 SYSTEM으로 돌며(`Impersonate="no"`), 종료 코드가 0이 아니면 설치가 실패합니다(`Return="check"`).
  - `HideTarget="yes"`로 명령줄이 MSI 기록에 남지 않습니다.
  - 순서는 `InstallServices` 바로 뒤(`StartServices` 전)이고(INS-003 BR-46), 조건은 `NOT REMOVE~="ALL"`입니다. 그래서 새 설치·재설치·업그레이드 때 돌고 제거 때는 돌지 않습니다.
- BR-10: `setup`은 서비스 등록(`InstallServices`) 바로 뒤에 돌고 서비스 시작(`StartServices`)보다 먼저 끝납니다(INS-003 BR-46). 서비스가 처음 시작할 때 설정·토큰·규칙 파일과 서비스 환경 값이 이미 있습니다.
- BR-11: `setup`이 0이 아닌 코드로 끝나면 MSI는 오류 1603으로 끝나고 파일 복사와 서비스 등록을 롤백합니다. `setup`이 그때까지 데이터 폴더에 만든 것(BR-41의 기록 파일 포함)은 남습니다.
- BR-12: MSI는 각 값을 큰따옴표로 감싸 넘깁니다(4.3절). 그래서 값에 큰따옴표(`"`)가 있거나 값이 역슬래시(`\`)로 끝나면 Windows의 인수 나누기 규칙 때문에 인수 경계가 어긋납니다. 이때 `setup`은 BR-7의 사용 오류로 끝나고 설치가 실패합니다.
  - 예 1(끝 역슬래시): `TLS_CERT_DIR=D:\certs\`는 끝의 `\"`가 따옴표 글자로 읽혀 뒤 인수와 붙습니다. `... "TLS_CERT_DIR=D:\certs\" "RUN_OFFSET_EXTRACTION=0" "PORTAL_TOKEN=s3cret"`처럼 이어지면 일곱 번째 인수가 `TLS_CERT_DIR=D:\certs" RUN_OFFSET_EXTRACTION=0 PORTAL_TOKEN=s3cret` 하나로 합쳐지고, 값에 `"`가 있으므로 `사용 오류: 7번째 인수의 형식이 올바르지 않습니다`로 끝납니다. 합쳐진 인수 안에 토큰이 있어도 오류 줄에는 값이 나오지 않습니다.
  - 예 2(따옴표): `AGENT_ID=a"b`는 값에 `"`가 있으므로 같은 문구로 끝납니다(`<n>`은 그 인수의 순서).
  - 운영자는 `D:\certs`처럼 끝 역슬래시 없이, 값에 큰따옴표 없이 줍니다.

### 3.3 속성 검증

이 절은 `setup`이 무엇을 받고 무엇을 거부하는지 정합니다. 에이전트가 같은 값을 설정으로 읽을 때와 같은 기준을 씁니다. 설치는 통과했는데 서비스가 설정 오류로 시작하지 못하는 일을 막기 위해서입니다.

- BR-13: `setup`은 9개 값을 모두 검증한 뒤에야 BR-42 표의 2단계 이후(설정 덮어쓰기 파일부터)를 시작합니다. 하나라도 틀리면 설정 덮어쓰기 파일, 토큰 파일, 규칙 파일, 인증서 폴더, 심볼 캐시 폴더를 건드리지 않고 서비스 환경 값과 설치 입력값 레지스트리도 쓰지 않은 채 종료 코드 1로 끝납니다. 검증하는 값은 속성과 이전 입력값, 기본값을 합친 값입니다(INS-003 BR-39).
- BR-14: 각 값의 뜻과 허용 범위는 아래 표와 같습니다. "비어 있음"은 값이 빈 글자라는 뜻입니다. "비어 있으면" 칸은 속성이 비어 있고 쓸 이전 입력값도 없을 때의 처리입니다(INS-003 BR-39). 대소문자 무시는 `OrdinalIgnoreCase` 비교입니다.

  | 이름 | 비어 있으면 | 받는 값 | 허용 문구 |
  | --- | --- | --- | --- |
  | `SERVER_PORTAL_URL` | 주지 않음 | 에이전트 `ServerPortalUrl` 검증을 통과하는 값(PORTAL-001 BR-1) | `http:// 또는 https://로 시작하고 사용자 정보·쿼리·조각이 없는 절대 URL` |
  | `PROTECTION_MODE` | 주지 않음 | `Ldap`, `Rpc`, `Both`(대소문자 무시) | `Ldap, Rpc, Both` |
  | `AGENT_PROFILE` | `Production` | `Local`, `Dev`, `Production`(대소문자 무시) | `Local, Dev, Production` |
  | `AGENT_ID` | 주지 않음 | 공백만 있는 값이 아닌 글자(`auto` 포함) | `auto 또는 비어 있지 않은 이름` |
  | `USE_TLS`, `GRPC_TLS` | 주지 않음 | `1`, `0`, `true`, `false`(대소문자 무시) | `1, 0, true, false` |
  | `TLS_CERT_DIR` | `<ProgramData>\certs` | 드라이브부터 쓴 절대 경로(`Path.IsPathFullyQualified`가 참) | `절대 경로` |
  | `RUN_OFFSET_EXTRACTION` | `0`과 같음 | `0`, `1` | `0, 1` |
  | `PORTAL_TOKEN` | 주지 않음 | 앞뒤 공백을 뺀 뒤 비어 있지 않고 공백·제어 문자가 없는 글자(PORTAL-001 BR-8) | `공백·제어 문자가 없는 글자` |

  `AGENT_PROFILE`은 비어 있으면 이전 입력값을 쓰고, 그것도 없으면 `Production`입니다. 늘 값을 채우는 까닭은, 빈 값이 서비스 환경 값으로 들어가면 에이전트가 조용히 `Local` 프로필을 쓰기 때문입니다(BR-53).
- BR-15: 틀린 값마다 한 줄을 씁니다. 형식은 에이전트의 설정 오류 문구(AGT-001)와 같고, 이름 자리에 MSI 속성 이름을 씁니다.
  - 형식: `설정 오류: <이름> 값 '<값>'이(가) 올바르지 않습니다 (허용: <허용 문구>)`
  - 예: `PROTECTION_MODE=ldpa`이면 `설정 오류: PROTECTION_MODE 값 'ldpa'이(가) 올바르지 않습니다 (허용: Ldap, Rpc, Both)`
  - 줄 순서는 BR-1의 이름 순서입니다.
- BR-16: `PORTAL_TOKEN`이 틀리면 `<값>` 자리에 `(숨김)`을 씁니다. 예: `설정 오류: PORTAL_TOKEN 값 '(숨김)'이(가) 올바르지 않습니다 (허용: 공백·제어 문자가 없는 글자)`.

### 3.4 설정 덮어쓰기 파일

이 절은 설치 옵션을 에이전트 설정으로 옮기는 파일을 정합니다.

- BR-17: `setup`은 설치 폴더(`setup`을 실행한 `purplex-agent.exe`가 있는 폴더)에 `appsettings.override.json`을 씁니다. 에이전트가 이 파일을 읽는 폴더와 같습니다. 새 설치·재설치·업그레이드마다 덮어씁니다.
  - **이전 입력값(INS-003이 한계를 해결)**: INS-003 전에는 업그레이드·재설치·복구 때 속성을 다시 주지 않으면 설치 때 준 값이 기본값으로 돌아갔습니다. INS-003부터 `setup`은 설치 입력값 7개를 `HKLM\Software\PurpleXAgent\Settings`에 저장하고, 속성이 비어 있으면 저장된 값을 씁니다(INS-003 BR-38~BR-44). 이 파일의 내용은 그렇게 합친 값으로 만듭니다(INS-003 BR-48). 토큰은 저장하지 않으며, `PORTAL_TOKEN`을 주지 않으면 기존 토큰 파일이 그대로 남습니다(BR-25).
- BR-18: 파일은 BOM 없는 UTF-8 JSON 객체 하나이고, 최상위 키는 `Agent` 하나입니다. `Agent` 안의 키는 아래 순서로, "주지 않음"인 값의 키는 빼고 씁니다. 표의 "출처" 값은 속성과 이전 입력값, 기본값을 합친 값입니다(INS-003 BR-39·BR-48).

  | 순서 | 키 | 값 | 출처 |
  | --- | --- | --- | --- |
  | 1 | `ServerPortalUrl` | 받은 글자 그대로(문자열) | `SERVER_PORTAL_URL` |
  | 2 | `ProtectionMode` | `Ldap`·`Rpc`·`Both` 중 표준 표기(문자열) | `PROTECTION_MODE` |
  | 3 | `AgentId` | 받은 글자 그대로(문자열) | `AGENT_ID` |
  | 4 | `PortalTls` | `1`·`true`면 `true`, `0`·`false`면 `false`(JSON 참·거짓) | `USE_TLS` |
  | 5 | `GrpcTls` | 위와 같음 | `GRPC_TLS` |
  | 6 | `GrpcTlsCertPath` | `<인증서 폴더>\client.crt`(문자열, 늘 씀) | `TLS_CERT_DIR` |
  | 7 | `GrpcTlsKeyPath` | `<인증서 폴더>\client.key`(문자열, 늘 씀) | `TLS_CERT_DIR` |
  | 8 | `GrpcTlsCaCertPath` | `<인증서 폴더>\collector-ca.crt`(문자열, 늘 씀) | `TLS_CERT_DIR` |

  `<인증서 폴더>`는 `TLS_CERT_DIR`의 값이고, 비어 있으면 `<ProgramData>\certs`입니다. 파일 이름 셋은 PRD 8장의 `certs\` 내용과 같습니다.
  - 예: `SERVER_PORTAL_URL=https://portal.example:8443`, `PROTECTION_MODE=ldap`, `USE_TLS=1`이고 나머지가 비어 있으면, `Agent`의 키는 `ServerPortalUrl`(`https://portal.example:8443`), `ProtectionMode`(`Ldap`), `PortalTls`(`true`), `GrpcTlsCertPath`(`C:\ProgramData\PurpleXAgent\certs\client.crt`), `GrpcTlsKeyPath`(`...\client.key`), `GrpcTlsCaCertPath`(`...\collector-ca.crt`) 여섯 개입니다.
- BR-19: `setup`은 같은 폴더의 임시 파일에 다 쓴 뒤 이름을 바꿔 기존 파일을 대체합니다. 에이전트가 반쯤 쓴 파일을 읽지 않게 하기 위해서입니다.
- BR-20: BR-18로 만든 파일을 에이전트의 설정 겹쳐 읽기(AGT-001)로 읽으면 설정 오류가 없고, 각 키의 값이 BR-18 표와 같습니다.
- BR-21: MSI는 제거할 때 설치 폴더의 `appsettings.override.json`을 지웁니다(`RemoveFile`, `On="uninstall"`). 이 파일은 MSI가 복사한 파일이 아니라서, 지우지 않으면 제거 뒤 설치 폴더가 남아 INS-001 S-35가 깨지기 때문입니다.

### 3.5 포털 토큰 파일

이 절은 PORTAL-001 4.5절 토큰 파일의 **쓰는 쪽**을 정합니다. 읽는 쪽은 이미 있습니다.

- BR-22: `PORTAL_TOKEN`이 주어지면 `setup`은 `<ProgramData>\.portal-token`을 씁니다. 내용은 앞뒤 공백을 뺀 토큰의 UTF-8 바이트를 DPAPI 컴퓨터 범위(`CRYPTPROTECT_LOCAL_MACHINE`)로 암호화한 바이트 전체이고, 보조 엔트로피는 UTF-8 `Purplex.Agent.PortalToken.v1`입니다(PORTAL-001 4.5절과 같은 값). 이미 파일이 있으면 덮어씁니다.
- BR-23: 토큰 파일의 권한은 보호된 DACL이고, `SYSTEM`과 `Administrators`에게만 전체 권한을 줍니다. 파일에는 숨김 특성을 켭니다(PRD 8장 "숨김").
  - 까닭: 컴퓨터 범위 DPAPI는 그 컴퓨터의 어떤 프로세스든 풀 수 있습니다. 그래서 파일을 읽을 수 있는 사람을 줄이는 것이 토큰을 지키는 유일한 장치입니다.
- BR-24: `setup`은 같은 폴더의 임시 파일을 BR-23의 권한으로 먼저 만든 뒤 내용을 쓰고, 이름을 바꿔 대체합니다. 권한이 넓은 순간이 없게 하기 위해서입니다.
- BR-25: `PORTAL_TOKEN`이 주어지지 않으면 `setup`은 제품에 들어 있는 기본 토큰을 BR-22~BR-24의 방법으로 토큰 파일에 씁니다. 이미 있는 파일도 덮어씁니다. 설치·재설치·업그레이드마다 같습니다. 기록에는 `완료: 포털 토큰 (내장 값)`을 씁니다. 기본 토큰 값은 코드 한 곳(`DefaultPortalToken`)에만 두고 문서·기록·테스트에는 적지 않습니다(2026-12-10 사용자 지시).
- BR-60: `purplex-agent set-token "PORTAL_TOKEN=<값>"`은 토큰만 바꿉니다. 인수는 이 하나입니다. 모양이 다르면 종료 코드 2, 값이 비었거나 공백·제어 문자가 있으면 종료 코드 1이며 둘 다 아무것도 바꾸지 않습니다.
- BR-61: 값이 맞으면 BR-22~BR-24의 방법으로 토큰 파일만 다시 쓰고, 서비스가 돌고 있으면 멈췄다가 다시 시작합니다(에이전트는 토큰을 시작할 때 한 번만 읽습니다). 멈춰 있으면 시작하지 않습니다. 쓰기나 다시 시작에 실패하면 종료 코드 3입니다. 결과 줄은 표준 출력과 `<ProgramData>\token-change.log`에 쓰고 토큰 값은 싣지 않습니다.
- BR-62: MSI에 `TOKEN_ONLY=1`을 주면 이미 설치한 같은 패키지에서 `setup` 대신 `set-token`을 부릅니다. 설치되지 않았거나(업그레이드 포함) `PORTAL_TOKEN`이 없으면 설치를 시작하기 전에 거부합니다.
- BR-63: 지연 자동 시작과 "실패하면 5초 뒤 다시 시작(세 번 모두), 하루 뒤 횟수 초기화"는 설치 중 `sc.exe`로 설정합니다. MSI 내장 `ServiceConfig`·`ServiceConfigFailureActions`는 쓰지 않습니다. 설치가 `Service 'Purplex Agent' could not be configured`(오류 1939)로 멈추기 때문입니다.
- BR-64: `CLEAN_INSTALL=1`이면 `setup` 앞에서 `purplex-agent clean-data`가 데이터 폴더의 이전 내용(규칙, 로그, 큐, 토큰, 데이터 폴더 안 인증서)을 지우고, 이번 설치가 놓은 `rules\samples`만 남깁니다. 설치 화면의 Reinstall이 이 속성을 켭니다. 속성 없는 업그레이드는 데이터를 남깁니다. 지우지 못한 항목은 `clean-data.log`에 적고 설치는 계속합니다.
- BR-26: 토큰 값은 `setup`의 표준 출력·표준 오류, 설치 기록 파일(BR-41), 예외 메시지 어디에도 들어가지 않습니다. 토큰을 글자로 보여야 하는 자리에는 `(숨김)`을 씁니다. 사용 오류 줄(BR-7)에는 인수의 값을 어떤 경우에도 싣지 않으므로 어긋난 인수 안에 토큰이 섞여 있어도 나가지 않습니다. 토큰 단계가 실패했을 때의 `<이유>`는 예외 메시지가 아니라 예외 형식 이름입니다(예: `UnauthorizedAccessException`).

### 3.6 데이터 폴더, 빈 규칙 파일, 인증서 폴더

이 절은 서비스가 처음 시작할 때 필요한 폴더와 파일을 정합니다.

- BR-27: `setup`은 데이터 폴더 `<ProgramData>`가 없으면 만듭니다. 있든 없든 권한을 보호된 DACL로 맞춥니다. `SYSTEM`과 `Administrators`에게 전체 권한을 주고 하위 폴더·파일로 물려주며(`ContainerInherit`, `ObjectInherit`), 소유자는 `Administrators`입니다.
  - 그래서 상속을 쓰는 하위 항목(로그, 규칙, 인증서, 예시 규칙)도 같은 권한이 됩니다. 스스로 보호된 DACL을 가진 하위 항목(WAL 폴더, 크래시 반복 방지 표시 파일, 토큰 파일)은 바뀌지 않습니다.
  - 까닭: Windows 기본 권한은 일반 사용자가 `C:\ProgramData` 아래 폴더를 만들고 그 안에 쓸 수 있게 둡니다. 규칙 파일과 토큰이 있는 폴더를 관리자만 바꿀 수 있게 하기 위해서입니다.
- BR-28: 데이터 폴더가 이미 있는데 연결 지점이면 `setup`은 권한을 바꾸지 않고 `실패: 데이터 폴더 (연결 지점입니다)`를 쓴 뒤 종료 코드 3으로 끝납니다. 다른 곳을 가리키는 폴더에 권한과 파일을 쓰지 않기 위해서입니다.
- BR-29: 데이터 폴더가 이미 있고 소유자가 `SYSTEM`도 `Administrators`도 아니면 `setup`은 권한을 바꾸지 않고 `실패: 데이터 폴더 (소유자가 SYSTEM이나 Administrators가 아닙니다)`를 쓴 뒤 종료 코드 3으로 끝납니다. 일반 사용자가 설치 전에 미리 만든 폴더(그 안에 심어 둔 규칙 파일 포함)를 그대로 믿지 않기 위해서입니다. 소유자 판단은 LDAP-002 BR-45와 같습니다.
  - MSI가 예시 규칙을 복사하면서 만든 데이터 폴더는 소유자가 `SYSTEM` 또는 `Administrators`이므로 이 규칙에 걸리지 않습니다.
- BR-30: `setup`은 `<ProgramData>\rules\`가 없으면 만듭니다(권한은 상속).
- BR-31: `setup`은 `<ProgramData>\rules\ldap-rules.json`과 `<ProgramData>\rules\rpc-rules.json`이 **없을 때만** 만듭니다. 같은 이름의 파일이나 폴더가 있으면 그대로 둡니다. 만들 때는 "새로 만들기"로 열어, 그 사이에 생긴 파일을 덮어쓰지 않습니다.
  - 내용은 `contracts/rules/ldap-install-default.json`, `contracts/rules/rpc-empty.json`과 바이트가 같습니다. 곧 `apiVersion` `purplex/v1`, `kind` `LdapRuleSet`(또는 `RpcRuleSet`), `rules` `[]`입니다. LDAP 파일에는 `settings.inputLimits` 기본값 6개도 적습니다(LDAP-008).
  - 이 내용은 `purplex-rules.dll` 검증을 통과하고 규칙 수가 0입니다.
- BR-32: `setup`은 기존 규칙 파일과 `.bak` 파일, `rpc-platform-filters.json`을 읽거나 바꾸지 않습니다. 업그레이드해도 운영자의 규칙이 그대로 남습니다.
- BR-33: `TLS_CERT_DIR`이 비어 있으면 `setup`은 `<ProgramData>\certs\`가 없을 때 만듭니다(권한은 상속). `TLS_CERT_DIR`이 주어지면 그 폴더를 만들거나 권한을 바꾸지 않습니다. 운영자가 관리하는 폴더이기 때문입니다.
- BR-34: MSI와 `setup`은 인증서 파일을 설치하거나 쓰거나 덮어쓰지 않습니다. FR-INSTALL-01의 "인증서 샘플"을 넣지 않고, FR-INSTALL-07의 "인증서 3종은 설치할 때마다 덮어씀"을 따르지 않습니다(Q3). 고객이 넣은 인증서는 재설치·업그레이드 뒤에도 그대로입니다.

### 3.7 심볼 캐시 폴더

이 절은 PRD 313줄 "폐쇄망 주의"의 `C:\Symbols` 폴더를 정합니다. 기본 `SymbolSearchPath`가 이 폴더를 캐시로 쓰고, LSASS에 걸 함수 위치가 이 폴더의 심볼 파일로 정해지므로 관리자만 바꿀 수 있어야 합니다.

- BR-35: `setup`은 `C:\Symbols`가 없으면 만들고, BR-27과 같은 권한(보호된 DACL, `SYSTEM`·`Administrators` 전체 권한, 하위로 물려줌, 소유자 `Administrators`)을 겁니다. 이미 보통 폴더로 있으면 내용은 그대로 두고 권한과 소유자만 같게 맞춥니다.
- BR-36: `C:\Symbols`가 파일이거나 연결 지점이면 `setup`은 아무것도 바꾸지 않고 `경고: 심볼 캐시 폴더 (파일입니다)` 또는 `경고: 심볼 캐시 폴더 (연결 지점입니다)`를 쓴 뒤 다음 단계로 갑니다.
- BR-37: 만들기나 권한 바꾸기가 실패하면 `setup`은 `경고: 심볼 캐시 폴더 (<이유>)`를 쓰고 다음 단계로 갑니다. 종료 코드에는 영향이 없습니다. 인터넷이 되는 DC는 이 폴더 없이도 주입할 수 있기 때문입니다.

### 3.8 함수 주소 계산(선택)

- BR-38: `RUN_OFFSET_EXTRACTION`이 `1`이면 `setup`은 다른 단계를 모두 마친 뒤 `purplex-agent offsets`(인수 없음)와 같은 계산을 한 번 합니다(HEALTH-001 BR-38~BR-43). 성공하면 `offsets`가 표준 출력에 쓰는 줄(머리줄과 키마다 한 줄)을 그대로 설치 기록에 덧붙입니다.
- BR-39: 계산이 실패하면 `경고: 함수 주소 계산 (<원인>)`을 씁니다. `<원인>`은 `offsets`가 쓰는 `offsets-error: ` 뒤의 글자입니다. 120초 안에 끝나지 않으면 기다리기를 멈추고 `경고: 함수 주소 계산 (120초 안에 끝나지 않았습니다)`를 씁니다. 어느 경우에도 종료 코드는 바뀌지 않습니다(FR-INSTALL-04 "실패해도 설치는 계속").
- BR-40: 계산 결과는 설정 파일에 쓰지 않습니다. 에이전트는 주입할 때마다 새로 계산합니다(PRD 5.9절 `NtdsaiOffsets` 행, Q11).

### 3.9 설치 기록과 종료 코드

이 절은 `setup`이 무엇을 남기고 어떤 코드로 끝나는지 정합니다. exe Custom Action의 출력은 MSI 기록에 남지 않으므로, 실패 까닭은 따로 남겨야 합니다.

- BR-41: `setup`은 실행할 때마다 `<ProgramData>\install-setup.log`를 새로 씁니다(BOM 없는 UTF-8, 한 줄에 한 항목). 같은 줄을 표준 출력에도 씁니다. 데이터 폴더 단계가 실패해 기록 파일을 열 수 없으면 표준 출력에만 씁니다.
- BR-42: `setup`의 단계와 순서는 아래 표와 같습니다. 각 단계는 끝나면 한 줄을 씁니다. INS-003 BR-48에 따라 `이전 입력값`, `서비스 환경 값`, `설치 입력값 저장` 행이 더해졌습니다.

  | 순서 | 단계 이름 | 성공 줄 | 실패하면 |
  | --- | --- | --- | --- |
  | 1 | `데이터 폴더` | `완료: 데이터 폴더` | `실패: 데이터 폴더 (<이유>)`, 종료 코드 3 |
  | - | `이전 입력값` | INS-003 BR-41의 줄 | `경고: 이전 입력값 (<예외 형식>)`, 계속 |
  | - | 속성 검증(합친 값) | (없음) | BR-15 줄들, 종료 코드 1 |
  | 2 | `설정 덮어쓰기 파일` | `완료: 설정 덮어쓰기 파일` | `실패: 설정 덮어쓰기 파일 (<이유>)`, 종료 코드 3 |
  | 3 | `포털 토큰` | `완료: 포털 토큰` | `실패: 포털 토큰 (<이유>)`, 종료 코드 3 |
  | 4 | `빈 규칙 파일` | `완료: 빈 규칙 파일 (만든 파일 <n>개)` | `실패: 빈 규칙 파일 (<이유>)`, 종료 코드 3 |
  | 5 | `인증서 폴더` | `완료: 인증서 폴더` | `실패: 인증서 폴더 (<이유>)`, 종료 코드 3 |
  | 6 | `서비스 환경 값` | `완료: 서비스 환경 값` | `실패: 서비스 환경 값 (<이유>)`, 종료 코드 3 |
  | 7 | `설치 입력값 저장` | `완료: 설치 입력값 저장` | `경고: 설치 입력값 저장 (<예외 형식>)`, 계속 |
  | 8 | `심볼 캐시 폴더` | `완료: 심볼 캐시 폴더` | `경고: 심볼 캐시 폴더 (<이유>)`, 계속 |
  | 9 | `함수 주소 계산` | BR-38의 줄 | `경고: 함수 주소 계산 (<원인>)`, 계속 |

  - 데이터 폴더 단계가 속성 검증보다 먼저인 까닭은, 검증 오류를 남길 기록 파일 자리가 필요하기 때문입니다. 데이터 폴더 단계는 설치 옵션을 쓰지 않습니다.
  - 3단계는 `PORTAL_TOKEN`이 없으면 BR-25대로 기본 토큰을 씁니다. 5단계는 `TLS_CERT_DIR`의 합친 값이 있으면 아무것도 하지 않고 성공 줄을 씁니다. 9단계는 `RUN_OFFSET_EXTRACTION`이 `1`일 때만 있습니다. `<n>`은 0, 1, 2 중 하나입니다.
  - 종료 코드 3으로 끝나면 그 뒤 단계는 실행하지 않습니다.
  - `<이유>`는 예외 메시지입니다(토큰 단계는 BR-26). BR-28·BR-29·BR-36의 이유는 그 규칙의 글자입니다.
- BR-43: 기록의 마지막 줄은 늘 `종료 코드 <n>`입니다.
- BR-44: `setup`의 종료 코드는 0 성공(경고가 있어도), 1 속성 검증 실패, 2 사용 오류(BR-7), 3 필수 단계(BR-42 표의 1~6단계) 실패입니다. 사용 오류는 기록 파일을 만들지 않습니다.
- BR-45: `setup`은 재부팅을 요청하지 않고, 서비스를 멈추거나 시작하지 않으며(서비스 키의 `Environment` 값만 씀, INS-003 BR-45), LSASS·RPC 프로세스, 공유 메모리, 이벤트 파이프, Windows 필터 엔진을 건드리지 않습니다.

### 3.10 예시 규칙

- BR-46: MSI는 예시 규칙 파일 19개를 `<ProgramData>\rules\samples\`에 설치합니다. 원본은 `contracts/rules/appendix-b/`의 같은 이름 파일이고, PRD 부록 B의 예시입니다.
  - `b1-1.json`~`b1-9.json`(B.1.1~B.1.9, LDAP 9개)
  - `b2-1.json`~`b2-9.json`(B.2.1~B.2.9, RPC 9개)
  - `b3.json`(B.3, Windows 내장 RPC 필터 1개)
- BR-47: `b1-10.json`(B.1.10 "조건 없는 block, 쓰지 마세요")과 B.4의 거부 예시(`b4-*.json`), `*.canonical.json`·`*.hash` 같은 시험용 파일은 넣지 않습니다.
- BR-48: `install/build.ps1`의 5단계 `설치 파일 모으기`는 BR-46의 19개를 `contracts/rules/appendix-b/<이름>`에서 `install/publish/samples/<이름>`으로 복사합니다. 하나라도 없으면 지금 문구 그대로 `설치 파일을 찾을 수 없습니다: <경로>`를 쓰고 5단계가 1로 끝납니다.
- BR-49: 예시는 적용되지 않습니다. 에이전트는 `LdapRulesPath`·`RpcRulesPath`·`RpcPlatformFiltersPath`의 파일만 읽고, `samples\`는 이 경로들과 다릅니다. 예시 파일은 MSI 구성 요소이므로 업그레이드하면 새 판으로 바뀌고 제거하면 지워집니다.

### 3.11 서비스 등록

이 절은 FR-INSTALL-05의 서비스 등록을 MSI 표준 기능으로 정합니다. WiX 확장 없이 기본 요소만 씁니다.

- BR-50: MSI는 서비스를 아래 값으로 등록합니다. 서비스 실행 파일은 `purplex-agent.exe`이고 인수가 없습니다. 인수가 없으면 에이전트는 호스트(서비스) 모드로 돕니다(AGT-001).

  | 항목 | 값 |
  | --- | --- |
  | 서비스 이름 | `PurplexAgent` |
  | 표시 이름 | `Purplex Agent` |
  | 형식 | 자기 프로세스(`ownProcess`) |
  | 시작 | 자동, 지연 시작 |
  | 계정 | `LocalSystem`(Q9) |
  | 오류 제어 | `normal` |
  | 실패 시 | 1·2·3차 모두 5,000ms 뒤 재시작, 실패 횟수 초기화 86,400초 |

- BR-51: MSI는 설치 때 서비스를 시작하되 시작이 끝나기를 기다리지 않습니다(`Wait="no"`). 서비스가 시작하지 못해도 설치는 성공으로 끝나고, 운영자는 `purplex-agent status`와 BR-50의 재시작으로 확인합니다(Q6).
- BR-52: MSI는 설치·제거 때 서비스를 멈추고(`Stop="both"`), 제거 때 서비스를 지웁니다(`Remove="uninstall"`). 멈춤은 서비스가 멈출 때까지 기다립니다(`Wait="yes"`). 그래서 서비스 제어 요소는 시작용과 멈춤용 둘입니다(INS-003 BR-54).
- BR-53: 서비스의 환경 값에는 `PURPLEX_PROFILE=<합친 AGENT_PROFILE 값>`이 들어갑니다. 위치는 `HKLM\SYSTEM\CurrentControlSet\Services\PurplexAgent`의 다중 문자열 값 `Environment`입니다. INS-003부터 이 값은 MSI가 아니라 `setup`이 씁니다(INS-003 BR-45~BR-47). 시스템 전체 환경 변수는 만들지 않습니다(Q4).
  - 까닭: 서비스 관리자는 설치 중에 새로 생긴 시스템 환경 변수를 재부팅 전까지 서비스에 넘기지 않습니다. 서비스별 `Environment` 값은 서비스가 시작할 때마다 읽힙니다.
  - 그래서 프로필은 서비스 프로세스에만 보이고, 운영자가 명령창에서 실행한 `purplex-agent` 명령에는 보이지 않습니다. 운영 명령은 설정 파일을 읽지 않으므로(AGT-001 BR-20) 영향이 없습니다.
- BR-54: BR-50~BR-52와 BR-21은 모두 `purplex-agent.exe` 파일의 구성 요소 안에 둡니다. MSI는 서비스 등록 요소가 서비스 실행 파일과 같은 구성 요소에 있기를 요구합니다.

### 3.12 재부팅 억제

- BR-55: MSI는 `Property` `MSIRESTARTMANAGERCONTROL`=`Disable`을 둡니다. Restart Manager를 끄면, 설치 파일을 쓰고 있는 프로그램(예: `purplex-rpc.dll`이 들어간 RPC 서비스 프로세스)을 MSI가 멈추지 않습니다.
  - 그 대신 잠긴 파일은 다음 부팅 때 바뀌도록 예약되고(PendingFileRenameOperations), `REBOOT=ReallySuppress`(INS-001 BR-22)이므로 MSI는 재부팅하지 않고 종료 코드 3010으로 끝납니다(FR-INSTALL-06, FR-LDAP-18).
- BR-56: 패키지에 `ScheduleReboot`·`ForceReboot` 요소가 없고, `setup`은 재부팅을 요청하지 않습니다(BR-45). 종료 코드 3010은 성공입니다.

### 3.13 패키지 정의

- BR-57: `install/PurplexAgent.wxs`와 `install/PurplexAgentScreens.wxs`의 요소와 속성은 4.4절 허용 목록 그대로입니다(INS-003 4.4절과 INS-005 4.4절의 변경을 반영). 이 목록이 INS-001 4.5절을 대체합니다. INS-001 BR-23("서비스·Custom Action·레지스트리·ProgramData 없음")은 이 스펙의 범위에서 대체됩니다(10장).
- BR-58: 이 스펙의 설치 처리에는 WiX 확장 패키지나 새 NuGet 패키지가 필요 없습니다. 지금 패키지에 있는 확장은 설치 화면용 `WixToolset.UI.wixext` 5.0.2 하나뿐이고, 이름공간은 WiX 기본(`http://wixtoolset.org/schemas/v4/wxs`)과 `ui` 둘뿐입니다(INS-005 4.3·4.4절). DPAPI 암호화는 이미 쓰는 `crypt32.dll`을 P/Invoke로 부르고(PORTAL-001 Q6과 같은 방식), 폴더 권한은 .NET 8에 들어 있는 기능으로 겁니다.

## 4. 경계 계약

계약은 양쪽이 함께 지켜야 하는 형식 약속입니다. 이 스펙의 계약은 모두 C#·MSI 사이이고, C#↔C++ 계약(공유 메모리, 이벤트 파이프, `purplex-rules.dll` C 내보내기, `injection` 출력)은 바뀌지 않습니다.

| 계약 | 쓰는 쪽 | 읽는 쪽 | 변경 |
| --- | --- | --- | --- |
| MSI → `setup` 명령줄(이름=값 9개, 종료 코드 0~3) | `install/PurplexAgent.wxs`(Custom Action) | `purplex-agent/src/Purplex.Agent.Core/`(명령 해석·검증), `purplex-agent/src/Purplex.Agent.Service/`(명령 실행) | 신설. 4.1·4.3절 |
| 설정 덮어쓰기 파일 `appsettings.override.json` | `setup`(Core가 내용을 만들고 Infrastructure가 씀) | 에이전트 설정 겹쳐 읽기 `purplex-agent/src/Purplex.Agent.Service/Bootstrap/ConfigurationFlattener.cs` → Core 설정 검증 | 쓰는 쪽 신설. BR-18 |
| 포털 토큰 파일 `<ProgramData>\.portal-token` | `setup`(Infrastructure의 DPAPI 암호화) | `purplex-agent/src/Purplex.Agent.Infrastructure/Portal/DpapiPortalTokenFile.cs` | 쓰는 쪽 신설. 형식은 PORTAL-001 4.5절 그대로. 엔트로피 글자는 양쪽이 같은 상수를 씀 |
| 빈 규칙 파일 | `setup` | 에이전트 규칙 읽기, `purplex-rules.dll` | 신설. 내용은 `contracts/rules/ldap-install-default.json`·`rpc-empty.json`과 같은 바이트 |
| 서비스 환경 값 `PURPLEX_PROFILE` | `setup`(Infrastructure가 서비스 키에 씀) | `purplex-agent/src/Purplex.Agent.Core/Settings/AgentProfileParser.cs` | 전달 방법 변경(PRD 8장은 시스템 환경 변수). 쓰는 쪽은 INS-003 BR-45에 따라 `install/PurplexAgent.wxs`에서 `setup`으로 바뀜. BR-53 |
| 설치 기록 `<ProgramData>\install-setup.log` | `setup` | 운영자 | 신설. BR-41~BR-43 |
| 예시 규칙 19개 | `install/build.ps1` 5단계(`contracts/rules/appendix-b/`에서 복사) | `install/PurplexAgent.wxs` | 신설. 양쪽 목록이 같아야 함(BR-46, BR-48) |

### 4.1 `setup` 명령줄

```text
purplex-agent setup SERVER_PORTAL_URL=<값> PROTECTION_MODE=<값> AGENT_PROFILE=<값> AGENT_ID=<값> USE_TLS=<값> GRPC_TLS=<값> TLS_CERT_DIR=<값> RUN_OFFSET_EXTRACTION=<값> PORTAL_TOKEN=<값>
```

| 종료 코드 | 뜻 |
| --- | --- |
| 0 | 성공(경고가 있을 수 있음) |
| 1 | 속성 검증 실패. 설정·토큰·규칙·인증서·심볼 캐시를 건드리지 않음 |
| 2 | 사용 오류(BR-7). 아무것도 만들지 않음 |
| 3 | 필수 단계 실패(BR-42 표의 1~6단계). 그 뒤 단계는 실행하지 않음 |

### 4.2 설정 덮어쓰기 파일 예

`SERVER_PORTAL_URL=https://portal.example:8443`, `PROTECTION_MODE=ldap`, `AGENT_ID=dc01`, `USE_TLS=true`, `GRPC_TLS=0`이고 `TLS_CERT_DIR`이 비어 있을 때, 파일을 JSON으로 읽은 결과는 아래와 같습니다. 줄 바꿈과 들여쓰기는 계약이 아니고, 키 순서와 값이 계약입니다.

```json
{
  "Agent": {
    "ServerPortalUrl": "https://portal.example:8443",
    "ProtectionMode": "Ldap",
    "AgentId": "dc01",
    "PortalTls": true,
    "GrpcTls": false,
    "GrpcTlsCertPath": "C:\\ProgramData\\PurpleXAgent\\certs\\client.crt",
    "GrpcTlsKeyPath": "C:\\ProgramData\\PurpleXAgent\\certs\\client.key",
    "GrpcTlsCaCertPath": "C:\\ProgramData\\PurpleXAgent\\certs\\collector-ca.crt"
  }
}
```

### 4.3 Custom Action과 속성 (`install/PurplexAgent.wxs`)

| 요소 | 속성과 값 |
| --- | --- |
| `File`(실행 파일) | `Id="AgentExe"`, `Source="publish\purplex-agent.exe"` |
| `CustomAction` | `Id="RunAgentSetup"`, `FileRef="AgentExe"`, `Execute="deferred"`, `Impersonate="no"`, `Return="check"`, `HideTarget="yes"`, `ExeCommand`는 아래 글자 |
| `Custom`(`InstallExecuteSequence` 안) | `Action="RunAgentSetup"`, `After="InstallServices"`, `Condition="NOT REMOVE~=&quot;ALL&quot;"` |
| `Property` | `Id="AGENT_PROFILE" Secure="yes"`(값 없음), `Id="RUN_OFFSET_EXTRACTION" Value="0" Secure="yes"`, 나머지 7개는 `Id="<이름>" Secure="yes"`(값 없음), `PORTAL_TOKEN`만 `Hidden="yes"`를 더함, `Id="KEEP_DATA" Secure="yes"`(값 없음, INS-003), `Id="REBOOT" Value="ReallySuppress"`, `Id="MSIRESTARTMANAGERCONTROL" Value="Disable"` |

제거용 Custom Action 셋(`MarkAgentRemoval`, `UnmarkAgentRemoval`, `RunAgentCleanup`)과 그 순서, 둘로 나눈 `ServiceControl`은 INS-003 4.3절이 정합니다.

`ExeCommand`의 글자는 아래 한 줄입니다(이름 순서는 BR-1, 값마다 큰따옴표).

```text
setup "SERVER_PORTAL_URL=[SERVER_PORTAL_URL]" "PROTECTION_MODE=[PROTECTION_MODE]" "AGENT_PROFILE=[AGENT_PROFILE]" "AGENT_ID=[AGENT_ID]" "USE_TLS=[USE_TLS]" "GRPC_TLS=[GRPC_TLS]" "TLS_CERT_DIR=[TLS_CERT_DIR]" "RUN_OFFSET_EXTRACTION=[RUN_OFFSET_EXTRACTION]" "PORTAL_TOKEN=[PORTAL_TOKEN]"
```

만든 MSI의 `CustomAction` 표에서 이 행의 `Type`은 11282입니다. 실행 파일 Custom Action(18) + 지연 실행(1024) + SYSTEM으로 실행(2048) + 명령줄 숨김(8192)의 합입니다.

`ExeCommand`는 285자라서 WiX가 `CustomAction.Target` 255자 경고(WIX1076)를 냅니다. 2026-12-03 리뷰에서 빌드된 MSI의 `CustomAction` 표를 읽어, 285자가 잘리지 않고 그대로 들어 있음을 확인했습니다. 실제 설치에서 9개 인수가 온전히 넘어가는지는 테스트 VM 시험 S-39에서 확인합니다. 만약 잘리면 대안은 두 가지입니다. 하나는 `SetProperty`로 명령줄을 둘로 나눠 조립하는 것이고, 다른 하나는 비밀이 아닌 값을 INS-003이 만들 레지스트리로 옮기는 것입니다.

### 4.4 패키지 정의 허용 목록 (BR-57)

INS-001 4.5절의 행은 그대로 두고, 아래 표의 "바뀜"·"새로" 행을 더하거나 바꿉니다. 표에 없는 요소·속성은 쓰지 않습니다. `Property`, `ServiceControl`, `CustomAction`, `Custom` 행은 INS-003 4.4절의 변경을 반영한 값이고, `RegistryValue` 행은 빠졌습니다. `Property`, `StandardDirectory`, `CustomAction` 행은 INS-005 4.4절의 변경도 반영했습니다. 설치 화면 때문에 새로 생긴 요소(`RegistrySearch`, `WixUI`, `UIRef`, `Fragment`, `UI`, `Dialog`, `Control`, `ComboBox`, `ListItem`, `Publish`, `SetProperty`)는 INS-005 4.4절 표를 따릅니다.

| 요소 | 속성 | 정해진 값 | 구분 |
| --- | --- | --- | --- |
| `Property` | `Id`, `Value`, `Secure`, `Hidden` | 18개: 4.3절의 9개 속성 + `KEEP_DATA` + `REBOOT` + `MSIRESTARTMANAGERCONTROL` + 미리 채우기용 `PX_LAST_*` 6개(INS-005 4.1절, 값·`Secure` 없음). `AGENT_PROFILE`에 `Value` 없음 | 바뀜(INS-001은 1개) |
| `StandardDirectory` | `Id` | 3개: `ProgramFiles64Folder`, `CommonAppDataFolder`, 자식 없는 `System64Folder`(INS-005) | 바뀜 |
| `Directory` | `Id`, `Name` | 4개: `INSTALLFOLDER`/`PurpleXAgent`, `DATAFOLDER`/`PurpleXAgent`, `RULESFOLDER`/`rules`, `SAMPLESFOLDER`/`samples` | 바뀜 |
| `ComponentGroup` | `Id`, `Directory` | 2개: `AgentFiles`/`INSTALLFOLDER`, `RuleSamples`/`SAMPLESFOLDER` | 바뀜 |
| `Component` | (없음) | 30개: 설치 파일 11 + 예시 19 | 바뀜 |
| `File` | `Id`, `Source` | `Id`는 실행 파일의 `AgentExe` 하나만. 예시의 `Source`는 `publish\samples\<이름>` | 바뀜 |
| `ComponentGroupRef` | `Id` | `AgentFiles`, `RuleSamples` | 바뀜 |
| `ServiceInstall` | `Name`, `DisplayName`, `Type`, `Start`, `ErrorControl`, `Account`, `Vital` | `PurplexAgent`, `Purplex Agent`, `ownProcess`, `auto`, `normal`, `LocalSystem`, `yes` | 새로 |
| `ServiceControl` | `Id`, `Name`, `Start`, `Stop`, `Remove`, `Wait` | 2개(INS-003 4.3절): `AgentServiceStart`, `AgentServiceStop` | 새로 |
| `RemoveFile` | `Id`, `Name`, `On` | `RemoveOverrideFile`, `appsettings.override.json`, `uninstall` | 새로 |
| `CustomAction` | `Id`, `FileRef`, `Directory`, `Execute`, `Impersonate`, `Return`, `HideTarget`, `ExeCommand` | 8개(4.3절, INS-003 4.3절, INS-005의 `PxStartOldRemoval`, `RunAgentTokenChange`, BR-63의 `SetAgentDelayedStart`·`SetAgentRecovery`). `Directory`는 `PxStartOldRemoval`과 BR-63의 둘만 | 새로 |
| `InstallExecuteSequence` | (없음) | 1개 | 새로 |
| `Custom` | `Action`, `After`, `Before`, `Condition` | 4개(4.3절과 INS-003 4.3절) | 새로 |

`ServiceInstall`, `ServiceControl`, `RemoveFile`은 `File Id="AgentExe"`가 든 `Component` 안에 있습니다(BR-54). 금지 요소는 `Binary`, `RegistryKey`, `RegistryValue`, `ScheduleReboot`, `ForceReboot`, `Environment`입니다(INS-005 4.4절. `UI`, `UIRef`, `RegistrySearch`는 금지에서 빠짐). 적지 않는 것이 계약인 속성은 INS-001 4.5절 그대로이고, 아래를 더합니다.

- `ServiceInstall`의 `Arguments`가 없습니다. 인수가 있으면 서비스가 호스트 모드로 돌지 않습니다.
- `ServiceInstall`의 `Password`가 없습니다.
- `purplex-agent.exe`를 부르는 `CustomAction` 넷(`RunAgentSetup`과 제거용 셋)에 `Impersonate="yes"`나 `Execute="immediate"`가 없습니다. 화면에서 옛 제품 제거를 띄우는 `PxStartOldRemoval`만 `Execute="immediate"`입니다(INS-005 BR-6).

## 5. 비기능·안전

- **fail 방향**: 이 스펙은 요청 판정과 hook 경로를 바꾸지 않습니다. 다만 설치 결과가 보호 시작에 영향을 줍니다.
  - 설치 옵션이 틀리면 설치가 실패하고 롤백됩니다(BR-13, BR-11). 서비스가 잘못된 설정으로 등록되는 일이 없습니다.
  - 서비스 시작이 실패해도 설치는 성공입니다(BR-51). DC 설치 작업이 에이전트 문제로 되돌려지지 않게 하는 쪽을 골랐습니다.
  - 빈 규칙 파일은 "전부 허용하고 기록"입니다(PRD 5.11절 "시작할 때 규칙 파일이 없음"과 같은 결과).
- **보안(사람 확인 권장)**: 토큰 파일 권한(BR-23), 데이터 폴더 권한과 소유자 확인(BR-27~BR-29), 심볼 캐시 폴더 권한(BR-35~BR-37), 서비스 계정 `LocalSystem`(BR-50), 토큰을 명령줄로 넘기는 일(Q13)은 보안 방향 결정입니다.
- **비밀**: 토큰 값은 MSI 자세한 기록(BR-4), Custom Action 명령줄 기록(BR-9의 `HideTarget`), `setup`의 모든 출력과 기록 파일(BR-26)에 없습니다. 저장소와 MSI 파일에도 토큰이 들어가지 않습니다(Q2). 명령줄은 실행되는 짧은 동안 같은 컴퓨터의 관리자에게 보일 수 있습니다(Q13).
- **재부팅**: 설치는 DC를 재부팅하지 않습니다. 3010은 성공입니다(BR-55, BR-56).
- **롤백 한계**: `setup`이 데이터 폴더에 쓴 파일, 바꾼 권한, `C:\Symbols`는 MSI 롤백으로 되돌아가지 않습니다. 새 설치가 실패하면 데이터 폴더와 기록 파일이 남을 수 있습니다.
- **성능**: `setup`은 함수 주소 계산을 빼면 수 초 안에 끝나야 합니다. 함수 주소 계산은 120초 상한입니다(BR-39). `Test-InstallBuild.ps1`은 지금처럼 수 초 안에 끝납니다.
- **개발 PC**: 자동 시험은 설치하지 않고, 서비스를 등록하지 않으며, `C:\Symbols`와 실제 `C:\ProgramData`를 건드리지 않습니다. 폴더 경로는 시험이 임시 폴더로 바꿉니다. 실제 권한 걸기와 실제 DPAPI는 integration 등급입니다.

## 6. 수락 기준

- AC-1: `setup`은 9개 이름을 정확히 한 번씩 받을 때만 실행되고, 어긋나면 정해진 한 줄과 종료 코드 2로 끝나며 토큰은 `(숨김)`으로 보입니다 → S-06, S-22
- AC-2: 속성 값은 BR-14 표대로 받거나 거부되고, 거부 문구는 `설정 오류: <이름> 값 '<값>'이(가) 올바르지 않습니다 (허용: <허용 문구>)`이며, 틀린 값이 있으면 종료 코드 1로 끝나고 쓰기 단계가 없습니다 → S-01, S-02, S-03, S-04, S-05, S-21
- AC-3: 설정 덮어쓰기 파일은 BR-18의 키 순서와 값이고, 에이전트가 설정 오류 없이 같은 값으로 읽으며, 다시 설치하면 덮어씁니다 → S-07, S-08, S-09, S-17, S-20
- AC-4: 토큰이 주어지면 PORTAL-001 형식으로 암호화돼 관리자 전용·숨김 파일로 쓰이고 에이전트가 같은 토큰으로 풀며, 주어지지 않으면 기존 파일이 그대로이고, 토큰 값은 어떤 출력에도 없습니다 → S-04, S-16, S-19, S-20, S-24, S-43
- AC-5: 빈 규칙 파일은 없을 때만 `contracts`의 빈 문서와 같은 바이트로 만들어지고 검증을 통과하며, 있던 규칙 파일은 바이트가 그대로입니다 → S-10, S-18, S-20
- AC-6: 데이터 폴더와 `C:\Symbols`는 `SYSTEM`·`Administrators` 전용 보호된 DACL이 되고, 연결 지점이나 낯선 소유자의 데이터 폴더는 실패, 파일·연결 지점인 `C:\Symbols`는 경고만 남깁니다 → S-12, S-13, S-25, S-26, S-39
- AC-7: 인증서 폴더는 기본 경로일 때만 만들어지고 인증서 파일은 설치되지 않습니다 → S-08, S-09, S-39
- AC-8: 함수 주소 계산은 `RUN_OFFSET_EXTRACTION=1`일 때만 돌고, 실패나 120초 초과가 종료 코드를 바꾸지 않습니다 → S-14, S-44
- AC-9: 단계는 BR-42 순서이고, 필수 단계 실패는 종료 코드 3과 함께 뒤 단계를 멈추며, 기록 파일의 마지막 줄은 `종료 코드 <n>`입니다 → S-11, S-15, S-23
- AC-10: 패키지가 속성 9개(`Secure`, 기본값 하나, 토큰 숨김)와 Restart Manager 끄기를 정의합니다 → S-27, S-38
- AC-11: Custom Action이 4.3절 값으로 `InstallServices` 뒤에, 제거가 아닐 때만 돕니다 → S-28, S-38
- AC-12: 서비스가 BR-50 값으로 등록되고 설치 때 시작하며, 프로세스가 죽으면 5초 뒤 다시 시작합니다 → S-29, S-30, S-31, S-38, S-39, S-45
- AC-13: 서비스 프로세스가 `AGENT_PROFILE`의 프로필로 돕니다 → S-32, S-41
- AC-14: 예시 규칙 19개가 `samples\`에 설치되고, 빌드 5단계와 패키지의 목록이 같으며, 하나라도 없으면 5단계가 실패합니다 → S-34, S-36, S-38, S-39
- AC-15: 패키지 정의가 4.4절 허용 목록 그대로이고 재부팅 요소가 없으며(WiX 확장은 INS-005의 UI 확장 하나), 실제 WiX 빌드가 ICE 오류 없이 MSI를 만듭니다 → S-35, S-37
- AC-16: 제거하면 서비스와 설정 덮어쓰기 파일과 예시 규칙이 사라지고 설치 폴더가 남지 않습니다 → S-33, S-46
- AC-17: 테스트 VM에서 화면 없는 설치가 0 또는 3010으로 끝나고 재부팅이 없으며, 틀린 속성은 1603과 롤백으로 끝납니다 → S-39, S-40
- AC-18: LDAP DLL이 LSASS에 있는 채로 업그레이드하면 3010으로 끝나고, 다른 서비스가 멈추지 않으며, 재부팅 뒤 새 DLL이 쓰입니다 → S-42

## 7. 영향 경계와 담당

| 경계 | 담당 | 테스트 프로젝트 |
| --- | --- | --- |
| `purplex-agent/src/Purplex.Agent.Core/`: `setup` 인수 해석·속성 검증·설정 덮어쓰기 내용·단계 계획·폴더 판단·기록 줄·종료 코드, 명령 해석에 `setup` 더하기 | core-engineer | `Purplex.Agent.Core.Tests` + Architecture |
| `purplex-agent/src/Purplex.Agent.Infrastructure/`: 파일 쓰기(임시 파일 뒤 이름 바꾸기, 새로 만들기), DPAPI 암호화, 폴더·파일 권한, 연결 지점·소유자 확인 | adapter-engineer | `Purplex.Agent.Core.Tests`(Tests 표), `Purplex.Agent.Integration.Tests` |
| `purplex-agent/src/Purplex.Agent.Service/`: `setup` 명령 실행·조립, `offsets` 계산 재사용 | adapter-engineer | `Purplex.Agent.Service.Tests` + Architecture |
| `install/PurplexAgent.wxs`, `install/build.ps1` 5단계 | adapter-engineer | `tools/tests/Test-InstallBuild.ps1` + `@manual` |
| `tools/tests/Test-InstallBuild.ps1` 기대값·새 사례, C# 테스트 | test-engineer | 위 |
| 문서(보고서의 "함께 고칠 곳"), INS-001 변경(10장), `docs/e2e-test-scenario.md` | 메인 세션 | `tools/check-spec-trace.ps1`, `tools/check-doc-wording.ps1` |

네이티브 모듈은 바뀌지 않습니다(native-engineer 없음).

## 8. 승인 지점

**기록하고 진행하는 결정 지점**

| 결정 지점 | 내용 |
| --- | --- |
| 스펙 승인 | `상태: approved`와 "사용자 위임으로 승인" 이력. 9장 질문을 권장안으로 결정 |
| 테스트 기대값 변경 | INS-001 S-20·S-21(설치 파일 목록에 예시 19개), S-22(금지 요소), S-30(File·Component 행 수), S-33(서비스 없음), S-36(허용 목록·개수). 10장 목록을 INS-001에 먼저 반영 |
| 경계 계약 변경 | 4장 표: `setup` 명령줄 신설, 설정 덮어쓰기 파일과 토큰 파일의 쓰는 쪽 신설, `PURPLEX_PROFILE` 전달 방법 변경 |
| PRD `[결정 필요]` | FR-INSTALL-07 인증서 보존: 권장 A(덮어쓰지 않고 샘플도 넣지 않음, Q3) |

이 스펙을 승인할 때 새 NuGet·WiX 확장은 없었습니다(BR-58, 지금의 UI 확장은 INS-005가 더함). 포털 토큰 상수(엔트로피 글자)는 바꾸지 않습니다.

**멈추고 묻는 관문**

| 관문 | 내용 |
| --- | --- |
| 설치·서비스 등록·실제 서버 시험 | S-39~S-46은 사람이 테스트 VM에서 실행합니다. 개발 PC에서 MSI를 설치하거나 `setup`을 실제 `C:\ProgramData`·`C:\Symbols`에 실행하지 않습니다 |
| 삭제, 커밋 | 사람이 요청할 때만 |

**최종 보고의 "사람 확인 권장"에 적을 것**

- 토큰 출처와 전달 방법(Q2, Q13): MSI 속성, 명령줄로 넘김
- 인증서를 넣지도 덮어쓰지도 않음(Q3, PRD·기존 제품과 다름)
- 데이터 폴더·`C:\Symbols` 권한을 관리자 전용으로 바꿈, 기존 `C:\Symbols`의 권한도 바꿈(Q7, Q8)
- 서비스 계정 `LocalSystem`(Q9)
- 서비스 시작 실패에도 설치 성공(Q6), Restart Manager 끄기(Q12)
- 이 MSI는 제거 정리가 없어 여전히 테스트 VM 전용

## 9. 확인 필요 질문

모든 BR은 권장안 A로 적었습니다. B를 고르면 적힌 BR을 고칩니다.

- **Q1. Custom Action을 무엇으로 만들까요?**
  - 권장 A: `purplex-agent.exe`의 하위 명령 `setup`을 지연 실행 exe Custom Action으로 부릅니다. 새 NuGet·WiX 확장·새 실행 파일이 없고(실행 파일 6개 유지, FR-INSTALL-01), 판단 로직이 에이전트 Core에 있어 xUnit으로 시험합니다. 대가는 출력이 MSI 기록에 남지 않는 것이라 설치 기록 파일을 둡니다(BR-41).
  - B: WiX DTF(관리 코드 Custom Action DLL). NuGet `WixToolset.Dtf.*`와 .NET Framework 대상 프로젝트가 새로 생기고, MSI 기록에 직접 쓸 수 있습니다.
- **Q2. 포털 토큰은 어디서 오나요? (보안)** PRD FR-INSTALL-04는 "고정 토큰"이라 적고, 하네스 13.4절에는 "포털 토큰 상수 변경"이 결정 지점으로 있습니다. 기존 제품은 설치 프로그램에 토큰을 넣어 둔 것으로 보입니다.
  - 권장 A: 설치할 때 숨긴 MSI 속성 `PORTAL_TOKEN`으로 받습니다. 저장소·빌드 산출물·MSI 파일에 토큰이 없습니다. 비어 있으면 기존 파일을 그대로 둡니다(BR-25). 업그레이드할 때 토큰을 다시 주지 않아도 토큰 파일은 그대로 남습니다. 다른 속성(`SERVER_PORTAL_URL` 등)은 다시 주지 않으면 기본값으로 돌아가던 한계가 있었으나, INS-003이 해결했습니다. `setup`이 저장한 이전 입력값을 씁니다(BR-17).
  - B: 빌드할 때 토큰을 입력받아 MSI에 넣습니다(기존 제품과 비슷). MSI 파일을 가진 누구나 `Property` 표에서 토큰을 읽을 수 있고, 토큰을 바꾸려면 다시 빌드해야 합니다. 고른다면 INS-004에서 다룹니다.
- **Q3. FR-INSTALL-07 `[결정 필요]`: 고객이 바꾼 인증서를 보존할까요? (보안)**
  - 권장 A: 인증서를 MSI에 넣지 않고 덮어쓰지 않습니다(BR-34). 샘플 인증서에는 개인 키가 들어 있어 모든 고객이 같은 키를 갖게 되고, 덮어쓰면 업그레이드할 때마다 Collector mTLS가 끊깁니다. FR-INSTALL-01의 "인증서 샘플"도 빠집니다.
  - B: 기존 제품처럼 샘플 3종을 넣고 설치마다 덮어씁니다.
- **Q4. 프로필(`PURPLEX_PROFILE`)을 어떻게 넘길까요?**
  - 권장 A: 서비스별 `Environment` 값(BR-53). 설치 직후 첫 시작부터 맞는 프로필로 돕니다. PRD 8장의 "시스템 환경 변수"를 고칩니다.
  - B: 시스템 환경 변수(PRD 8장). 서비스 관리자가 재부팅 전까지 새 값을 넘기지 않아, 설치 직후에는 `Local` 프로필(지표 포트 9101 열림)로 돕니다.
- **Q5. `AGENT_PROFILE`의 기본값은?**
  - 권장 A: `Production`. 운영 DC에 설치하는 패키지이므로 지표 포트를 닫은 상태(`MetricsPort` 0)가 기본입니다.
  - B: `Local`. 에이전트의 기본값과 같지만 DC에서 지표 포트가 열립니다.
- **Q6. 서비스가 시작하지 못하면 설치를 되돌릴까요?**
  - 권장 A: 되돌리지 않습니다(`Wait="no"`, BR-51). 포털·Collector가 없거나 주입이 실패해도 서비스는 돌게 설계되어 있고, 시작 실패는 `status`와 실패 시 재시작으로 드러납니다. 설치 실패로 DC 작업 전체가 롤백되는 일을 피합니다.
  - B: 기다리고 실패하면 1603으로 롤백합니다(`Wait="yes"`). 설치 결과가 곧 실행 결과가 되지만, 일시적 문제로도 설치가 실패합니다.
- **Q7. 데이터 폴더 권한을 바꿀까요? (보안)**
  - 권장 A: 설치마다 보호된 DACL(`SYSTEM`·`Administrators`)로 맞추고, 연결 지점이나 낯선 소유자면 설치를 실패시킵니다(BR-27~BR-29). 일반 사용자가 규칙 파일을 심거나 토큰 파일을 읽는 길을 막습니다.
  - B: Windows 기본 권한을 그대로 둡니다. 일반 사용자가 `C:\ProgramData` 아래에 미리 폴더를 만들 수 있습니다.
- **Q8. `C:\Symbols`가 이미 있으면 권한을 바꿀까요? (보안)**
  - 권장 A: 보통 폴더면 권한을 관리자 전용으로 바꾸고, 파일·연결 지점이면 건드리지 않고 경고만 남깁니다(BR-35~BR-37). 이 폴더의 심볼이 LSASS에 걸 함수 위치를 정하므로 일반 사용자가 바꾸면 안 됩니다. 다른 도구가 일반 사용자 권한으로 이 폴더에 쓰고 있었다면 그 도구는 더 쓰지 못합니다.
  - B: `setup`이 새로 만든 경우에만 권한을 겁니다. 기존 폴더는 고객 책임으로 둡니다.
- **Q9. 서비스 계정 (보안)** — PRD FR-INSTALL-05는 `LocalSystem`입니다.
  - 권장 A: `LocalSystem`. LSASS 주입과 규칙 공유 메모리(SYSTEM만 씀, NFR-04)에 필요합니다.
  - B: 더 좁은 계정. LSASS 주입이 되지 않아 지금 설계와 맞지 않습니다.
- **Q10. `setup`을 도움말에 보일까요?**
  - 권장 A: 보이지 않습니다(BR-8). 운영자가 손으로 실행하면 설정 덮어쓰기 파일과 토큰이 바뀌므로 운영 명령과 섞지 않습니다. `docs/operations.md` 설치 절에는 적습니다.
  - B: 도움말에 넣습니다.
- **Q11. 함수 주소 계산(`RUN_OFFSET_EXTRACTION`)을 어떻게 다룰까요?**
  - 권장 A: 이 조각에 넣고, 결과를 설치 기록에만 남기며 120초 상한을 둡니다(BR-38~BR-40). PRD 5.9절의 `NtdsaiOffsets` 키는 만들지 않고 PRD 행을 고칩니다. 에이전트는 매번 새로 계산하므로 설정 값이 쓰일 곳이 없습니다.
  - B: INS-003으로 미루고 이번에는 속성만 받습니다.
- **Q12. Restart Manager를 끌까요?**
  - 권장 A: 끕니다(BR-55). 화면 없는 설치에서 Restart Manager는 `purplex-rpc.dll`을 쓰는 RPC 서비스 프로세스를 멈추고 다시 띄우려 할 수 있습니다. DC의 핵심 서비스가 설치 중에 멈추는 것보다, 다음 부팅 때 파일을 바꾸고 3010을 돌려주는 편이 안전합니다.
  - B: 기본값으로 둡니다.
- **Q13. 토큰을 명령줄로 넘겨도 될까요? (보안)**
  - 권장 A: 넘깁니다. MSI 기록에는 남지 않고(BR-4, BR-9), 명령줄은 `setup`이 도는 짧은 동안 같은 컴퓨터의 관리자에게만 보입니다. 관리자는 어차피 컴퓨터 범위 DPAPI 파일을 풀 수 있습니다.
  - B: 임시 파일로 넘깁니다. 파일 권한·지우기 처리가 늘고 남을 위험이 생깁니다.
- **Q14. 예시 규칙은 어느 것을 넣을까요?**
  - 권장 A: B.1.1~B.1.9, B.2.1~B.2.9, B.3의 19개를 `contracts`와 같은 이름으로 넣습니다(BR-46). B.1.10은 "쓰지 마세요" 예시라 뺍니다. 이름이 PRD 부록 B 번호와 바로 이어져 찾기 쉽습니다.
  - B: 전체 문서 예 셋(B.1.1, B.2.1, B.3)만 넣습니다.

## 10. INS-001 변경 목록

INS-001 문서는 이 스펙 범위가 아닙니다. 승인 뒤 메인 세션이 아래를 고치고 INS-001 변경 이력에 "INS-002 승인, 서비스·Custom Action·예시 규칙 추가"를 남깁니다.

| 위치 | 현재 | 변경 후 |
| --- | --- | --- |
| `spec.md` BR-23 | 서비스·Custom Action·설치 화면·레지스트리·ProgramData 없음 | 설치 화면만 없음. 나머지는 INS-002 |
| `spec.md` 4.4절 | 설치 파일 11개 | 11개는 그대로 두고, 예시 규칙 19개는 INS-002 BR-46이라고 적음 |
| `spec.md` 4.5절 | 허용 목록 | "INS-002 4.4절이 대체" 한 줄 |
| `spec.md` AC-13 | 서비스·Custom Action·확장이 없음 | 확장이 없음 |
| `scenarios.md` S-20·S-21 | File Source 11개, 5단계 목록과 같음 | 설치 폴더 11개 + 예시 19개(`publish\samples\<이름>`) |
| `scenarios.md` S-22 | 금지 요소에 `ServiceInstall`·`ServiceControl`·`CustomAction`·`Custom`·`RegistryValue` | 금지 요소는 `Binary`·`RegistryKey`·`UI`·`UIRef`·`ScheduleReboot`·`ForceReboot` |
| `scenarios.md` S-30 | File·Component 11행, Property 표의 값 | 30행, Component 64비트 비트는 30행 모두. Property 표 값은 INS-002 S-38 |
| `scenarios.md` S-33 | 서비스 없음, 파일 11개만 | INS-002 S-39로 대체(기대값 변경과 이력) |
| `scenarios.md` S-36 | Property·Directory 1개, Component 11개 | INS-002 4.4절의 개수 |
| `tools/tests/Test-InstallBuild.ps1` | 위 시나리오의 기대값 | 같게(test-engineer) |

## 변경 이력

| 날짜 | 변경 | 사유 |
| --- | --- | --- |
| 2026-12-07 | INS-005 승인에 따른 변경: 설치 화면을 더함(1.2절 둘째 행, BR-5), 허용 목록과 개수 변경(BR-57·BR-58, 4.4절: 속성 19개, `CustomAction` 5개, `StandardDirectory` 3개, 금지 요소 INS-005 4.4절), AC-15. 시나리오 S-27·S-28·S-35의 기대값 변경 | INS-005 10장, 4.4절 |
| 2026-12-03 | 초안 작성. Phase 8을 INS-002(설치 때 하는 일)·INS-003(제거·업그레이드·설치 화면)·INS-004(서명·출시)로 나누고 첫 조각을 씀. FR-INSTALL-07 `[결정 필요]`는 권장 A(인증서 보존, 샘플 없음)로 BR-34에 반영 | `artifacts/00-input.md`(Phase 8, PRD 16.4절 단계 크기 조절). 보안 결정 Q2·Q3·Q7·Q8·Q9·Q13은 사람 확인 권장 |
| 2026-12-03 | 승인(상태 approved). 사용자 위임(2026-11-04)에 따라 메인 세션이 확인 질문 Q1~Q14를 권장안대로 결정함. 보안 방향 결정 Q2(토큰은 숨긴 MSI 속성), Q3(인증서 샘플 없음·덮어쓰지 않음), Q7(데이터 폴더 권한 관리자 전용), Q8(`C:\Symbols` 권한 변경), Q9(LocalSystem), Q13(토큰을 명령줄로 전달)은 사람 확인 권장 | 기획 승인(위임) |
| 2026-12-03 | 리뷰 1회차 반영 1: 사용 오류 줄(BR-7)은 인수의 값을 어떤 경우에도 싣지 않고 `사용 오류: <n>번째 인수의 형식이 올바르지 않습니다`만 씀. BR-7·BR-12(끝 역슬래시·따옴표 예)·BR-26 보정, S-06 문구 맞춤 | `artifacts/final/review-report.md` Major 1: 앞 인수가 `\`로 끝나거나 `"`를 담으면 인수가 한 줄로 붙어 토큰이 섞여 나갈 수 있음 |
| 2026-12-03 | 리뷰 1회차 반영 2: 업그레이드·재설치·복구 때 속성을 다시 주지 않으면 설정이 기본값으로 돌아가는 것을 INS-002의 한계로 인정(BR-17, Q2, S-43 기대 결과). 이전 입력값 보존은 INS-003(FR-INSTALL-07)이 맡음. `ExeCommand` 285자(WIX1076) 확인 결과를 4.3절에 적음 | `artifacts/final/review-report.md` Major 2와 Minor(ExeCommand) |
| 2026-12-03 | 구현 완료(상태 implemented). 리뷰 반영과 기준 문서(PRD·AGENTS.md·operations·glossary·contracts·build.md) 갱신 | 구현·게이트 PASS, 리뷰 Major 3 |
| 2026-12-03 | INS-003 승인에 따른 변경(구현은 INS-003에서 함): `AGENT_PROFILE`의 `Property` 기본값을 없애고 빈 값은 이전 입력값, 없으면 `Production`(BR-3·BR-14, 4.3절), `setup`은 `InstallServices` 뒤(BR-9·BR-10, 4.3절, AC-11), 단계 표에 `이전 입력값`·`서비스 환경 값`·`설치 입력값 저장` 추가와 종료 코드 3은 1~6단계(BR-13·BR-18·BR-42·BR-44, 4.1절), 서비스 환경 값은 `setup`이 씀(BR-45·BR-53·BR-54, 4장), 서비스 제어 둘과 허용 목록(BR-52·BR-57, 4.4절, AC-10), 이전 입력값 한계 해결(1.2절, BR-1·BR-5·BR-17, Q2) | INS-003 10절, 8장 "테스트 기대값 변경" |
| 2026-12-07 | INS-005의 설치 폴더 고정 반영(4.4절): `Property` 18개, `ComponentSearch`·`CreateFolder`·`PermissionEx`·`Component`의 `Guid`를 쓰지 않음 | 사용자 결정(설치 폴더 선택 화면을 뺌), INS-005 BR-22 |
| 2026-12-10 | BR-25를 바꿈: `PORTAL_TOKEN`이 없으면 기존 파일을 두지 않고 내장 기본 토큰을 저장함. S-16 기대값 변경. "저장소와 MSI에 토큰이 없다"(Q2 권장 A, 5장 비밀)는 기본 토큰에는 더 이상 맞지 않음 | 사용자 지시로 토큰 값을 고정(PRD D-55). 사람 확인 권장: 설치 파일을 가진 사람이 토큰을 꺼낼 수 있음 |
| 2026-12-10 | BR-60~BR-62 추가: 토큰만 바꾸는 `set-token` 명령과 MSI `TOKEN_ONLY=1`. S-47~S-52 추가 | 사용자 지시("msi를 cli로 호출할때 옵션을 주어서 token값만 변경"). 승인은 위임받은 메인 세션이 결정 |
| 2026-12-10 | BR-63: 서비스 지연 시작·복구 설정을 `sc.exe`로 바꿈. `ServiceConfig` 계열 요소 삭제, `CustomAction` 8개. S-30·S-31 갱신 | 사용자 보고: 설치 중 "Service Purplex Agent could not be configured"(오류 1939) |
| 2026-12-10 | BR-64 추가(`CLEAN_INSTALL`, `clean-data`), S-53·S-54 | 사용자 지시와 확인 답변("데이터도 모두 삭제") |
| 2026-12-14 | 새로 만드는 `ldap-rules.json`의 내용을 `contracts/rules/ldap-install-default.json`(`settings.inputLimits` 기본값 6개 포함)으로 바꿈. 정규화 바이트와 해시는 빈 규칙과 같음 | LDAP-008 승인 |
| 2026-12-14 | RPC-006으로 대체된 부분이 있습니다: 내장 필터 파일과 `RpcPlatformFilterSet` 종류가 없어지고 `rpc-rules.json` 규칙의 `target`을 씁니다(RPC-006 10.1절) | 사용자 요청 |
