# INS-005 설치 화면 (서버 연결·TLS·고급 화면, 기존 설치 화면, 이전 값 미리 채우기)

상태: implemented

**쉽게 말하면**: 지금 MSI(Windows 설치 파일)를 두 번 누르면 진행 막대만 나오고 아무것도 묻지 않습니다. 설치 옵션은 명령줄 속성으로만 줄 수 있습니다(INS-003 BR-49·BR-50). 이 스펙은 참조 제품의 설치 화면과 같은 구성(환영 → 서버 연결 → TLS·고급 → 확인)과 "이미 설치됨" 화면(다시 설치 / 제거)을 새 이름으로 다시 만듭니다. 참조 제품에 있는 설치 폴더 선택 화면은 사용자 결정(2026-12-07)으로 뺐고, 설치 폴더는 항상 `C:\Program Files\PurpleXAgent`입니다. 화면은 지난번 입력값을 미리 채워 보여 주고, 사용자가 고른 값을 지금과 같은 MSI 속성으로 `purplex-agent.exe setup`에 넘깁니다. 그래서 `setup`·제거 정리·명령줄 무인 설치(`/qn`)는 바뀌지 않습니다.

- 배경: 사용자가 "설치 화면을 만들지 않는다"는 결정(INS-003 Q12·BR-49·BR-50, PRD D-50의 화면 부분)을 뒤집었습니다. 요청 원문은 `artifacts/00-input.md`입니다. "설치 화면에서 collector, portal의 접속 정보와 tls 설정 등등 ldapfw-agent-new에 있는 것과 동일하게 만들어주도록 한다."
- 크기: **대**입니다. 설치 영역이고, 새 WiX 확장(NuGet 패키지)이 들어오며, MSI가 `setup`이 쓰는 레지스트리를 처음으로 읽고, INS-001·INS-002·INS-003의 패키지 정의 기대값이 바뀝니다.
- 관련 기준 문서: PRD FR-INSTALL-02·03·07, D-49·D-50; INS-001(4.5절 허용 목록, BR-23, S-17·S-22·S-36~S-38), INS-002(BR-1~BR-5, BR-12, BR-14, BR-25, 4.3·4.4절), INS-003(BR-29, BR-38~BR-44, BR-49·BR-50, 4.4절, Q10·Q12), INS-004(MSI 서명), `docs/operations.md`의 "설치 때 하는 일".
- 참조(읽기만 함): 참조 제품 `ldapfw-agent-new`의 설치 프로젝트 화면 정의 네 파일. 화면 구성·항목·흐름은 같게 하고, 대화 상자 ID·속성 이름·파일 구조·문구의 제품 이름은 새로 짓습니다(clean-room, 기존 제품을 베끼지 않는 규칙). 참조와 일부러 다르게 한 곳은 3.10절에 모았습니다.

## 1. 목표 / 범위 밖

### 1.1 목표

1. **새 설치 화면 흐름**: MSI를 두 번 눌러 설치하면 환영 → 서버 연결 → TLS·고급 → 설치 확인 → 진행 → 완료 순서로 화면이 나옵니다. 설치 폴더 선택 화면과 라이선스 화면은 나오지 않습니다.
2. **서버 연결 화면**: 포털 주소, 프로필(Local/Dev/Production 목록), 에이전트 ID를 받습니다. Collector 주소 입력란은 없고 "Collector 목록은 시작할 때 포털에서 받는다"고 안내합니다.
3. **TLS·고급 화면**: 포털 TLS 인증서 검사, Collector gRPC TLS(mTLS), 인증서 폴더, 설치 중 함수 위치 확인을 받습니다.
4. **이미 설치된 경우**: 같은 MSI를 다시 실행하거나 다른 판(같은 버전의 다른 빌드 포함)이 이미 설치되어 있으면 "다시 설치 / 제거" 화면이 나옵니다. 제거는 반드시 우리 제거 정리(INS-003의 `uninstall prepare`·`cleanup`)를 거칩니다.
5. **미리 채우기**: 다시 설치·업그레이드 때 화면에 지난번 입력값을 채웁니다. 우선순위는 명령줄 속성 > 지난번 값 > 화면 기본값입니다.
6. **무인 설치 그대로**: `/qn`·`/qb`·`/passive` 설치의 속성 처리와 `setup` 호출은 바뀌지 않습니다(단 하나의 예외는 명령줄 `INSTALLFOLDER`를 쓰지 않는 것, BR-22).

### 1.2 범위 밖

| 항목 | 들어갈 곳 |
| --- | --- |
| `setup`·`uninstall` 명령의 동작, 이전 입력값 합치기(INS-003 BR-39) | 바뀌지 않음. 화면은 속성만 채움 |
| 화면에서 `PROTECTION_MODE`·`KEEP_DATA` 고르기 | 두지 않음(참조 화면에 없음, Q9). 명령줄 속성과 이전 값으로만 정함 |
| 화면 문구 번역(한국어 화면) | 하지 않음. 참조와 같게 영어(Package `Language` 1033) |
| 회사 로고 등 화면 그림 바꾸기 | 하지 않음. WiX 기본 그림을 씀 |
| 화면에서 모든 값을 완전히 검사하기 | 하지 않음. 화면은 명령줄을 깨뜨리는 입력만 막고(3.7절), 나머지는 `setup`이 검사함 |
| 인증서 파일을 화면에서 고르거나 복사하기 | 하지 않음(INS-002 BR-34 그대로) |

## 2. 용어

- **설치 화면(대화 상자)**: MSI가 설치 중에 띄우는 창입니다. 창 하나가 대화 상자(Dialog) 하나이고, 안의 입력란·체크 상자·단추가 컨트롤(Control)입니다.
- **WixUI**: WiX 도구에 딸린 표준 설치 화면 묶음입니다. NuGet 패키지 `WixToolset.UI.wixext`(WiX UI 확장)로 들어옵니다. 이 스펙은 그중 "설치 폴더를 고르는 흐름"(`WixUI_InstallDir`)을 바탕으로 쓰되 폴더 선택 화면은 건너뛰고, 우리 화면을 사이에 끼웁니다.
- **화면 순서(UI 순서)와 실행 순서**: MSI는 먼저 화면 순서(`InstallUISequence`)를 돌며 창을 띄우고 속성을 모은 뒤, 실행 순서(`InstallExecuteSequence`)에서 실제로 파일을 복사하고 Custom Action을 실행합니다. `/qn`·`/qb`·`/passive`처럼 화면이 없거나 기본 진행 표시만 있는 설치는 화면 순서의 창을 띄우지 않습니다.
- **미리 채우기**: 화면이 뜨기 전에 화면 순서가 레지스트리의 지난번 입력값을 읽어 입력란에 넣어 두는 일입니다.
- **화면 도움 속성**: 체크 상자처럼 MSI 속성을 그대로 묶을 수 없는 컨트롤을 위해 화면 안에서만 쓰는 속성입니다. 이름에 소문자가 있어 명령줄로 줄 수 없고 실행 순서로 넘어가지 않습니다(3.5절).
- **다른 판 감지**: MSI 메이저 업그레이드 정의가 이미 설치된 낮은(또는 같은) 버전의 제품을 찾으면 속성 `WIX_UPGRADE_DETECTED`에 그 제품 코드를 넣습니다. 높은 버전이 있으면 지금처럼 오류로 멈춥니다(INS-001).
- **`Installed`**: 지금 실행한 MSI와 제품 코드가 같은 제품이 이미 설치되어 있을 때 Windows Installer가 채우는 속성입니다. 빌드마다 제품 코드가 새로 생기므로, 같은 MSI 파일을 다시 실행했을 때만 참입니다.

## 3. 동작 규칙

### 3.1 화면 흐름

이 절은 어떤 상황에서 어떤 화면이 어떤 순서로 나오는지 정합니다.

- BR-1: MSI는 WiX 표준 흐름 `WixUI_InstallDir`을 쓰고, 설치 폴더 속성은 `INSTALLFOLDER`입니다. 이 흐름의 설치 폴더 선택 화면 `InstallDirDlg`는 어떤 길로도 나오지 않습니다. 우리 화면 이동(`Publish`)이 그 화면을 건너뜁니다(BR-22). 설치 화면 정의는 WiX UI 확장(`WixToolset.UI.wixext` 5.0.2, 3.9절)에서 옵니다.
- BR-2: 처음 설치할 때(제품이 없음) 화면은 아래 순서로 나옵니다. 라이선스 동의 화면은 어느 경우에도 나오지 않습니다.

  | 순서 | 화면 | 출처 | "Next"를 누르면 | "Back"을 누르면 |
  | --- | --- | --- | --- | --- |
  | 1 | 환영 | WixUI `WelcomeDlg` | 서버 연결 | - |
  | 2 | 서버 연결 | 새 `PurplexConnectionDlg` | TLS·고급(입력 확인 통과 때, 3.7절) | 환영 |
  | 3 | TLS·고급 | 새 `PurplexTransportDlg` | 설치 확인 | 서버 연결 |
  | 4 | 설치 확인 | WixUI `VerifyReadyDlg` | ("Install") 설치 시작 | TLS·고급 |
  | 5 | 진행, 완료 | WixUI `ProgressDlg`, `ExitDialog` | - | - |

- BR-3: 다른 판이 감지되면(`WIX_UPGRADE_DETECTED`가 있고 `Installed`가 아님) 환영 화면의 "Next"는 기존 설치 화면 `PurplexExistingDlg`로 갑니다.
  - "Reinstall"을 누르면 서버 연결 → TLS·고급 → 설치 확인 → 설치 순서로 갑니다. 설치는 지금과 같은 메이저 업그레이드입니다(옛 제품을 지운 뒤 새 제품 설치, INS-003 BR-29의 업그레이드 행). 이때 서버 연결 화면의 "Back"은 기존 설치 화면으로 갑니다.
  - "Uninstall"은 BR-6을 따릅니다.
- BR-4: 같은 MSI를 다시 실행하면(`Installed`가 참) WixUI 유지관리 환영 화면(`MaintenanceWelcomeDlg`)의 "Next"가 WixUI의 "변경/복구/제거" 화면 대신 기존 설치 화면 `PurplexExistingDlg`로 갑니다.
  - "Reinstall"을 누르면 서버 연결 → TLS·고급 순서로 갑니다. 서버 연결 화면의 "Back"은 기존 설치 화면으로 갑니다.
  - TLS·고급 화면의 "Next"는 확인 화면 없이 곧바로 다시 설치를 시작합니다(Q8). 다시 설치 방식은 `REINSTALLMODE` 값 `ecmus`(같은 버전이거나 오래된 파일, 깨진 파일을 다시 쓰고, 컴퓨터·사용자 레지스트리와 바로 가기를 다시 씀)와 `REINSTALL` 값 `ALL`입니다. 참조 제품과 같은 흐름입니다.
  - 다시 설치에서도 실행 순서의 `RunAgentSetup`이 돌므로(조건 `NOT REMOVE~="ALL"`, INS-002 BR-9) 화면에서 바꾼 값이 설정 덮어쓰기 파일과 이전 입력값 레지스트리에 반영됩니다.
- BR-5: 모든 우리 화면의 "Cancel"은 WixUI의 취소 확인 창(`CancelDlg`)을 띄웁니다. 높은 버전이 이미 있으면 지금처럼 `A newer version of Purplex Agent is already installed.` 오류로 끝나고 화면 흐름에 들어가지 않습니다.

### 3.2 기존 설치 화면의 제거

이 절은 "Uninstall" 단추가 우리 제거 정리를 반드시 거치게 하는 방법을 정합니다. 참조 제품은 다른 판을 지울 때 새 패키지가 옛 제품을 "업그레이드로" 지우게 했는데, 그러면 옛 제품의 제거 정리 조건(`REMOVE~="ALL" AND NOT UPGRADINGPRODUCTCODE`, INS-003 BR-29)이 거짓이 되어 LDAP DLL 빼기·필터 지우기·토큰 지우기가 모두 건너뛰어집니다. 그래서 그 방식을 따르지 않습니다(Q3).

- BR-6: 기존 설치 화면의 "Uninstall"은 상황에 따라 아래처럼 동작합니다.

  | 상황 | "Uninstall"이 하는 일 | 제거 정리 |
  | --- | --- | --- |
  | 같은 MSI(`Installed` 참) | 이 MSI의 제거(`REMOVE`=`ALL`)를 시작하고 화면을 닫은 뒤 진행 화면으로 갑니다 | 돕니다. `UPGRADINGPRODUCTCODE`가 비어 있기 때문입니다 |
  | 다른 판 감지(`Installed` 거짓) | 새 Custom Action `PxStartOldRemoval`이 `msiexec.exe /x <WIX_UPGRADE_DETECTED의 제품 코드>`를 기다리지 않고 따로 실행한 뒤, 이 설치는 아무것도 설치하지 않고 끝납니다 | 옛 제품의 MSI가 진짜 제거로 돌므로 옛 제품에 들어 있는 정리가 돕니다 |

  - 다른 판 감지에서 이 설치가 끝날 때 WixUI는 표준 "설치가 중단됨" 화면(`UserExit`)을 보여 줍니다. 그래서 기존 설치 화면은 이 경우 "Uninstall" 아래 설명을 `Opens the removal of the installed version in a new window and closes this setup.`으로 바꿔 미리 알립니다(3.6절).
  - `PxStartOldRemoval`은 화면 순서에서만 도는 즉시 실행 Custom Action이고, 설치하는 사용자의 권한으로 `msiexec.exe`를 띄웁니다. 띄워진 제거는 스스로 관리자 권한(UAC)을 묻습니다. 이 설치는 아직 실행 단계에 들어가지 않았으므로 두 설치가 겹치지 않습니다.
  - 작업 폴더는 시스템 폴더(`System64Folder`)입니다. 처음 설치 상황이라 설치 폴더가 아직 없을 수 있어, 설치 폴더를 작업 폴더로 쓰면 실행이 실패하기 때문입니다.
  - `WIX_UPGRADE_DETECTED`에 제품 코드가 둘 이상(`;`로 이어짐)이면 "Uninstall" 단추는 눌리지 않는 상태로 나옵니다. 두 판이 함께 설치된 컴퓨터는 지원하지 않는 상태이고(INS-003 범위 밖), 이때는 "프로그램 추가/제거"에서 각각 지웁니다.
- BR-7: 기존 설치 화면은 제거 때 데이터를 남길지(`KEEP_DATA`) 묻지 않습니다(Q9). 남기려면 지금처럼 명령줄로 `msiexec /x <MSI> KEEP_DATA=1`을 씁니다. 같은 MSI의 화면 제거에서도 명령줄로 `KEEP_DATA=1`을 줬다면 그 값이 그대로 정리 명령에 갑니다.
- BR-8: 다시 설치와 제거 모두 Windows를 재부팅하지 않습니다(`REBOOT=ReallySuppress`, INS-001). 화면 설치에서도 Windows Installer는 "다시 시작하시겠습니까" 질문을 띄우지 않고, 쓰고 있는 파일은 다음 부팅 때 바뀝니다. 기존 설치 화면은 이 사실을 안내문으로 보여 줍니다(3.6절).

### 3.3 서버 연결 화면과 TLS·고급 화면의 항목

이 절은 화면에 무엇이 있고 어느 MSI 속성과 이어지는지 정합니다. 속성 이름과 뜻은 INS-002 BR-1·BR-14 그대로입니다.

- BR-9: 서버 연결 화면 `PurplexConnectionDlg`에는 아래 컨트롤이 위에서 아래 순서로 있습니다.

  | 순서 | 컨트롤 | 이어지는 속성 | 화면 기본값(명령줄·지난번 값이 없을 때) |
  | --- | --- | --- | --- |
  | 1 | 입력란 "Management portal URL" | `SERVER_PORTAL_URL` | `https://172.22.9.12:8443`(BR-29) |
  | 2 | 목록 상자 "Agent profile"(항목 `Local`, `Dev`, `Production`, 이 순서. 목록에서만 고름) | `AGENT_PROFILE` | `Production`(Q1) |
  | 3 | 입력란 "Agent ID" | `AGENT_ID` | `auto`(Q1) |

  - BR-29: 포털 주소 기본값은 `https://172.22.9.12:8443`입니다(2026-12-10 사용자 지시). 패키지 파일 `PurplexAgent.wxs`의 `PxDefaultPortalUrl`이 넣습니다. 명령줄에 `SERVER_PORTAL_URL`이 없고, 저장된 지난번 값(`PX_LAST_PORTAL_URL`)이 없고, 설치된 제품의 유지 관리가 아닐 때만 넣습니다. 화면 설치와 무인 설치(`/qn`) 모두에 적용합니다(`Sequence="both"`). 그래서 처음 설치에서 입력란을 지워도 이 주소가 쓰입니다.
  - `auto`는 에이전트가 컴퓨터 이름으로 바꿔 쓰는 값입니다(INS-002 BR-14의 `AGENT_ID` 행).
- BR-10: TLS·고급 화면 `PurplexTransportDlg`에는 아래 컨트롤이 위에서 아래 순서로 있습니다.

  | 순서 | 컨트롤 | 이어지는 속성 | 화면 기본값(명령줄·지난번 값이 없을 때) |
  | --- | --- | --- | --- |
  | 1 | 체크 상자 "Validate the portal TLS certificate" | `USE_TLS`(3.5절 거쳐) | 켜짐(Q1) |
  | 2 | 체크 상자 "Use TLS (mTLS) for Collector gRPC" | `GRPC_TLS`(3.5절 거쳐) | 꺼짐(Q1) |
  | 3 | 입력란 "TLS certificate folder" | `TLS_CERT_DIR` | 빈칸 |
  | 4 | 체크 상자 "Check ntdsai.dll function locations during setup (up to 120 seconds)" | `RUN_OFFSET_EXTRACTION`(3.5절 거쳐) | 꺼짐(Q1) |
  | 5 | 안내문(입력 없음) | - | - |

  - 포털 TLS 체크는 설정 `PortalTls`(포털 인증서 검증)이고, 실제 암호화 여부는 포털 주소의 `http`·`https`가 정합니다(`docs/operations.md`). gRPC TLS 체크는 설정 `GrpcTls`(Collector 통신을 mTLS로 암호화)입니다.
- BR-11: `PROTECTION_MODE`와 `KEEP_DATA`에 이어지는 컨트롤은 어느 화면에도 없습니다. 화면 설치에서 `PROTECTION_MODE`는 명령줄로 준 값, 없으면 `setup`의 이전 입력값 합치기(INS-003 BR-39)로 정해집니다.

### 3.4 미리 채우기와 우선순위

이 절은 화면이 뜰 때 입력란에 무엇이 들어 있는지 정합니다. 핵심은 "명령줄로 준 값이 언제나 이긴다"입니다.

- BR-12: 화면 순서는 레지스트리 `HKLM\Software\PurpleXAgent\Settings`(64비트 보기, INS-003 BR-44)의 값 6개를 읽어 **별도의 읽기 전용 속성**에 넣습니다. 명령줄 속성에 바로 넣지 않는 까닭은, Windows Installer의 레지스트리 찾기(`AppSearch`)가 찾은 값으로 속성을 덮어써 명령줄 값을 지우기 때문입니다.

  | 레지스트리 값 이름 | 읽어 넣는 속성 | 화면에서 채우는 속성 |
  | --- | --- | --- |
  | `SERVER_PORTAL_URL` | `PX_LAST_PORTAL_URL` | `SERVER_PORTAL_URL` |
  | `AGENT_PROFILE` | `PX_LAST_PROFILE` | `AGENT_PROFILE` |
  | `AGENT_ID` | `PX_LAST_AGENT_ID` | `AGENT_ID` |
  | `USE_TLS` | `PX_LAST_PORTAL_TLS` | `PxScreenPortalTls`(체크 상자) |
  | `GRPC_TLS` | `PX_LAST_GRPC_TLS` | `PxScreenGrpcTls`(체크 상자) |
  | `TLS_CERT_DIR` | `PX_LAST_CERT_DIR` | `TLS_CERT_DIR` |

  - `PROTECTION_MODE`는 화면에 없으므로 읽지 않습니다. 화면에 없는 값은 지금처럼 `setup`이 레지스트리에서 가져옵니다.
  - `PORTAL_TOKEN`과 `RUN_OFFSET_EXTRACTION`은 레지스트리에 없으므로(INS-003 BR-38) 미리 채우지 않습니다. 토큰 입력란은 없고, `PORTAL_TOKEN`은 명령줄로만 줍니다(주지 않으면 내장 토큰, INS-002 BR-25).
  - 레지스트리는 일반 사용자도 읽을 수 있으므로(INS-003 BR-44), 관리자 권한을 얻기 전인 화면 단계에서도 읽힙니다.
- BR-13: 화면 순서는 레지스트리를 읽은 바로 뒤, 화면을 띄우기 전에 아래 Custom Action을 표의 순서대로 실행합니다. 모두 속성 하나에 값을 넣는 일만 합니다(형식 51). 조건이 거짓이면 아무것도 하지 않습니다.

  | 순서 | Custom Action | 넣는 속성 | 넣는 값 | 조건(말로) |
  | --- | --- | --- | --- | --- |
  | 1 | `PxFillPortalUrl` | `SERVER_PORTAL_URL` | `[PX_LAST_PORTAL_URL]` | 속성이 비어 있고 지난번 값이 있을 때 |
  | 2 | `PxFillProfile` | `AGENT_PROFILE` | `[PX_LAST_PROFILE]` | 속성이 비어 있고 지난번 값이 있을 때 |
  | 3 | `PxDefaultProfile` | `AGENT_PROFILE` | `Production` | 2번 뒤에도 속성이 비어 있을 때 |
  | 4 | `PxFillAgentId` | `AGENT_ID` | `[PX_LAST_AGENT_ID]` | 속성이 비어 있고 지난번 값이 있을 때 |
  | 5 | `PxDefaultAgentId` | `AGENT_ID` | `auto` | 4번 뒤에도 속성이 비어 있을 때 |
  | 6 | `PxFillCertDir` | `TLS_CERT_DIR` | `[PX_LAST_CERT_DIR]` | 속성이 비어 있고 지난번 값이 있을 때 |
  | 7 | `PxShowPortalTls` | `PxScreenPortalTls` | `1` | `USE_TLS`가 `1`·`true`(대소문자 무시)이거나, `USE_TLS`가 비어 있고 지난번 값이 `0`이 아닐 때(지난번 값이 없을 때 포함) |
  | 8 | `PxShowGrpcTls` | `PxScreenGrpcTls` | `1` | `GRPC_TLS`가 `1`·`true`(대소문자 무시)이거나, `GRPC_TLS`가 비어 있고 지난번 값이 `1`일 때 |
  | 9 | `PxShowOffsets` | `PxScreenOffsets` | `1` | `RUN_OFFSET_EXTRACTION`이 `1`일 때 |

  - 예 1(명령줄이 이김): 레지스트리 `AGENT_PROFILE=Dev`, 명령줄 `msiexec /i <MSI> AGENT_PROFILE=Local` → 2·3번이 하지 않으므로 목록 상자는 `Local`입니다.
  - 예 2(지난번 값): 레지스트리 `USE_TLS=0`, 명령줄에 `USE_TLS` 없음 → 7번 조건이 거짓이라 포털 TLS 체크 상자가 꺼진 채 나옵니다.
  - 예 3(기본값): 레지스트리 키가 없고 명령줄도 없음 → 프로필 `Production`, 에이전트 ID `auto`, 포털 TLS 켜짐, gRPC TLS 꺼짐, 함수 위치 확인 꺼짐, 포털 주소는 `https://172.22.9.12:8443`(BR-29), 인증서 폴더는 빈칸입니다.
  - 예 4(틀린 명령줄 값): 명령줄 `USE_TLS=yes` → 7번 조건이 거짓이라 체크 상자가 꺼진 채 나오고, 그대로 진행하면 3.5절에 따라 `USE_TLS=0`이 넘어갑니다. 화면 설치에서는 사용자가 체크 상자로 값을 확인하므로 이렇게 바꿔 읽습니다. 무인 설치에서는 지금처럼 `setup`이 `yes`를 거부합니다.
- BR-14: 13번 표의 Custom Action과 레지스트리 읽기 결과는 화면 순서에서만 쓰입니다. 실행 순서에는 이 Custom Action들이 없습니다. 그래서 `/qn`·`/qb`·`/passive` 설치는 미리 채우기를 하지 않고, 속성은 지금처럼 명령줄 값 그대로 `setup`에 가며, `setup`이 이전 입력값을 합칩니다(INS-003 BR-39).
  - 화면을 줄인 설치(`/qr`)는 화면 순서가 돌므로 미리 채우기와 화면 기본값(`Production`, `auto`)이 적용됩니다. TLS·고급 화면의 "Next"는 지나지 않으므로 체크 값 셋은 `1`/`0`으로 바뀌지 않습니다.
  - 레지스트리 읽기(`AppSearch`)는 Windows Installer가 실행 순서에서도 한 번 더 하지만, 결과를 넣는 `PX_LAST_*` 속성은 실행 순서의 어떤 동작도 쓰지 않습니다.
- BR-15: 화면에서 넘긴 값은 `setup`에게 "명령줄로 준 속성"과 같습니다. 그래서 `setup`의 동작은 바뀌지 않지만 결과가 두 가지 달라집니다.
  - `setup` 기록의 `완료: 이전 입력값 (가져온 값 <n>개...)`에서 `<n>`이 작아집니다. 화면이 미리 채운 값은 레지스트리가 아니라 속성에서 온 것으로 세기 때문입니다.
  - 화면 기본값(`AGENT_PROFILE=Production`, `AGENT_ID=auto`, 체크 상자의 `0`/`1`)도 속성으로 넘어가므로 `setup`이 레지스트리에 저장합니다(INS-003 BR-43의 "1·2번에서 온 값"). 무인 설치라면 기본값은 저장하지 않고 지웁니다. 에이전트가 쓰는 값은 두 경우가 같습니다.
- BR-16: 입력란을 비우면 그 속성은 "비어 있음"으로 넘어가고, `setup`은 지난번 값을 씁니다(INS-003 BR-40). 그래서 화면에서도 저장된 값을 지울 수 없습니다. 인증서 폴더 안내문이 이 사실을 알립니다(3.6절).

### 3.5 체크 상자 값을 명시 값으로 넘기기

이 절은 "체크를 끈 것"과 "값을 주지 않은 것"이 섞이지 않게 하는 방법을 정합니다. Windows Installer의 체크 상자는 켜면 속성에 정해진 값을 넣고, 끄면 속성을 비웁니다. 그런데 `setup`에서 빈 속성은 "지난번 값을 씀"이라서(INS-003 BR-40), 지난번에 켜 두었던 값을 화면에서 꺼도 다시 켜진 값으로 설치됩니다.

- BR-17: 세 체크 상자는 MSI 속성이 아니라 화면 도움 속성 `PxScreenPortalTls`, `PxScreenGrpcTls`, `PxScreenOffsets`에 이어집니다. 켜면 값은 `1`이고, 끄면 비어 있습니다.
  - 이름에 소문자가 있어 Windows Installer가 개인 속성으로 다룹니다. 그래서 명령줄로 줄 수 없고 실행 순서로 넘어가지 않습니다.
  - 체크 상자를 `USE_TLS`에 바로 이으면 안 되는 까닭이 하나 더 있습니다. 체크 상자는 속성이 비어 있지 않으면 켜진 것으로 보이므로, `USE_TLS=0`이나 `RUN_OFFSET_EXTRACTION`의 기본값 `0`도 켜진 체크로 나타납니다.
- BR-18: TLS·고급 화면의 "Next"는 화면을 옮기기 전에 아래 여섯 동작을 먼저 합니다. 처음 설치·업그레이드·다시 설치의 모든 갈래에서 같습니다.

  | 화면 도움 속성 | 켜져 있으면 | 꺼져 있으면 |
  | --- | --- | --- |
  | `PxScreenPortalTls` | `USE_TLS`=`1` | `USE_TLS`=`0` |
  | `PxScreenGrpcTls` | `GRPC_TLS`=`1` | `GRPC_TLS`=`0` |
  | `PxScreenOffsets` | `RUN_OFFSET_EXTRACTION`=`1` | `RUN_OFFSET_EXTRACTION`=`0` |

  - 예: 레지스트리 `USE_TLS=1`인 컴퓨터에서 화면 업그레이드 중 포털 TLS 체크를 끄면 `setup`은 속성 `USE_TLS=0`을 받습니다. 설정 덮어쓰기 파일의 `PortalTls`는 `false`, 레지스트리 `USE_TLS`는 `0`이 됩니다.
  - `USE_TLS`·`GRPC_TLS`·`RUN_OFFSET_EXTRACTION`은 이미 `Secure="yes"`(INS-002 BR-2)이므로 관리자 권한으로 도는 실행 순서까지 값이 갑니다.

### 3.6 화면 문구

이 절은 화면에 보이는 글자를 정합니다. 문구는 참조 제품처럼 영어입니다. `[ProductName]`은 Windows Installer가 `Purplex Agent`로 바꿔 보여 주는 자리 표시입니다.

- BR-19: 화면 제목·설명·이름표·안내문·단추 글자는 아래 표 그대로이고, 모두 ASCII 글자입니다(긴 줄표 같은 글자를 쓰지 않음). 단추 글자의 `&`는 Alt 키 바로 가기 표시입니다. 제목 글자는 WixUI의 제목 글꼴로 보입니다.

  | 화면 | 자리 | 글자 |
  | --- | --- | --- |
  | 서버 연결 | 창 제목 | `[ProductName] Setup - Portal Connection` |
  | 서버 연결 | 제목 | `Portal Connection` |
  | 서버 연결 | 설명 | `Enter how the agent connects to the management portal.` |
  | 서버 연결 | 이름표 1 | `Management portal URL:` |
  | 서버 연결 | 안내 1 | `Leave blank to use the agent default. The agent gets the Collector list from the portal at startup.` |
  | 서버 연결 | 이름표 3 | `Agent profile:` |
  | 서버 연결 | 안내 3 | `Choose Local, Dev, or Production.` |
  | 서버 연결 | 이름표 4 | `Agent ID:` |
  | 서버 연결 | 안내 4 | `auto = computer name` |
  | TLS·고급 | 창 제목 | `[ProductName] Setup - TLS and Advanced Options` |
  | TLS·고급 | 제목 | `TLS and Advanced Options` |
  | TLS·고급 | 설명 | `Choose transport security and domain controller options.` |
  | TLS·고급 | 체크 상자 1·2 | BR-10 표의 글자 |
  | TLS·고급 | 이름표 | `TLS certificate folder:` |
  | TLS·고급 | 안내 | `Leave blank to keep the saved folder, or C:\ProgramData\PurpleXAgent\certs if none is saved. Expected files: client.crt, client.key, collector-ca.crt.` |
  | TLS·고급 | 체크 상자 3 | BR-10 표의 글자 |
  | TLS·고급 | 아래 안내문 | `Command-line installation still works. These values are passed to purplex-agent.exe setup.` |
  | 기존 설치 | 창 제목 | `[ProductName] Setup - Existing Installation` |
  | 기존 설치 | 제목 | `[ProductName] is already installed` |
  | 기존 설치 | 설명 | `Reinstall the agent with new settings, or remove it completely.` |
  | 기존 설치 | 단추 1 | `&Reinstall` |
  | 기존 설치 | 단추 1 설명 | `Deletes all agent files and data (rules, logs, certificates), then installs again.` |
  | 기존 설치 | 단추 2 | `&Uninstall` |
  | 기존 설치 | 단추 2 설명(`Installed` 참) | `Removes the agent and its whole data folder, unless KEEP_DATA=1 is given on the command line.` |
  | 기존 설치 | 단추 2 설명(다른 판 감지) | `Opens the removal of the installed version in a new window and closes this setup.` |
  | 기존 설치 | 아래 안내문 | `Windows is never restarted automatically. Files in use by LSASS are replaced at the next restart.` |
  | 입력 알림 | 창 제목 | `[ProductName] Setup` |
  | 입력 알림 | 단추 | `OK` |
  | 모든 우리 화면 | 단추 | `&Back`, `&Next`, `Cancel` |

### 3.7 화면의 입력 확인

이 절은 화면이 어떤 입력을 미리 막는지 정합니다. 화면은 `setup`의 검사(INS-002 BR-13~BR-16)를 다시 만들지 않고, 명령줄이 깨지거나 흔히 틀리는 경우만 막습니다(Q2).

- BR-20: "Next"를 누를 때 아래 조건에 걸리면 화면은 다음 화면으로 가지 않고 입력 알림 창 `PurplexInputNoticeDlg`에 해당 문구를 띄웁니다. 알림 창의 "OK"를 누르면 같은 화면으로 돌아갑니다. 여러 칸이 틀리면 표의 위쪽 하나만 알립니다. 조건은 Windows Installer 조건식(포함 `><`, 시작 `<<`, 끝 `>>`, 대소문자 무시 `~`)만으로 씁니다.

  | 화면 | 칸 | 막는 입력 | 문구 |
  | --- | --- | --- | --- |
  | 서버 연결 | 포털 주소 | 비어 있지 않은데 `http://`·`https://`(대소문자 무시)로 시작하지 않음 | `The management portal URL must start with http:// or https://.` |
  | 서버 연결 | 포털 주소 | 큰따옴표(`"`)가 있거나 역슬래시(`\`)로 끝남 | `The management portal URL must not contain a double quotation mark (") or end with a backslash (\).` |
  | 서버 연결 | 에이전트 ID | 큰따옴표가 있거나 역슬래시로 끝남 | `The agent ID must not contain a double quotation mark (") or end with a backslash (\).` |
  | TLS·고급 | 인증서 폴더 | 큰따옴표가 있거나 역슬래시로 끝남 | `The TLS certificate folder must not contain a double quotation mark (") or end with a backslash (\).` |

  - 까닭: 큰따옴표와 끝 역슬래시는 `setup` 명령줄의 인수 경계를 깨뜨려 사용 오류(INS-002 BR-12)로 설치가 되돌려지는데, 그때 화면에는 원인 없이 "설치 중 오류"만 보입니다. 폴더 찾아보기 창이 끝 역슬래시를 붙이기 쉬워 흔히 걸립니다. 예: `D:\certs\`는 알림이 뜨고, `D:\certs`는 통과합니다.
  - 알림 문구에는 사용자가 넣은 값을 싣지 않습니다. 문구는 화면 도움 속성 `PxNoticeText`에 넣어 알림 창이 보여 줍니다.
- BR-21: 화면이 통과시킨 값이 `setup`의 검사에서 틀리면(예: 포털 주소에 쿼리가 있음, 인증서 폴더가 상대 경로) 지금처럼 `setup`이 종료 코드 1로 끝나고 MSI가 1603으로 되돌립니다. 원인은 `<ProgramData>\install-setup.log`에 남습니다(INS-002 BR-41).

### 3.8 설치 폴더

이 절은 설치 폴더를 정합니다. 설치 폴더는 고를 수 없습니다. 일반 사용자가 폴더를 미리 만들 수 있는 위치에 설치하면, 설치 때 권한을 다시 걸어도 폴더 소유자와 미리 넣은 파일이 남아 SYSTEM 서비스와 LSASS가 읽는 폴더에 DLL을 심는 일(PRD FR-INSTALL-02의 "DLL 심기")을 막지 못하기 때문입니다.

- BR-22: 설치 폴더는 항상 `C:\Program Files\PurpleXAgent\`입니다(2026-12-07 사용자 결정).
  - 설치 화면에는 폴더 선택 화면이 없습니다(BR-1~BR-4).
  - 명령줄로 `INSTALLFOLDER`를 줘도 쓰지 않습니다. 속성 넣기 동작 `PxFixFolder`가 `CostFinalize`(설치 폴더를 확정하는 단계) 앞에서 화면 순서와 실행 순서 모두에 조건 없이 `INSTALLFOLDER`를 `[ProgramFiles64Folder]PurpleXAgent\`로 덮어씁니다. 명령줄 `INSTALLFOLDER`는 이 스펙 전에도 문서로 약속한 기능이 아니었습니다.
  - 예: `msiexec /i <MSI> /qn INSTALLFOLDER=D:\Apps`를 실행하면 기본 폴더에 설치되고 `D:\Apps`는 그대로입니다.
  - 예전 판을 명령줄로 다른 폴더에 설치한 컴퓨터를 올리면 새 판은 기본 폴더에 설치됩니다. 옛 폴더의 파일은 업그레이드가 지우고, LSASS가 쓰고 있는 파일은 다음 부팅 때 지웁니다.
  - MSI는 설치 폴더에 권한을 따로 걸지 않습니다. 폴더는 `Program Files`의 권한을 물려받고, 일반 사용자는 그 아래에 파일을 만들 수 없습니다.
- BR-23: 삭제됨(2026-12-07 사용자 결정). MSI가 설치 폴더 권한을 걸던 규칙입니다. 설치 폴더를 고를 수 없게 되어(BR-22) 따로 걸 필요가 없습니다.
- BR-28: 삭제됨(2026-12-07 사용자 결정). 고른 폴더 아래에 `PurpleXAgent` 하위 폴더를 붙이던 규칙입니다. 폴더를 고를 수 없게 되어(BR-22) 필요 없습니다.

### 3.9 WiX UI 확장과 패키지 정의

- BR-24: `install/PurplexAgent.wixproj`는 `PackageReference` 하나 `WixToolset.UI.wixext` 판 `5.0.2`를 갖습니다. WiX SDK 판(`WixToolset.Sdk/5.0.2`)과 같은 판입니다. 다른 새 패키지는 없습니다.
  - 빌드 PC는 이 패키지를 NuGet에서 받거나 로컬 NuGet 캐시에 갖고 있어야 합니다. `install/build.ps1`의 단계 구성은 바뀌지 않습니다(7단계 `dotnet build`가 패키지를 받음).
  - 이 확장은 MSI 안에 화면용 Custom Action DLL(설치 폴더 경로 확인 등)을 넣습니다. 이 DLL은 화면 순서에서만 돕니다. MSI 전체는 지금처럼 INS-004로 서명합니다.
- BR-25: 화면 정의는 새 파일 `install/PurplexAgentScreens.wxs` 하나에 둡니다(Q6). WiX SDK는 `install/` 아래의 `.wxs`를 모두 컴파일하므로 프로젝트 파일에 따로 적지 않습니다. `install/PurplexAgent.wxs`에는 패키지와 실행 순서, 속성과 레지스트리 찾기, 설치 폴더 고정(BR-22)을 두고, 화면 묶음을 참조합니다.
- BR-26: 두 파일의 요소와 속성은 4.4절 허용 목록 그대로입니다. `Binary`, `RegistryKey`, `RegistryValue`, `ScheduleReboot`, `ForceReboot`, `Environment` 요소는 지금처럼 쓰지 않습니다. MSI는 레지스트리에 아무것도 쓰지 않고 읽기만 합니다. 이전 입력값을 쓰는 쪽은 여전히 `setup` 하나입니다(INS-003 BR-43).
- BR-27: `setup`을 부르는 Custom Action(`RunAgentSetup`)의 명령줄, 제거 Custom Action 셋, 서비스 요소, 속성 12개의 값(`AGENT_PROFILE`에 값 없음, `RUN_OFFSET_EXTRACTION=0`, `PORTAL_TOKEN`은 `Hidden="yes"`)은 INS-002·INS-003 그대로입니다.

### 3.10 참조 제품과 다르게 한 곳

이 절은 같은 화면을 만들되 일부러 다르게 한 점과 까닭을 한곳에 모읍니다.

| 참조 제품 | 이 스펙 | 까닭 |
| --- | --- | --- |
| 포털 토큰이 소스에 고정되어 화면에 없음 | 화면에 없음. 명령줄 `PORTAL_TOKEN`이 없으면 내장 토큰 저장(INS-002 BR-25) | 2026-12-10 사용자 지시(PRD D-55) |
| 포털 주소 기본값이 사내 주소 | 빈칸 | 고객 환경 주소를 제품에 넣지 않음 |
| 프로필 기본값 `Dev`, 직접 입력 가능 | `Production`, 목록에서만 고름 | `setup` 기본값과 같게(Q1), 오타 방지 |
| 두 TLS 체크 기본값 켜짐 | 포털 켜짐, gRPC 꺼짐 | 에이전트 설정 기본값(`PortalTls` true, `GrpcTls` false)과 같게(Q1) |
| 함수 위치 계산 기본 켜짐, "DC에 필요" 문구 | 기본 꺼짐, "120초까지 걸리는 확인" 문구 | 우리 에이전트는 주입할 때마다 계산하므로 설치 때 필요하지 않음(INS-002 BR-40) |
| MSI가 입력값을 레지스트리에 쓰고, 쓰기 직전에 체크 값을 바꿈 | MSI는 읽기만, 화면을 떠날 때 체크 값을 `1`/`0`으로 바꿈 | 이전 입력값의 쓰는 쪽은 `setup` 하나(INS-003 Q10) |
| 다른 판 제거를 새 패키지의 업그레이드 제거로 처리 | 옛 제품의 진짜 제거를 따로 띄움 | 업그레이드 제거는 우리 정리를 건너뜀(BR-6, Q3) |
| 입력 확인 없음 | 명령줄을 깨뜨리는 입력만 알림 | 원인 없는 1603을 줄임(Q2) |
| 설치 폴더를 고르는 화면이 있음 | 화면이 없고 항상 `C:\Program Files\PurpleXAgent` | 일반 사용자가 미리 만든 폴더에 설치되면 DLL 심기를 막을 수 없음(BR-22, 사용자 결정) |
| "프로그램 추가/제거"의 복구 단추 숨김 | 숨기지 않음 | 지금 있는 기능을 줄이지 않음(Q7) |

## 4. 경계 계약

계약은 양쪽이 함께 지켜야 하는 형식 약속입니다. 이 스펙의 계약은 모두 MSI 안이거나 MSI와 `setup` 사이입니다. 공유 메모리, 이벤트 파이프, `purplex-rules.dll` C 내보내기, `injection` 출력, 설정 키, C#↔C++ 형식은 바뀌지 않습니다.

| 계약 | 쓰는 쪽 | 읽는 쪽 | 변경 |
| --- | --- | --- | --- |
| 설치 입력값 레지스트리 `HKLM\Software\PurpleXAgent\Settings`(값 7개 중 6개) | `setup`(INS-003 BR-43, 바뀌지 않음) | `setup`(그대로), `uninstall cleanup`(그대로), **MSI 화면 순서**(`install/PurplexAgent.wxs`의 `RegistrySearch`, BR-12) | 읽는 쪽 추가. 값 이름과 표준 표기(INS-003 BR-43)를 바꾸면 화면 미리 채우기도 같은 변경에서 고침 |
| MSI 속성 9개 → `setup` 명령줄 | 화면(`install/PurplexAgentScreens.wxs`) 또는 명령줄 → `install/PurplexAgent.wxs`의 `RunAgentSetup` | `purplex-agent/src/Purplex.Agent.Core/InstallSetup/`(명령 해석·검증, 바뀌지 않음) | 형식 그대로. 화면 설치에서 체크 값 셋은 늘 `1` 또는 `0`(BR-18) |
| 옛 제품 제거 실행 `msiexec.exe /x <제품 코드>` | 새 MSI의 `PxStartOldRemoval`(BR-6) | 옛 제품 MSI의 제거(INS-003 4.3절 정리 Custom Action) | 신설 |

### 4.1 `install/PurplexAgent.wxs`에 더하는 것

| 요소 | 값 |
| --- | --- |
| 루트 이름공간 | 지금의 `http://wixtoolset.org/schemas/v4/wxs`에 더해 `xmlns:ui="http://wixtoolset.org/schemas/v4/wxs/ui"` 하나 |
| `Property`(6개 더함, 값 없음, `Secure` 없음) | `PX_LAST_PORTAL_URL`, `PX_LAST_PROFILE`, `PX_LAST_AGENT_ID`, `PX_LAST_PORTAL_TLS`, `PX_LAST_GRPC_TLS`, `PX_LAST_CERT_DIR`. 각각 `RegistrySearch` 하나를 가짐 |
| `SetProperty` 1개 | `Id="INSTALLFOLDER"`, `Action="PxFixFolder"`, `Value="[ProgramFiles64Folder]PurpleXAgent\"`, `Sequence="both"`, `Before="CostFinalize"`, 조건 없음(BR-22) |
| `RegistrySearch`(6개) | `Root="HKLM"`, `Key="Software\PurpleXAgent\Settings"`, `Name`=BR-12 표의 레지스트리 값 이름, `Type="raw"`, `Bitness="always64"` |
| `StandardDirectory` | 자식 없는 `Id="System64Folder"` 하나를 더함(`PxStartOldRemoval`의 작업 폴더, BR-6) |
| `ui:WixUI` | `Id="WixUI_InstallDir"`, `InstallDirectory="INSTALLFOLDER"` |
| `UIRef` | `Id="PurplexScreenFlow"`(4.2절의 화면 묶음) |
| `Property` 전체 | 18개: INS-003 4.4절의 12개 + 위 6개 |

### 4.2 `install/PurplexAgentScreens.wxs`

| 요소 | 값 |
| --- | --- |
| `Fragment` 하나 안에 `UI` 하나 | `Id="PurplexScreenFlow"` |
| `Dialog` 4개 | `PurplexConnectionDlg`, `PurplexTransportDlg`, `PurplexExistingDlg`, `PurplexInputNoticeDlg` |
| 컨트롤과 속성 | BR-9·BR-10 표. 프로필은 `Type="ComboBox"`, `ComboList="yes"`, 항목 셋. 체크 상자는 `CheckBoxValue="1"` |
| `Publish` | BR-2~BR-6의 화면 이동(설치 폴더 선택 화면 `InstallDirDlg`를 건너뜀), BR-18의 체크 값 바꾸기, BR-20의 알림, BR-4의 `ReinstallMode` `ecmus`·`Reinstall` `ALL`, BR-6의 `Remove` `ALL`·`DoAction` `PxStartOldRemoval` |
| `SetProperty` 9개 | BR-13 표. 모두 `Sequence="ui"`, 1번은 `After="AppSearch"`, 나머지는 바로 앞 번호 뒤 |
| `CustomAction` `PxStartOldRemoval` | `Directory="System64Folder"`, `ExeCommand="msiexec.exe /x [WIX_UPGRADE_DETECTED]"`, `Execute="immediate"`, `Return="asyncNoWait"` |

만든 MSI의 표에서 기대하는 값은 아래와 같습니다(S-11).

| 표 | 기대 |
| --- | --- |
| `Dialog` | 우리 대화 상자 4개가 있음 |
| `Control` | `PROTECTION_MODE`·`KEEP_DATA`·`PORTAL_TOKEN`에 이어진 컨트롤이 없음 |
| `ControlEvent` | `PurplexTransportDlg`의 `Next`에 `[USE_TLS]`·`[GRPC_TLS]`·`[RUN_OFFSET_EXTRACTION]` 행이 값 `1`(조건 도움 속성)과 `0`(조건 `NOT` 도움 속성)으로 2개씩 있음 |
| `AppSearch`, `RegLocator` | `PX_LAST_*` 6개. `Root` 2(HKLM), `Type` 18(raw 2 + 64비트 16). `CompLocator` 행은 없음 |
| `CustomAction` | `PxFill*`·`PxDefault*`·`PxShow*` 9개와 `PxFixFolder`는 `Type` 51, `PxStartOldRemoval`은 `Type` 226(폴더 기준 실행 파일 34 + 기다리지 않음 192). INS-003 4.3절의 넷은 그대로 |
| `InstallUISequence` | BR-13 표의 9개가 `AppSearch` 뒤, `CostFinalize` 앞에 표 순서대로 있음. `PxFixFolder`가 `CostFinalize` 앞에 있음 |
| `InstallExecuteSequence` | BR-13 표의 9개와 `PxStartOldRemoval`이 없음. 우리가 새로 넣은 동작은 `CostFinalize` 앞의 `PxFixFolder`뿐. `RunAgentSetup`과 제거 Custom Action 셋은 INS-003 4.3절 순서 그대로 |
| `Property` | `AGENT_PROFILE` 행이 없고 `RUN_OFFSET_EXTRACTION=0`(INS-003 S-42 그대로). `MsiHiddenProperties`에 `PORTAL_TOKEN`이 있음 |
| `MsiLockPermissionsEx` | 표가 없거나 행이 없음 |

### 4.3 `install/PurplexAgent.wixproj`

`Project`의 자식은 `Import`(`..\version.props`), `PropertyGroup`(지금 셋 그대로), `ItemGroup` 하나입니다. `ItemGroup`에는 `<PackageReference Include="WixToolset.UI.wixext" Version="5.0.2" />` 하나만 있습니다.

### 4.4 패키지 정의 허용 목록 (INS-003 4.4절에 대한 변경)

INS-003 4.4절까지의 행은 그대로 두고 아래를 바꿉니다. 허용 목록은 이제 `install/PurplexAgent.wxs`와 `install/PurplexAgentScreens.wxs` 두 파일 모두에 적용합니다. 표에 없는 요소·속성은 쓰지 않습니다.

| 요소 | 속성 | 정해진 값 | 구분 |
| --- | --- | --- | --- |
| `Property` | `Id`, `Value`, `Secure`, `Hidden` | 18개(4.1절) | 바뀜(12개) |
| `RegistrySearch` | `Root`, `Key`, `Name`, `Type`, `Bitness` | 6개(4.1절) | 신설(금지 해제) |
| `StandardDirectory` | `Id` | 3개: `ProgramFiles64Folder`, `CommonAppDataFolder`, 자식 없는 `System64Folder` | 바뀜(2개) |
| `WixUI`(이름공간 `ui`) | `Id`, `InstallDirectory` | 1개 | 신설 |
| `UIRef` | `Id` | 1개 | 신설(금지 해제) |
| `Fragment` | - | 1개(`PurplexAgentScreens.wxs`) | 신설 |
| `UI` | `Id` | 1개 | 신설(금지 해제) |
| `Dialog` | `Id`, `Width`, `Height`, `Title` | 4개 | 신설 |
| `Control` | `Id`, `Type`, `X`, `Y`, `Width`, `Height`, `Text`, `Property`, `Password`, `CheckBoxValue`, `ComboList`, `Default`, `Cancel`, `Transparent`, `NoPrefix`, `DisableCondition`, `ShowCondition`, `HideCondition` | BR-9·BR-10·BR-19 | 신설 |
| `ComboBox` | `Property` | 1개 | 신설 |
| `ListItem` | `Text`, `Value` | 3개 | 신설 |
| `Publish` | `Dialog`, `Control`, `Event`, `Value`, `Property`, `Order`, `Condition` | 4.2절 | 신설 |
| `SetProperty` | `Id`, `Action`, `Value`, `Sequence`, `After`, `Before`, `Condition` | 10개(BR-13의 9개 + BR-22의 `PxFixFolder`) | 신설 |
| `CustomAction` | 지금 속성에 `Directory` 더함 | 5개(INS-003 4개 + `PxStartOldRemoval`) | 바뀜(4개) |

- 금지 요소는 `Binary`, `RegistryKey`, `RegistryValue`, `ScheduleReboot`, `ForceReboot`, `Environment`입니다(`UI`, `UIRef`, `RegistrySearch`는 금지에서 빠짐).
- `Component` 30개는 지금처럼 속성이 없습니다. `ComponentSearch`, `CreateFolder`, `PermissionEx`는 쓰지 않습니다.
- 루트 이름공간은 WiX 기본과 `ui` 둘뿐입니다(`util` 등 다른 확장은 없음).
- `install/` 아래 정의 파일(`.wxs`·`.wxl`·`.wxi`, `publish`·`bin`·`obj` 밖)은 `PurplexAgent.wxs`, `PurplexAgentScreens.wxs`, `PurplexAgent.wxl` 셋입니다.
- 우리 컨트롤 ID·속성 이름·Custom Action 이름은 참조 제품의 이름과 달라야 합니다. 게이트 `cleanroom`이 잡도록 참조 제품의 화면 이름을 금지어에 더합니다(10장).

## 5. 비기능·안전

- **fail 방향·hook 경로**: 바뀌지 않습니다. 화면은 설치 옵션만 모으고, 요청 판정·주입·제거 정리는 INS-002·INS-003 그대로입니다.
- **비밀(토큰)**: 토큰 입력란은 없습니다. `PORTAL_TOKEN`은 `Hidden="yes"`라서(INS-002 BR-4) Windows Installer는 화면에서 값이 바뀔 때의 기록과 속성 목록에도 별표를 씁니다. `setup` 명령줄은 `HideTarget="yes"`로 기록에 남지 않습니다. 토큰은 레지스트리에 저장되지 않고 미리 채워지지 않으며, 입력 알림 문구에도 실리지 않습니다. 테스트 VM에서 `/l*v` 기록에 토큰 글자가 없는지 확인합니다(S-13).
- **DC 안정성**: 화면 설치도 재부팅하지 않고 재부팅을 묻지도 않습니다(BR-8). 다시 설치는 `RunAgentSetup`을 다시 돌리고 서비스를 멈췄다 시작합니다(INS-003 BR-54).
- **권한**: 화면 순서는 설치하는 사용자의 권한으로 돕니다. 화면 순서가 하는 일은 레지스트리 읽기, 속성 넣기, 옛 제품 제거 띄우기뿐입니다. 설치 폴더는 항상 `Program Files` 아래라서(BR-22) 일반 사용자가 파일을 만들 수 있는 위치에 설치되지 않습니다.
- **레지스트리 읽기의 한계**: `Type="raw"`로 읽은 문자열 값이 `#`으로 시작하면 Windows Installer는 앞에 `#`을 하나 더 붙여 돌려줍니다. 포털 주소·프로필·인증서 폴더·체크 값은 `#`으로 시작할 수 없지만, 에이전트 ID가 `#`으로 시작하면 화면에 `##...`로 미리 채워집니다. 그런 이름은 지원하지 않는다고 운영 문서에 적습니다.
- **공급망**: 새 NuGet 패키지 `WixToolset.UI.wixext` 5.0.2가 들어옵니다. WiX SDK와 같은 출처·판입니다. 화면용 Custom Action DLL이 MSI에 들어갑니다(BR-24).
- **개발 PC**: 자동 시험은 WiX 소스를 XML로 읽기만 합니다. 만든 MSI는 읽기 전용으로 열거나 설치 없이 세션으로만 엽니다(S-11·S-12). 설치·제거·화면 확인은 테스트 VM에서 사람이 합니다.

## 6. 수락 기준

- AC-1: 처음 설치·업그레이드·같은 MSI 다시 실행에서 화면이 BR-2~BR-4 순서로 나오고 설치 폴더 선택 화면과 라이선스 화면이 없다 → S-08, S-13, S-14, S-16
- AC-2: 두 입력 화면의 컨트롤·이어지는 속성·문구·기본값이 BR-9·BR-10·BR-19와 같고, `PROTECTION_MODE`·`KEEP_DATA` 컨트롤이 없으며, 문구가 ASCII다 → S-06, S-11, S-13
- AC-3: 미리 채우기는 명령줄 > 지난번 값 > 화면 기본값 순서이고, 토큰과 함수 위치 확인은 미리 채우지 않으며, 화면 순서에서만 돈다 → S-04, S-05, S-12, S-14, S-15
- AC-4: TLS·고급 화면을 떠날 때 체크 값 셋이 늘 `1` 또는 `0`으로 넘어가 꺼진 체크가 지난번 값으로 되돌아가지 않는다 → S-07, S-11, S-14
- AC-5: 화면에 토큰 입력란이 없고, MSI 기록·설치 기록 어디에도 토큰 글자가 없다 → S-06, S-11, S-13, S-14
- AC-6: 기존 설치 화면의 다시 설치는 `setup`을 다시 돌리고, 제거는 같은 MSI든 다른 판이든 우리 제거 정리를 거친다 → S-08, S-09, S-11, S-16, S-17, S-18
- AC-7: 명령줄을 깨뜨리는 입력과 `http(s)://`가 아닌 포털 주소는 화면이 알림 문구로 막고, 그 밖의 틀린 값은 `setup`이 거부한다 → S-08, S-19
- AC-8: `/qn` 무인 설치의 `setup` 명령줄·속성 처리·제거 정리가 INS-002·INS-003 그대로다(명령줄 `INSTALLFOLDER`를 쓰지 않는 것만 다름) → S-03, S-05, S-09, S-11, S-20
- AC-9: WiX 프로젝트는 `WixToolset.UI.wixext` 5.0.2 하나만 더하고, 두 정의 파일이 새 허용 목록 그대로이며, 만든 MSI가 오류 없이 나온다 → S-01, S-02, S-03, S-10
- AC-10: 처음 설치와 업그레이드 화면에서 설치 폴더를 고를 수 없고 기본 폴더에 설치되며, MSI는 폴더 권한을 따로 걸지 않는다 → S-08, S-09, S-11, S-13, S-14
- AC-11: 명령줄로 `INSTALLFOLDER`를 줘도 기본 폴더에 설치되고, 준 폴더는 바뀌지 않는다 → S-21, S-22

## 7. 영향 경계와 담당

| 경계 | 담당 | 테스트 프로젝트 |
| --- | --- | --- |
| `install/PurplexAgent.wxs`, 새 `install/PurplexAgentScreens.wxs`, `install/PurplexAgent.wixproj` | adapter-engineer | `tools/tests/Test-InstallBuild.ps1` + `@manual` |
| `tools/tests/Test-InstallBuild.ps1` 기대값 변경과 새 사례 | test-engineer | 위 |
| 기준 문서·INS-001·INS-002·INS-003·PRD 변경(10장), `docs/e2e-test-scenario.md`, `tools/cleanroom/legacy-identifiers.txt`, `AGENTS.md` | 메인 세션 | `tools/check-spec-trace.ps1`, `tools/check-doc-wording.ps1`, `tools/tests/Test-CheckCleanroom.ps1` |

C# 코드(`purplex-agent/`)와 네이티브 모듈은 바뀌지 않습니다(core-engineer·native-engineer 없음). `tools/gates/AffectedTargets.ps1`은 이미 `install/**/*.wxs`·`*.wixproj`를 `Test-InstallBuild.ps1`과 clean-room에 잇고 있으므로 바뀌지 않습니다. 새 `contracts/` 폴더는 만들지 않습니다.

## 8. 승인 지점

**기록하고 진행하는 결정 지점**

| 결정 지점 | 내용 |
| --- | --- |
| 스펙 승인 | `상태: approved`와 "사용자 위임으로 승인" 이력. 9장 질문을 권장안으로 결정 |
| 새 NuGet·WiX 확장 | `WixToolset.UI.wixext` 5.0.2(BR-24). INS-003 8장이 "화면을 만들면 결정 지점"이라고 적어 둔 항목 |
| 테스트 기대값 변경 | INS-001 S-17·S-22·S-36·S-37·S-38, INS-002 S-27·S-28·S-35, INS-003 S-35·S-36·S-40·S-51(10장). 스펙·시나리오를 먼저 고치고 이력에 남김 |
| 경계 계약 변경 | 4장 표: MSI가 설치 입력값 레지스트리를 읽는 쪽으로 추가, 옛 제품 제거 실행 |
| PRD 결정 변경 | D-50의 "설치 화면은 만들지 않으며" 부분을 새 결정 D-51이 대체. FR-INSTALL-03·07 문장 변경 |
| clean-room 목록 변경 | `tools/cleanroom/legacy-identifiers.txt`에 참조 제품의 화면 이름 추가(10장, Q10) |
| 보안 결정 | 설치 폴더 고정(BR-22, 사용자 결정), 화면 단계에서 일반 사용자 권한으로 띄우는 옛 제품 제거(BR-6, Q3, 사람 확인 권장) |

**멈추고 묻는 관문**

| 관문 | 내용 |
| --- | --- |
| 설치·제거·화면 확인 | S-13~S-20과 S-22는 사람이 테스트 VM에서 실행합니다. 개발 PC에서 MSI를 설치·제거하지 않습니다 |
| 삭제, 커밋 | 사람이 요청할 때만 |

**최종 보고의 "사람 확인 권장"에 적을 것**

- 설치 폴더는 고를 수 없고 명령줄 `INSTALLFOLDER`도 쓰지 않음. 예전에 다른 폴더에 설치한 컴퓨터는 업그레이드 때 폴더가 기본 폴더로 바뀜(BR-22)
- 다른 판 감지에서 "Uninstall"은 옛 제품 제거를 따로 띄우고 이 설치는 "중단됨" 화면으로 끝남(BR-6, Q3)
- 화면 설치는 기본값까지 레지스트리에 저장해 무인 설치와 저장 내용이 다름(BR-15)
- 화면에서도 저장된 값을 비워 지울 수 없음(BR-16, INS-003 BR-40)
- 빌드 PC가 NuGet에서 `WixToolset.UI.wixext`를 받아야 함(BR-24)

## 9. 확인 필요 질문

모든 BR은 권장안 A로 적었습니다. B를 고르면 적힌 BR을 고칩니다. 다만 Q4와 Q5는 2026-12-07 사용자 결정으로 대체되었습니다(BR-22).

- **Q1. 명령줄·지난번 값이 없을 때 화면 기본값을 무엇으로 할까요?**
  - 권장 A: 프로필 `Production`, 에이전트 ID `auto`, 포털 TLS 켜짐, gRPC TLS 꺼짐, 함수 위치 확인 꺼짐(BR-9·BR-10). 프로필은 `setup`의 기본값(INS-003 BR-39)과 같아 화면 설치와 무인 설치가 같은 프로필로 돕니다. 두 TLS 값은 에이전트 설정 기본값과 같습니다. 함수 위치 확인은 우리 에이전트에서 설치 때 필요하지 않고(INS-002 BR-40) 최대 120초가 걸립니다. 에이전트 ID `auto`는 참조와 같고 에이전트 기본값(컴퓨터 이름)과 뜻이 같습니다.
  - B: 참조와 같게 프로필 `Dev`, 두 TLS 켜짐, 함수 위치 확인 켜짐. 운영 DC를 화면으로 설치하면 개발 프로필(지표 포트 열림)로 돌 수 있고, 인증서가 없는 DC에서 Collector 연결이 mTLS 오류로 실패합니다.
- **Q2. 화면에서 입력을 확인할까요?**
  - 권장 A: 명령줄을 깨뜨리는 입력(큰따옴표, 끝 역슬래시)과 `http(s)://`가 아닌 포털 주소만 알림 창으로 막고(BR-20), 나머지는 `setup`에 맡깁니다(BR-21). Windows Installer 조건식만 쓰므로 새 Custom Action DLL이 없습니다.
  - B: 참조처럼 확인하지 않습니다. 틀린 값은 설치가 1603으로 되돌려진 뒤 `install-setup.log`에서만 원인을 알 수 있습니다.
- **Q3. 다른 판이 감지됐을 때 "Uninstall"을 어떻게 할까요? (사람 확인 권장)**
  - 권장 A: 옛 제품의 진짜 제거(`msiexec /x <제품 코드>`)를 따로 띄우고 이 설치를 끝냅니다(BR-6). 옛 제품의 정리가 그대로 돕니다. 대가는 이 설치가 "중단됨" 화면으로 끝나는 것입니다.
  - B: 참조처럼 새 패키지가 옛 제품을 업그레이드 제거로 지웁니다. 옛 제품의 정리 조건이 거짓이 되어 LDAP DLL·필터·토큰·데이터가 남습니다. 권하지 않습니다.
  - C: 다른 판 감지에서는 "Uninstall"을 숨기고 "프로그램 추가/제거"를 쓰라고 안내합니다. 기능이 줄어듭니다.
- **Q4. 업그레이드 화면의 설치 폴더를 무엇으로 채울까요?** (대체됨: 사용자 결정으로 설치 폴더 선택 화면을 빼고 항상 기본 폴더에 설치합니다, BR-22. 아래는 그때의 선택지입니다)
  - 권장 A: 지난번 설치 폴더(컴포넌트 GUID 고정과 컴포넌트 찾기, BR-22). 다른 폴더에 설치한 DC를 화면으로 올릴 때 폴더가 기본값으로 바뀌어 LSASS의 옛 DLL 경로와 새 서비스의 DLL 경로가 어긋나는 일을 막습니다.
  - B: 참조처럼 늘 기본 폴더. 컴포넌트 GUID 계약이 없지만, 다른 폴더에 설치한 경우 사용자가 매번 폴더를 다시 골라야 합니다.
- **Q5. 설치 폴더 권한을 MSI가 맞출까요?** (대체됨: 사용자 결정으로 폴더를 고정해 MSI가 권한을 걸지 않습니다, BR-22. 아래는 그때의 선택지입니다)
  - 권장 A: 맞춥니다(BR-23, `PermissionEx`의 SDDL, 새 확장 없음). 화면에서 `C:\Purplex` 같은 폴더를 고르면 부모 권한 때문에 일반 사용자가 SYSTEM 서비스·LSASS가 읽는 폴더에 파일을 만들 수 있기 때문입니다. 무인 설치에도 적용되어 무인 설치 동작이 한 가지 바뀝니다.
  - B: 맞추지 않습니다. 무인 설치가 완전히 그대로지만, 설치 폴더를 바꾼 경우 DLL 심기 위험이 남습니다. 지금도 명령줄 `INSTALLFOLDER`로 같은 위험이 있습니다.
- **Q6. 화면 정의를 어디에 둘까요?**
  - 권장 A: 새 파일 `install/PurplexAgentScreens.wxs` 하나(BR-25). 패키지 파일은 설치 내용과 순서만, 새 파일은 화면만 맡습니다. 참조 제품의 세 파일 구성과도 다릅니다.
  - B: 모두 `install/PurplexAgent.wxs`에 둡니다. INS-001 S-38(정의 파일 하나)이 그대로지만 파일이 커지고 설치 내용과 화면이 섞입니다.
- **Q7. "프로그램 추가/제거"의 복구 단추를 숨길까요?**
  - 권장 A: 숨기지 않습니다(`ARPNOREPAIR`를 두지 않음). 복구는 지금 있는 기능이고(INS-003 BR-29 표의 복구 행), 기능을 줄이지 않는다는 요청에 맞습니다.
  - B: 참조처럼 숨깁니다. 기존 설치 화면의 "Reinstall"이 같은 일을 하므로 단추가 겹치지 않습니다.
- **Q8. 같은 MSI의 "Reinstall"에서 확인 화면을 보일까요?**
  - 권장 A: 참조처럼 보이지 않고 TLS·고급 화면의 "Next"에서 곧바로 다시 설치합니다(BR-4).
  - B: 설치 확인 화면(`VerifyReadyDlg`)을 한 번 더 보입니다. 흐름이 한 단계 길어집니다.
- **Q9. 화면에서 `KEEP_DATA`·`PROTECTION_MODE`를 고르게 할까요?**
  - 권장 A: 두지 않습니다(BR-7·BR-11). 참조 화면에 없고, 두 값은 명령줄과 이전 값으로 지금처럼 정합니다.
  - B: 기존 설치 화면에 "데이터 남기기" 체크 상자, 서버 연결 화면에 보호 모드 목록을 더합니다. 참조와 달라지고 시나리오가 늘어납니다.
- **Q10. 참조 제품의 화면 이름을 clean-room 금지어에 더할까요?**
  - 권장 A: 더합니다(10장의 이름들, `\b` 경계 정규식). 화면 소스를 참조하며 만드는 동안 이름이 남는 실수를 게이트가 잡습니다. COLL-001·PIPE-001·HEALTH-001과 같은 방식입니다.
  - B: 더하지 않고 리뷰에 맡깁니다.

## 10. 함께 고칠 곳

이 스펙의 범위 밖 문서와 파일입니다. 승인 뒤 메인 세션이 고치고 각 문서의 변경 이력에 "INS-005 승인"을 남깁니다.

| 문서·위치 | 지금 | 바꿀 내용 |
| --- | --- | --- |
| PRD 결정 표: D-50 뒤 새 결정 **D-51** | 없음 | "설치 화면을 WixUI 설치 폴더 흐름과 새 화면 셋(서버 연결, TLS·고급, 기존 설치)으로 만들고, 지난번 입력값을 화면에 미리 채우며, 체크 값은 늘 `1`/`0`으로 넘기고, 다른 판 제거는 옛 제품의 진짜 제거로 하며, 설치 폴더는 항상 `C:\Program Files\PurpleXAgent`로 고정한다. D-50의 '설치 화면은 만들지 않으며'를 대체"(INS-005 Q1~Q5). 장점·대가 칸은 8장의 사람 확인 권장 목록 |
| PRD D-50 | "설치 화면은 만들지 않으며", 장점의 "새 NuGet·WiX 확장이 필요 없고", 대가의 "설치 값은 명령줄 속성으로만 입력" | 화면 부분에 "(2026-12-07 D-51로 바뀜)"을 붙임. 나머지 결정은 그대로 |
| PRD D-49 대가 칸 | "설치 화면은 만들지 않기로 함, D-50" | "설치 화면은 D-51" |
| PRD FR-INSTALL-03 | "입력 화면은 만들지 않습니다 ... 같은 이전 입력값을 씁니다" | 화면 설치는 서버 연결·TLS·고급 화면으로 같은 속성을 받고, `/qn`은 그대로라고 씀. "Collector 주소 입력란은 없습니다"는 그대로 |
| PRD FR-INSTALL-07 | "입력 화면이 없으므로 화면에 미리 채우지 않고" | 화면 설치는 레지스트리 값을 화면에 미리 채우고(명령줄이 이김), 저장과 합치기는 그대로 `setup`이 함 |
| PRD FR-INSTALL-02 | 설치 위치 `C:\Program Files\PurpleXAgent` | 설치 폴더는 고를 수 없고 항상 기본 폴더라는 한 문장(BR-22) |
| PRD 16.2절 Phase 8 행, 16.4절 Phase 8 문단 | "설치 화면 없음(D-50)", "설치 화면은 만들지 않기로 함, D-50" | "설치 화면(INS-005, D-51)" |
| INS-001 `spec.md` BR-23, 4.5절, S-17·S-22·S-36·S-37·S-38 | 설치 화면 없음, `PackageReference` 없음, 정의 파일 하나, 금지 요소에 `UI`·`UIRef` | INS-005 4.3·4.4절 |
| INS-002 `spec.md` BR-5, 1.2절 첫 행, 4.4절, S-27(속성 12개)·S-28(CustomAction 4개)·S-35(금지 요소와 개수) | 화면 없음 | 화면은 INS-005. 속성 18개, CustomAction 5개, StandardDirectory 3개, 금지 요소 INS-005 4.4절 |
| INS-003 `spec.md` 1.1절 4번, 1.2절 화면 행, BR-49·BR-50, Q12, 8장 NuGet 행, AC-12, S-35·S-36·S-40·S-51 | 화면 없음 | "INS-005(2026-12-07)로 바뀜"을 적고, S-51은 대체됨(INS-005 S-13)으로 표시. S-35·S-36·S-40의 개수·금지 요소는 INS-005 4.4절 |
| `docs/operations.md` "설치 속성"의 "입력 화면은 없습니다" 줄, "이전 입력값" | 화면 없음 | 새 절 "설치 화면": 흐름, 항목과 속성, 미리 채우기 우선순위, 체크 값, 입력 알림, 기존 설치 화면의 다시 설치·제거(다른 판은 따로 뜸), 설치 폴더(고정), `#`으로 시작하는 에이전트 ID의 한계 |
| `docs/e2e-test-scenario.md` | INS-003/S-51 | INS-003/S-51에 "INS-005 S-13으로 대체" 표시, INS-005 S-10~S-20 행 |
| `AGENTS.md` 설치 절 | "(`docs/operations.md`의 "제거", 설치 화면은 만들지 않음)" | 설치 화면은 `docs/operations.md`의 "설치 화면"이라고 씀. 계약 표의 "설치 입력값 레지스트리" 행 읽는 쪽에 "MSI 화면 미리 채우기" 추가 |
| `contracts/README.md`, `cross-boundary-contracts` Skill 표 | 설치 입력값 레지스트리 읽는 쪽 | MSI 화면 미리 채우기 추가 |
| `tools/cleanroom/legacy-identifiers.txt` | - | 참조 제품의 화면 이름(`\b` 경계): `ServerConfigDlg`, `SecurityConfigDlg`, `AgentMaintenanceDlg`, `ServerConfigUI`, `ServerConfigUIOverrides`, `AgentMaintenanceUI`, `USE_TLS_SAVED`, `GRPC_TLS_SAVED`, `OFFSET_SAVED`, `REMOVE_RELATED_ONLY`, `MarkUseTlsSaved`, `MarkGrpcTlsSaved`, `MarkOffsetSaved`, `INSTALLFOLDER_CLEANUP`, `DATADIR_CLEANUP`, `PortalUrlEdit`, `AgentProfileCombo`, `TlsCertDirEdit`, `PortalTlsCheck`, `GrpcTlsCheck`, `OffsetCheck` |
| `docs/glossary.md` | - | 설치 화면(대화 상자), WixUI, 화면 순서·실행 순서, 다른 판 감지 |
| `docs/dev/build.md` | - | 빌드 PC가 `WixToolset.UI.wixext`를 NuGet에서 받는다는 한 줄 |

## 변경 이력

| 날짜 | 변경 | 사유 |
| --- | --- | --- |
| 2026-12-07 | 초안 작성. WixUI 설치 폴더 흐름에 새 화면 셋(서버 연결·TLS·고급·기존 설치)과 입력 알림 창, 레지스트리 값 6개 미리 채우기(명령줄 우선), 체크 값의 `1`/`0` 명시 전달, 다른 판 제거는 옛 제품의 진짜 제거를 따로 띄움, 지난번 설치 폴더 채우기와 설치 폴더 권한, `WixToolset.UI.wixext` 5.0.2 | 사용자 지시(INS-003 Q12·BR-49·BR-50, PRD D-50의 화면 부분을 뒤집음, `artifacts/00-input.md`). 보안 결정 Q3·Q5는 사람 확인 권장 |
| 2026-12-07 | 승인(상태 approved). 사용자 위임(2026-11-04)에 따라 메인 세션이 Q1~Q10을 권장안대로 결정. 사람 확인 권장: Q1(gRPC TLS·함수 위치 확인의 화면 기본값은 참조 제품과 달리 꺼짐), Q3(다른 판 제거는 옛 제품 제거를 따로 띄움), Q5(설치 폴더 권한, 무인 설치에도 적용). 사용자 확인: Collector 주소는 입력받지 않음(2026-12-07) | 사용자 지시(설치 화면은 ldapfw-agent-new와 같게) |
| 2026-12-07 | 지난번 설치 폴더 찾기를 `ComponentSearch Type="directory"`에서 `Type="file"`(`CompLocator` `Type` 1)로 바로잡음(4.1·4.2절, S-04·S-11 기대값). WiX UI 확장 때문에 "프로그램 추가/제거"의 "변경" 단추가 없어지는 것을 `docs/operations.md`에 적음 | 구현 확인: 기준 항목이 파일인 컴포넌트를 `directory`로 찾으면 Windows Installer가 빈 값을 돌려줘 BR-22(AC-10)가 동작하지 않음. 설치 없는 세션에서 두 값을 견줘 확인 |
| 2026-12-07 | 리뷰 반영. BR-28 신설(고른 폴더 아래 `PurpleXAgent` 하위 폴더, AC-11, S-21·S-22), 포털 주소의 큰따옴표·끝 역슬래시 검사(BR-20), `INSTALLFOLDER` `Secure`(속성 19→20, `SetProperty` 10→12), `/qr` 동작(BR-14), BR-23 설명 바로잡음. 메인 세션이 위임(2026-11-04)으로 결정, 사람 확인 권장: BR-28 | 리뷰 Major: 이미 있는 폴더나 드라이브 루트를 고르면 그 폴더 전체의 권한이 바뀜. 권한 보호는 유지하면서 남의 폴더를 건드리지 않는 방법을 고름 |
| 2026-12-07 | 사용자 결정: 설치 폴더 선택 화면을 빼고 항상 `C:\Program Files\PurpleXAgent`에 설치함. BR-22를 폴더 고정(`PxFixFolder`, 명령줄 `INSTALLFOLDER`도 쓰지 않음)으로 바꾸고 BR-23(폴더 권한)·BR-28(하위 폴더)은 삭제. 화면 순서(BR-1~BR-4), BR-13의 10번, 3.10·4~8장, AC-1·AC-8·AC-10·AC-11을 맞춤. `Property` 20→18, `SetProperty` 12→10, 컴포넌트 GUID 계약 삭제. Q4·Q5는 이 결정으로 대체 | 사용자 결정(2026-12-07, 선택지 중 "폴더 선택 화면 빼기"를 직접 고름). 배경은 재리뷰 Major(`artifacts/final/review-report.md`): 기본 위치 밖 폴더는 일반 사용자가 미리 만들어 DLL을 심을 수 있고, 권한을 다시 걸어도 소유자와 파일이 남음 |
| 2026-12-10 | BR-29 추가: 처음 설치의 포털 주소 기본값 `https://172.22.9.12:8443`. BR-9 표, BR-13 예 3, S-03의 `SetProperty` 10→11, S-23 추가 | 사용자 지시("설치시 디폴트로 portal url을 https://172.22.9.12:8443로"). 저장된 값과 명령줄 값은 덮어쓰지 않게 메인 세션이 위임으로 결정 |
| 2026-12-10 | 토큰 안내 문구를 `Leave blank to use the built-in token.`으로 바꿈 | INS-002 BR-25 변경(빈칸이면 내장 토큰 저장) |
| 2026-12-10 | 서버 연결 화면의 토큰 입력란과 안내·입력 알림(토큰)을 빼고 아래 컨트롤을 위로 올림. S-06, S-08, S-11, S-13, S-14, S-19 기대값 변경 | 사용자 지시("입력란 빼줘"). 원본 제품도 토큰을 묻지 않음 |
| 2026-12-10 | S-03: `Property` 19, `CustomAction` 6, `RunAgentSetup` 조건에 `TOKEN_ONLY` 제외, 허용 요소에 `Launch` 추가 | INS-002 BR-62 |
| 2026-12-10 | 기존 설치 화면 설명 두 줄 변경, Reinstall이 `CLEAN_INSTALL=1`을 둠(INS-002 BR-64) | 사용자 지시 |

### 2026-12-17 완료 화면 안내 개정

사용자 요청에 따라 설치와 제거의 완료 화면에 서버 재부팅 안내를 추가합니다. `PurplexAgent.wxl`은 공통 완료 본문 `ExitDialogDescription`만 바꿉니다. 문구는 `Restart this server after installing or uninstalling Purplex Agent. Restart is not automatic. Click Finish to exit.`입니다. 처음 설치에서만 보이는 선택 문구 대신 설치와 제거에서 모두 보이는 본문을 사용합니다.

프로젝트의 `Cultures`는 `neutral,en-US`입니다. 공통 안내 문구와 기본 영어 문구를 함께 사용하며, MSI 산출물 경로는 기존 `install/bin/Release/PurplexAgent-<버전>.msi`입니다. 따라서 S-01과 INS-001/S-37의 프로젝트 속성은 넷이고, S-02와 INS-001/S-38의 정의 파일 수는 셋입니다. 자동 재부팅 억제와 종료 코드는 바꾸지 않습니다. `/qn`은 화면 없이 실행하므로 운영 문서에서 수동 재부팅을 안내합니다.
