# INS-003 제거·업그레이드·이전 입력값 (제거 정리, 업그레이드 구분, 설치 입력값 기억, 설치 화면 결정)

상태: implemented

**쉽게 말하면**: 지금 MSI(Windows 설치 파일)로 제품을 제거하면 LDAP DLL이 LSASS 안에 남고, Windows 내장 RPC 필터와 토큰 파일과 데이터 폴더도 남으며, 포털은 에이전트가 사라진 줄 모릅니다. 또 업그레이드할 때 설치 옵션을 다시 주지 않으면 포털 주소 같은 설정이 기본값으로 돌아갑니다. 이 스펙은 제거할 때 DLL 빼기·필터 지우기·`unregister` 보내기·토큰과 데이터 지우기를 하고, 업그레이드에서는 이 정리를 하지 않으며, 설치 옵션을 레지스트리에 기억해 다음 설치에서 다시 쓰게 만듭니다. 판단은 `purplex-agent.exe`의 Core 순수 로직에 두어 개발 PC에서 설치 없이 C# 테스트로 확인하고, 실제 제거·업그레이드는 테스트 VM에서 사람이 확인합니다.

- 배경: PRD 16.4절에 따라 Phase 8을 셋으로 나눈 두 번째 조각입니다(INS-002 1.3절). 요청은 `artifacts/00-input.md`("그 다음단계 진행", Phase 8a 다음)입니다.
- 크기: **대**입니다. 설치 영역이고, MSI와 에이전트 사이에 새 명령줄·표시 파일·레지스트리 계약이 생기며, 에이전트가 LSASS 안 DLL에 빼기 신호를 처음으로 켭니다(C#→C++ 경계의 켜는 쪽). INS-002의 기대값도 바뀝니다.
- 관련 기준 문서: PRD FR-INSTALL-03(화면 부분)·07·08·09, FR-LDAP-17(켜는 쪽)·18, FR-RPC-06a, 5.11절 "제품 제거" 행(876줄), 8장 레지스트리 행(982줄), D-41·D-42·D-49, 16.4절; INS-002(`setup`, 4.4절 허용 목록, BR-17·BR-25), INS-001, PORTAL-001 BR-55~BR-59, LDAP-002 BR-28·BR-60, LDAP-004 BR-19~BR-24, RPC-005 BR-20·BR-45·4.5절, PIPE-001 BR-59·BR-60(이벤트 로그 원본), `docs/operations.md` "설치 때 하는 일".
- clean-room(기존 제품을 베끼지 않고 새로 설계하는 규칙): 기존 제품의 설치 프로젝트·제거 처리 소스를 열지 않고 정했습니다. 제거 정리는 기존 제품처럼 서비스 안에서 몰아 하지 않고, 서비스가 멈춘 뒤 도는 명령 하나로 다시 설계합니다(Q1).

## 1. 목표 / 범위 밖

### 1.1 목표

1. **제거 정리(FR-INSTALL-08)**: 제품을 제거하면 아래가 일어납니다.
   - 서비스가 멈추면서 포털에 종료 heartbeat 대신 `unregister`를 보냅니다(PORTAL-001 BR-58의 "제거 중" 입력을 이 스펙이 채움).
   - 서비스가 멈춘 뒤 LDAP DLL에 빼기 신호(`Global\PurplexLdapUnload`)를 켜고 LSASS에서 빠지기를 정해진 시간만 기다립니다.
   - Windows 내장 RPC 필터·하위 계층·공급자를 모두 지웁니다(`filters remove`와 같음).
   - 포털 토큰 파일을 지우고, 데이터 폴더를 정책(`KEEP_DATA`)대로 정리하고, 설치 입력값 레지스트리와 Windows 이벤트 로그 원본을 지웁니다.
   - 정리의 어느 단계가 실패해도 MSI 제거는 계속됩니다.
2. **업그레이드(FR-INSTALL-09)**: 업그레이드에서는 위 정리를 하지 않습니다. LDAP DLL은 LSASS에 남아 마지막 규칙으로 계속 보호하고, 데이터·토큰·필터가 그대로이며, 포털에는 `unregister`가 가지 않습니다. 서비스가 다 멈춘 뒤에 옛 제품을 지웁니다.
3. **이전 입력값(FR-INSTALL-07)**: `setup`이 설치 옵션 7개를 `HKLM\Software\PurpleXAgent\Settings`에 저장하고, 다음 설치·업그레이드·복구에서 속성을 주지 않으면 저장된 값을 씁니다. 토큰은 저장하지 않습니다.
4. **설치 화면(FR-INSTALL-03의 화면 부분)**: 이 스펙은 입력 화면을 만들지 않기로 했습니다(Q12). **INS-005(2026-12-07)로 바뀜**: 이제 MSI에 설치 화면이 있습니다. 화면 설치와 `/qn` 설치가 같은 속성과 같은 이전 입력값을 쓰는 것은 그대로입니다.
5. **재부팅(FR-LDAP-18)**: 제거·업그레이드는 DC를 재부팅하지 않습니다. 쓰고 있어 지우거나 바꾸지 못한 파일이 있으면 MSI가 3010으로 끝납니다.

### 1.2 범위 밖

| 항목 | 들어갈 곳 |
| --- | --- |
| 코드 서명·MSI 서명, 네이티브 DLL 버전 리소스, 릴리스마다 버전 올리기 확인, 재부팅 5회 수용 시험(FR-INSTALL-09의 버전 부분·11·12) | INS-004 |
| 입력 화면(대화 상자), WiX UI 확장 | 이 스펙에서는 만들지 않음(Q12). INS-005(2026-12-07)로 바뀜: [INS-005](../INS-005-install-screens/spec.md)가 만듦 |
| 제거 뒤 RPC 프로세스에 남은 `purplex-rpc.dll`의 마지막 규칙을 지우는 일(빈 규칙 쓰기) | 하지 않음(Q15). 프로세스가 다시 시작하거나 재부팅하면 빠짐(FR-INSTALL-08) |
| `C:\Symbols` 폴더와 그 권한 되돌리기 | 하지 않음(Q18). 다른 도구와 함께 쓰는 심볼 캐시이기 때문 |
| 이벤트 로그 원본을 설치 때 등록하는 일 | 지금처럼 에이전트가 시작할 때 등록(PIPE-001 BR-60). 이 스펙은 제거 때 지우는 일만 함(Q17) |
| 다른 컴퓨터로 옮기기, 여러 제품 버전 동시 설치 | 범위 밖 |

이 조각을 마친 MSI는 서명이 없으므로 여전히 **테스트 VM 전용**입니다(서명은 INS-004).

## 2. 용어

- **제거(uninstall)**: 설치된 제품을 없애는 MSI 작업입니다. `msiexec /x` 또는 "프로그램 추가/제거"에서 시작합니다. MSI 안에서는 속성 `REMOVE`의 값이 `ALL`입니다.
- **메이저 업그레이드(major upgrade)**: 새 MSI가 옛 제품을 먼저 제거한 뒤 새 제품을 설치하는 방식입니다(FR-INSTALL-09). 이때 옛 제품의 제거도 `REMOVE`가 `ALL`이므로, 진짜 제거와 구분하려면 아래 `UPGRADINGPRODUCTCODE`를 봅니다.
- **`UPGRADINGPRODUCTCODE`**: Windows Installer가 "새 제품이 이 제품을 업그레이드하느라 지우는 중"일 때만 옛 제품 쪽에 채워 주는 속성입니다. 진짜 제거에서는 비어 있습니다.
- **복구(repair)**: 설치된 같은 MSI로 파일과 설정을 다시 맞추는 작업입니다. 예: `msiexec /fa PurplexAgent-<버전>.msi`.
- **롤백 Custom Action**: MSI 작업이 도중에 실패해 되돌릴 때만 도는 Custom Action입니다(`Execute="rollback"`). Custom Action은 MSI가 설치 도중 실행하는 추가 작업입니다(INS-002 2장).
- **제거 표시 파일**: "지금 제품을 제거하는 중"이라는 사실을 서비스에 알리려고 MSI가 서비스를 멈추기 직전에 만드는 빈 파일입니다(3.2절).
- **정리 명령**: 이 스펙이 더하는 `purplex-agent uninstall cleanup`입니다. MSI가 서비스를 멈춘 뒤 실행합니다(3.4절).
- **설치 입력값**: 설치 옵션 중 비밀이 아닌 7개 값입니다(BR-38). 레지스트리 `HKLM\Software\PurpleXAgent\Settings`에 저장합니다.
- **`<ProgramData>`**, **설치 폴더**, **연결 지점**: INS-002 2장과 같습니다.

## 3. 동작 규칙

### 3.1 제거 흐름 전체

이 절은 제거할 때 누가 무엇을 어떤 순서로 하는지 한 표로 보여 줍니다. 아래 절이 각 행을 자세히 정합니다.

- BR-1: 진짜 제거(BR-29의 조건이 참)에서 일은 아래 순서로 일어납니다. MSI 표준 동작(StopServices 등)은 MSI가 정한 순서이고, 우리 Custom Action은 그 사이에 끼웁니다.

  | 순서 | 하는 쪽 | 할 일 | 규칙 |
  | --- | --- | --- | --- |
  | 1 | MSI(Custom Action `MarkAgentRemoval`) | `uninstall prepare`로 제거 표시 파일을 만듭니다 | BR-5 |
  | 2 | MSI(StopServices) | 서비스를 멈추라고 하고, 멈출 때까지 최대 30초 기다립니다 | BR-54 |
  | 3 | 에이전트 서비스 | 멈추면서 제거 표시 파일을 보고 포털에 `unregister`를 보냅니다. DLL 빼기 신호는 켜지 않습니다 | BR-8 |
  | 4 | MSI(DeleteServices) | 서비스를 지웁니다 | INS-002 BR-52 |
  | 5 | MSI(Custom Action `RunAgentCleanup`) | `uninstall cleanup`이 BR-14 표의 8단계를 합니다(서비스 멈춤 확인, LDAP DLL 빼기, 필터 지우기, 토큰·데이터·레지스트리·원본 지우기) | 3.4~3.8절 |
  | 6 | MSI(RemoveFiles 등) | 설치 폴더 파일, 예시 규칙, 설정 덮어쓰기 파일을 지웁니다. 쓰고 있는 파일은 다음 부팅 때 지우도록 예약합니다 | BR-52 |

  - PRD 5.11절 표는 "제거 표시 파일 감지 → DLL 빼기 신호 → 필터 삭제 → `unregister`" 순서였습니다. 이 스펙은 `unregister`를 맨 앞(3번)으로 옮깁니다. 포털 연결은 서비스만 갖고 있어서 서비스가 멈추는 순간에만 보낼 수 있기 때문입니다. 나머지는 서비스가 멈춘 뒤 정리 명령이 합니다(Q1).
- BR-2: 정리 명령이 하는 일은 서비스가 돌고 있지 않아도(이미 멈췄거나, 시작하지 못했거나, 사용 안 함으로 바뀌었어도) 그대로 일어납니다. 이 경우 3번이 없으므로 포털에는 아무것도 가지 않습니다.
- BR-3: 우리 Custom Action 셋(`UnmarkAgentRemoval`, `MarkAgentRemoval`, `RunAgentCleanup`)은 모두 결과를 무시합니다(`Return="ignore"`). 명령이 0이 아닌 코드로 끝나거나 실행되지 못해도 MSI 제거는 계속됩니다(Q6).
  - 까닭: 정리가 실패할 때마다 제거가 막히면 제품을 지울 수 없게 됩니다. 정리 결과는 제거 기록(BR-21)에 남습니다.
- BR-4: 제거는 DC를 재부팅하지 않습니다. 우리 명령은 재부팅을 요청하지 않습니다(BR-51).

### 3.2 제거 표시 파일과 "제거 중" 입력

이 절은 PORTAL-001 BR-58의 "제거 중" 입력을 무엇으로 알아내는지 정합니다. 그 전까지 이 입력은 늘 "제거 아님"이었습니다.

- BR-5: `purplex-agent uninstall prepare`는 `<ProgramData>\uninstall-pending.flag`를 만듭니다. 내용은 0바이트이고, 이미 있으면 그대로 둡니다. 결과는 표준 출력에 한 줄로 씁니다.
  - 성공: `완료: 제거 표시 파일`, 종료 코드 0
  - 데이터 폴더가 없음: `실패: 제거 표시 파일 (데이터 폴더가 없습니다)`, 종료 코드 1
  - 데이터 폴더가 연결 지점이거나 소유자가 낯섦: `실패: 제거 표시 파일 (연결 지점입니다)` 또는 `실패: 제거 표시 파일 (소유자가 SYSTEM이나 Administrators가 아닙니다)`, 종료 코드 1. 판단은 INS-002 BR-28·BR-29와 같습니다.
  - 그 밖의 쓰기 실패: `실패: 제거 표시 파일 (<예외 형식>)`, 종료 코드 1
- BR-6: `purplex-agent uninstall cancel`은 `<ProgramData>\uninstall-pending.flag`가 있으면 지웁니다. 없어도 성공입니다. 성공은 `완료: 제거 표시 파일 지우기`와 종료 코드 0, 실패는 `실패: 제거 표시 파일 지우기 (<예외 형식>)`와 종료 코드 1입니다. MSI는 이 명령을 제거가 되돌려질 때만 부릅니다(롤백 Custom Action `UnmarkAgentRemoval`, 4.3절).
  - 예: 제거 도중 다른 단계가 실패해 MSI가 되돌리면, 1번에서 만든 표시 파일을 이 명령이 지웁니다. 그래야 되살아난 서비스가 나중에 평범하게 멈출 때 `unregister`를 잘못 보내지 않습니다.
- BR-7: 서비스 모드의 에이전트는 "제거 중" 입력을 **서비스가 멈추는 순간**(PORTAL-001 BR-56의 2단계) 한 번 판단합니다. `<ProgramData>\uninstall-pending.flag`가 보통 파일이면 "제거 중"이고, 없거나 폴더이거나 연결 지점이면 "제거 아님"입니다. 확인하다 예외가 나면 "제거 아님"으로 봅니다.
  - 내용과 소유자는 보지 않습니다. 데이터 폴더는 INS-002 BR-27로 `SYSTEM`·`Administrators`만 쓸 수 있으므로, 이 파일을 만들 수 있는 주체는 관리자뿐입니다.
- BR-8: "제거 중"이면 에이전트는 PORTAL-001 BR-56대로 종료 heartbeat 대신 `unregister`를 보냅니다. 에이전트는 이때도 DLL 빼기 신호를 켜지 않고 필터를 지우지 않습니다(LDAP-002 BR-60, RPC-005 BR-33 그대로). 그 일은 정리 명령이 합니다(BR-14).
- BR-9: 서비스 모드의 에이전트는 시작할 때 `<ProgramData>\uninstall-pending.flag`가 보통 파일로 있으면 지우고, 경고 로그 `남아 있던 제거 표시 파일을 지웠습니다 (제거가 끝나지 않은 것으로 봅니다)`를 남깁니다. 지우지 못하면 경고 로그 `남아 있던 제거 표시 파일을 지우지 못했습니다: <예외 형식>`을 남기고 시작을 계속합니다.
  - 까닭: 서비스가 다시 시작했다는 것은 그 제거가 끝나지 않았다는 뜻입니다(끝났다면 서비스가 없음). 롤백 Custom Action(BR-6)이 돌지 못한 경우를 덮습니다.
- BR-10: 콘솔 실행과 운영 명령은 표시 파일을 읽거나 지우지 않습니다(PORTAL-001 BR-60과 같은 까닭).

### 3.3 `uninstall` 명령

이 절은 MSI가 부르는 새 하위 명령의 모양과 종료 코드를 정합니다. 기존 `setup`에 더하지 않고 따로 둡니다(Q2).

- BR-11: `purplex-agent.exe`는 새 하위 명령 `uninstall`을 갖습니다. 모양은 아래 셋뿐입니다. 대소문자를 구분합니다.
  - `purplex-agent uninstall prepare`
  - `purplex-agent uninstall cancel`
  - `purplex-agent uninstall cleanup KEEP_DATA=<값>` — `KEEP_DATA=`로 시작하는 인수가 정확히 하나. 값은 첫 `=` 뒤의 글자 전체이고 비어 있어도 됩니다.

  이 셋이 아니면 표준 오류에 `사용 오류: uninstall 인수가 올바르지 않습니다`를 쓰고 종료 코드 2로 끝납니다. 아무것도 만들거나 지우지 않습니다.
- BR-12: `uninstall`은 프로세스 계정이 `SYSTEM`(SID `S-1-5-18`)일 때만 실행합니다. 아니면 표준 오류에 `사용 오류: uninstall은 설치 프로그램만 실행합니다`를 쓰고 종료 코드 2로 끝납니다. 인수 모양 검사(BR-11)가 먼저입니다(Q16).
  - 까닭: 정리 명령은 데이터 폴더를 지우고 LSASS의 DLL을 뺍니다. 관리자가 실수로, 또는 개발 PC에서 실행해 보호가 풀리는 일을 막습니다. MSI는 지연 실행·`Impersonate="no"`로 부르므로 늘 `SYSTEM`입니다.
- BR-13: `uninstall`은 `--help` 도움말에 나오지 않습니다(INS-002 BR-8과 같은 까닭). 다른 명령의 해석은 바뀌지 않습니다.

### 3.4 정리 명령의 단계와 기록

이 절은 `uninstall cleanup`이 무엇을 어떤 순서로 하고 무엇을 남기는지 정합니다.

- BR-14: 정리 명령의 단계와 순서는 아래 표와 같습니다. 각 단계는 끝나면 한 줄 이상을 씁니다. 어떤 단계가 경고로 끝나도 다음 단계를 계속합니다.

  | 순서 | 단계 이름 | 규칙 |
  | --- | --- | --- |
  | 1 | `서비스 멈춤 확인` | BR-15 |
  | 2 | `제거 표시 파일` | BR-16 |
  | 3 | `LDAP DLL 빼기` | 3.5절 |
  | 4 | `Windows 필터 지우기` | 3.6절 |
  | 5 | `포털 토큰 지우기` | BR-32 |
  | 6 | `데이터 정리` | BR-33~BR-35 |
  | 7 | `설치 입력값 지우기` | BR-36 |
  | 8 | `이벤트 로그 원본 지우기` | BR-37 |

  - 토큰(5번)을 데이터 정리와 따로 두는 까닭은, 데이터 정리를 건너뛰는 경우(BR-15)에도 비밀은 지우기 위해서입니다.
- BR-15: `서비스 멈춤 확인`은 서비스 `PurplexAgent`의 상태를 500밀리초마다 읽어, 멈춤(STOPPED)이거나 서비스가 없으면 `완료: 서비스 멈춤 확인`을 씁니다. 30초 안에 그렇게 되지 않으면 `경고: 서비스 멈춤 확인 (30초 안에 멈추지 않았습니다)`를, 상태를 읽다 예외가 나면 `경고: 서비스 멈춤 확인 (<예외 형식>)`을 씁니다.
  - 이 단계가 경고로 끝나면 6번 `데이터 정리`는 하지 않고 `경고: 데이터 정리 (서비스가 멈추지 않아 건너뜁니다)`를 씁니다. 아직 도는 서비스가 쓰는 파일을 지우다 엉키지 않게 하기 위해서입니다. 다른 단계는 그대로 합니다.
- BR-16: `제거 표시 파일` 단계는 표시 파일이 있었는지만 기록합니다. 보통 파일로 있으면 `완료: 제거 표시 파일`, 없으면 `경고: 제거 표시 파일 (없습니다. 포털에 unregister가 가지 않았을 수 있습니다)`를 씁니다. 파일은 6번 단계가 지웁니다.
- BR-17: `KEEP_DATA`의 값은 아래와 같이 읽습니다. 비교는 대소문자를 구분하지 않습니다.

  | 값 | 뜻 |
  | --- | --- |
  | 빈 글자, `0` | 데이터를 지움(기본) |
  | `1` | 데이터를 남김 |
  | 그 밖 | 데이터를 남김. 1번 단계 앞에 `경고: KEEP_DATA (값 '<값>'을(를) 알 수 없어 데이터를 남깁니다)`를 씀 |

  - 알 수 없는 값을 "남김"으로 읽는 까닭은, 지운 데이터는 되돌릴 수 없기 때문입니다. 토큰은 어느 경우에도 지웁니다(BR-32).
- BR-18: 정리 명령의 종료 코드는 0(모든 단계가 `완료`), 1(`경고` 줄이 하나 이상), 2(사용 오류, BR-11·BR-12)입니다. MSI는 이 코드를 무시합니다(BR-3).
- BR-19: 정리 명령은 재부팅을 요청하지 않고, 서비스를 시작하거나 멈추지 않으며, 공유 메모리·이벤트 파이프를 만들지 않습니다. LSASS에는 BR-24의 모듈 목록 읽기만 합니다.
- BR-20: 모든 줄은 표준 출력에도 씁니다. 줄에 토큰 값은 들어가지 않습니다. 토큰 파일의 내용을 읽지 않기 때문입니다.
- BR-21: 정리 명령은 끝에서 `<ProgramData>\uninstall.log`(제거 기록)를 새로 씁니다. BOM 없는 UTF-8이고 한 줄에 한 항목이며 마지막 줄은 늘 `종료 코드 <n>`입니다. 데이터 폴더가 없거나, 연결 지점이거나, 소유자가 낯설면 쓰지 않고 표준 출력에만 남깁니다. 쓰지 못해도 종료 코드는 바뀌지 않습니다(Q14).
  - 그래서 기본 제거 뒤에도 데이터 폴더에는 `uninstall.log`(와 BR-33의 인증서 폴더)가 남습니다. 데이터 정리를 건너뛴 경우(BR-15, BR-33, BR-35)에는 다른 데이터도 남습니다. 이 파일로 LDAP DLL 빼기의 결과를 알 수 있습니다(한계는 BR-24 아래).

  예: Both 모드 DC를 기본값으로 제거했고 DLL이 5초 만에 빠졌을 때의 제거 기록입니다.

  ```text
  완료: 서비스 멈춤 확인
  완료: 제거 표시 파일
  완료: LDAP DLL 빼기
  완료: Windows 필터 지우기 (filters-removed: decision=3 audit=3 sublayer=yes provider=yes)
  완료: 포털 토큰 지우기
  완료: 데이터 정리 (지운 항목 42개)
  남김: certs
  완료: 설치 입력값 지우기
  완료: 이벤트 로그 원본 지우기
  종료 코드 0
  ```

### 3.5 LDAP DLL 빼기

이 절은 FR-LDAP-17의 "켜는 쪽"입니다. DLL이 신호를 받아 빠지는 쪽은 LDAP-003 BR-19와 LDAP-004 BR-19~BR-24가 이미 정했습니다.

- BR-22: 정리 명령은 `Global\PurplexLdapUnload`를 **열기만** 하고(새로 만들지 않음), 열리면 켭니다(SetEvent). 신호 객체는 LSASS 안의 DLL이 열어 두고 있으므로 서비스가 멈춘 뒤에도 남아 있습니다.
- BR-23: MSI는 서비스를 멈출 때 최대 30초 기다립니다(BR-54, 4.3절 `AgentServiceStop`). 그래서 정리 명령이 신호를 켤 때 서비스는 대개 이미 멈춰 있습니다.
  - 서비스가 멈추는 데 드는 시간은 포털 7초 남짓(PORTAL-001 BR-56), LDAP·RPC 보호 경로 10초 이내(LDAP-002 BR-59), 큐 보관 5초 이내(PIPE-001 BR-44)로 모두 합쳐 22초 남짓입니다.
- BR-24: 신호를 켠 뒤 정리 명령은 LSASS의 모듈 목록을 500밀리초마다 읽어, 설치 폴더의 `purplex-ldap.dll`(전체 경로, 대소문자 무시)이 목록에서 사라지기를 최대 30초 기다립니다(Q5). 결과 줄은 아래 표와 같습니다. `<코드>`는 Windows 오류 코드를 `0x` 뒤 16진수 8자리로 쓴 값입니다(예: `0x00000002`).

  | 상황 | 줄 |
  | --- | --- |
  | 처음부터 LSASS에 DLL이 없음(신호가 열리면 켜기는 함) | `완료: LDAP DLL 빼기 (LSASS에 DLL이 없습니다)` |
  | DLL이 있었고 30초 안에 사라짐 | `완료: LDAP DLL 빼기` |
  | DLL이 있었고 30초가 지나도 남음 | `경고: LDAP DLL 빼기 (30초 안에 빠지지 않았습니다. 재부팅하면 사라집니다)` |
  | DLL이 있는데 신호를 열지 못함 | `경고: LDAP DLL 빼기 (빼기 신호를 열지 못했습니다: 오류 <코드>)` |
  | LSASS 모듈 목록을 읽지 못함 | `경고: LDAP DLL 빼기 (LSASS 모듈 목록을 읽지 못했습니다: 오류 <코드>)` |

  - 30초인 까닭: DLL은 후킹 풀기에 최대 10초, 관리 이벤트 전송에 최대 5초, 내리기 전 유예 500밀리초를 씁니다(LDAP-004 BR-20·BR-22). 합이 15.5초이므로 두 배 가까운 여유를 둡니다. 스레드가 DLL을 떠나기를 기다리는 시간(LDAP-004 BR-22 6번)에는 상한이 없으므로 30초를 넘을 수 있고, 그때는 경고로 끝나고 다음 단계로 갑니다.
  - 모듈 목록을 읽지 못하면 신호는 켜되(열리면) 기다리지 않습니다.
  - LSASS가 보호 프로세스(RunAsPPL)이면 DLL이 처음부터 없습니다(LDAP-002). 목록을 읽지 못하는 경우는 위 표의 마지막 행입니다.
  - **한계(설정 `LdapHookDllPath`를 바꾼 DC)**: 서비스가 LSASS에 넣는 DLL의 경로는 설정 `LdapHookDllPath`인데, 정리 명령은 `<설치 폴더>\purplex-ldap.dll`만 찾습니다. 그래서 이 설정을 다른 경로로 바꾼 DC에서는 DLL이 LSASS에 남아 있어도 `완료: LDAP DLL 빼기 (LSASS에 DLL이 없습니다)`라고 적을 수 있습니다. 신호는 열리면 켜지만, DLL이 빠지기를 기다리거나 빠졌는지 확인하지는 않습니다. 이번에는 코드를 바꾸지 않고, 비교 방법(예: LDAP-002 BR-33처럼 파일 이름으로 비교)은 후속 작업으로 정합니다.
- BR-25: DLL이 30초 안에 빠지지 않아도 정리 명령은 기다리기를 멈추고 다음 단계로 갑니다. 이때 DLL은 판정하지 않는 상태로 LSASS에 남고(LDAP-004 BR-24), 파일은 MSI가 다음 부팅 때 지우도록 예약하며, 제거는 3010으로 끝납니다(BR-52).
- BR-26: 이 단계의 신호와 대기는 제거에서만 일어납니다. 업그레이드·복구·서비스 재시작·재부팅 전 종료에서는 아무도 신호를 켜지 않습니다(FR-LDAP-17, BR-29).

### 3.6 Windows 필터 지우기

- BR-27: 정리 명령은 RPC-005 BR-20의 "모두 지우기"(우리 필터, 우리 하위 계층, 우리 공급자를 한 트랜잭션으로)를 합니다. 보호 모드와 관계없이 늘 합니다. `Ldap` 모드에서도 공급자와 하위 계층이 남아 있을 수 있기 때문입니다.
  - 성공하면 `완료: Windows 필터 지우기 (<RPC-005 4.5절의 filters-removed 한 줄>)`를 씁니다. 지울 것이 없어도 성공입니다. 예: `완료: Windows 필터 지우기 (filters-removed: decision=0 audit=0 sublayer=no provider=no)`.
  - 실패하면 `경고: Windows 필터 지우기 (<RPC-005 4.5절의 표준 오류 문구>)`를 씁니다. 예: `경고: Windows 필터 지우기 (Windows 필터 엔진 오류: 공급자 지우기 (오류 0x80320009))`. 트랜잭션이 취소되므로 필터는 이전 그대로 남습니다.
- BR-28: 필터 지우기에 실패하면 우리 필터가 제거 뒤에도 남아 RPC 호출을 계속 막을 수 있습니다. 운영자는 제거 기록에서 경고를 보고 다시 설치한 뒤 `filters remove`를 실행하거나 Windows 필터 도구로 지웁니다(운영 문서에 적음).

### 3.7 업그레이드 구분

- BR-29: 우리 제거 Custom Action 셋의 조건은 모두 `REMOVE~="ALL" AND NOT UPGRADINGPRODUCTCODE`입니다. 그래서 아래처럼 됩니다.

  | 작업 | `REMOVE` | `UPGRADINGPRODUCTCODE` | 제거 정리 |
  | --- | --- | --- | --- |
  | 진짜 제거(`msiexec /x`, 프로그램 추가/제거) | `ALL` | 비어 있음 | 함 |
  | 메이저 업그레이드 중 옛 제품 지우기 | `ALL` | 새 제품 코드 | 하지 않음 |
  | 새 설치, 재설치, 복구 | 비어 있음 | 비어 있음 | 하지 않음 |

  - 이 조건은 **옛 제품의 MSI**에 들어 있는 조건이 쓰입니다. 그래서 INS-002로 만든 MSI(제거 정리가 없음)를 이 스펙의 MSI로 업그레이드할 때도 정리가 일어나지 않습니다.
- BR-30: 업그레이드에서 에이전트는 표시 파일이 없으므로 종료 heartbeat를 보내고(PORTAL-001 BR-59), LDAP DLL은 LSASS에 남아 마지막 규칙으로 보호하며, 새 서비스가 시작하면 DLL에 다시 연결합니다(LDAP-002). 데이터 폴더, 토큰 파일, 필터, 설치 입력값 레지스트리는 그대로입니다.
- BR-31: 메이저 업그레이드 방식(`MajorUpgrade`, 같은 버전 허용, 높은 버전이 있으면 거부)은 INS-001 그대로입니다. 버전을 올리는 규칙은 INS-004가 다룹니다.

### 3.8 토큰, 데이터, 레지스트리, 이벤트 로그 원본 지우기

이 절은 FR-INSTALL-08의 "데이터 폴더·토큰 파일 삭제"와 "정책에 따라 남을 수 있음"을 정합니다.

- BR-32: `포털 토큰 지우기`는 `KEEP_DATA`와 관계없이 `<ProgramData>\.portal-token`을 지웁니다. 지우면 `완료: 포털 토큰 지우기`, 처음부터 없으면 `완료: 포털 토큰 지우기 (파일이 없습니다)`, 실패하면 `경고: 포털 토큰 지우기 (<예외 형식>)`를 씁니다. 숨김·읽기 전용 특성이 있어도 지웁니다(Q4).
  - 그래서 `KEEP_DATA=1`로 지운 뒤 다시 설치할 때는 `PORTAL_TOKEN`을 다시 줘야 합니다.
> **2026-12-10 변경**: 기본 제거(`KEEP_DATA`가 1이 아님)는 인증서를 포함해 데이터 폴더를 통째로 지웁니다. BR-33의 인증서 폴더 남기기와 BR-35의 `TLS_CERT_DIR` 확인은 없어졌습니다. 모든 단계가 경고 없이 끝나면 폴더 자체도 지우고 `uninstall.log`를 남기지 않습니다. 경고가 있으면 폴더에 `uninstall.log`를 남깁니다. 아래 본문에서 이와 다른 설명은 이 줄이 대신합니다.

- BR-33: `데이터 정리`는 `KEEP_DATA`가 "지움"(BR-17)이면 `<ProgramData>` 안의 모든 항목을 지우되, 아래는 남깁니다.
  - 인증서 폴더: `<ProgramData>\certs`와, 레지스트리의 `TLS_CERT_DIR`(BR-43)이 데이터 폴더 안을 가리키면 그 폴더. 단 안에 파일이 하나 이상 있을 때만 남기고, 비어 있으면 지웁니다. 고객이 넣은 인증서를 설치 프로그램이 건드리지 않는다는 INS-002 Q3을 제거에도 적용합니다.
  - `uninstall.log`(BR-21이 이 단계 뒤에 씀).
  - 예: `<ProgramData>`에 `rules\`, `logs\`, `sent-logs\`, `ldap-queue\`, `certs\client.crt`, `install-setup.log`, `uninstall-pending.flag`가 있으면, 정리 뒤에는 `certs\client.crt`와 `uninstall.log`만 남습니다.
  - 남긴 인증서 폴더마다 `남김: <데이터 폴더 기준 상대 경로>` 줄을 씁니다.
  - 레지스트리의 `TLS_CERT_DIR`이 아래 중 하나이면 **데이터 정리 전체를 건너뛰고** 경고를 씁니다. 어느 파일이 고객의 인증서인지 가릴 수 없고, 지운 인증서는 되돌릴 수 없기 때문입니다.
    - 데이터 폴더 자체를 가리킵니다. 비교하기 전에 경로의 `.`·`..`를 정리하고 끝의 `\`를 떼며, 대소문자는 구분하지 않습니다. 예: `C:\ProgramData\PurpleXAgent\`, `c:\programdata\purplexagent`, `C:\ProgramData\PurpleXAgent\certs\..`
    - 데이터 폴더의 상위 폴더를 가리킵니다(같은 방법으로 정리해 비교). 예: `C:\ProgramData`, `C:\`
    - 값에 8.3 짧은 이름에 쓰는 `~` 글자가 있어 데이터 폴더와 비교할 수 없습니다. 예: `C:\PROGRA~3\PurpleXAgent`
  - 건너뛸 때 `데이터 정리` 단계는 `uninstall-pending.flag`를 포함해 아무것도 지우지 않고 `경고: 데이터 정리 (<까닭>)` 틀의 경고 줄 하나를 씁니다. 까닭은 데이터 폴더 자체 또는 상위 폴더이면 `TLS_CERT_DIR이 데이터 폴더이거나 그 상위 폴더라 건너뜁니다`, 값에 `~`가 있으면 `TLS_CERT_DIR에 짧은 이름 표기 ~가 있어 건너뜁니다`입니다. `포털 토큰 지우기`(BR-32)를 비롯한 다른 단계는 그대로 합니다. 경고가 있으므로 종료 코드는 1입니다(BR-18). `KEEP_DATA`가 "남김"이면 이 판단을 하지 않고 BR-34대로 합니다.
- BR-34: `데이터 정리`는 `KEEP_DATA`가 "남김"이면 `uninstall-pending.flag`만 지우고 `완료: 데이터 정리 (KEEP_DATA=1이라 제거 표시 파일만 지웁니다)`를 씁니다. 규칙, 로그, 보낸 로그(`sent-logs\`), 큐, 인증서, 적용 이력, 상태 파일이 그대로 남습니다.
- BR-35: `데이터 정리`는 아래를 지킵니다.
  - 데이터 폴더가 없으면 `완료: 데이터 정리 (데이터 폴더가 없습니다)`를 씁니다.
  - 데이터 폴더가 연결 지점이면 아무것도 지우지 않고 `경고: 데이터 정리 (연결 지점입니다)`, 소유자가 `SYSTEM`도 `Administrators`도 아니면 `경고: 데이터 정리 (소유자가 SYSTEM이나 Administrators가 아닙니다)`를 씁니다. 판단은 INS-002 BR-28·BR-29와 같습니다.
  - 안에 있는 연결 지점은 따라 들어가지 않고 연결 지점 자체만 지웁니다. 다른 곳을 가리키는 폴더의 내용을 지우지 않기 위해서입니다.
  - 숨김·읽기 전용 특성이 있는 파일도 지웁니다.
  - 지우지 못한 항목마다 `지우지 못함: <상대 경로> (<예외 형식>)` 줄을 쓰고 계속합니다. 하나라도 있으면 단계 줄은 `경고: 데이터 정리 (지우지 못한 항목 <k>개)`이고, 없으면 `완료: 데이터 정리 (지운 항목 <n>개)`입니다. `<n>`은 지운 파일과 폴더의 수입니다.
  - 데이터 폴더 자체는 지우지 않습니다. 안이 모두 지워져도 뒤이어 그 폴더에 `uninstall.log`를 쓰기 때문입니다(BR-21).
  - `KEEP_DATA`가 "지움"일 때 데이터 정리는 지우기 전에 설치 입력값(레지스트리 `HKLM\Software\PurpleXAgent\Settings`)에서 `TLS_CERT_DIR`을 읽습니다. **이 읽기에 실패하면(예외) 데이터 정리는 아무것도 지우지 않고** `경고: 데이터 정리 (<예외 형식>)`를 씁니다. `certs`만 남기고 나머지를 지우지도 않습니다. 고객의 인증서 폴더가 어디인지 모른 채 지우면 되돌릴 수 없기 때문입니다. 다른 단계는 그대로 합니다. 키나 값이 없는 것은 실패가 아닙니다.
- BR-36: `설치 입력값 지우기`는 "지움"이면 `HKLM\Software\PurpleXAgent\Settings` 키를 지우고, 그 부모 `HKLM\Software\PurpleXAgent`가 비면 부모도 지웁니다. 결과는 `완료: 설치 입력값 지우기`(키가 없어도 완료) 또는 `경고: 설치 입력값 지우기 (<예외 형식>)`입니다. "남김"이면 지우지 않고 `완료: 설치 입력값 지우기 (KEEP_DATA=1이라 남깁니다)`를 씁니다.
  - "남김"에서 레지스트리를 남기는 까닭은, `KEEP_DATA=1`이 "다시 설치해 이어 쓰겠다"는 뜻이기 때문입니다.
- BR-37: `이벤트 로그 원본 지우기`는 `KEEP_DATA`와 관계없이 Application 로그의 원본 `PurplexAgent`(PIPE-001 BR-59)를 지웁니다. 결과는 `완료: 이벤트 로그 원본 지우기`(원본이 없어도 완료) 또는 `경고: 이벤트 로그 원본 지우기 (<예외 형식>)`입니다. 이미 남은 이벤트 항목은 지우지 않습니다.

### 3.9 이전 입력값 저장과 읽기 (`setup` 변경)

이 절은 INS-002 BR-17의 한계("업그레이드·재설치·복구 때 속성을 다시 주지 않으면 기본값으로 돌아감")를 없앱니다.

- BR-38: 설치 입력값은 아래 7개입니다. `RUN_OFFSET_EXTRACTION`은 "이번 설치에서 한 번 할 일"이라서, `PORTAL_TOKEN`은 비밀이라서 저장하지 않습니다(Q9).
  `SERVER_PORTAL_URL`, `PROTECTION_MODE`, `AGENT_PROFILE`, `AGENT_ID`, `USE_TLS`, `GRPC_TLS`, `TLS_CERT_DIR`
- BR-39: `setup`은 7개 각각의 값을 아래 순서로 정합니다. 이것을 "합친 값"이라고 부릅니다.
  1. MSI 속성이 비어 있지 않으면 속성 값
  2. 아니면 레지스트리 `HKLM\Software\PurpleXAgent\Settings`의 같은 이름 값(문자열, 비어 있지 않을 때)
  3. 아니면 기본값: `AGENT_PROFILE`은 `Production`, 나머지 6개는 "주지 않음"(INS-002 BR-14 표의 "비어 있으면" 칸)

  - 예: 레지스트리에 `SERVER_PORTAL_URL=https://p1.example`, `PROTECTION_MODE=Ldap`, `AGENT_PROFILE=Dev`가 있고, 업그레이드에 `PROTECTION_MODE=Both`만 줬습니다. 합친 값은 `SERVER_PORTAL_URL=https://p1.example`, `PROTECTION_MODE=Both`, `AGENT_PROFILE=Dev`이고 나머지 넷은 "주지 않음"입니다.
  - 합친 값은 INS-002 BR-13~BR-16대로 검증합니다. 다만 `AGENT_PROFILE`이 비어 있어도 더는 거부하지 않습니다. 3번의 기본값이 늘 채우기 때문입니다(INS-002 BR-14 표의 `AGENT_PROFILE` 행이 바뀜).
  - **한계(INS-002 MSI에서의 첫 업그레이드)**: INS-002로 만든 MSI는 입력값을 레지스트리에 저장하지 않았습니다. 그래서 첫 업그레이드에서는 레지스트리가 비어 있고, 속성을 다시 주지 않은 값은 "주지 않음"이 되며 `AGENT_PROFILE`은 `Production`으로 돌아갑니다. 예: `AGENT_PROFILE=Dev`로 설치한 VM을 속성 없이 올리면 프로필이 `Production`이 됩니다. `TLS_CERT_DIR`도 기억되지 않으므로, 그 값으로 `certs`가 아닌 데이터 폴더 안의 폴더를 썼다면 다음 기본 제거가 그 폴더를 남길 대상으로 알지 못합니다(BR-33). 그래서 첫 업그레이드에는 설치 속성을 다시 줍니다.
- BR-40: 빈 속성은 "이전 값을 씀"이라는 뜻이 됩니다. 그래서 운영자는 속성으로 이전 값을 지울 수 없습니다. 값을 없애려면 `KEEP_DATA` 없이 제거한 뒤 다시 설치합니다(Q13).
- BR-41: `setup`은 데이터 폴더 단계(INS-002 BR-42의 1단계) 바로 뒤, 속성 검증 전에 레지스트리를 읽고 한 줄을 씁니다.
  - 읽었으면 `완료: 이전 입력값 (가져온 값 <n>개<목록>)`입니다. `<n>`은 2번에서 정해진 이름의 수이고, `<목록>`은 1개 이상일 때 `: ` 뒤에 BR-38 순서로 이름을 `, `로 이은 글자입니다. 값은 싣지 않습니다. 예: `완료: 이전 입력값 (가져온 값 2개: SERVER_PORTAL_URL, AGENT_PROFILE)`, `완료: 이전 입력값 (가져온 값 0개)`.
  - 키가 없으면 `완료: 이전 입력값 (가져온 값 0개)`입니다.
  - 읽다가 예외가 나면 `경고: 이전 입력값 (<예외 형식>)`을 쓰고 레지스트리 값이 없는 것처럼 계속합니다.
- BR-42: 레지스트리 값이 INS-002 BR-14의 허용 범위를 벗어나면(속성은 비어 있는 경우) `setup`은 그 값을 쓰지 않고 3번(기본값)으로 갑니다. 이름마다 `경고: 이전 입력값 (<이름> 값이 올바르지 않아 쓰지 않습니다)`를 씁니다. 종료 코드에는 영향이 없습니다.
  - 까닭: 손으로 바꾼 레지스트리 값 하나 때문에 업그레이드가 실패해 되돌려지는 일을 막습니다. 속성으로 준 틀린 값은 지금처럼 종료 코드 1입니다.
- BR-43: `setup`은 새 단계 `설치 입력값 저장`에서 `HKLM\Software\PurpleXAgent\Settings`의 7개 이름을 합친 값으로 맞춥니다.
  - 합친 값이 1·2번에서 왔으면 그 이름에 문자열(REG_SZ)로 씁니다. 값은 표준 표기입니다: `PROTECTION_MODE`·`AGENT_PROFILE`은 `Ldap`·`Rpc`·`Both`·`Local`·`Dev`·`Production` 중 하나, `USE_TLS`·`GRPC_TLS`는 `1` 또는 `0`, 나머지는 받은 글자 그대로입니다.
  - 합친 값이 3번(기본값)에서 왔으면 그 이름의 값을 지웁니다. 기본값을 저장하지 않아야 다음 버전에서 기본값이 바뀌었을 때 새 기본값을 따릅니다.
  - 키 아래의 다른 이름은 건드리지 않습니다.
  - 성공하면 `완료: 설치 입력값 저장`, 실패하면 `경고: 설치 입력값 저장 (<예외 형식>)`이고 종료 코드에는 영향이 없습니다.
- BR-44: 레지스트리 키는 64비트 보기(`KEY_WOW64_64KEY`와 같은 위치)를 씁니다. 키의 권한은 Windows 기본(`HKLM\Software` 상속)을 그대로 씁니다. 저장하는 값이 비밀이 아니고, 쓰기는 관리자만 할 수 있기 때문입니다.

### 3.10 서비스 환경 값을 `setup`이 씀

- BR-45: 서비스의 환경 값 `PURPLEX_PROFILE`(INS-002 BR-53)은 이제 MSI가 아니라 `setup`이 씁니다. MSI가 `[AGENT_PROFILE]`을 그대로 쓰면, 속성이 비어 있을 때 `PURPLEX_PROFILE=`이 되어 에이전트가 `Local` 프로필로 돌기 때문입니다(Q11).
  - 위치와 형식은 INS-002 BR-53 그대로입니다: `HKLM\SYSTEM\CurrentControlSet\Services\PurplexAgent`의 다중 문자열 값 `Environment`, 항목 하나 `PURPLEX_PROFILE=<합친 AGENT_PROFILE>`. 기존 값은 통째로 바뀝니다.
- BR-46: 서비스 키가 있어야 하므로 MSI는 `setup`을 `InstallServices` 바로 뒤(`StartServices` 전)에 부릅니다. 서비스가 처음 시작할 때 설정·토큰·규칙 파일과 환경 값이 이미 있다는 INS-002 BR-10의 약속은 그대로입니다.
- BR-47: 새 단계 `서비스 환경 값`은 필수 단계입니다. 실패하면 `실패: 서비스 환경 값 (<이유>)`를 쓰고 종료 코드 3으로 끝나며, MSI는 1603으로 끝나고 되돌립니다. 성공 줄은 `완료: 서비스 환경 값`입니다.
  - 까닭: 환경 값이 없으면 운영 DC에서 지표 포트가 열린 `Local` 프로필로 돌 수 있습니다(INS-002 Q5).
- BR-48: `setup`의 단계 표(INS-002 BR-42)는 아래로 바뀝니다. 굵은 행이 새로 생긴 행입니다.

  | 순서 | 단계 이름 | 실패하면 |
  | --- | --- | --- |
  | 1 | `데이터 폴더` | 종료 코드 3 |
  | - | **`이전 입력값`**(BR-41) | 경고, 계속 |
  | - | 속성 검증(합친 값) | 종료 코드 1 |
  | 2 | `설정 덮어쓰기 파일` | 종료 코드 3 |
  | 3 | `포털 토큰` | 종료 코드 3 |
  | 4 | `빈 규칙 파일` | 종료 코드 3 |
  | 5 | `인증서 폴더` | 종료 코드 3 |
  | 6 | **`서비스 환경 값`**(BR-47) | 종료 코드 3 |
  | 7 | **`설치 입력값 저장`**(BR-43) | 경고, 계속 |
  | 8 | `심볼 캐시 폴더` | 경고, 계속 |
  | 9 | `함수 주소 계산` | 경고, 계속 |

  - 종료 코드 3의 뜻은 "필수 단계(1~6단계) 실패"가 됩니다(INS-002 4.1절은 1~5단계).
  - `설정 덮어쓰기 파일`(INS-002 BR-18)의 내용은 합친 값으로 만듭니다. 그래서 업그레이드에서 속성을 주지 않아도 이전 설정이 이어집니다.
  - INS-002 BR-45("서비스를 건드리지 않음")는 "서비스를 멈추거나 시작하지 않음. 서비스 키의 `Environment` 값만 씀"으로 바뀝니다.

### 3.11 설치 화면

**INS-005(2026-12-07)로 바뀜**: 아래 두 규칙은 INS-005가 대신합니다.

- BR-49: (바뀌기 전: 패키지에 입력 화면과 WiX UI 확장을 넣지 않음, Q12) 패키지는 설치 화면과 WiX UI 확장 `WixToolset.UI.wixext` 5.0.2를 씁니다(INS-005 BR-1~BR-26).
- BR-50: (바뀌기 전: MSI 파일을 두 번 눌러 설치하면 기본 진행 표시만 나오고 입력을 받지 않음) 두 번 눌러 설치하면 INS-005의 설치 화면이 나오고, 지난번 입력값을 화면에 미리 채웁니다. `/qn`·`/qb`·`/passive` 설치는 화면 없이 진행하며, `setup`은 속성 → 이전 입력값 → 기본값 순서로 값을 정합니다. 그래서 FR-INSTALL-03의 "화면 설치와 `/qn`이 같은 옵션을 씀"은 그대로 지킵니다.

### 3.12 재부팅과 종료 코드 3010

- BR-51: 우리 명령은 재부팅을 요청하지 않습니다(BR-19, INS-002 BR-56). 3010은 MSI가 쓰고 있는 파일을 지우거나 바꾸지 못해 다음 부팅으로 미뤘을 때만 나옵니다(`REBOOT=ReallySuppress`, Restart Manager 꺼짐, INS-002 BR-55).
- BR-52: 아래 경우 3010이 나옵니다. 3010은 성공입니다.

  | 작업 | 3010이 나오는 경우 |
  | --- | --- |
  | 제거 | LDAP DLL이 30초 안에 빠지지 않음(BR-25), 또는 `Rpc`·`Both` 모드라 RPC 프로세스가 `purplex-rpc.dll`·`purplex-rules.dll`을 쥐고 있음 |
  | 업그레이드 | LSASS에 LDAP DLL이 있음(늘 남으므로, LDAP 보호가 돌던 DC에서는 대개 3010), 또는 RPC 프로세스가 DLL을 쥐고 있음 |
  | 복구 | 위와 같은 파일이 바뀌어야 할 때 |

  - 재부팅 전까지 RPC 프로세스의 DLL은 마지막 규칙으로 판정을 계속합니다(Q15). 운영 문서는 "제거가 3010으로 끝나면 재부팅해야 보호 DLL이 모두 빠진다"고 안내합니다.
- BR-53: DLL이 빠지지 않은 채(3010) 재부팅 전에 다시 설치하면, 새 서비스가 LSASS의 "판정하지 않는" 옛 DLL을 만납니다. 운영 문서는 3010 뒤에는 재부팅한 다음 다시 설치하라고 안내합니다.

### 3.13 서비스 멈춤 기다리기

- BR-54: MSI의 서비스 제어를 둘로 나눕니다(4.3절). 시작은 지금처럼 기다리지 않고(`Wait="no"`, INS-002 BR-51), 멈춤은 멈출 때까지 기다립니다(`Wait="yes"`, Windows Installer 기준 최대 30초). 설치·제거 모두 멈춤을 기다립니다(`Stop="both"`).
  - 까닭: 업그레이드에서 옛 서비스가 아직 멈추는 중인데 새 제품이 같은 이름의 서비스를 만들면 "삭제 대기 중인 서비스"(오류 1072)로 설치가 실패할 수 있습니다. 제거에서도 정리 명령이 도는 동안 서비스가 데이터 폴더에 쓰지 않게 합니다.
  - 30초 안에 멈추지 않을 때 Windows Installer가 어떻게 끝나는지(오류 1921로 실패하는지, 계속하는지)는 테스트 VM에서 확인합니다(S-50). 실패로 끝나면 구현자는 멈추고 이 절을 고칩니다.

## 4. 경계 계약

계약은 양쪽이 함께 지켜야 하는 형식 약속입니다. 이 스펙의 계약은 대부분 MSI와 에이전트 사이입니다. C#→C++ 계약 중에서는 DLL 빼기 신호의 **켜는 쪽**만 생기고, 신호의 이름·종류·권한(LDAP-002 BR-28)과 DLL 쪽 동작은 바뀌지 않습니다. 공유 메모리, 이벤트 파이프, `purplex-rules.dll` C 내보내기, `injection` 출력은 바뀌지 않습니다.

| 계약 | 쓰는 쪽 | 읽는 쪽 | 변경 |
| --- | --- | --- | --- |
| MSI → `uninstall` 명령줄(3모양, 종료 코드 0~2) | `install/PurplexAgent.wxs`(Custom Action 셋) | `purplex-agent/src/Purplex.Agent.Core/`(명령 해석·단계 판단), `purplex-agent/src/Purplex.Agent.Service/`(명령 실행) | 신설. 4.1절 |
| MSI 속성 `KEEP_DATA` | 운영자 → `install/PurplexAgent.wxs` | `uninstall cleanup`(Core의 값 해석) | 신설. BR-17 |
| 제거 표시 파일 `<ProgramData>\uninstall-pending.flag` | `uninstall prepare`(Infrastructure 파일 쓰기) | 서비스의 "제거 중" 입력 `purplex-agent/src/Purplex.Agent.Infrastructure/Portal/`(지금 `NoUninstallState.cs` 자리) → `purplex-agent/src/Purplex.Agent.Service/Portal/PortalOutgoing.cs`, 서비스 시작(BR-9), `uninstall cancel`·`cleanup` | 신설. BR-5~BR-9 |
| DLL 빼기 신호 `Global\PurplexLdapUnload` 켜기 | `uninstall cleanup`(Communication의 신호 열기·켜기) | `purplex-ldap/host/`(LDAP-003 BR-19, 바뀌지 않음) | 켜는 쪽 신설. 형식 그대로 |
| Windows 필터 "모두 지우기" | `uninstall cleanup`(Infrastructure `PlatformFilters`, RPC-005 BR-20 재사용) | Windows 필터 엔진 | 부르는 곳 추가. 출력 줄은 RPC-005 4.5절 |
| 설치 입력값 레지스트리 `HKLM\Software\PurpleXAgent\Settings`(문자열 값 7개) | `setup`(BR-43) | `setup`(BR-39), `uninstall cleanup`(`TLS_CERT_DIR` 읽기 BR-33, 지우기 BR-36), MSI 설치 화면의 미리 채우기(INS-005 BR-12, 2026-12-07 추가) | 신설 |
| 서비스 환경 값 `PURPLEX_PROFILE` | `setup`(BR-45, 이전에는 `install/PurplexAgent.wxs`의 `RegistryValue`) | `purplex-agent/src/Purplex.Agent.Core/Settings/AgentProfileParser.cs` | 쓰는 쪽 변경 |
| `setup` 종료 코드 3의 범위 | `setup` | MSI(`Return="check"`) | 1~5단계 → 1~6단계 |
| 제거 기록 `<ProgramData>\uninstall.log` | `uninstall cleanup` | 운영자 | 신설. BR-21 |
| 이벤트 로그 원본 `PurplexAgent` 지우기 | `uninstall cleanup` | Windows 이벤트 로그 | 신설. BR-37 |

### 4.1 `uninstall` 명령줄

```text
purplex-agent uninstall prepare
purplex-agent uninstall cancel
purplex-agent uninstall cleanup KEEP_DATA=<값>
```

| 명령 | 종료 코드 0 | 1 | 2 |
| --- | --- | --- | --- |
| `prepare` | 표시 파일을 만듦(또는 이미 있음) | 만들지 못함(BR-5) | 사용 오류(BR-11·BR-12) |
| `cancel` | 표시 파일을 지움(또는 없음) | 지우지 못함(BR-6) | 사용 오류 |
| `cleanup` | 모든 단계 `완료` | `경고` 줄이 하나 이상(BR-18) | 사용 오류 |

### 4.2 설치 입력값 레지스트리 예

BR-39의 예(업그레이드에 `PROTECTION_MODE=Both`만 줌) 뒤 `HKLM\Software\PurpleXAgent\Settings`의 값입니다.

| 이름 | 종류 | 값 |
| --- | --- | --- |
| `SERVER_PORTAL_URL` | REG_SZ | `https://p1.example` |
| `PROTECTION_MODE` | REG_SZ | `Both` |
| `AGENT_PROFILE` | REG_SZ | `Dev` |

`AGENT_ID`, `USE_TLS`, `GRPC_TLS`, `TLS_CERT_DIR`는 값이 없습니다. `RUN_OFFSET_EXTRACTION`과 `PORTAL_TOKEN`은 어떤 경우에도 이 키에 없습니다.

### 4.3 Custom Action, 순서, 서비스 제어 (`install/PurplexAgent.wxs`)

| 요소 | 속성과 값 |
| --- | --- |
| `Property` | INS-002 4.3절에서 `AGENT_PROFILE`의 `Value`를 뺌(`Id="AGENT_PROFILE" Secure="yes"`). `Id="KEEP_DATA" Secure="yes"`(값 없음)를 더함 |
| `CustomAction` `RunAgentSetup` | INS-002 4.3절 그대로(`ExeCommand`, `Type` 11282) |
| `CustomAction` `MarkAgentRemoval` | `FileRef="AgentExe"`, `Execute="deferred"`, `Impersonate="no"`, `Return="ignore"`, `ExeCommand="uninstall prepare"` |
| `CustomAction` `UnmarkAgentRemoval` | `FileRef="AgentExe"`, `Execute="rollback"`, `Impersonate="no"`, `Return="ignore"`, `ExeCommand="uninstall cancel"` |
| `CustomAction` `RunAgentCleanup` | `FileRef="AgentExe"`, `Execute="deferred"`, `Impersonate="no"`, `Return="ignore"`, `ExeCommand`는 아래 글자 |
| `Custom` `RunAgentSetup` | `After="InstallServices"`, `Condition="NOT REMOVE~=&quot;ALL&quot;"` (바뀜: 이전 `After="InstallFiles"`) |
| `Custom` `UnmarkAgentRemoval` | `Before="MarkAgentRemoval"`, 조건 BR-29 |
| `Custom` `MarkAgentRemoval` | `Before="StopServices"`, 조건 BR-29 |
| `Custom` `RunAgentCleanup` | `Before="RemoveFiles"`, 조건 BR-29 |
| `ServiceControl` `AgentServiceStart` | `Name="PurplexAgent"`, `Start="install"`, `Wait="no"` |
| `ServiceControl` `AgentServiceStop` | `Name="PurplexAgent"`, `Stop="both"`, `Remove="uninstall"`, `Wait="yes"` |

`RunAgentCleanup`의 `ExeCommand`:

```text
uninstall cleanup "KEEP_DATA=[KEEP_DATA]"
```

조건 BR-29를 wxs에 쓴 글자: `REMOVE~=&quot;ALL&quot; AND NOT UPGRADINGPRODUCTCODE`.

만든 MSI의 표에서 기대하는 값은 아래와 같습니다(S-42).

| 표 | 행 | 값 |
| --- | --- | --- |
| `CustomAction` | `MarkAgentRemoval`, `RunAgentCleanup` | `Type` 3154 = 실행 파일(18) + 결과 무시(64) + 지연 실행(1024) + SYSTEM으로 실행(2048) |
| `CustomAction` | `UnmarkAgentRemoval` | `Type` 3410 = 위 3154 + 롤백(256) |
| `CustomAction` | `RunAgentSetup` | `Type` 11282(INS-002 그대로) |
| `ServiceControl` | `AgentServiceStart` | `Event` 1(설치 때 시작), `Wait` 0 |
| `ServiceControl` | `AgentServiceStop` | `Event` 162 = 설치 때 멈춤(2) + 제거 때 멈춤(32) + 제거 때 지움(128), `Wait` 1 |
| `InstallExecuteSequence` | 순서 번호 | `UnmarkAgentRemoval` < `MarkAgentRemoval` < `StopServices` < `RunAgentCleanup` < `RemoveFiles`, `InstallServices` < `RunAgentSetup` < `StartServices` |
| `Registry` | 서비스 키 `Environment` | 행이 없음(BR-45) |

### 4.4 패키지 정의 허용 목록 (INS-002 4.4절에 대한 변경)

INS-002 4.4절의 행은 그대로 두고 아래를 바꿉니다. 표에 없는 요소·속성은 지금처럼 쓰지 않습니다.

**INS-005(2026-12-07)로 바뀜**: 지금 기준은 [INS-005](../INS-005-install-screens/spec.md) 4.3·4.4절입니다. `Property`는 18개, `CustomAction`은 5개, `StandardDirectory`는 3개이고, 금지 요소는 `Binary`, `RegistryKey`, `RegistryValue`, `ScheduleReboot`, `ForceReboot`, `Environment`입니다(`UI`, `UIRef`, `RegistrySearch`는 금지에서 빠짐). `install/PurplexAgent.wixproj`에는 `PackageReference` `WixToolset.UI.wixext` 5.0.2 하나가 있습니다. 아래 표와 목록은 이 스펙을 구현할 때의 값입니다.

| 요소 | 속성 | 정해진 값 | 구분 |
| --- | --- | --- | --- |
| `Property` | `Id`, `Value`, `Secure`, `Hidden` | 12개: 설치 속성 9개 + `KEEP_DATA` + `REBOOT` + `MSIRESTARTMANAGERCONTROL`. `AGENT_PROFILE`에 `Value` 없음 | 바뀜(11개) |
| `ServiceControl` | `Id`, `Name`, `Start`, `Stop`, `Remove`, `Wait` | 2개(4.3절) | 바뀜(1개) |
| `RegistryValue` | - | 쓰지 않음 | 빠짐(BR-45) |
| `CustomAction` | `Id`, `FileRef`, `Execute`, `Impersonate`, `Return`, `HideTarget`, `ExeCommand` | 4개(4.3절). `HideTarget`은 `RunAgentSetup`만 | 바뀜(1개) |
| `Custom` | `Action`, `After`, `Before`, `Condition` | 4개(4.3절) | 바뀜(`Before` 더함, 1개) |

- 금지 요소는 INS-002 그대로 `Binary`, `RegistryKey`, `UI`, `UIRef`, `ScheduleReboot`, `ForceReboot`이고, 여기에 `RegistryValue`, `RegistrySearch`가 더해집니다.
- `install/PurplexAgent.wixproj`는 바뀌지 않습니다(새 `PackageReference` 없음, INS-001 S-37 그대로).
- `MajorUpgrade`의 속성은 INS-001 그대로입니다(`Schedule`을 적지 않아 WiX 기본 `afterInstallValidate`).

## 5. 비기능·안전

- **fail 방향**: 요청 판정과 hook 경로는 바뀌지 않습니다. 제거에서 보호가 풀리는 순서는 다음과 같습니다.
  - 서비스가 멈춘 뒤 정리 명령이 신호를 켤 때까지(수 초) LDAP DLL은 마지막 규칙으로 계속 판정합니다. 신호를 받으면 판정을 멈추고(LDAP-004 BR-19) 빠지거나, 못 빠지면 판정 없이 남습니다(fail-open, 재부팅까지).
  - Windows 필터는 정리 명령이 지운 순간 없어집니다. 지우기에 실패하면 필터가 남아 막기를 계속합니다(BR-28, 경고로 드러남).
  - RPC DLL은 재부팅이나 프로세스 재시작까지 마지막 규칙으로 판정합니다(Q15, 사람 확인 권장).
- **DC 안정성**: 정리 명령은 LSASS에 쓰지 않고 모듈 목록만 읽습니다(BR-19). DLL 빼기는 기다림에 상한(30초)이 있어 제거가 멈추지 않습니다(BR-24·BR-25). 3010이 나와도 DC를 재부팅하지 않습니다.
- **제거가 막히지 않음(사람 확인 권장)**: 우리 Custom Action은 모두 결과를 무시합니다(BR-3). 정리가 실패한 채로 제거가 끝날 수 있고, 그 내용은 `uninstall.log`에만 남습니다.
- **비밀**: 토큰 값은 레지스트리(BR-38), 제거 기록(BR-20), `setup` 출력(INS-002 BR-26) 어디에도 없습니다. 토큰 파일은 `KEEP_DATA`와 관계없이 지웁니다(BR-32). 레지스트리에는 비밀이 아닌 7개 값만 있고 Users가 읽을 수 있습니다(BR-44).
- **되돌리기 한계**: 정리 명령이 한 일(DLL 빼기, 필터·토큰·데이터·레지스트리·원본 지우기)은 MSI 롤백으로 되돌아가지 않습니다. 정리 명령은 지울 파일이 필요한 `RemoveFiles` 바로 앞이라, 그 뒤에 MSI가 실패하는 경우는 드뭅니다. 되돌려지면 서비스가 다시 시작하지만 토큰과 데이터가 없을 수 있습니다.
- **성능**: 정리 명령은 최악의 경우 서비스 멈춤 확인 30초 + DLL 빼기 30초 + 나머지 수 초 안에 끝납니다. MSI 멈춤 기다림 30초를 더해도 제거 전체가 2분 안에 끝납니다.
- **개발 PC**: 자동 시험은 MSI를 설치·제거하지 않고, 서비스·필터·실제 레지스트리 키·실제 `C:\ProgramData`·LSASS를 건드리지 않습니다. OS 경계는 가짜로 바꾸고, 실제 레지스트리 왕복과 실제 파일 시스템 지우기는 integration 등급에서 시험용 키·임시 폴더로만 합니다. `uninstall`은 `SYSTEM`이 아니면 돌지 않으므로(BR-12) 개발 PC에서 손으로 실행해도 아무것도 지우지 않습니다.

## 6. 수락 기준

- AC-1: `setup`은 7개 설치 입력값을 속성 → 레지스트리 → 기본값 순서로 정하고, 틀린 레지스트리 값은 경고와 함께 버리며, 읽기 실패에도 설치를 계속하고, 합친 값을 표준 표기로 저장(기본값은 지움)하며 토큰과 `RUN_OFFSET_EXTRACTION`은 저장하지 않는다 → S-01, S-02, S-03, S-04, S-05, S-06, S-08, S-30, S-32, S-45, S-46
- AC-2: 서비스 환경 값은 `setup`이 합친 프로필로 쓰고, 실패하면 종료 코드 3이며, 패키지에는 `RegistryValue`가 없고 `setup`은 `InstallServices` 뒤에 돈다 → S-07, S-09, S-30, S-38, S-42, S-45
- AC-3: `uninstall`은 세 모양만 받고, `SYSTEM`이 아니면 아무것도 하지 않으며, 도움말에 없다 → S-10, S-28, S-31
- AC-4: 제거 표시 파일은 `prepare`가 만들고 `cancel`·서비스 시작·정리가 지우며, 서비스는 멈출 때 표시 파일이 보통 파일이면 `unregister`를, 아니면 종료 heartbeat를 보낸다 → S-24, S-26, S-27, S-28, S-37, S-43, S-47
- AC-5: 정리 명령은 BR-14 순서로 8단계를 하고, 경고가 있어도 끝까지 가며, 종료 코드는 0·1·2이고, 제거 기록의 마지막 줄은 `종료 코드 <n>`이며 토큰 값이 없다 → S-12, S-25, S-29
- AC-6: 서비스가 30초 안에 멈추지 않으면 데이터 정리만 건너뛴다 → S-13
- AC-7: LDAP DLL 빼기는 신호를 열기만 해 켜고, 500밀리초마다 확인해 30초에서 멈추며, 상황별 줄이 BR-24 표와 같다 → S-14, S-15, S-34, S-43
- AC-8: 필터 지우기는 모드와 관계없이 "모두 지우기"를 하고 실패해도 다음 단계로 간다 → S-16, S-29, S-43, S-48
- AC-9: 토큰은 늘 지우고, 데이터는 `KEEP_DATA`대로 정리하되 인증서 폴더(파일이 있을 때)와 제거 기록을 남기며, 연결 지점은 따라가지 않고, 레지스트리와 원본을 BR-36·BR-37대로 지운다 → S-11, S-17, S-18, S-19, S-20, S-21, S-22, S-23, S-33, S-43, S-44
- AC-10: 업그레이드·복구에서는 제거 정리가 하나도 돌지 않고, LDAP DLL이 LSASS에 남으며, 이전 설정이 속성 없이 이어진다 → S-37, S-45, S-46
- AC-11: 우리 제거 Custom Action은 결과를 무시해 정리 실패가 제거를 막지 않는다 → S-36, S-42, S-49
- AC-12: 패키지는 허용 목록 그대로이고 금지 요소가 없으며, 두 번 눌러 설치해도 이전 입력값을 쓴다 → S-35, S-40, S-41, S-51. INS-005(2026-12-07)로 바뀜: 설치 화면과 UI 확장이 생겼고, S-51은 INS-005 S-13으로 대체
- AC-13: 서비스 제어는 시작(기다리지 않음)과 멈춤(기다림)으로 나뉘고, 업그레이드가 서비스 삭제 대기 오류 없이 끝난다 → S-39, S-42, S-45, S-50
- AC-14: 제거·업그레이드는 재부팅하지 않고, 쓰고 있는 파일이 있을 때만 3010으로 끝난다 → S-43, S-45, S-48

## 7. 영향 경계와 담당

| 경계 | 담당 | 테스트 프로젝트 |
| --- | --- | --- |
| `purplex-agent/src/Purplex.Agent.Core/`: 입력값 합치기·저장 계획, `setup` 단계 표 변경, `uninstall` 인수 해석·`KEEP_DATA` 해석, 정리 단계 순서·줄·종료 코드, DLL 빼기 대기 판단, 데이터 정리 대상 판단(남길 폴더, 연결 지점), 제거 표시 판단, 명령 해석에 `uninstall` 더하기 | core-engineer | `Purplex.Agent.Core.Tests` + Architecture |
| `purplex-agent/src/Purplex.Agent.Infrastructure/`: 레지스트리 읽기·쓰기·지우기, 서비스 환경 값 쓰기, 표시 파일 쓰기·읽기·지우기, 데이터 폴더 지우기(연결 지점 따라가지 않음), 이벤트 로그 원본 지우기, 서비스 상태 읽기, 필터 "모두 지우기" 재사용 | adapter-engineer | `Purplex.Agent.Core.Tests`(Tests 표), `Purplex.Agent.Integration.Tests` |
| `purplex-agent/src/Purplex.Agent.Communication/`: 빼기 신호 열기·켜기(새로 만들지 않음) | adapter-engineer | `Purplex.Agent.Communication.Tests`, `Purplex.Agent.Integration.Tests` |
| `purplex-agent/src/Purplex.Agent.Injection/`: LSASS 모듈 목록 읽기 재사용 | adapter-engineer | `Purplex.Agent.Injection.Tests` |
| `purplex-agent/src/Purplex.Agent.Service/`: `uninstall` 명령 실행·조립, 서비스 시작 때 표시 파일 지우기, "제거 중" 입력 연결 | adapter-engineer | `Purplex.Agent.Service.Tests` + Architecture |
| `install/PurplexAgent.wxs` | adapter-engineer | `tools/tests/Test-InstallBuild.ps1` + `@manual` |
| `tools/tests/Test-InstallBuild.ps1` 기대값·새 사례, C# 테스트, `tools/integration/integration-tests.example.json`의 새 값 | test-engineer | 위 |
| 기준 문서·INS-001·INS-002·PORTAL-001·LDAP-002 변경(10장), `docs/e2e-test-scenario.md` | 메인 세션 | `tools/check-spec-trace.ps1`, `tools/check-doc-wording.ps1` |

네이티브 모듈은 바뀌지 않습니다(native-engineer 없음). DLL이 신호를 받는 쪽은 LDAP-003·LDAP-004에 이미 있습니다.

새 `contracts/` 폴더는 만들지 않습니다. 새 계약은 모두 같은 `purplex-agent.exe`가 쓰고 읽거나(표시 파일, 레지스트리), MSI 정의와 명령 해석 사이(명령줄)라서 `Test-InstallBuild.ps1`과 C# 테스트가 같은 글자를 확인합니다. 그래서 `tools/gates/AffectedTargets.ps1`의 매핑은 바뀌지 않습니다.

## 8. 승인 지점

**기록하고 진행하는 결정 지점**

| 결정 지점 | 내용 |
| --- | --- |
| 스펙 승인 | `상태: approved`와 "사용자 위임으로 승인" 이력. 9장 질문을 권장안으로 결정 |
| 테스트 기대값 변경 | INS-002 S-02(`AGENT_PROFILE` 빈 값 행), S-27(`AGENT_PROFILE` 기본값), S-28(`After`), S-31(서비스 제어 하나), S-32(`RegistryValue`), S-35(허용 목록), S-38(Property·ServiceControl·Registry·순서 행), S-43(한계 문장), S-46(토큰·규칙이 남음); INS-002 BR-42 단계 표를 쓰는 C# 시험. 10장 목록을 INS-002에 먼저 반영 |
| 경계 계약 변경 | 4장 표: `uninstall` 명령줄·`KEEP_DATA`·표시 파일·레지스트리 신설, `PURPLEX_PROFILE` 쓰는 쪽 변경, 빼기 신호 켜는 쪽 신설, `setup` 종료 코드 3 범위 |
| fail 방향·hook 경로 | 제거 때 보호가 풀리는 순서와 RPC DLL의 남은 규칙(5장, Q15). hook 코드는 바뀌지 않음 |
| PRD `[결정 필요]`·바뀌는 PRD 문장 | FR-INSTALL-07(화면 없이 이전 입력값), FR-INSTALL-08(정책 `KEEP_DATA`), 5.11절 "제품 제거" 행의 순서, 8장 레지스트리 행 |
| 새 NuGet·WiX 확장 | 이 스펙에서는 **없음**(BR-49, Q12). INS-005(2026-12-07)로 바뀜: 설치 화면을 만들기로 해 `WixToolset.UI.wixext` 5.0.2를 더함(INS-005 8장의 결정 지점) |

**멈추고 묻는 관문**

| 관문 | 내용 |
| --- | --- |
| 설치·제거·서비스·실제 서버 시험 | S-43~S-51은 사람이 테스트 VM에서 실행합니다. 개발 PC에서 MSI를 설치·제거하거나 `uninstall`을 `SYSTEM`으로 실행하지 않습니다 |
| 삭제, 커밋 | 사람이 요청할 때만 |

**최종 보고의 "사람 확인 권장"에 적을 것**

- 정리 실패가 제거를 막지 않음(Q6, `Return="ignore"`)
- 데이터 정리 기본값과 `KEEP_DATA`, 인증서 폴더를 남김(Q3), 토큰은 늘 지움(Q4)
- 제거 뒤 RPC DLL이 재부팅까지 마지막 규칙으로 판정(Q15)
- `uninstall`을 `SYSTEM`만 실행(Q16)
- 서비스 멈춤을 기다리도록 바꿈과 30초 초과 때의 MSI 동작(Q8, S-50)
- 레지스트리 값은 Users가 읽을 수 있음(BR-44)
- `TLS_CERT_DIR`이 데이터 폴더 자체이거나 상위 폴더이거나 `~`가 있어 비교할 수 없으면 데이터 정리 전체를 건너뛰어 데이터가 남음(BR-33)
- INS-002 MSI에서의 첫 업그레이드는 속성을 다시 주지 않으면 이전 설정이 이어지지 않음(BR-39)
- 설정 `LdapHookDllPath`를 바꾼 DC에서는 LSASS에 DLL이 남아도 "DLL 없음"으로 적을 수 있음(BR-24, 후속 작업)

## 9. 확인 필요 질문

모든 BR은 권장안 A로 적었습니다. B를 고르면 적힌 BR을 고칩니다.

- **Q1. 제거 정리를 누가 하나요?**
  - 권장 A: 서비스는 멈출 때 표시 파일을 보고 `unregister`만 보냅니다. 나머지(DLL 빼기, 필터, 토큰, 데이터, 레지스트리, 원본)는 서비스가 멈춘 뒤 정리 명령이 합니다(BR-1). 서비스가 돌지 않아도 정리가 되고, 서비스 멈춤이 길어지지 않으며, DLL이 빠졌는지를 LSASS 모듈 목록이라는 실제 사실로 확인합니다. 대가는 DLL이 보내는 `protection_removed`·`dll_counters`를 받을 서비스가 없어 기록되지 않는 것입니다. 결과는 `uninstall.log`에 남습니다.
  - B: PRD 5.11절처럼 서비스가 멈출 때 표시 파일을 보고 모두 합니다. `protection_removed`를 받을 수 있지만, 서비스가 돌지 않으면 아무 정리도 없고, 멈춤이 MSI의 30초 기다림을 넘기 쉽습니다.
- **Q2. 명령을 어떻게 둘까요?**
  - 권장 A: 새 숨은 명령 `uninstall`(`prepare`·`cancel`·`cleanup`). `setup`의 "9개 이름이 정확히 한 번" 규칙(INS-002 BR-6)과 종료 코드 뜻을 건드리지 않고, 제거만의 규칙(`SYSTEM`만, 결과 무시, 별도 기록)을 따로 둡니다.
  - B: `setup`에 첫 인수로 모드를 더합니다(`setup remove ...`). 명령 수는 그대로지만 INS-002 BR-6·BR-7의 해석과 시험이 바뀝니다.
- **Q3. 제거할 때 데이터를 지울까요? (보안)** FR-INSTALL-08은 "데이터 폴더·토큰 파일 삭제. ProgramData 데이터와 인증서는 정책에 따라 남을 수 있음"입니다.
  - 권장 A: 기본은 지웁니다(인증서 폴더에 파일이 있으면 남기고, 제거 기록을 남김). 속성 `KEEP_DATA=1`이면 규칙·로그·보낸 로그·큐·인증서·설치 입력값을 남깁니다(BR-33·BR-34·BR-36). 알 수 없는 값은 남김으로 읽습니다.
  - B: 기본은 남기고 `KEEP_DATA=0`일 때만 지웁니다. 실수로 지우는 일은 없지만 제거 뒤 큐 속 이벤트와 로그가 디스크에 계속 남습니다.
- **Q4. `KEEP_DATA=1`이어도 토큰을 지울까요? (보안)**
  - 권장 A: 지웁니다(BR-32). 토큰은 컴퓨터 범위 DPAPI라 그 컴퓨터의 관리자 누구나 풀 수 있으므로, 제품이 없는 컴퓨터에 남길 까닭이 없습니다. 다시 설치할 때 `PORTAL_TOKEN`을 다시 줍니다.
  - B: `KEEP_DATA=1`이면 남깁니다. 다시 설치할 때 토큰을 줄 필요가 없습니다.
- **Q5. LDAP DLL이 빠지기를 얼마나 기다릴까요?**
  - 권장 A: 30초(BR-24). DLL 쪽 시간 합 15.5초의 두 배 가까운 여유이고, 넘으면 남기고 계속합니다.
  - B: 15초. 제거가 빨라지지만 후킹 풀기가 10초 가까이 걸린 경우 빠졌는데도 경고가 남을 수 있습니다.
- **Q6. 정리가 실패하면 제거를 막을까요? (사람 확인 권장)**
  - 권장 A: 막지 않습니다(`Return="ignore"`, BR-3). 막으면 필터 엔진 오류 하나로 제품을 지울 수 없게 되고, 운영자가 MSI를 손으로 고쳐야 합니다. 실패는 제거 기록의 `경고` 줄로 드러납니다.
  - B: 필터 지우기나 DLL 빼기가 실패하면 1603으로 되돌립니다. 정리가 확실하지만 DC에서 제거가 막히는 일이 생깁니다.
- **Q7. 업그레이드를 어떻게 구분할까요?**
  - 권장 A: 조건 `REMOVE~="ALL" AND NOT UPGRADINGPRODUCTCODE`(BR-29). Windows Installer가 정한 방법이고 같은 버전 업그레이드에도 맞습니다.
  - B: 새 MSI가 업그레이드 때 옛 제품에 속성을 넘깁니다. 옛 MSI가 그 속성을 알아야 하므로 INS-002 MSI에서 올 때는 쓸 수 없습니다.
- **Q8. 서비스가 멈추기를 기다릴까요?**
  - 권장 A: 서비스 제어를 둘로 나눠 멈춤만 기다리고(`Wait="yes"`), 정리 명령도 30초 더 확인합니다(BR-15·BR-54). 업그레이드의 오류 1072를 막습니다. 30초를 넘을 때 MSI 동작은 S-50으로 확인합니다.
  - B: 지금처럼 기다리지 않습니다(`Wait="no"`). 정리 명령만 30초 확인합니다. 업그레이드에서 오류 1072 위험이 남습니다.
- **Q9. 레지스트리에 몇 개를 저장할까요?**
  - 권장 A: 7개(BR-38). `RUN_OFFSET_EXTRACTION`은 그 설치에서 한 번 하는 일이라 기억하면 업그레이드마다 최대 120초 계산이 되풀이됩니다. 토큰은 비밀입니다.
  - B: `RUN_OFFSET_EXTRACTION`까지 8개.
- **Q10. 이전 입력값을 누가 읽고 쓸까요?**
  - 권장 A: `setup`(BR-39~BR-43). 합치기 규칙이 Core의 순수 로직이라 xUnit으로 시험하고, MSI에는 새 요소(`RegistrySearch`와 명령줄 값을 지키기 위한 속성 복사 Custom Action들)가 생기지 않습니다.
  - B: MSI가 `RegistrySearch`로 읽고 `RegistryValue`로 씁니다. 입력 화면을 만들 때는 필요하지만, `RegistrySearch`가 명령줄 값을 덮어쓰므로 속성 복사 Custom Action을 여러 쌍 더해야 하고 시험은 MSI 표 읽기뿐입니다.
- **Q11. 서비스 환경 값을 누가 쓸까요?**
  - 권장 A: `setup`이 합친 프로필로 쓰고, `setup`을 `InstallServices` 뒤로 옮깁니다(BR-45~BR-47).
  - B: MSI가 계속 쓰고, `AGENT_PROFILE`만 MSI `RegistrySearch`로 미리 채웁니다(Q10의 B 일부).
- **Q12. 설치 화면을 만들까요? (새 WiX 확장 결정 지점)** — INS-005(2026-12-07)로 바뀜: 사용자 지시로 설치 화면을 만듭니다. 아래는 그때의 선택지와 결정입니다.
  - 권장 A: 만들지 않습니다(BR-49·BR-50). 새 NuGet(`WixToolset.UI.wixext`)과 허용 목록의 큰 변경(`UI`·`UIRef`·`Dialog`·`Control` 등 금지 해제), 화면 문구 번역, 토큰 입력란의 숨김 처리가 필요 없습니다. DC 설치는 대개 명령줄·배포 도구로 하고, 두 번 눌러 설치해도 이전 입력값과 기본값으로 설치됩니다.
  - B: `WixToolset.UI.wixext` 5.0.2로 최소 입력 화면 하나(속성 8개 + 토큰)를 둡니다. 화면 미리 채우기에 Q10의 B가 필요하고, `Test-InstallBuild.ps1`의 금지 요소·허용 목록 시험이 크게 바뀌며, 공급망·MSI 크기 결정 지점이 생깁니다.
- **Q13. 이전 값을 지우는 방법을 둘까요?**
  - 권장 A: 두지 않습니다(BR-40). 빈 값은 "이전 값을 씀"이고, 지우려면 `KEEP_DATA` 없이 제거한 뒤 다시 설치합니다. 특별한 글자(예: `-`)를 "지움"으로 정하면 그 글자를 실제 값으로 쓸 수 없게 됩니다.
  - B: 특별한 값 하나를 "지움"으로 정합니다.
- **Q14. 제거 기록을 어디에 남길까요?**
  - 권장 A: `<ProgramData>\uninstall.log`(BR-21). 데이터 폴더가 관리자 전용이라 안전하고, 기본 제거 뒤에도 남아 DLL이 빠졌는지 볼 수 있습니다. 대가는 데이터 폴더가 완전히 사라지지 않는 것입니다.
  - B: `C:\Windows\Temp`. 데이터 폴더가 사라지지만, 일반 사용자가 미리 만든 링크를 SYSTEM이 따라가 다른 파일을 덮어쓰는 위험이 있습니다.
- **Q15. 제거 뒤 RPC DLL에 남은 규칙을 지울까요? (사람 확인 권장)**
  - 권장 A: 이번에는 지우지 않습니다. RPC DLL은 FR-INSTALL-08대로 프로세스 재시작·재부팅 때 빠지고, 그때까지 마지막 규칙으로 판정합니다. 제거는 이 경우 3010으로 끝나 재부팅이 필요함을 알립니다(BR-52). 운영 문서에 적습니다.
  - B: 정리 명령이 RPC 공유 메모리에 빈 규칙을 써서 곧바로 "전부 허용"으로 바꿉니다. 공유 메모리 쓰는 쪽이 하나 더 생겨 RPC-001 계약 시험이 늘어나므로 새 스펙으로 다룹니다.
- **Q16. `uninstall`을 `SYSTEM`만 실행하게 할까요? (사람 확인 권장)**
  - 권장 A: 그렇습니다(BR-12). 손으로 실행해 보호가 풀리고 데이터가 지워지는 일을 막습니다. 정리만 다시 하고 싶은 운영자는 `filters remove`를 씁니다.
  - B: 관리자도 실행할 수 있게 합니다.
- **Q17. 이벤트 로그 원본은 언제 등록·지울까요?**
  - 권장 A: 등록은 지금처럼 에이전트가 시작할 때(PIPE-001 BR-60), 지우기는 제거 때 정리 명령이(BR-37). PIPE-001 범위 밖 표의 "설치 때 등록"은 하지 않습니다. 에이전트가 이미 하므로 같은 일을 두 곳에 두지 않습니다.
  - B: `setup`도 원본을 등록합니다.
- **Q18. `C:\Symbols`를 제거 때 되돌릴까요?**
  - 권장 A: 남깁니다. 다른 도구와 함께 쓰는 캐시일 수 있고, INS-002가 기존 폴더의 권한을 바꿨으므로 원래 권한을 알 수 없습니다.
  - B: `setup`이 새로 만든 경우에만 지웁니다. 그 사실을 기록할 곳이 새로 필요합니다.
- **Q19. 제거가 되돌려질 때 표시 파일을 지우는 롤백 Custom Action을 둘까요?**
  - 권장 A: 둡니다(`UnmarkAgentRemoval`, BR-6). 서비스 시작 때 지우기(BR-9)와 함께 두 겹으로 막습니다.
  - B: 서비스 시작 때 지우기만 둡니다. Custom Action이 하나 줄지만, 제거가 서비스를 멈추기 전에 되돌려지면 표시 파일이 다음 멈춤까지 남습니다.

## 10. 함께 고칠 곳

이 스펙의 범위 밖 문서입니다. 승인 뒤 메인 세션이 고치고 각 문서의 변경 이력에 "INS-003 승인"을 남깁니다.

| 문서·위치 | 지금 | 바꿀 내용 |
| --- | --- | --- |
| INS-002 `spec.md` BR-3, 4.3절 `Property` 행 | `AGENT_PROFILE` 기본값 `Production`을 `Property` 표에 둠 | 값 없음. 기본값은 `setup`의 합치기(INS-003 BR-39) |
| INS-002 BR-9·BR-10, 4.3절 `Custom` 행 | `After="InstallFiles"` | `After="InstallServices"`(INS-003 BR-46) |
| INS-002 BR-14 표 `AGENT_PROFILE` 행 | 빈 값 거부 | 빈 값이면 이전 값, 없으면 `Production` |
| INS-002 BR-17 한계 문단, Q2, S-43 | 속성을 다시 줘야 함 | INS-003이 해결했다고 적음 |
| INS-002 BR-42 표, 4.1절 종료 코드 3 | 7단계, "1~5단계" | INS-003 BR-48 표, "1~6단계" |
| INS-002 BR-45, BR-53, 4장 `PURPLEX_PROFILE` 행, 4.4절 `RegistryValue`·`ServiceControl`·`Property`·`CustomAction`·`Custom` 행, S-31·S-32·S-35·S-38 | MSI가 환경 값을 씀, 서비스 제어 하나 | INS-003 4.3·4.4절 |
| INS-002 1.2절 첫 두 행, S-46 마지막 줄 | INS-003으로 미룸, 토큰·규칙이 남음 | INS-003 링크, 정리 정책 |
| INS-001 BR-23·S-22 | 설치 화면 없음 | 그대로(설치 화면은 INS-003 Q12로 만들지 않기로 함)라고 한 줄 |
| PRD FR-INSTALL-03·07 | 화면에 미리 채움 | 화면 없이 `setup`이 이전 입력값을 씀(BR-50) |
| PRD FR-INSTALL-08 | "정책에 따라 남을 수 있음" | `KEEP_DATA`, 토큰은 늘 지움, 인증서 폴더와 제거 기록을 남김, 정리 실패가 제거를 막지 않음 |
| PRD 5.11절 "제품 제거" 행(876줄), 8장 레지스트리 행(982줄)과 `<ProgramData>` 행 | 감지 → 신호 → 필터 → `unregister` | `unregister`(서비스 멈춤) → 정리 명령(신호 → 필터 → 토큰·데이터) 순서, `uninstall-pending.flag`·`uninstall.log`, 레지스트리 값 7개 |
| PRD FR-LDAP-17 마지막 문장, D-41 | 제거 Custom Action이 신호를 켬(Phase 8) | `uninstall cleanup`이 켬(INS-003) |
| PRD D-49 뒤 새 결정 D-50 | 없음 | INS-003 Q1·Q3·Q6·Q12·Q15 요약 |
| PRD 16.2절 Phase 8 행, 16.4절 | INS-003 범위 | 화면 없음 결정 반영 |
| PORTAL-001 BR-58, Q15, 1.2절 범위 밖 행 | 출처는 Phase 8, 늘 거짓 | 출처는 `uninstall-pending.flag`(INS-003 BR-7) |
| LDAP-002 범위 밖 행, BR-28, 4장 신호 행 | 켜는 코드는 Phase 8 | INS-003 `uninstall cleanup` |
| PIPE-001 범위 밖 행(원본 등록·지우기) | Phase 8 | 지우기는 INS-003 BR-37, 등록은 에이전트 그대로 |
| `docs/operations.md` "설치 때 하는 일" | 테스트 VM 전용 사유, "업그레이드와 재설치의 한계", 서비스 등록값의 프로필 행 | 한계 절을 "이전 입력값"으로 바꿈, `setup` 단계 표 9단계, 새 절 "제거" (`KEEP_DATA`, 정리 단계, `uninstall.log`, 3010 뒤 재부팅, 필터 지우기 실패 대처, RPC DLL이 재부팅까지 남음) |
| `docs/glossary.md` | - | 메이저 업그레이드, `UPGRADINGPRODUCTCODE`, 롤백 Custom Action, 제거 표시 파일 |
| `AGENTS.md` 계약 표, `contracts/README.md`, `cross-boundary-contracts` Skill 표 | DLL 빼기 신호 "에이전트 → DLL", `setup` 명령줄 행 | 켜는 쪽 `uninstall cleanup`, `uninstall` 명령줄 행·설치 입력값 레지스트리 행 추가, AGENTS.md 설치 절의 "업그레이드·재설치 때는 설치 속성을 다시 줘야 합니다" 문장 삭제 |
| `docs/e2e-test-scenario.md` | - | S-41~S-51 행 |
| `tools/integration/integration-tests.example.json` | - | `install.registryTests`(S-32) |

## 변경 이력

| 날짜 | 변경 | 사유 |
| --- | --- | --- |
| 2026-12-03 | 초안 작성. 제거 정리를 서비스(`unregister`)와 정리 명령(나머지)으로 나눔, 새 숨은 명령 `uninstall`, `KEEP_DATA` 정책, DLL 빼기 대기 30초, 정리 실패가 제거를 막지 않음, `UPGRADINGPRODUCTCODE`로 업그레이드 구분, 서비스 멈춤 기다림, 설치 입력값 7개를 `setup`이 레지스트리에 저장·합치기, 서비스 환경 값을 `setup`이 씀, 설치 화면 없음(새 NuGet·WiX 확장 없음) | `artifacts/00-input.md`(Phase 8b, INS-002 1.3절 나눔). 보안·안전 결정 Q3·Q4·Q6·Q15·Q16은 사람 확인 권장 |
| 2026-12-03 | 승인(상태 approved). 사용자 위임(2026-11-04)에 따라 메인 세션이 확인 질문 Q1~Q19를 권장안(A)대로 결정함. 사람 확인 권장: Q3·Q4(제거 때 데이터 기본 삭제, 토큰 항상 삭제), Q6(정리 실패가 제거를 막지 않음), Q8(서비스 멈춤 대기와 30초 초과 동작), Q15(RPC DLL은 재부팅 전까지 마지막 규칙으로 판정), Q16(uninstall은 SYSTEM만), 레지스트리 입력값을 Users가 읽을 수 있음(BR-44), PRD 5.11 제거 순서 변경(Q1) | 기획 승인(위임) |
| 2026-12-05 | 구현 중 확정(구현이 실제로 하는 대로 적음). (1) BR-35: 데이터 폴더 자체는 지우지 않음. "안이 비면 지움"은 뒤이어 그 폴더에 `uninstall.log`를 쓰는 BR-21과 맞지 않음. (2) BR-35: 데이터 정리 중 레지스트리 `TLS_CERT_DIR` 읽기가 실패하면 아무것도 지우지 않고 `경고: 데이터 정리 (<예외 형식>)`. (3) BR-33: `TLS_CERT_DIR`이 데이터 폴더 자체인 경우를 당시 구현대로 적음. 이 동작은 리뷰 1회차에서 데이터 정리 전체를 건너뛰는 것으로 바꿈(아래 행). 시나리오 기대값은 그대로 | core-engineer 구현 보고(`artifacts/20-agent-outputs/core-ins-003.md` 6절) |
| 2026-12-05 | 상태 implemented: 구현·자동 테스트 완료, `tools/run-gates.ps1` PASS(15/15), integration S-32~S-34 통과, 개발 PC의 MSI 빌드와 표 읽기(S-41·S-42) 확인. 테스트 VM 시험 S-43~S-51은 남음. 10절의 기준 문서를 함께 고침 | `artifacts/20-agent-outputs/adapter-ins-003.md` |
| 2026-12-05 | 리뷰 1회차, BR-33 보강: 저장된 `TLS_CERT_DIR`이 데이터 폴더 자체(끝 `\`·대소문자·`.`·`..` 정규화 뒤)이거나 상위 폴더이거나, 값에 `~`가 있어 비교할 수 없으면 데이터 정리 전체를 건너뛰고 경고함. 토큰 삭제와 다른 단계는 계속. 8절과 BR-21 아래 문장도 맞춤. 코드와 시험 반영은 뒤이어 함 | 리뷰 Major 1(`artifacts/final/review-report.md`): 고객 인증서가 지워질 수 있음. 메인 세션 결정 |
| 2026-12-05 | 리뷰 1회차, BR-35: 설치 입력값(레지스트리) 읽기에 실패하면 데이터 정리는 아무것도 지우지 않고 경고한다는 규칙을 분명히 적음 | 리뷰 Major 2 |
| 2026-12-05 | 리뷰 1회차, BR-35: "데이터 폴더가 비면 지운다"는 문장이 남아 있지 않고 "데이터 폴더 자체는 지우지 않음"(구현과 같음)임을 확인함. 본문은 더 바꾸지 않음 | 리뷰 Minor(BR-35와 BR-21의 어긋남) |
| 2026-12-05 | 리뷰 1회차, BR-39: INS-002 MSI에서의 첫 업그레이드는 레지스트리가 비어 있어, 속성을 다시 주지 않으면 값이 "주지 않음"이 되고 프로필이 `Production`으로 돌아간다는 한계를 적음. `docs/operations.md`도 맞춤 | 리뷰 Minor(첫 업그레이드의 한계) |
| 2026-12-07 | INS-005 승인에 따른 변경: "설치 화면은 만들지 않음" 결정을 바꿈(1.1절 4번, 1.2절 화면 행, BR-49·BR-50, Q12, 8장 NuGet 행, AC-12), 4.4절 허용 목록의 기준을 INS-005 4.4절로 넘김. 시나리오 S-35·S-36·S-40의 기대값 변경, S-51은 INS-005 S-13으로 대체 | INS-005 10장, 사용자 지시(설치 화면을 만듦) |
| 2026-12-05 | 리뷰 1회차, BR-24 아래: 정리 명령은 `<설치 폴더>\purplex-ldap.dll`만 찾으므로 설정 `LdapHookDllPath`를 바꾼 DC에서는 LSASS에 DLL이 남아도 "DLL 없음(완료)"로 적을 수 있다는 한계를 적고 후속 작업으로 남김. 코드는 바꾸지 않음. `docs/operations.md`도 맞춤 | 리뷰 Minor(DLL 경로) |
| 2026-12-07 | INS-005의 설치 폴더 고정 반영(4.4절 안내문의 `Property` 18개) | 사용자 결정(설치 폴더 선택 화면을 뺌), INS-005 BR-22 |
| 2026-12-10 | 기본 제거가 데이터 폴더 전체를 지움(BR-21·BR-33·BR-35 변경), S-17 갱신 | 사용자 확인 답변("데이터 폴더 전체 삭제") |
