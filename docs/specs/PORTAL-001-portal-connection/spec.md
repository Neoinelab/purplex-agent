# PORTAL-001 포털 연결·인증·봉투 (Phase 5)

상태: implemented

**쉽게 말하면**: 포털은 관리자가 규칙을 만들어 에이전트에 배포하는 중앙 웹 화면입니다. 이 스펙은 에이전트가 포털과 WebSocket(한 번 연결해 두고 양쪽이 아무 때나 메시지를 보내는 통신 방식)으로 연결하는 방법을 정합니다. 에이전트는 설치 때 저장된 토큰으로 자신을 증명하고, 연결되면 `register`로 자신을 알리고, 30초마다 `heartbeat`(생존 신호)를 보내고, 포털이 `health`를 물으면 상태를 답합니다. 연결이 끊기면 1초부터 두 배씩 늘린 시간(최대 60초)에 ±50% 무작위 폭을 더해 기다린 뒤 다시 연결하고, 서비스가 멈출 때는 종료 상태(`off`)를 알립니다. 규칙 배포(PORTAL-002)와 로그 제어(PORTAL-003)는 이 스펙이 만든 연결 위에 올라갑니다.

- 배경: PRD 16장 Phase 5 행("모의 포털로 register/heartbeat … 토큰 인증 … 을 확인합니다")을 세 스펙으로 나눈 첫 번째입니다. 기획 입력은 `artifacts/phase5/00-input.md`이고, 사용자가 2026-11-19에 정한 결정(PRD D-46)을 따릅니다. 원본 제품의 포털 통신 동작을 확인했고, PRD가 원본과 같은 부분은 원본 소스를 가져와 써도 된다는 사용자 허용(clean-room 예외, 7.1절)이 있습니다.
- 선행 스펙: AGT-001(설정 읽기와 오류 문구, 실행 형태), LDAP-001·RPC-001(이벤트 수, 메모리 큐), LDAP-002 BR-99(상태 사유를 켜고 끌 때 로그), RPC-004(보호 시작 경로와 멈춤 순서), RPC-005 BR-33(멈출 때 내장 필터가 남은 시간만 기다림), HAR-002(테스트 등급).
- 관련 기준 문서: PRD 5.4절(FR-PORTAL-01~06·14), FR-PIPE-11의 종료 상태 전송, 5.7절(FR-HEALTH-01~03), 5.9절 설정 표, 5.11절 표의 "서비스 시작"·"서비스 재시작 … 전 종료"·"제품 제거"·"포털이 오래 꺼짐" 행, D-41·D-45·D-46, NFR-04, FR-LOG-05; `docs/operations.md` 설정 표.

## 1. 목표 / 범위 밖

### 목표

1. 포털 연결에 쓰는 설정 키 8개의 기본값, 허용 값, 오류 문구를 정합니다.
2. 포털 토큰 파일을 읽는 방법과, 파일이 없거나 깨졌을 때의 결과를 정합니다. 토큰 값이 어디에도 새지 않게 합니다.
3. 연결 주소를 만드는 방법과 인증서 검증 규칙을 정합니다.
4. 연결, 끊김 판단, 재연결 대기(지수 백오프와 ±50% 무작위 폭)를 정합니다.
5. 메시지의 바깥 형식(봉투), 메시지 종류 14개, 모르는 메시지와 옛 이름의 처리를 정합니다.
6. `register`, `heartbeat`, `health`, `unregister`의 내용과 숫자를 세는 방법을 정합니다.
7. 서비스가 멈출 때 종료 상태를 보내는 순서와 시간 제한을 정합니다.
8. 통신 규약이 포털과 어긋나지 않도록 `contracts/portal-ws/` 예시 파일로 글자를 고정하고, 개발 PC에서 시험하는 방법을 정합니다.

### 범위 밖

아래 표의 앞쪽 일곱 행은 뒤 스펙에 넘기는 일입니다. 이 스펙은 그 스펙들이 올라탈 연결, 인증 헤더, TLS 규칙, 메시지 나누기 표(BR-34)를 만듭니다.

| 항목 | 맡는 곳 | 이 스펙이 넘기는 것 |
| --- | --- | --- |
| `ldap_config_push`·`ldap_config_pull`·`rpc_config_push`·`rpc_config_pull` 처리, `validation_errors`, 원인별 실패 메시지, 저장·되돌림, `ruleUpdated`(FR-PORTAL-07~10, FR-LDAP-09a) | PORTAL-002 | 메시지 나누기 표의 자리(BR-35), 같은 messageType 응답(BR-31), 봉투(BR-28) |
| RPC 배포 때 Windows 내장 필터 다시 적용과 실패 응답(RPC-005 BR-28) | PORTAL-002 | 위와 같음 |
| 시작할 때 REST로 LDAP·RPC 규칙 미리 받기(FR-PORTAL-12, 5초 간격 3번) | PORTAL-002 | 기준 주소·인증 헤더·TLS 규칙(BR-16), 시작 순서의 자리(BR-62) |
| 규칙 배포가 시작 때의 규칙 적용과 겹칠 때의 순서 | PORTAL-002 | 받은 메시지는 받은 순서대로 하나씩 처리됨(BR-40). 오래 걸리는 처리를 어떻게 나눌지는 PORTAL-002가 정함 |
| `log_level_change`·`log_runtime`·`log_runtime_appended`·`log_runtime_stop`·`log_file_list`·`log_file_download`(FR-PORTAL-11) | PORTAL-003 | 메시지 나누기 표의 자리(BR-35), 봉투, 보내기를 하나씩 하는 규칙(BR-38) |
| Collector 목록 REST 조회(FR-PORTAL-13) | PORTAL-003 | 포털 TLS 규칙(BR-13·BR-16) |
| 서비스 재연결 때 실시간 로그 전송을 멈추는 일 | PORTAL-003 | 연결이 끊기면 알리는 자리 |
| 제품 제거를 알아내는 방법(제거 표시 파일)과 제거 Custom Action | [INS-003](../INS-003-uninstall-upgrade/spec.md) | "제거 중" 입력(BR-58) |
| 상태 판정 주기(`HealthCheckIntervalSec`), 상태 응답·`status` 명령, Prometheus | Phase 7 | 숫자 세기(3.7절)를 그대로 다시 씀 |
| WAL 대기 수, Collector 연결 사유 `Collector disconnected after 3 consecutive attempts: …` | Phase 6 | `pendingQueueCount`의 원천을 WAL 대기 수로 바꿀 자리(BR-53) |
| 포털 쪽 구현과 포털 화면 | 포털 팀 | `contracts/portal-ws/` 예시 파일(4.2절) |
| 네이티브 코드(`purplex-rules`·`purplex-hostkit`·`purplex-ldap`·`purplex-rpc`) | 바뀌지 않음 | 없음 |
| functional 등급 테스트 | 뒤로 미룸 | HAR-002. 이 스펙에는 `@functional`이 없습니다 |

## 2. 용어

이 스펙에서 처음 나오는 말입니다. 공통 용어는 `docs/glossary.md`에 있습니다.

- **WebSocket**: 한 번 연결한 뒤 에이전트와 포털이 서로 아무 때나 메시지를 보낼 수 있는 통신 방식입니다. 처음에 HTTP 요청으로 연결을 바꾸는데, 이 첫 요청과 응답을 **핸드셰이크**라고 합니다. 포털이 응답 코드 101로 답하면 연결이 열린 것입니다. 주소는 `ws://`(암호화 없음) 또는 `wss://`(TLS 암호화)로 시작합니다.
- **프레임**: WebSocket으로 오가는 데이터 조각입니다. 메시지 하나는 프레임 하나 또는 여러 개로 옵니다. 마지막 프레임에 "메시지 끝" 표시가 붙습니다. 텍스트 프레임과 바이너리 프레임, 그리고 연결을 닫는 Close 프레임이 있습니다. Close 프레임에는 닫는 이유 코드(정상 종료 1000, 메시지가 너무 큼 1009)를 싣습니다.
- **봉투**: 메시지의 바깥 형식입니다. 어떤 종류의 메시지인지(`messageType`), 누가 보냈는지, 실제 내용(`payload` 또는 `data`)이 어디 있는지를 정합니다.
- **messageType**: 메시지 종류의 이름입니다. 예: `register`, `heartbeat`.
- **포털 토큰**: 포털이 에이전트를 알아보는 고정 비밀 글자입니다. 설치 프로그램이 받아서 암호화해 파일에 둡니다. 에이전트는 이 값을 `Authorization: Bearer <토큰>` 헤더로 포털에 보냅니다.
- **DPAPI**: Windows가 제공하는 데이터 암호화 기능입니다. "컴퓨터 범위"로 암호화한 데이터는 같은 컴퓨터에서만 풀 수 있습니다. **보조 엔트로피**는 암호화할 때 함께 넣는 추가 글자입니다. 같은 글자를 넣어야만 풀 수 있어서, 다른 용도로 암호화한 데이터와 섞이지 않습니다.
- **TLS 인증서 검증**: `wss://`로 연결할 때 에이전트가 "상대가 정말 그 포털인가"를 서버 인증서로 확인하는 일입니다. **CA**는 인증서에 서명해 주는 기관이고, **사설 CA**는 회사가 직접 운영하는 CA입니다. 인증서의 서명을 따라 CA까지 이어 보는 것을 **체인 만들기**라고 합니다.
- **지수 백오프**: 실패할 때마다 다음 대기 시간을 두 배로 늘리는 방식입니다. **지터(무작위 폭)**는 대기 시간에 무작위 값을 곱해 에이전트마다 다시 연결하는 순간을 흩어 놓는 것입니다. 포털이 되살아날 때 수많은 에이전트가 같은 순간에 몰려들지 않게 합니다.
- **기준 대기**: 지터를 곱하기 전의 대기 시간입니다. 1초에서 시작해 실패할 때마다 두 배가 됩니다.
- **모의 포털**: 시험에서 진짜 포털 대신 쓰는 가짜 포털입니다. 이 스펙은 두 가지를 씁니다. **메모리 모의 포털**은 네트워크를 쓰지 않고 테스트 프로세스 메모리 안에서 메시지를 주고받는 가짜입니다(unit 등급). **루프백 모의 포털**은 테스트 프로세스 안에 실제 WebSocket·HTTP 서버를 `127.0.0.1`에 띄운 것입니다(integration 등급, BR-65).
- **상태 사유**: 에이전트 상태가 `fail`인 까닭을 적은 한 줄입니다(LDAP-002 BR-99, FR-HEALTH-02).
- **서비스 모드**: Windows 서비스 관리자가 에이전트를 시작한 실행 형태입니다. 콘솔에서 직접 실행하는 것과 다릅니다.

## 3. 동작 규칙

### 3.1 설정 키

포털 연결에 쓰는 키를 `Agent` 구역에 더합니다. 읽는 순서와 오류 처리는 AGT-001의 다른 키와 같습니다.

- BR-1: 에이전트는 아래 8개 키를 읽고 검증합니다. 값이 "허용" 열에 맞지 않으면 에이전트는 `설정 오류: Agent:<키> 값 '<값>'이(가) 올바르지 않습니다 (허용: <허용>)`를 남기고 시작하지 않습니다(종료 코드 1, AGT-001과 같음). `<허용>` 자리에는 "허용" 열의 글자가 그대로 들어갑니다.

  | 키 | 기본값 | 허용 | 뜻 |
  | --- | --- | --- | --- |
  | `ServerPortalUrl` | `https://mgmt-server:443` | `http:// 또는 https://로 시작하고 사용자 정보·쿼리·조각이 없는 절대 URL` | 포털 주소 |
  | `WebSocketPath` | `/ws/agent` | `/로 시작하고 ?와 #이 없는 경로` | 포털 WebSocket 경로 |
  | `PortalTls` | `true` | `true, false` | 포털 암호화 사용 여부. 실제 암호화는 주소 방식이 정합니다(BR-12) |
  | `PortalInsecureSkipVerify` | `true` | `true, false` | 포털 인증서 검증을 끔. 기본값은 원본 제품과 같음(2026-12-10) |
  | `TlsCaCertPath` | `""` | `빈 값 또는 절대 경로` | 포털 인증서를 검증할 사설 CA 인증서 파일 |
  | `HeartbeatIntervalSec` | `30` | `1~3600` | heartbeat를 보내는 주기(초) |
  | `ReconnectInitialDelaySec` | `1` | `1~3600` | 재연결 기준 대기의 시작값(초) |
  | `ReconnectMaxDelaySec` | `60` | `ReconnectInitialDelaySec 이상 3600 이하의 정수` | 재연결 기준 대기의 상한(초) |

  - `true`·`false`는 대소문자를 가리지 않습니다.
  - 예: `ServerPortalUrl`이 `https://admin:pw@portal`이면 오류는 `설정 오류: Agent:ServerPortalUrl 값 'https://admin:pw@portal'이(가) 올바르지 않습니다 (허용: http:// 또는 https://로 시작하고 사용자 정보·쿼리·조각이 없는 절대 URL)`입니다. 주소에 비밀번호를 넣는 길을 막으려는 것입니다.
  - `ReconnectMaxDelaySec`은 다른 키와의 관계로 검사합니다(`LdapRuleApplyTimeoutSec`과 같은 방식). 정수인데 `ReconnectInitialDelaySec`보다 작으면 허용 자리에 지금 시작값이 나옵니다. 예: 시작값이 5이고 상한이 4이면 `(허용: ReconnectInitialDelaySec(5) 이상 3600 이하의 정수)`입니다. 정수가 아니거나 3600을 넘으면 허용 자리는 표의 글자 그대로입니다.
- BR-2: 에이전트는 이 키들을 시작할 때 한 번 읽습니다. 값을 바꾸면 서비스를 다시 시작해야 합니다.
- BR-3: 이 스펙은 `HealthCheckIntervalSec`과 `RestHeartbeatIntervalSec`을 더하지 않습니다. 앞의 것은 Phase 7의 상태 판정 주기이고, 뒤의 것은 쓰임이 확인되지 않았습니다(Q21). 두 키가 설정 파일에 있으면 지금처럼 모르는 키 경고만 남습니다.
- BR-4: 포털 토큰은 설정 키가 아닙니다. 누가 `Agent:PortalToken` 같은 키를 설정 파일에 넣어도 에이전트는 `알 수 없는 설정 키를 무시합니다: Agent:PortalToken` 경고만 남기고 값은 어디에도 적지 않습니다(AGT-001의 기존 동작).

### 3.2 포털 토큰

토큰은 포털이 이 에이전트를 믿을지 정하는 비밀입니다. 에이전트는 이 값을 포털로 가는 헤더에만 싣고, 그 밖의 곳에는 절대 적지 않습니다(NFR-04, FR-LOG-05).

- BR-5: 토큰 파일의 경로는 `<ProgramData>\.portal-token`, 곧 `C:\ProgramData\PurpleXAgent\.portal-token`입니다. 설정 키로 바꿀 수 없습니다.
- BR-6: 토큰 파일의 형식은 아래와 같습니다. 파일을 쓰는 쪽은 설치 프로그램(Phase 8)이고, 이 스펙이 형식을 먼저 정합니다(4.5절, Q7).
  - 파일 내용 전체가 DPAPI로 암호화한 바이트입니다. 범위는 "컴퓨터 범위"(`CRYPTPROTECT_LOCAL_MACHINE`)입니다.
  - 보조 엔트로피는 글자 `Purplex.Agent.PortalToken.v1`의 UTF-8 바이트입니다.
  - 풀어낸 바이트는 토큰 글자의 UTF-8입니다.
  - 에이전트는 Windows 함수 `CryptUnprotectData`(`crypt32.dll`)를 P/Invoke로 불러 풉니다. 새 NuGet 패키지를 쓰지 않습니다(Q6).
- BR-7: 에이전트는 서비스로 시작할 때 토큰 파일을 한 번 읽습니다. 결과는 아래 표와 같고, 어느 경우에도 에이전트는 멈추지 않고 포털 연결을 시도합니다(FR-PORTAL-03). 로그 문구는 4.4절입니다.

  | 파일 상태 | 연결 요청의 인증 헤더 | 로그 |
  | --- | --- | --- |
  | 정상 | `Authorization: Bearer <토큰>` | 정보 L7 |
  | 파일이나 폴더가 없음 | 붙이지 않음 | 경고 L5 |
  | 파일을 읽지 못함(권한 없음, 다른 프로그램이 잠금 등) | 붙이지 않음 | 오류 L6, 원인 `파일을 읽지 못함 (<예외 형식>)` |
  | 풀지 못함(다른 컴퓨터에서 만듦, 엔트로피가 다름, 파일이 깨짐) | 붙이지 않음 | 오류 L6, 원인 `복호화 실패 (오류 0x<8자리 대문자 16진수>)` |
  | 풀었지만 토큰 형식이 아님(BR-8) | 붙이지 않음 | 오류 L6, 원인 `토큰 형식이 올바르지 않음` |

  - 로그는 시작할 때 한 번만 남깁니다. 연결을 다시 시도할 때마다 되풀이하지 않습니다.
  - 토큰을 바꾸려면 설치 프로그램이 파일을 다시 쓰고 서비스를 다시 시작합니다.
- BR-8: 에이전트는 풀어낸 글자의 앞뒤 공백을 지운 값을 토큰으로 씁니다. 지운 뒤 빈 글자이거나, 가운데에 공백이나 제어 문자가 있으면 토큰 형식이 아닙니다. HTTP 헤더 한 줄에 그대로 넣을 수 없는 글자이기 때문입니다.
  - 예: `"  tok-9f3a \n"`은 `tok-9f3a`가 되고, `"tok 9f3a"`와 `"   "`는 형식 오류입니다.
- BR-9: 에이전트는 토큰을 `Authorization: Bearer <토큰>` 헤더로 WebSocket 핸드셰이크 요청에 붙입니다. 포털 REST 호출(PORTAL-002·003)도 같은 헤더를 씁니다(BR-16). Collector 통신에는 쓰지 않습니다.
- BR-10: 토큰 값은 아래 어디에도 들어가지 않습니다.
  - 로그(모든 수준), 예외 메시지, 상태 사유
  - 포털로 보내는 메시지의 내용(봉투와 payload)
  - 명령줄 출력
  - 에이전트가 쓰는 파일(로그 파일 포함)

  토큰을 담은 값을 글자로 바꾸면(예: 실수로 로그 인자에 넣으면) 토큰 대신 `(숨김)`이 나옵니다. 로그에 남기는 것은 경로, 원인 종류, 오류 코드뿐입니다.
- BR-11: 포털이 핸드셰이크에 401(인증 실패)로 답하면 에이전트는 연결 실패로 다룹니다(BR-24). 로그 L3의 원인은 `HTTP 401 (포털 토큰을 확인하세요)`이고, 다음 시도는 재연결 규칙(BR-21)을 따릅니다.

### 3.3 연결 주소와 TLS

- BR-12: 에이전트는 연결 주소를 아래처럼 만듭니다.
  1. `ServerPortalUrl` 끝의 `/`를 모두 지웁니다.
  2. 그 뒤에 `WebSocketPath`를 붙입니다.
  3. 앞의 `https://`는 `wss://`로, `http://`는 `ws://`로 바꿉니다(대소문자 무관).

  | `ServerPortalUrl` | `WebSocketPath` | 연결 주소 |
  | --- | --- | --- |
  | `https://mgmt-server:443` | `/ws/agent` | `wss://mgmt-server:443/ws/agent` |
  | `http://10.0.0.9:18080/` | `/ws/agent` | `ws://10.0.0.9:18080/ws/agent` |
  | `https://portal.example/purplex` | `/ws/agent` | `wss://portal.example/purplex/ws/agent` |

  - 암호화 여부는 주소의 방식이 정합니다. `PortalTls`가 주소 방식과 맞지 않으면(`true`인데 `http://`, `false`인데 `https://`) 에이전트는 시작할 때 경고 L12를 한 번 남기고 주소의 방식을 따릅니다(Q8).
  - 주소가 `http://`이면 에이전트는 시작할 때 경고 L13을 한 번 남깁니다. 토큰과 메시지가 암호화되지 않고 네트워크로 가기 때문입니다.
- BR-13: 주소가 `wss://`일 때 에이전트는 포털 인증서를 아래 셋 중 하나로 검증합니다.

  | 설정 | 수락하는 인증서 |
  | --- | --- |
  | `PortalInsecureSkipVerify`가 `true` | 모든 인증서. 시작할 때 경고 L11을 한 번 남깁니다 |
  | 위가 아니고 `TlsCaCertPath`가 비어 있지 않음 | Windows 기본 검증을 통과한 인증서. 또는 `TlsCaCertPath`의 CA를 유일한 신뢰 뿌리로 삼아 체인을 만들 수 있는 인증서(이름은 보지 않음, 폐기 확인은 하지 않음) |
  | 둘 다 아님 | Windows 기본 검증을 통과한 인증서 |

  - 사설 CA를 지정하면 그 CA가 서명한 인증서는 이름이 연결 주소와 달라도 수락합니다. 원본 제품과 같게 한 것입니다(2026-12-10 사용자 지시).
  - 예: `TlsCaCertPath`가 사내 CA이고 포털 인증서가 그 CA의 서명, 이름 `mgmt-server`이면 `wss://mgmt-server:443/ws/agent`와 `wss://10.0.0.9/ws/agent` 연결을 모두 수락합니다.
- BR-14: 에이전트는 `TlsCaCertPath` 파일을 연결을 시도할 때마다 읽습니다. 그래서 운영자가 파일을 고치면 서비스를 다시 시작하지 않아도 다음 시도부터 반영됩니다. 읽지 못하면 그 시도는 핸드셰이크를 보내지 않고 실패하며, L3의 원인은 `포털 CA 인증서를 읽지 못했습니다: <경로> (<예외 형식>)`입니다.
- BR-15: 주소가 `ws://`이면 인증서 설정을 쓰지 않습니다. `wss://`이고 `PortalTls`가 `true`일 때 `TlsCertPath`·`TlsKeyPath`(PEM)가 둘 다 있으면 WebSocket 연결에 클라이언트 인증서를 내밉니다. 읽지 못하면 그 시도는 실패합니다. REST 호출에는 클라이언트 인증서를 쓰지 않습니다. `PortalTls`가 `false`면 WebSocket은 Windows 기본 검증만 합니다(원본 제품과 같음).
- BR-16: 포털 REST 호출(PORTAL-002의 규칙 미리 받기, PORTAL-003의 Collector 목록)은 이 절과 같은 규칙을 씁니다. 기준 주소는 `ServerPortalUrl`에서 끝의 `/`를 지운 글자이고, 인증 헤더는 BR-9, 인증서 검증은 BR-13·BR-14입니다. REST를 실제로 부르는 코드는 PORTAL-002가 처음 만듭니다.

### 3.4 연결과 재연결

포털은 에이전트보다 자주 멈출 수 있습니다. 에이전트는 포털이 없어도 보호를 계속하고, 포털이 돌아오면 저절로 다시 연결합니다(5.11절 "포털이 오래 꺼짐").

- BR-17: 에이전트는 포털에 아래 순서로 연결합니다.
  1. 로그 L1을 남기고, 인증 헤더(BR-9)를 붙여 핸드셰이크를 보냅니다. 핸드셰이크는 30초 안에 끝나야 합니다.
  2. 포털이 101로 답하면 **연결 성공**입니다. 에이전트는 다른 어떤 메시지보다 먼저 `register`를 보냅니다(BR-42).
  3. 로그 L2를 남기고 포털 메시지를 받기 시작합니다.
- BR-18: 에이전트는 포털 연결을 시작하면 첫 연결을 기다림 없이 바로 시도합니다.
- BR-19: 에이전트는 아래 경우에 연결이 끊겼다고 봅니다.
  - 포털이 Close 프레임을 보냄
  - 받기나 보내기에서 오류가 남
  - 메시지 하나를 보내는 데 10초가 넘게 걸림(BR-38)
  - 받은 메시지가 상한을 넘음(BR-33)

  끊기면 에이전트는 소켓을 닫고, 로그 L4를 남기고, 재연결 대기(BR-21)를 한 뒤 다시 연결합니다.
- BR-20: 에이전트는 포털과 연결을 하나만 둡니다. 다시 연결하기 전에 이전 소켓을 정리합니다.
- BR-21: 재연결 대기는 Core의 순수 계산입니다. 시계와 난수를 직접 쓰지 않고, 난수는 밖에서 받습니다(0 이상 1 미만의 값).
  - 기준 대기 `b`(초)는 `ReconnectInitialDelaySec`(기본 1)에서 시작합니다.
  - 실제로 기다리는 시간은 `b × (0.5 + r)`초입니다. `r`은 그때 받은 난수입니다. 그래서 대기는 `0.5b` 이상 `1.5b` 미만입니다(±50%).
  - 연결 시도가 실패하면 `b`를 두 배로 늘리되 `ReconnectMaxDelaySec`(기본 60)을 넘지 않게 합니다.
  - 연결에 성공하면 `b`를 `ReconnectInitialDelaySec`으로 되돌립니다.
  - 연결이 끊긴 뒤 첫 대기는 지금의 `b`로 계산합니다. 성공한 뒤 끊겼다면 `b`는 시작값입니다.
  - 예(`r`이 늘 0.5라서 대기가 곧 `b`인 경우): 포털이 꺼져 있으면 시도 사이의 대기는 1, 2, 4, 8, 16, 32, 60, 60 …초입니다.
  - 예(`b`가 1): `r`이 0이면 0.5초, 0.5이면 1.0초, 0.999이면 1.499초를 기다립니다. `b`가 60이고 `r`이 0.999이면 89.94초입니다.
- BR-22: 에이전트는 횟수 제한 없이 다시 연결합니다.
- BR-23: 기다리는 동안 서비스가 멈추기 시작하면 에이전트는 기다림을 바로 끝내고 다시 연결하지 않습니다.
- BR-24: 연결 시도가 실패하면 에이전트는 시도마다 경고 L3를 남깁니다. `<원인>`은 아래 중 하나입니다.
  - 포털이 101이 아닌 HTTP 응답을 보냄: `HTTP <코드>`. 401이면 `HTTP 401 (포털 토큰을 확인하세요)`
  - 30초 안에 핸드셰이크가 끝나지 않음: `시간 초과 (30000ms)`
  - CA 파일을 읽지 못함: BR-14의 글자
  - 그 밖의 오류: `<예외 형식>: <예외 메시지>`
- BR-25: 연결 시도가 실패하거나 연결이 끊기면 에이전트는 상태 사유 `Collector disconnected: WebSocket`을 켭니다(FR-HEALTH-02의 글자 그대로). 연결에 성공하면 끕니다.
  - 서비스가 시작한 뒤 첫 시도의 결과가 나오기 전에는 켜지 않습니다.
  - 사유의 자리는 FR-HEALTH-02 순서대로 `RPC platform filters not applied: …` 사유 뒤, `RPC injection status unknown: …` 사유 앞입니다. Phase 6의 `Collector disconnected after 3 consecutive attempts: …`는 이 사유 바로 앞에 들어갑니다.
  - 이름에 "Collector"가 있지만 포털 WebSocket 연결을 뜻합니다. 포털 화면이 이 글자를 그대로 보여 주므로 바꾸지 않습니다(FR-PORTAL-14).
- BR-26: 포털 연결이 실패하거나 끊겨도 LDAP·RPC 보호, Windows 내장 필터, 이벤트 처리는 아무 영향을 받지 않습니다.

### 3.5 봉투와 메시지 종류

통신 규약(메시지 이름, 필드 이름과 순서, 응답 문구)은 포털과 정확히 같아야 합니다. 그래서 원본 제품과 같은 글자를 쓰고, `contracts/portal-ws/` 예시 파일로 고정합니다(BR-69, FR-PORTAL-14).

- BR-27: 에이전트는 메시지 하나를 텍스트 프레임으로 보냅니다. 내용은 공백 없는 JSON 한 개이고 UTF-8입니다.
  - JSON 글자에서 ASCII가 아닌 글자와 `<`, `>`, `&`, `'`, `+`, `` ` ``는 `\uXXXX`로 적습니다. 원본 제품과 같은 표기입니다. 예: `규칙`은 `\uADDC\uCE59`가 됩니다.
  - 값이 null인 필드는 이 스펙의 메시지에 없습니다. 모든 필드가 늘 값을 가집니다.
- BR-28: 에이전트가 보내는 봉투는 키 네 개를 이 순서로 가집니다: `messageType`, `agentId`, `agentIp`, `payload`. `payload`는 JSON 객체이고, 그 안에 `messageType`을 다시 넣지 않습니다(FR-PORTAL-02).
  - `agentId`는 설정 `AgentId`의 값입니다(`auto`이면 컴퓨터 이름).
  - `agentIp`는 BR-29의 값입니다.
- BR-29: `agentIp`는 이 컴퓨터의 IPv4 주소 글자입니다. 에이전트는 연결에 성공할 때마다 한 번 구하고, 그 연결에서 보내는 모든 메시지에 같은 값을 씁니다(Q12).
  - 구하는 방법: 포털 호스트로 가는 경로에서 이 컴퓨터가 쓰는 로컬 IPv4 주소입니다. 실제 패킷은 보내지 않습니다.
  - 구하지 못하면 `0.0.0.0`입니다.
- BR-30: 포털이 보내는 메시지는 JSON 객체이고 글자 `messageType`을 가집니다.
  - 객체에 `data` 키가 있으면 그 값이 내용(data)입니다. 없으면 객체 전체가 내용입니다(FR-PORTAL-02).
  - 에이전트는 키 이름과 messageType 값을 대소문자까지 그대로 비교합니다. `MessageType`이나 `type` 키는 보지 않습니다(Q18).
  - 예: `{"messageType":"health","data":{"x":1}}`의 내용은 `{"x":1}`이고, `{"messageType":"health"}`의 내용은 `{"messageType":"health"}`입니다.
- BR-31: 에이전트는 포털 요청에 요청과 같은 messageType으로 응답합니다. `_response` 같은 꼬리를 붙이지 않습니다.
- BR-32: 에이전트가 읽지 못한 메시지는 무시하고 경고 L9를 남깁니다. 연결은 유지합니다. `<원인>`은 아래 다섯 가지입니다.

  | 받은 것 | 원인 글자 |
  | --- | --- |
  | 바이너리 프레임 | `텍스트 메시지가 아님` |
  | JSON으로 읽을 수 없는 글자 | `JSON이 아님` |
  | JSON이지만 객체가 아님(배열, 숫자 등) | `JSON 객체가 아님` |
  | `messageType` 키가 없음 | `messageType 없음` |
  | `messageType` 값이 글자가 아님 | `messageType이 문자열이 아님` |

- BR-33: 받은 메시지 하나의 상한은 10,485,760바이트(10MB)입니다. 여러 프레임으로 온 메시지는 조각을 모아 크기를 셉니다. 모은 크기가 상한을 넘으면 에이전트는 경고 L10을 남기고, Close 프레임(코드 1009)을 보내고, 끊김으로 다룹니다(BR-19). 상한은 원본 제품과 같습니다.
- BR-34: 메시지 종류는 아래 14개뿐입니다(D-46, Q1). "먼저 보내는 쪽"은 그 메시지를 처음 보내는 쪽이고, 요청을 받은 쪽은 같은 이름으로 답합니다.

  | messageType | 먼저 보내는 쪽 | 에이전트가 받으면 | 처리를 맡는 스펙 |
  | --- | --- | --- | --- |
  | `register` | 에이전트 | 포털의 응답 확인. 디버그 L18만 남김 | PORTAL-001 |
  | `unregister` | 에이전트 | 포털의 응답 확인. 디버그 L18만 남김 | PORTAL-001 |
  | `heartbeat` | 에이전트 | 포털의 응답 확인. 디버그 L18만 남김 | PORTAL-001 |
  | `health` | 포털 | 상태로 응답(BR-46) | PORTAL-001 |
  | `ldap_config_push` | 포털 | 처리(그 전에는 BR-35) | PORTAL-002 |
  | `ldap_config_pull` | 포털 | 처리(그 전에는 BR-35) | PORTAL-002 |
  | `rpc_config_push` | 포털 | 처리(그 전에는 BR-35) | PORTAL-002 |
  | `rpc_config_pull` | 포털 | 처리(그 전에는 BR-35) | PORTAL-002 |
  | `log_level_change` | 포털 | 처리(그 전에는 BR-35) | PORTAL-003 |
  | `log_runtime` | 포털 | 처리(그 전에는 BR-35) | PORTAL-003 |
  | `log_runtime_stop` | 포털 | 처리(그 전에는 BR-35) | PORTAL-003 |
  | `log_file_list` | 포털 | 처리(그 전에는 BR-35) | PORTAL-003 |
  | `log_file_download` | 포털 | 처리(그 전에는 BR-35) | PORTAL-003 |
  | `log_runtime_appended` | 에이전트 | 받을 일이 없으므로 모르는 메시지로 다룸(BR-36) | PORTAL-003(보내기) |

- BR-35: PORTAL-002·003이 맡는 9개는 그 스펙의 처리가 붙기 전까지 경고 L17만 남기고 응답하지 않습니다. 처리가 붙으면 그 처리가 대신합니다. 이 스펙은 처리를 붙일 자리만 만들고, 자리마다 처리는 하나뿐입니다. PORTAL-001이 맡는 네 자리에는 다른 처리를 붙일 수 없습니다.
- BR-36: 위 표에 없는 messageType은 모르는 메시지입니다. 에이전트는 경고 L8을 남기고, 응답하지 않고, 연결을 유지합니다(FR-PORTAL-04).
  - 기존 제품의 옛 이름 `health_request`, `rule_config_pull`, `config_pull`, `config_request`, `log_download`도 모르는 메시지입니다. 에이전트는 옛 이름을 새 이름으로 바꿔 처리하지 않습니다(D-46).
  - 빈 글자 `""`도 모르는 메시지입니다.
- BR-37: 에이전트가 보내는 messageType은 `register`, `unregister`, `heartbeat`, 포털 요청에 대한 같은 이름의 응답, 그리고 PORTAL-003이 보낼 `log_runtime_appended`뿐입니다. `event_failure`는 어떤 경우에도 보내지 않습니다. 처리하지 못한 이벤트는 개별 상세 없이 `failedCountHour` 하나로만 보고합니다(BR-52, D-46).
- BR-38: 에이전트는 메시지를 한 번에 하나씩 보냅니다. heartbeat와 응답이 같은 순간에 나가도 두 메시지의 프레임이 섞이지 않습니다. 메시지 하나를 보내는 데는 10초 제한이 있고, 넘으면 끊김으로 다룹니다(BR-19).
- BR-39: 메시지를 처리하다 예외가 나면 에이전트는 경고 L19를 남기고 연결을 유지합니다. 그 메시지에는 응답하지 않습니다.
- BR-40: 에이전트는 받은 메시지를 받은 순서대로 하나씩 처리합니다. 앞 메시지의 처리가 끝나야 다음 메시지를 처리합니다.
- BR-41: 로그에 넣는 messageType은 포털이 보낸 글자이므로 RPC-001 BR-67과 같은 방식으로 다듬습니다. 제어 문자는 `\uXXXX`(대문자 16진수)로 바꾸고, 256 코드 단위를 넘으면 잘라 `…`를 붙입니다.

### 3.6 register, heartbeat, health, unregister

- BR-42: `register`의 payload는 `{"status":"running","startedAt":"<시작 시각>"}`입니다. `status`는 상태 사유가 있어도 늘 `running`입니다(FR-PORTAL-04).
- BR-43: `startedAt`은 에이전트 서비스가 시작한 시각입니다. UTC로 바꾸고 초 아래를 버려 `yyyy-MM-ddTHH:mm:ssZ` 형식으로 적습니다. `register`, `heartbeat`, `health`가 모두 같은 값을 씁니다(Q11).
  - 예: 시작 시각이 `2026-11-19 10:02:03.987 +09:00`이면 `2026-11-19T01:02:03Z`입니다.
- BR-44: 에이전트는 서비스 시작부터 `HeartbeatIntervalSec`(기본 30초)마다 heartbeat 차례를 셉니다. 차례가 왔을 때 연결돼 있으면 heartbeat를 보내고, 연결돼 있지 않으면 그 차례를 건너뜁니다. 건너뛴 heartbeat는 나중에 몰아서 보내지 않고, 건너뛸 때 로그도 남기지 않습니다.
- BR-45: heartbeat의 payload는 아래 9개 필드를 이 순서로 가집니다(FR-PORTAL-05). 원본의 `droppedCount`는 넣지 않습니다(Q5).

  | 필드 | 형식 | 값 |
  | --- | --- | --- |
  | `status` | 글자 | BR-47 |
  | `startedAt` | 글자 | BR-43 |
  | `message` | 글자 | BR-47 |
  | `eventsSecond` | 정수 | BR-51 |
  | `eventsMinute` | 정수 | BR-51 |
  | `eventsHour` | 정수 | BR-51 |
  | `acceptedPerDay` | 정수 | BR-51 |
  | `failedCountHour` | 정수 | BR-51 |
  | `pendingQueueCount` | 정수 | BR-53 |

- BR-46: 포털이 `health`를 보내면 에이전트는 받은 내용(data)을 보지 않고 `health`로 한 번 응답합니다. payload는 아래 13개 필드를 이 순서로 가집니다(FR-PORTAL-06, 원본 순서에서 `droppedCount`만 뺌).
  - `header`: `{"success":true,"message":""}`
  - `status`, `message`: BR-47
  - `eventsSecond`, `eventsMinute`, `eventsHour`, `acceptedPerDay`, `failedCountHour`, `pendingQueueCount`: heartbeat와 같음
  - `cpuUsage`, `diskUsage`, `memoryUsage`: BR-48
  - `startedAt`: BR-43

  응답을 보내기 전에 연결이 끊기면 다시 연결한 뒤에 그 응답을 다시 보내지 않습니다.
- BR-47: `status`와 `message`는 보내는 순간의 상태 사유로 정합니다(FR-HEALTH-01).
  - 상태 사유가 없으면 `status`는 `running`, `message`는 `""`입니다.
  - 실패 사유가 하나라도 있으면 `status`는 `fail`, 경고 사유만 있으면 `warn`입니다(PORTAL-004 BR-13). `message`는 켜진 사유 모두를 FR-HEALTH-02 순서대로 `; `로 이은 글자입니다.
  - 서비스가 멈출 때 보내는 종료 heartbeat는 `status`가 `off`, `message`가 `graceful shutdown`입니다(BR-56, 원본과 같은 글자, Q20).
  - 예: 실행 계정이 SYSTEM이 아니라 두 안전 잠금이 모두 거절하면 사유가 `DLL not injected into LSASS: 실행 계정이 SYSTEM이 아닙니다`와 `RPC rules not applied by hook: 실행 계정이 SYSTEM이 아닙니다` 두 개입니다. 이때 `message`는 `DLL not injected into LSASS: 실행 계정이 SYSTEM이 아닙니다; RPC rules not applied by hook: 실행 계정이 SYSTEM이 아닙니다`입니다.
- BR-48: `cpuUsage`, `diskUsage`, `memoryUsage`는 0~100의 숫자(백분율)이고, 소수 셋째 자리에서 반올림해 둘째 자리까지 적습니다(0.5는 올림). 정수가 되면 소수점 없이 적습니다(예: `75`).
  - `cpuUsage`: 에이전트 프로세스가 쓴 CPU 시간 ÷ (지난 시간 × 논리 프로세서 수) × 100입니다. "지난 시간"은 이전 `health` 응답부터 지금까지이고, 첫 응답이면 프로세스 시작부터입니다.
  - `diskUsage`: `<ProgramData>` 폴더가 있는 드라이브의 (전체 − 남은 공간) ÷ 전체 × 100입니다.
  - `memoryUsage`: 에이전트 프로세스의 작업 집합(실제 메모리에 올라온 크기) ÷ 컴퓨터의 실제 메모리 전체 × 100입니다.
  - 예: 10초 동안 CPU 시간 2초, 논리 프로세서 4개이면 `cpuUsage`는 5입니다. 드라이브 100GB 중 25GB가 남았으면 `diskUsage`는 75입니다. 작업 집합 512MB, 실제 메모리 16,384MB이면 `memoryUsage`는 3.13입니다(3.125를 반올림).
  - 어느 값을 구하지 못하면 그 값은 `0`이고, 경고 L20을 남깁니다. 같은 항목의 L20은 다시 구하는 데 성공할 때까지 한 번만 남깁니다(Q19).
- BR-49: `unregister`의 payload는 빈 객체 `{}`입니다. 에이전트는 제품을 제거할 때만 보냅니다(BR-58).

### 3.7 숫자 세기

heartbeat와 health의 숫자는 에이전트가 처리한 이벤트의 양과 잃은 이벤트의 양을 보여 줍니다. 세는 방법은 Core의 순수 계산이고 시계를 밖에서 받습니다.

- BR-50: 에이전트는 1초마다 처리 누적 수의 증가분을 직전 1초 칸에 더합니다. 유실 누적 수의 증가분은 10초 경계를 처음 지난 집계에서 직전 10초 칸에 더합니다(PORTAL-005 BR-5). 서비스가 시작할 때 누적 수와 칸은 모두 0입니다.
  - **처리 수**: 초당 처리 상한(`MaxEventsPerSecond`)을 통과한 일반 이벤트의 누적 수입니다. LDAP과 RPC의 수를 더합니다(FR-HEALTH-04, 지금의 처리 수와 같은 시점).
  - **유실 수**: BR-52의 누적 수입니다.
- BR-51: 다섯 숫자는 아래처럼 칸을 더한 값입니다.
  - `eventsSecond`: 가장 최근 1초 칸의 처리 수
  - `eventsMinute`: 최근 60개 1초 칸의 처리 수 합
  - `eventsHour`: 최근 3,600개 1초 칸의 처리 수 합
  - `acceptedPerDay`: 최근 24시간의 처리 수 합. 24시간은 지금 시각이 든 UTC 정시 칸과 그 앞 23개 정시 칸입니다
  - `failedCountHour`: 완료된 최근 10초 칸 360개의 유실 수 합(PORTAL-005 BR-6)

  서비스가 다시 시작하면 다섯 숫자는 모두 0부터 다시 셉니다.
  - 예: 10:00:00.2에 3건, 10:00:01.5에 2건이 처리되고 heartbeat를 10:00:02.1에 보내면 `eventsSecond`는 2, `eventsMinute`는 5입니다. 10:00:00 칸은 10:00:01의 읽기에, 10:00:01 칸은 10:00:02의 읽기에 들어갑니다.
  - 예: 11월 19일 09:10에 처리된 이벤트는 11월 20일 08:59의 `acceptedPerDay`에 들어가고, 11월 20일 09:00부터는 빠집니다.
- BR-52: 유실 수는 DLL과 에이전트가 잃은 이벤트 수입니다. 에이전트에서는 아래 다섯 가지 누적 수를 LDAP·RPC 모두 더합니다(Q13).
  1. 파이프 수신 버퍼가 가득 차서 버린 이벤트
  2. 읽지 못한 이벤트 줄
  3. 초당 처리 상한을 넘어 버린 이벤트
  4. 메모리 큐와 쓰기 대기열이 모두 차서 버린, 새로 들어온 이벤트
  5. 전송 창구가 받지 못했거나 예외가 난 이벤트
     - PIPE-001로 바뀜: WAL에 들어간 이벤트("다시 보낼 수 있음"과 예외)는 세지 않습니다. 대신 Collector로 보내지도 WAL에 보관하지도 못한 이벤트(보낼 수 없음, WAL 쓰기 대기열 가득 참, WAL 쓰기 3번 실패와 디스크 상한, 너무 큰 문서, WAL에서 읽을 수 없음, 멈출 때 옮기지 못함)를 더합니다(PIPE-001 BR-40).

  DLL 안에서 잃은 이벤트도 더합니다(PORTAL-005). 에이전트는 DLL별 `EventsLost`와 `OtherLost`의 증가분을 더합니다. `DiagnosticsLost`, `ConnectionsDropped`, `FaultsCaught`, `UnrecordedConnections`는 더하지 않습니다. 첫 보고는 0에서 늘어난 것으로 셉니다. RPC는 프로세스 ID별로 기억하고, 새 보호 시작 보고나 누적 값 감소를 받으면 새 기준으로 셉니다.
- BR-53: `pendingQueueCount`는 보내는 순간 메모리 큐(LDAP·RPC가 함께 쓰는 큐)에 든 이벤트 수입니다. Phase 6에서 WAL(디스크에 남기는 이벤트 기록)이 생기면 WAL 대기 수로 바뀝니다.
  - PIPE-001로 바뀜: 메모리 큐의 이벤트 수, LDAP·RPC 두 WAL 쓰기 대기열의 이벤트 수, 두 WAL의 못 보낸 이벤트 수를 더한 값입니다. 정상일 때는 메모리 큐 수가, Collector 장애 때는 WAL 수가 보입니다(PIPE-001 BR-39, Q5).
- BR-54: 보호가 하나만 켜졌으면(예: `Ldap` 모드) 켜진 쪽의 수만 셉니다. 보호가 하나도 켜지지 않았으면 다섯 숫자와 `pendingQueueCount`는 0입니다.

### 3.8 서비스가 멈출 때

- BR-55: 서비스가 멈출 때 포털 연결은 LDAP·RPC 보호 경로보다 먼저 멈춥니다(Q16). 보호 경로의 멈춤 순서와 Windows 내장 필터의 기다림(RPC-004 BR-22, RPC-005 BR-33)은 바뀌지 않습니다.
- BR-56: 포털 연결은 아래 순서로 멈춥니다.
  1. 재연결 대기와 새 연결 시도를 멈춥니다(BR-23). 포털 요청도 더 처리하지 않습니다.
  2. 연결돼 있으면 종료 heartbeat(`status` `off`, `message` `graceful shutdown`, 숫자는 그 순간의 값)를 보냅니다. 제거 중이면 대신 `unregister`를 보냅니다(BR-58). 이 보내기는 5,000ms 안에 끝나야 합니다. 성공하면 정보 L15(또는 L16)를 남깁니다.
  3. Close 프레임(코드 1000, 설명 `shutdown`)을 보냅니다. 2,000ms 안에 끝나지 않으면 그만둡니다.
  4. 받기를 멈추고 소켓을 닫습니다.

  그래서 포털 연결 때문에 멈춤이 늘어나는 시간은 많아야 7초 남짓입니다.
- BR-57: 멈출 때 연결돼 있지 않으면 에이전트는 종료 상태를 보내려고 새로 연결하지 않습니다. 경고 L14(원인 `연결되어 있지 않음`)를 남깁니다. 종료 heartbeat가 5,000ms 안에 나가지 않거나 오류가 나면 L14(원인 `시간 초과 (5000ms)` 또는 `<예외 형식>: <예외 메시지>`)를 남기고 3단계로 넘어갑니다. `unregister`의 실패는 L21입니다.
- BR-58: "제거 중"은 이번 멈춤이 제품 제거 때문인지를 알려 주는 입력입니다. 제거 중이면 에이전트는 종료 heartbeat 대신 `unregister`를 보내고, 종료 heartbeat는 보내지 않습니다. 이 입력의 출처는 제거 표시 파일 `<ProgramData>\uninstall-pending.flag`입니다. 서비스가 멈추는 순간 이 파일이 보통 파일로 있으면 "제거 중"이고, 아니면 "제거 아님"입니다([INS-003](../INS-003-uninstall-upgrade/spec.md) BR-7, Q15).
- BR-59: 재시작·업그레이드·재부팅 전 종료에서 에이전트는 `unregister`를 보내지 않습니다. 포털은 다음 `register`로 같은 에이전트가 돌아온 것을 압니다.

### 3.9 언제 동작하는가

- BR-60: 포털 연결은 에이전트가 서비스 모드로 실행될 때만 동작합니다. 콘솔 실행과 운영 명령(`validate`, `injection`, `filters` 등)은 포털에 연결하지 않고 토큰 파일도 읽지 않습니다. 개발 PC에서 실수로 실제 포털에 에이전트가 등록되지 않게 하려는 것입니다.
- BR-61: 서비스 모드이면 LDAP·RPC 안전 잠금의 결과와 관계없이 포털에 연결합니다(Q14). 예를 들어 두 보호가 모두 시작하지 않은 경우에도 포털은 heartbeat의 `fail` 상태와 사유를 볼 수 있습니다.
- BR-62: 시작 순서는 아래와 같습니다(5.11절 "서비스 시작" 행).
  1. 에이전트가 토큰 파일을 읽습니다(BR-7).
  2. 에이전트가 보호 시작 경로를 띄웁니다. 시작 경로가 끝나기를 기다리지 않습니다(RPC-004 BR-11).
  3. 에이전트가 포털 연결을 배경에서 시작합니다. 포털 연결은 서비스 시작을 기다리게 하지 않습니다.

  PORTAL-002는 3단계 앞에 REST로 규칙을 미리 받는 단계를 넣습니다.
- BR-63: 포털 연결이 시작하지 못하거나 계속 실패해도 서비스는 "실행 중"을 유지하고 다른 시작 단계를 그대로 진행합니다.

### 3.10 시험 방법

- BR-64: unit 등급(`@unit`, `@feature`) 시험은 실제 네트워크와 실제 DPAPI를 쓰지 않습니다. 아래 가짜를 씁니다.
  - 메모리 모의 포털: 에이전트의 WebSocket 연결 창구를 흉내 냅니다. 핸드셰이크에 실린 헤더와 주소를 기록하고, 받은 메시지를 순서대로 기록하고, 테스트가 정한 메시지(조각 나눔 포함)를 에이전트에 넣고, 연결 거부(HTTP 코드)·시간 초과·끊김·보내기 지연을 흉내 냅니다.
  - 가짜 토큰 원천: 풀어낸 글자 또는 실패 종류와 오류 코드를 테스트가 정합니다.
  - 가짜 시계(`TimeProvider`), 테스트가 정한 난수, 가짜 사용률 원천, 가짜 IP 원천.
- BR-65: 루프백 모의 포털 시험은 integration 등급입니다. 실제 운영체제 소켓을 쓰기 때문입니다(HAR-002 BR-2·Q2, Q4). 개발 PC에서 `tools/run-integration-tests.ps1`로 돌리고, 설정 값 `portal.mockLoopback`이 `true`일 때만 돕니다. 실제 DPAPI 시험도 integration이고 `portal.dpapi`가 `true`일 때만 돕니다.
- BR-66: 실제 포털 시험은 integration(`portal.url`이 있을 때만, 토큰은 비밀 환경 변수 `PURPLEX_IT_SECRET_PORTAL_TOKEN`)과 `@manual`(테스트 DC)입니다.
- BR-67: 루프백 모의 포털은 `127.0.0.1`의 빈 포트에만 열고 시험이 끝나면 닫습니다. 관리자 권한이 필요하지 않아야 합니다.
- BR-68: `wss://` 핸드셰이크와 인증서 검증의 실제 동작은 `@manual`로 확인합니다. 인증서 검증 판단 자체(BR-13)는 테스트가 메모리에서 만든 인증서로 unit 시험합니다.
- BR-69: 에이전트가 보내는 메시지의 글자는 `contracts/portal-ws/`의 예시 파일과 바이트까지 같아야 합니다(4.2절). 포털 쪽 코드는 이 저장소에 없으므로 읽는 쪽 시험은 C#만 있습니다. 그래서 시나리오 태그는 `@contract`가 아니라 `@unit @csharp`입니다(Q3, RPC-002 `contracts/rpc-injection/`과 같은 방식).

## 4. 경계 계약

### 4.1 계약 목록

| 계약 | 쓰는 쪽 | 읽는 쪽 | 변경 |
| --- | --- | --- | --- |
| 포털 WebSocket 메시지(봉투, 메시지 종류, register·heartbeat·health·unregister 내용) | 에이전트 Core(`purplex-agent/src/Purplex.Agent.Core/`, 새 코드)와 Communication의 WebSocket 어댑터(`purplex-agent/src/Purplex.Agent.Communication/`, 새 코드) | 포털(이 저장소 밖). 예시 `contracts/portal-ws/`를 `Purplex.Agent.Core.Tests`가 읽음 | 새로 생김. 4.2절 |
| 포털이 보내는 메시지(봉투, `health` 요청) | 포털 | 에이전트 Core의 메시지 읽기·나누기 | 새로 생김. BR-30~BR-36 |
| 포털 토큰 파일 `<ProgramData>\.portal-token` | 설치 프로그램(Phase 8, `install/`) | 에이전트 Infrastructure(`purplex-agent/src/Purplex.Agent.Infrastructure/`, P/Invoke 선언은 `*NativeMethods.cs`) | 새로 생김. 4.5절 |
| 인증 헤더 `Authorization: Bearer <토큰>` | 에이전트 | 포털(WebSocket, REST) | 새로 생김. BR-9 |
| 설정 키 8개 | 운영자·설치 프로그램(`appsettings.override.json`) | 에이전트 Core 설정 읽기(`purplex-agent/src/Purplex.Agent.Core/Settings/`) | 새로 생김. BR-1 |
| 로그 L1~L21, 상태 사유 `Collector disconnected: WebSocket` | 에이전트 | 운영자, 포털(heartbeat의 `message`), 상태 응답(Phase 7) | 새로 생김. 4.4절 |
| integration 설정 값 `portal.mockLoopback`, `portal.dpapi`, `portal.url`, 비밀 `PURPLEX_IT_SECRET_PORTAL_TOKEN` | `tools/integration/integration-tests.example.json` | `purplex-agent/tests/Purplex.Agent.Integration.Tests/` | 새로 생김. 4.6절 |

- 공유 메모리, 이벤트 파이프 NDJSON, `purplex-rules.dll` C 함수, `injection` 출력은 바뀌지 않습니다.

### 4.2 `contracts/portal-ws/` 예시 파일

예시 파일은 에이전트가 포털로 보내는 메시지의 글자를 고정합니다. 파일 하나에 메시지 하나이고, UTF-8(BOM 없음), 줄 끝 LF, 끝에 줄바꿈 하나입니다. 읽는 쪽 시험은 끝 줄바꿈을 지운 뒤 바이트로 비교합니다(`contracts/README.md` 규칙).

예시의 입력 값은 모두 같습니다: `agentId` `DC01`, `agentIp` `10.0.70.5`, `startedAt` `2026-11-19T01:02:03Z`, 처리 수 `3`/`120`/`5400`/`86000`, 대기 수 `2`.

| 파일 | 내용 |
| --- | --- |
| `register.agent.json` | `{"messageType":"register","agentId":"DC01","agentIp":"10.0.70.5","payload":{"status":"running","startedAt":"2026-11-19T01:02:03Z"}}` |
| `heartbeat-running.agent.json` | `{"messageType":"heartbeat","agentId":"DC01","agentIp":"10.0.70.5","payload":{"status":"running","startedAt":"2026-11-19T01:02:03Z","message":"","eventsSecond":3,"eventsMinute":120,"eventsHour":5400,"acceptedPerDay":86000,"failedCountHour":0,"pendingQueueCount":2}}` |
| `heartbeat-fail.agent.json` | 위와 같고 `status`가 `fail`, `message`가 `Collector disconnected: WebSocket`, `failedCountHour`가 `7` |
| `heartbeat-fail-korean.agent.json` | `heartbeat-fail`과 같고 `message`만 `LDAP rules file invalid: 빈 규칙으로 시작했습니다; Collector disconnected: WebSocket`. 한글은 BR-27대로 `\uXXXX`로 적힘 |
| `heartbeat-off.agent.json` | `heartbeat-running`과 같고 `status`가 `off`, `message`가 `graceful shutdown` |
| `health.agent.json` | `{"messageType":"health","agentId":"DC01","agentIp":"10.0.70.5","payload":{"header":{"success":true,"message":""},"status":"running","message":"","eventsSecond":3,"eventsMinute":120,"eventsHour":5400,"acceptedPerDay":86000,"failedCountHour":0,"pendingQueueCount":2,"cpuUsage":1.25,"diskUsage":75,"memoryUsage":3.13,"startedAt":"2026-11-19T01:02:03Z"}}` |
| `unregister.agent.json` | `{"messageType":"unregister","agentId":"DC01","agentIp":"10.0.70.5","payload":{}}` |
| `health-request.portal.json` | `{"messageType":"health"}` (포털이 보내는 요청, data 없음) |
| `health-request-data.portal.json` | `{"messageType":"health","data":{}}` (포털이 보내는 요청, data 있음) |
| `message-types.tsv` | 줄마다 `<messageType>` 탭 `<먼저 보내는 쪽: agent 또는 portal>` 탭 `<맡는 스펙>`. BR-34 표의 14줄, 표 순서 |
| `legacy-types.txt` | 줄마다 이름 하나: `health_request`, `rule_config_pull`, `config_pull`, `config_request`, `log_download`, `event_failure` |

- `.agent.json`은 에이전트가 쓰는 쪽(Core 메시지 만들기)의 기대값이고, `.portal.json`은 에이전트가 읽는 쪽(Core 메시지 읽기)의 입력입니다.
- 상태 사유 글자는 지금 코드에 있는 사유(`LDAP rules file invalid: 빈 규칙으로 시작했습니다`)와 이 스펙의 사유를 썼습니다.
- `message-types.tsv`는 에이전트가 아는 종류 목록과 같아야 합니다. `legacy-types.txt`의 이름은 하나도 그 목록에 없어야 하고, 에이전트가 보내는 messageType에도 없어야 합니다.
- 이 파일을 바꾸는 것은 포털과의 계약 변경이므로 스펙 변경과 승인이 필요합니다. 필드를 더하는 것은 포털이 모르는 필드를 무시하므로 안전하고, 이름·순서·문구를 바꾸는 것은 위험합니다(FR-PORTAL-14).

### 4.3 설정 키

BR-1의 표가 계약입니다. 승인 뒤 `docs/operations.md` 설정 표와 PRD 5.9절 표를 같은 글자로 고칩니다(10절).

### 4.4 로그와 상태 사유 문구 (글자 그대로)

`<대기>`는 초를 소수 첫째 자리까지 적은 글자입니다(예: `0.5`, `60.0`). `<messageType>`은 BR-41로 다듬은 글자입니다. `<예외 형식>`은 예외 타입의 이름(예: `WebSocketException`)입니다.

| ID | 수준 | 문구 |
| --- | --- | --- |
| L1 | 정보 | `포털에 연결합니다: <연결 주소>` |
| L2 | 정보 | `포털에 연결했고 register를 보냈습니다 (에이전트 ID <agentId>, 에이전트 IP <agentIp>)` |
| L3 | 경고 | `포털에 연결하지 못했습니다: <원인> (연속 실패 <n>번, <대기>초 뒤 다시 시도)` |
| L4 | 경고 | `포털 연결이 끊겼습니다: <원인> (<대기>초 뒤 다시 연결)` |
| L5 | 경고 | `포털 토큰 파일이 없어 인증 헤더 없이 연결합니다: <경로>` |
| L6 | 오류 | `포털 토큰 파일을 쓸 수 없어 인증 헤더 없이 연결합니다: <경로> (<원인>)` |
| L7 | 정보 | `포털 토큰을 읽었습니다: <경로>` |
| L8 | 경고 | `알 수 없는 포털 메시지를 무시합니다: <messageType>` |
| L9 | 경고 | `포털 메시지를 읽지 못해 무시합니다: <원인>` |
| L10 | 경고 | `포털 메시지가 상한 10485760바이트를 넘어 연결을 닫습니다` |
| L11 | 경고 | `포털 인증서 검증을 끕니다(PortalInsecureSkipVerify=true). 운영 환경에서는 쓰지 마세요` |
| L12 | 경고 | `PortalTls(<true 또는 false>)와 포털 주소의 방식(<http 또는 https>)이 맞지 않아 주소의 방식을 따릅니다` |
| L13 | 경고 | `포털 주소가 http://라서 토큰과 메시지가 암호화되지 않습니다` |
| L14 | 경고 | `포털에 종료 상태를 보내지 못했습니다: <원인>` |
| L15 | 정보 | `포털에 종료 상태(off)를 보냈습니다` |
| L16 | 정보 | `포털에 unregister를 보냈습니다` |
| L17 | 경고 | `아직 처리하지 않는 포털 메시지를 무시합니다: <messageType>` |
| L18 | 디버그 | `포털 응답을 받았습니다: <messageType>` |
| L19 | 경고 | `포털 메시지를 처리하다 오류가 났습니다: <messageType>: <예외 형식>: <예외 메시지>` |
| L20 | 경고 | `<CPU 또는 디스크 또는 메모리> 사용률을 구하지 못해 0으로 보냅니다: <예외 형식>` |
| L21 | 경고 | `포털에 unregister를 보내지 못했습니다: <원인>` |

L4의 `<원인>`은 아래 중 하나입니다.

- `포털이 연결을 닫음 (코드 <Close 코드>)`
- `받기 오류: <예외 형식>: <예외 메시지>`
- `보내기 오류: <예외 형식>: <예외 메시지>`
- `보내기 시간 초과 (10000ms)`
- `메시지 상한 초과`

| 상태 사유 | 켜지는 경우 | 꺼지는 경우 |
| --- | --- | --- |
| `Collector disconnected: WebSocket` | 연결 시도 실패, 연결 끊김(BR-25) | 연결 성공 |

### 4.5 포털 토큰 파일 형식 — 승인 지점

| 항목 | 값 |
| --- | --- |
| 경로 | `C:\ProgramData\PurpleXAgent\.portal-token` |
| 내용 | DPAPI로 암호화한 바이트 전체(머리말 없음) |
| DPAPI 범위 | 컴퓨터 범위(`CRYPTPROTECT_LOCAL_MACHINE`) |
| 보조 엔트로피 | UTF-8 `Purplex.Agent.PortalToken.v1` |
| 풀어낸 내용 | 토큰 글자의 UTF-8. 쓰는 쪽은 앞뒤 공백을 지우고, 비었거나 공백·제어 문자가 있으면 쓰지 않음 |
| 파일 속성과 권한 | 숨김 파일. SYSTEM과 Administrators만 접근(쓰는 쪽인 설치 프로그램이 정함, FR-PORTAL-03) |

- 이 값들은 "포털 토큰 상수"입니다. 바꾸면 설치·업그레이드 경로에 영향을 주므로 결정 지점입니다(`docs/harness-guide.md` 13.4절).
- 원본 제품의 엔트로피 글자는 옛 제품 이름을 담고 있어 쓰지 않습니다. 그래서 원본 제품이 만든 토큰 파일은 이 에이전트가 풀 수 없습니다. 새 설치 프로그램이 파일을 새로 씁니다.

### 4.6 integration 설정 값

| 값 이름 | 예시 파일의 값 | 뜻 |
| --- | --- | --- |
| `portal.mockLoopback` | `"true"` | `true`이면 루프백 모의 포털 시험(S-67~S-70)을 돌립니다. 관리자 권한과 외부 서버가 필요 없습니다 |
| `portal.dpapi` | `"true"` | `true`이면 실제 DPAPI 시험(S-12, S-13)을 돌립니다 |
| `portal.url` | `""`(비어 있음) | 실제 포털 주소. 비어 있으면 S-71을 건너뜁니다 |
| 비밀 `PURPLEX_IT_SECRET_PORTAL_TOKEN` | 파일에 넣지 않음 | 실제 포털 토큰. 환경 변수로만 줍니다(HAR-002) |

## 5. 비기능·안전

- **안전 방향**: 이 스펙이 정하는 안전 방향은 아래와 같습니다. 모두 8절의 "사람 확인 권장" 대상입니다.
  - 토큰이 없거나 풀지 못해도 에이전트는 멈추지 않고 헤더 없이 연결을 시도합니다(BR-7). 보호는 계속되고, 포털은 401로 거부합니다.
  - `PortalInsecureSkipVerify=true`면 어떤 인증서든 받습니다(BR-13). 기본값은 `false`이고 켜면 경고합니다. 켜진 채로 운영하면 중간에서 가로채는 사람이 토큰을 얻을 수 있습니다.
  - 사설 CA를 지정해도 이름이 다른 인증서는 거부합니다(BR-13). 원본 제품보다 엄격하므로, 포털 인증서의 이름과 `ServerPortalUrl`의 호스트가 다르면 원본에서는 되던 연결이 실패합니다.
  - `http://` 주소는 막지 않고 경고만 합니다(BR-12).
  - `PortalTls`와 주소 방식이 어긋나도 에이전트를 멈추지 않고 주소를 따릅니다(BR-12). 포털 설정 하나 때문에 LDAP·RPC 보호가 꺼지지 않게 하려는 것입니다.
  - 포털 장애는 보호에 영향을 주지 않습니다(BR-26, BR-63).
  - 멈출 때 종료 상태를 보내느라 서비스 멈춤이 최대 7초 남짓 늘어납니다(BR-56).
- **비밀**: 토큰 값은 BR-10의 어느 곳에도 들어가지 않습니다. 설정 검증이 주소의 사용자 정보를 막으므로(BR-1) 연결 주소(L1)에도 비밀이 없습니다. 예외 메시지를 로그에 넣는 곳(L3, L4, L19)은 토큰을 다루지 않는 코드에서 난 예외만 받습니다. S-10이 실제 흐름에서 이것을 확인합니다.
- **남는 위험(소리 없는 끊김)**: 네트워크가 응답 없이 패킷만 사라지면 .NET 8의 WebSocket은 바로 알지 못합니다. 보내기 10초 제한(BR-38)도 운영체제 송신 버퍼가 비어 있으면 곧바로 실패하지 않을 수 있습니다. 그동안 heartbeat는 "보냈다"고 기록되지만 포털에는 가지 않습니다. 포털은 heartbeat가 오지 않는 것으로 알아챕니다. PRD Q-1(Collector 쪽 같은 문제)과 함께 다룹니다.
- **성능**: 숫자 세기는 1초마다 누적 수를 두 번 읽고, 1초 칸 3,600개와 정시 칸 24개(두 종류)만 둡니다. 이벤트 처리 경로에는 아무것도 더하지 않습니다.
- **동시성**: 시나리오로 확인하는 동시성은 "heartbeat와 응답을 같은 순간에 보내도 프레임이 섞이지 않음"(BR-38, S-44) 하나입니다. 받은 메시지는 하나씩 처리합니다(BR-40).
- **구조 제한**: 새 코드는 R1~R3(300줄, 파라미터 3개, 주석 70%), A1~A12를 지킵니다. P/Invoke 선언은 `*NativeMethods.cs`에만 두고 핸들은 `SafeHandle`로 감쌉니다. 새 NuGet과 새 C# 프로젝트는 없습니다(Q6). 원본에서 가져온 코드도 같습니다(7.1절).

## 6. 수락 기준

- AC-1: 설정 키 8개의 기본값이 BR-1 표와 같고, 잘못된 값은 정해진 오류 문구로 시작을 막으며, 토큰을 설정 파일에 넣어도 값이 로그에 남지 않습니다 → S-01, S-02, S-03, S-04
- AC-2: 토큰 파일이 정상·없음·읽기 실패·복호화 실패·형식 오류일 때 BR-7 표대로 헤더를 붙이거나 빼고 정해진 로그를 한 번 남기며, 실제 DPAPI로 만든 파일을 풀 수 있습니다 → S-05, S-06, S-07, S-08, S-12, S-13
- AC-3: 토큰 값은 로그, 예외, 상태 사유, 보낸 메시지 어디에도 없고, 토큰을 글자로 바꾸면 `(숨김)`입니다 → S-10, S-11
- AC-4: 포털이 401로 거부하면 연결 실패로 다루고 원인 `HTTP 401 (포털 토큰을 확인하세요)`를 남깁니다 → S-09, S-68
- AC-5: 연결 주소가 BR-12대로 만들어지고, `PortalTls` 불일치와 `http://`는 경고만 합니다 → S-14, S-15, S-18
- AC-6: 인증서 검증이 BR-13의 세 갈래대로이고, 사설 CA여도 이름이 다르면 거부하며, CA 파일을 읽지 못하면 그 시도가 실패합니다 → S-16, S-17, S-19, S-75
- AC-7: 재연결 대기가 `b × (0.5 + r)`이고, 실패하면 두 배(상한까지), 성공하면 시작값으로 돌아갑니다 → S-20, S-21, S-22, S-23, S-74
- AC-8: 첫 연결은 기다림 없이 시도하고, 연결되면 `register`가 첫 메시지이며, 끊기면 대기 뒤 다시 연결해 다시 `register`를 보냅니다 → S-24, S-25, S-28, S-67, S-69
- AC-9: 핸드셰이크 30초, 보내기 10초 제한이 지켜지고, 기다리는 중 서비스가 멈추면 더 시도하지 않습니다 → S-26, S-29, S-30
- AC-10: 연결이 실패하거나 끊기면 상태 사유 `Collector disconnected: WebSocket`이 켜지고 연결되면 꺼집니다 → S-27
- AC-11: 에이전트가 보내는 `register`·`heartbeat`·`health`·`unregister`의 글자가 `contracts/portal-ws/` 예시와 바이트까지 같고, 포털 메시지에 `data`가 없으면 객체 전체를 내용으로 읽습니다 → S-31, S-32, S-45, S-46, S-47, S-48, S-63, S-76
- AC-12: 메시지 종류는 14개이고 각 종류를 BR-34 표대로 다루며, PORTAL-002·003 몫은 처리가 붙기 전까지 L17만 남깁니다 → S-33, S-34, S-39, S-40
- AC-13: 모르는 메시지, 옛 이름, 읽지 못하는 메시지는 경고만 남기고 연결을 유지하며, 로그의 messageType은 다듬고, 10MB를 넘는 메시지는 연결을 닫고 다시 연결합니다 → S-35, S-36, S-37, S-38, S-42, S-43, S-70
- AC-14: `event_failure`와 `droppedCount`를 보내지 않고 유실은 `failedCountHour`로만 보고합니다 → S-41, S-45
- AC-15: 메시지는 한 번에 하나씩 보내져 프레임이 섞이지 않습니다 → S-44
- AC-16: heartbeat는 `HeartbeatIntervalSec`마다 연결돼 있을 때만 나가고, `status`·`message`·`startedAt`이 BR-43·BR-47대로입니다 → S-49, S-50, S-77
- AC-17: `health` 요청에 같은 이름으로 한 번 응답하고, CPU·디스크·메모리 사용률이 BR-48대로이며, 못 구하면 0과 경고입니다 → S-51, S-52, S-53, S-71
- AC-18: 다섯 숫자와 `pendingQueueCount`가 BR-50~BR-54대로 셉니다 → S-54, S-55, S-56, S-57, S-58
- AC-19: 서비스가 멈출 때 보호 경로보다 먼저 종료 heartbeat(또는 제거 중이면 `unregister`)와 Close를 보내고, 연결이 없거나 늦으면 기다리지 않습니다 → S-59, S-60, S-61, S-62, S-73
- AC-20: 포털 연결은 서비스 모드에서만, 안전 잠금 결과와 관계없이 동작하고, 포털 실패가 보호 시작을 막지 않습니다 → S-64, S-65, S-66
- AC-21: 테스트 DC에서 실제 포털이 이 에이전트를 `running`으로 보여 주고 `health`에 응답합니다 → S-72

## 7. 영향 경계와 담당

| 경계 | 담당 | 테스트 프로젝트 |
| --- | --- | --- |
| Core: 설정 키 검증(3.1절), 토큰 글자 검사와 `(숨김)`(BR-8·BR-10), 연결 주소(BR-12), 인증서 검증 판단(BR-13), 재연결 대기 계산(BR-21), 봉투 만들기·읽기(BR-27~BR-30), 프레임 조각 모으기와 상한(BR-33), 메시지 나누기 표(BR-34~BR-36), register·heartbeat·health·unregister 내용(3.6절), 사용률 계산식(BR-48), 숫자 세기(3.7절), 로그 문구(4.4절) | core-engineer | `Purplex.Agent.Core.Tests`(`@unit`, `contracts/portal-ws/` 읽기) |
| Communication: WebSocket 어댑터(`ClientWebSocket`로 핸드셰이크·헤더·보내기·받기·Close, 인증서 검증 판단 연결, 시간 제한) | adapter-engineer | `Purplex.Agent.Integration.Tests`(루프백 모의 포털, S-67~S-71) |
| Infrastructure: 토큰 파일 읽기(`crypt32.dll` P/Invoke), CPU·디스크·메모리 원천, 로컬 IPv4 원천 | adapter-engineer | `Purplex.Agent.Integration.Tests`(S-12, S-13), 원천의 계산식은 Core에서 unit |
| Service: 조립(DI 등록), 서비스 모드 조건(BR-60·BR-61), 시작 순서(BR-62), 연결 관리 작업(연결·재연결·heartbeat 차례·1초 읽기), 멈춤 순서(BR-55~BR-57), 상태 사유 자리 | adapter-engineer | `Purplex.Agent.Service.Tests`의 `Features/`(`@feature`, 메모리 모의 포털) |
| 의존 방향, P/Invoke 위치, 가변 콜백 속성 금지(A8), 협력자 묶음 금지(A11) | adapter-engineer | `Purplex.Agent.Architecture.Tests` |
| 계약 예시 `contracts/portal-ws/`(새 폴더, 4.2절) | test-engineer | `Purplex.Agent.Core.Tests` |
| 실제 포털·테스트 DC 시험 | 사람 | `docs/e2e-test-scenario.md`(S-72~S-75) |
| 네이티브 모듈 | 없음 | 바뀌지 않음 |

- 상태 사유 자리 `Collector disconnected: WebSocket`은 지금의 상태 사유 모음에 새 자리로 더합니다. 자리 순서는 BR-25입니다.
- 지금 호스트 조립은 두 안전 잠금이 모두 거절하면 서비스 모드 부품을 하나도 등록하지 않습니다. BR-61을 지키려면 포털 부품은 잠금 판정과 따로 서비스 모드 조건만 보고 등록해야 합니다. 등록 위치는 멈춤 순서(BR-55)를 지키는 자리여야 합니다. 호스트는 등록의 반대 순서로 멈추므로, 포털 서비스는 보호 서비스들보다 뒤에 등록합니다.
- `tools/gates/AffectedTargets.ps1`의 계약 표에 `portal-ws`가 없으면, 게이트는 이 폴더가 바뀔 때 네이티브 테스트를 모두 돌립니다. 승인 뒤 `'portal-ws' = @()`(C# `Purplex.Agent.Core.Tests`만)를 하네스 변경으로 더합니다(10절).

### 7.1 원본 소스 가져오기 (clean-room 예외, 사용자 허용 2026-11-19)

사용자가 포털 통신에 한해 "PRD가 원본과 같은 부분은 원본 소스를 가져와 써도 된다"고 허용했습니다. 포털과 통신 규약이 똑같아야 하기 때문입니다. 아래 표는 가져와도 되는 부분과 새로 만들어야 하는 부분을 나눕니다. 원본 경로는 `C:\workspace\ldapfw-agent\`입니다.

**가져와 써도 되는 부분** (PRD와 원본 동작이 같은 곳)

| 원본 위치 | 가져올 동작 | 이 스펙과 다른 점 |
| --- | --- | --- |
| `agent/src/LdapFwAgent.Communication/WebSocket/WebSocketControlClient.cs`의 연결 시작 부분 | 주소 바꾸기, 인증 헤더 싣기, 연결 뒤 `register` | 핸드셰이크 30초 제한(BR-17), `startedAt`은 서비스 시작 시각(BR-43) |
| 같은 파일의 보내기 부분 | 봉투 키 순서, 쓰기 잠금으로 하나씩 보내기 | 보내기 10초 제한(BR-38), null 필드 없음 |
| 같은 파일의 받기 루프 | 조각 모으기, 10MB 상한과 1009 Close, Close 프레임 처리, 처리 예외 뒤 루프 유지 | 조각 모으기·상한은 Core로 옮김 |
| 같은 파일의 메시지 나누기 | `messageType`과 `data` 읽기, 같은 이름 응답, `register`·`unregister` 응답 확인 | `type` 키와 옛 이름(`health_request`, `log_download`)을 받지 않음(BR-30·BR-36). 나누기 표 14개(BR-34) |
| 같은 파일의 heartbeat·health 내용 | 필드 이름과 순서, `fail`·`off`에서만 `message` | `droppedCount` 뺌(BR-45), 사용률 반올림(BR-48) |
| 같은 파일의 TLS 설정 부분 | 검증 세 갈래 | 이름 불일치 거부(BR-13), 클라이언트 인증서 부분 뺌(BR-15) |
| 같은 파일의 멈춤 부분과 `agent/src/LdapFwAgent.Service/AgentWorker.cs`의 종료 부분 | `unregister`와 종료 heartbeat 나누기, Close 순서, `graceful shutdown` 글자 | 시간 제한 5,000ms·2,000ms(BR-56), 멈춤 순서(BR-55) |
| `agent/src/LdapFwAgent.Communication/ReconnectBackoffPolicy.cs` | 기준 대기 두 배·상한·성공 때 되돌림·`b × (0.5 + r)` | 같음 |
| `agent/src/LdapFwAgent.Core/Models/PortalAuthorization.cs` | `Bearer` 헤더 글자 | 토큰 형식 검사(BR-8) |

**새로 만들 부분** (PRD가 원본과 다르거나 원본에 없는 곳)

- 토큰 읽기 전체(BR-5~BR-8, 4.5절): 원본 `PortalTokenStore`·`PortalTokenProvider`는 쓰지 않습니다. 엔트로피 글자에 옛 제품 이름이 있고, NuGet 패키지 대신 P/Invoke로 읽으며, 결과별 로그가 다릅니다.
- 연결 관리(BR-17~BR-26): 원본 `ConnectionManager`는 Collector gRPC와 포털을 함께 고정 10초로 다시 연결합니다. 이 스펙은 포털만 따로, 지터 정책으로 다시 연결합니다.
- 숫자 세기(3.7절), `status`·`message`를 상태 사유에서 만들기(BR-47), `agentIp` 구하기(BR-29), 상태 사유 `Collector disconnected: WebSocket`의 켜고 끄기(BR-25).
- 메시지 종류 표와 PORTAL-002·003 자리(BR-34·BR-35), `event_failure` 없음(BR-37).
- 설정 키 검증(BR-1), 서비스 모드 조건과 시작·멈춤 순서(3.8절·3.9절).

**가져온 코드도 지킬 것**

- 금지어를 모두 바꿉니다: `tools/cleanroom/legacy-identifiers.txt`의 이름(`firewall`, `fw`, `LdapFw…` 등). 게이트 `cleanroom`이 잡습니다.
- 원본의 타입·멤버 이름도 새 이름으로 바꿉니다. 예: `WebSocketControlClient`, `ITcpConfigClient`, `OnTcpDisconnected`, `HealthInfoProvider`, `ConnectionManager`, `ReconnectBackoffPolicy`, `PortalTokenProvider`, `PortalTokenStore`, `PortalAuthorization`, `LocalIpResolver`, `HealthInfo`, `SendJsonAsync`, `DispatchAsync`(Q22).
- 통신 규약의 글자는 바꾸지 않습니다: messageType 값, JSON 필드 이름, `graceful shutdown`, `Bearer`, Close 설명 `shutdown`. 이것은 식별자가 아니라 포털과의 계약입니다.
- 파일 300줄 이하(R1), 파라미터 3개 이하(R2), 주석은 "왜"만(R3). 원본 파일은 1,800줄 남짓이고 C# 문법 설명 주석이 많으므로, 책임별로 나누고 설명 주석은 지웁니다.
- 아키텍처 테스트 A1~A12를 지킵니다. 특히 원본의 `Action<>`·`Func<>` 설정 속성(`OnTcpDisconnected`, `HealthInfoProvider`)은 A8 위반이므로 `event`나 생성자 주입 포트로 바꿉니다. 협력자 묶음 객체(A11)도 쓰지 않습니다.
- 로그는 구조화 템플릿만 씁니다(문자열 보간 금지, CA2254). 빈 `catch { }`를 쓰지 않습니다.
- 구현하는 사람은 가져온 원본 파일과 범위를 이 스펙의 변경 이력에 파일 단위로 적습니다. 최종 보고의 "사람 확인 권장"에 올립니다.

## 8. 승인 지점

`docs/harness-guide.md` 13.4절 기준입니다.

1. **스펙 승인**: 상태를 `approved`로 바꾸기 전에는 테스트도 구현도 시작하지 않습니다. 사용자 위임에 따라 메인 세션이 9절의 질문을 권장안으로 정하고 변경 이력에 남깁니다.
2. **하네스 변경(해결됨, 2026-11-19)**: 스펙 ID `PORTAL-001`이 게이트 `spec-trace`의 ID 형식에 맞지 않아, 형식의 글자 부분을 2~6자로 넓혔습니다(Q2 권장안, 변경 이력 참고).
3. **안전 방향 — 사람 확인 권장**: 5절 "안전 방향"의 항목 전부입니다. 특히 토큰 없이 계속 시작(BR-7), 인증서 검증 끄기 허용(BR-13), 사설 CA의 이름 불일치 거부(BR-13, 원본과 다름), `PortalTls` 불일치를 경고로만 다룸(BR-12), 종료 heartbeat를 보호 멈춤보다 먼저 보냄(BR-55)입니다.
4. **경계 계약 신설**: 포털 WebSocket 메시지와 `contracts/portal-ws/`(4.2절), 토큰 파일 형식(4.5절, 포털 토큰 상수), 설정 키 8개(BR-1), 로그와 상태 사유(4.4절), integration 설정 값(4.6절).
5. **clean-room 예외**: 원본 소스 가져오기(7.1절). 가져온 파일과 범위를 변경 이력에 남기고 "사람 확인 권장"에 올립니다. 원본 타입 이름을 금지어 목록에 더하는 것(Q22)은 clean-room 목록 변경이라 결정 지점입니다.
6. **새 의존성**: 새 NuGet과 새 C# 프로젝트는 없습니다(Q6). P/Invoke 대상 `crypt32.dll`이 새로 쓰입니다.
7. **멈추는 관문**: 실제 포털·테스트 DC 시험(S-72~S-75)은 사람이 합니다. 개발 PC에서 서비스를 띄우지 않습니다. `git commit`·`push`·PR은 사용자가 요청할 때만 합니다.

## 9. 확인 필요 질문

각 질문에 권장안을 적었습니다. 위의 BR은 권장안으로 썼습니다.

- **Q1. 메시지 종류는 15개인가요, 14개인가요?** D-46과 기획 입력은 "15개"라고 하지만 나열된 이름은 14개입니다(`register`, `unregister`, `heartbeat`, `health`, `log_level_change`, `ldap_config_push`, `ldap_config_pull`, `rpc_config_push`, `rpc_config_pull`, `log_runtime`, `log_runtime_appended`, `log_runtime_stop`, `log_file_list`, `log_file_download`). 권장: 14개로 보고 PRD 문구를 고칩니다(BR-34). 빠진 이름이 있다면 포털 팀에 확인해 `message-types.tsv`에 더합니다. 대안: 15번째 이름을 확인할 때까지 구현을 미룹니다.
- **Q2. 스펙 ID `PORTAL`이 게이트 형식에 맞지 않습니다(막는 문제).** `tools/check-spec-trace.ps1`의 스펙 ID 형식과 `tools/integration/IntegrationCore.ps1`의 `-Scenario` 형식은 접두어를 2~5글자로 봅니다. `PORTAL`은 6글자라 제목·시나리오 ID를 읽지 못해 `spec-trace`가 실패합니다. `docs/specs/README.md`의 접두어 목록에도 `PORTAL`이 없습니다. 권장: 하네스 변경으로 두 정규식을 `[A-Z]{2,6}`으로 넓히고, `tools/tests/Test-CheckSpecTrace.ps1`에 6글자 인식 사례를 더하고, README 접두어 목록에 `PORTAL`(포털 통신)을 더합니다. PORTAL-002·003도 같은 이름을 쓰므로 한 번에 해결됩니다. 대안: 접두어를 5글자 이하(예: `PTL`)로 바꿉니다. 하네스는 그대로지만 세 스펙의 이름과 서로의 참조를 모두 바꿔야 합니다.
- **Q3. 포털 계약 시험의 태그를 무엇으로 할까요?** 게이트 `spec-trace`는 `@contract`에 C#과 네이티브 시험을 모두 요구합니다. 포털 쪽 코드는 이 저장소에 없습니다. 권장: `contracts/portal-ws/` 예시를 C# 시험이 바이트로 비교하고 태그는 `@unit @csharp`로 둡니다(BR-69). RPC-002의 `contracts/rpc-injection/`과 같은 방식입니다. `AffectedTargets.ps1`에 `'portal-ws' = @()`를 더합니다. 대안: `spec-trace`에 "저장소 밖 시스템과의 계약" 수준을 새로 둡니다. 하네스 규칙을 바꾸는 결정 지점이고 얻는 것이 적습니다.
- **Q4. 모의 포털 시험은 어느 등급인가요?** 기획 입력은 "모의 포털(로컬 WebSocket·HTTP)로 개발 PC unit/feature 테스트"라고 합니다. 그러나 HAR-002는 실제 운영체제 자원(Named Pipe 등)을 쓰는 시험을 integration으로 정했고(BR-2, Q2), 루프백 소켓도 같습니다. 권장: unit·feature 시험은 메모리 모의 포털로 하고(BR-64), 실제 소켓을 여는 루프백 모의 포털은 integration으로 개발 PC에서 스크립트로 돌립니다(BR-65). 루프백 시험은 외부 서버 없이 돌므로 예시 설정 값을 `"true"`로 둡니다. 대안: 루프백 모의 포털을 unit에 둡니다. HAR-002 기준을 바꿔야 하고, 포트 충돌이나 보안 프로그램 때문에 빌드가 흔들릴 수 있습니다.
- **Q5. heartbeat에 `droppedCount`를 넣을까요?** 원본은 보냈지만 PRD 필드에는 없습니다. 권장: 사용자 확인 전까지 넣지 않습니다(BR-45). 포털이 쓴다고 확인되면 필드를 더하는 것은 안전합니다(FR-PORTAL-14). 대안: 원본처럼 넣습니다.
- **Q6. DPAPI를 무엇으로 부를까요?** 권장: `crypt32.dll`의 `CryptUnprotectData`를 P/Invoke로 부릅니다(BR-6). 새 NuGet이 없고, RPC-005가 WFP를 P/Invoke로 부른 것과 같은 방식입니다. 대안: NuGet `System.Security.Cryptography.ProtectedData`를 더합니다. 코드는 짧지만 새 의존성 결정 지점이 생깁니다.
- **Q7. 토큰 파일 형식(엔트로피 글자)을 이렇게 정해도 될까요?** 권장: 컴퓨터 범위 DPAPI, 엔트로피 `Purplex.Agent.PortalToken.v1`(4.5절). 원본 엔트로피는 옛 제품 이름이라 쓸 수 없습니다. 설치 프로그램(Phase 8)이 같은 값을 씁니다. 대안: 엔트로피 없이 암호화합니다. 다른 DPAPI 데이터와 섞일 위험이 생깁니다.
- **Q8. `PortalTls`와 주소 방식이 어긋나면 어떻게 할까요?** 권장: 경고 L12를 한 번 남기고 주소 방식을 따릅니다(BR-12). 설정 오류로 다루면 에이전트 전체가 시작하지 않아 LDAP·RPC 보호도 꺼집니다. 대안: 설정 오류(종료 코드 1)로 다룹니다. 잘못된 설치를 빨리 드러내지만 보호가 멈춥니다.
- **Q9. 사설 CA를 지정했을 때 인증서 이름이 다르면 받을까요?** 원본은 받았습니다. 권장: 거부합니다(BR-13). 같은 사설 CA가 서명한 다른 서버가 포털 행세를 하면 토큰이 새기 때문입니다. 대안: 원본처럼 받습니다. IP 주소로 연결하는 현장에서 설정이 쉽지만 보안이 약합니다.
- **Q10. `PortalInsecureSkipVerify`의 기본값은 무엇인가요?** PRD 표는 "없음"입니다. 권장: `false`(BR-1). 원본은 공용 키로 넘어갔지만 이 제품에는 그 키가 없습니다.
- **Q11. `startedAt`은 무엇의 시각인가요?** 원본의 `register`는 연결한 시각을, heartbeat·health는 서비스 시작 시각을 보냈습니다. 권장: 셋 모두 서비스 시작 시각으로 통일합니다(BR-43). 포털 화면에서 "시작 시각"이 재연결마다 바뀌지 않게 하려는 것입니다. 대안: 원본처럼 `register`만 연결 시각을 씁니다.
- **Q12. `agentIp`를 어떻게 구할까요?** 원본은 `8.8.8.8`로 가는 경로의 로컬 주소를 썼습니다. 인터넷 경로가 없는 DC에서는 `0.0.0.0`이 됩니다. 권장: 포털 호스트로 가는 경로의 로컬 IPv4, 실패하면 `0.0.0.0`(BR-29). 대안: 원본과 같게 `8.8.8.8`을 씁니다.
- **Q13. `failedCountHour`에 무엇을 넣을까요?** 결정: 에이전트의 이벤트 유실과 DLL의 `EventsLost + OtherLost` 증가분을 더합니다. 진단 로그 유실은 제외합니다. 완료된 10초 칸 360개의 합으로 보고합니다(2026-12-18 사용자 승인, PORTAL-005).
- **Q14. 언제 포털에 연결할까요?** 권장: 서비스 모드면 안전 잠금 결과와 관계없이 연결합니다(BR-60·BR-61). 보호가 시작하지 못한 DC도 포털에서 `fail`로 보여야 하기 때문입니다. 대안: 두 잠금 중 하나라도 통과할 때만 연결합니다.
- **Q15. `unregister`는 언제 보낼까요?** 권장: 이 스펙은 "제거 중" 입력과 보내기까지 만들고, 입력을 알아내는 방법은 Phase 8이 정합니다(BR-58). 그 전에는 늘 종료 heartbeat를 보냅니다. 대안: 지금 제거 표시 파일의 이름과 위치를 정합니다. 설치 설계 없이 정하면 Phase 8에서 다시 바뀔 수 있습니다. (INS-003에서 출처를 `uninstall-pending.flag`로 정함, INS-003 BR-7)
- **Q16. 종료 heartbeat를 보호 멈춤보다 먼저 보낼까요?** 권장: 먼저 보냅니다(BR-55). 보호 경로 멈춤이 10초 넘게 걸리면 호스트 종료 시간이 모자라 종료 상태가 사라질 수 있습니다. 보호는 그 몇 초 동안 계속 동작합니다. 대안: 보호를 멈춘 뒤 보냅니다. 상태가 더 정확하지만 놓칠 수 있습니다.
- **Q17. 시간 제한 값(핸드셰이크 30초, 보내기 10초, 종료 heartbeat 5,000ms, Close 2,000ms)과 메시지 상한 10MB가 맞을까요?** 권장: 그대로 둡니다. 메시지 상한은 원본과 같고, 나머지는 원본에 없던 값이라 서비스 멈춤과 재연결이 끝없이 걸리지 않게 새로 정했습니다. 대안: 원본처럼 제한을 두지 않습니다.
- **Q18. 포털 메시지의 `type` 키와 대소문자를 받아 줄까요?** 원본은 `messageType`이 없으면 `type`을 봤습니다. 권장: 받지 않습니다(BR-30). PRD는 `messageType`만 정했고 포털이 아직 개발 중입니다. 대안: 원본처럼 `type`도 봅니다.
- **Q19. 사용률을 구하지 못하면 무엇을 보낼까요?** 권장: `0`과 경고 L20(BR-48). 포털 화면이 음수를 보여 주지 않게 합니다. 대안: `-1`로 "모름"을 알립니다. 포털이 이 값을 알아야 합니다.
- **Q20. 종료 heartbeat의 `message` 글자는 무엇인가요?** 권장: 원본과 같은 `graceful shutdown`(BR-47). 포털 화면이 이 글자를 보여 줄 수 있어 바꾸지 않습니다.
- **Q21. `HealthCheckIntervalSec`·`RestHeartbeatIntervalSec`을 지금 더할까요?** 권장: 더하지 않습니다(BR-3). 앞의 것은 Phase 7이 쓰고, `RestHeartbeatIntervalSec`(기본 5)은 PRD 어디에도 쓰임이 없습니다. 쓰임을 확인하면 그 단계에서 더합니다.
- **Q22. 원본 타입 이름을 금지어 목록에 더할까요?** 권장: 7.1절의 원본 타입·멤버 이름을 `tools/cleanroom/legacy-identifiers.txt`에 더합니다. 원본을 가져다 쓰는 동안 이름이 그대로 남는 실수를 게이트가 잡게 하려는 것입니다. clean-room 목록 변경이라 결정 지점입니다. 대안: 목록은 그대로 두고 리뷰로만 봅니다.
- **Q23. "연결 성공"을 무엇으로 볼까요?** PRD는 "연결에 성공하면 기준 대기를 1초로 되돌린다"입니다. 포털이 핸드셰이크를 받은 뒤 바로 닫기를 되풀이하면 에이전트는 약 1초마다 다시 연결합니다. 권장: PRD대로 핸드셰이크 성공(101)을 성공으로 봅니다(BR-17). 대안: 연결이 일정 시간(예: 30초) 유지되어야 성공으로 봅니다. 포털 부하는 줄지만 PRD와 다릅니다.

## 10. 승인 뒤 함께 고칠 기준 문서 (PRD 반영 필요 목록)

이 스펙은 아래 문서를 고치지 않았습니다. 승인 뒤 메인 세션이 같은 변경에서 고치도록 맡깁니다.

| 문서·위치 | 지금 | 바꿀 내용 | 근거 |
| --- | --- | --- | --- |
| PRD D-46 | "messageType 15개" | 14개(Q1의 결정대로) | BR-34 |
| PRD FR-PORTAL-04 | 끝이 `(D-46)..` | 마침표 하나. 받은 `register`·`unregister`·`heartbeat`는 응답 확인으로 봄, `log_runtime_appended`를 받으면 모르는 메시지 | BR-34, BR-36 |
| PRD FR-PORTAL-01 | 성공의 뜻과 시간 제한 없음 | 연결 성공은 핸드셰이크 101, 핸드셰이크 30초·보내기 10초 제한, 메시지 상한 10MB와 1009 Close, 끊김 판단 | BR-17, BR-19, BR-33, BR-38 |
| PRD FR-PORTAL-02 | `type` 키 언급 없음 | `messageType`만 대소문자 그대로 비교, JSON 표기(BR-27) | BR-27, BR-30 |
| PRD FR-PORTAL-03 | 파일이 없을 때만 적음 | 읽기 실패·복호화 실패·형식 오류도 경고(오류) 후 헤더 없이 계속, DPAPI 컴퓨터 범위와 엔트로피, 서비스 모드에서만 읽음 | BR-5~BR-8, BR-60 |
| PRD FR-PORTAL-05 | 필드 목록만 | 필드 순서, `startedAt`은 서비스 시작 시각(register 포함), `off`의 `message`는 `graceful shutdown`, 다섯 숫자의 창과 유실 원천, `droppedCount` 없음, 연결되지 않으면 건너뜀 | BR-43~BR-45, BR-47, BR-50~BR-53 |
| PRD FR-PORTAL-06 | 필드 목록만 | 필드 순서, CPU·디스크·메모리 계산식과 반올림, 못 구하면 0 | BR-46, BR-48 |
| PRD FR-PIPE-11 | "정해진 시간 안에 포털에 종료 상태" | 종료 heartbeat 5,000ms, Close 2,000ms, 연결이 없으면 보내지 않음 | BR-56, BR-57 |
| PRD 5.9절 설정 표 | `PortalInsecureSkipVerify` 기본값 "없음", 허용 범위 없음, `HealthCheckIntervalSec`·`RestHeartbeatIntervalSec`이 함께 적힘 | BR-1 표의 기본값·허용, `PortalTls`는 주소 방식과 어긋나면 경고, 두 키는 각 단계에서 더한다고 적음 | BR-1, BR-3, BR-12 |
| PRD 5.11절 "서비스 시작" 행 | "토큰 읽기 → … → 포털 WebSocket `register`" | 서비스 모드에서만, 보호 시작 경로를 띄운 뒤 배경에서 연결 | BR-60~BR-62 |
| PRD 5.11절 "서비스 재시작 … 전 종료" 행 | "종료 상태 하트비트를 보내고(Phase 5)" | 보호 경로보다 먼저 종료 heartbeat와 Close, 시간 제한 | BR-55, BR-56 |
| PRD 5.11절 "제품 제거" 행 | "… → `unregister`" | 에이전트는 "제거 중" 입력이 참일 때 종료 heartbeat 대신 `unregister`를 보냄. 입력의 출처는 Phase 8 | BR-58 |
| PRD FR-HEALTH-02 | `Collector disconnected: WebSocket` | 포털 WebSocket 연결이 실패하거나 끊긴 동안 켜지는 사유라고 풀어 적음(글자는 그대로) | BR-25 |
| PRD 7장 계약 표 | 포털 WebSocket 행에 예시 파일 없음 | `contracts/portal-ws/`(PORTAL-001 4.2절), 토큰 파일 형식 행 | 4.1절, 4.5절 |
| PRD Q 목록 | 없음 | Q1(15개?)·Q5(`droppedCount`)를 포털 팀 확인 항목으로 | Q1, Q5 |
| `AGENTS.md` 계약 표 | 포털 행 없음 | "포털 WebSocket │ 에이전트 ↔ 포털(예시 `contracts/portal-ws/`, PORTAL-001 4.2절)", "포털 토큰 파일 │ 설치 프로그램 → 에이전트(PORTAL-001 4.5절)" | 4.1절 |
| `contracts/README.md` | `portal-ws/` 없음 | 행 추가: 쓰는 쪽 `Purplex.Agent.Core.Tests`, 읽는 쪽 포털(저장소 밖) | 4.2절 |
| `.claude/skills/cross-boundary-contracts/` | 포털 계약 없음 | 포털 WebSocket·토큰 파일 행 | 4.1절 |
| `tools/gates/AffectedTargets.ps1`(하네스) | `portal-ws` 없음 | `'portal-ws' = @()`, `tools/tests/Test-RunGates.ps1` 사례 | 7절, Q3 |
| `tools/check-spec-trace.ps1`, `tools/integration/IntegrationCore.ps1`(하네스) | 접두어 2~5글자 | 2~6글자, `Test-CheckSpecTrace.ps1` 사례, `CLAUDE.md` 하네스 변경 이력 | Q2 |
| `tools/cleanroom/legacy-identifiers.txt` | 원본 포털 타입 이름 없음 | 7.1절의 원본 타입·멤버 이름(Q22의 결정대로) | Q22 |
| `docs/specs/README.md` | 접두어 6개, PORTAL-001 행 없음 | 접두어 `PORTAL`(포털 통신)과 이 스펙의 행 | Q2 |
| `docs/operations.md` 설정 표와 새 절 "포털 연결 (Phase 5)" | 포털 키 없음 | 키 8개, 토큰 파일 결과 표(BR-7), 로그 L1~L21, 상태 사유, 인증서 검증 세 갈래, `http://` 경고, 재연결 대기 예, 종료 때 동작 | 3장, 4.4절 |
| `docs/glossary.md` | 포털 통신 용어 없음 | WebSocket, 핸드셰이크, 봉투, messageType, 포털 토큰, DPAPI, 지수 백오프와 지터, 모의 포털 | 2절 |
| `docs/e2e-test-scenario.md` | 없음 | `@manual` S-72~S-75 항목 | 7절 |
| `tools/integration/integration-tests.example.json` | 값 없음 | `portal.mockLoopback`(`"true"`), `portal.dpapi`(`"true"`), `portal.url`(`""`) | 4.6절 |

## 변경 이력

| 날짜 | 변경 | 사유 |
| --- | --- | --- |
| 2026-11-19 | 초안 작성(draft). 원본 `WebSocketControlClient.cs`(연결·헤더·보내기·받기·나누기·heartbeat·health·TLS·멈춤), `ReconnectBackoffPolicy.cs`, `ConnectionManager.cs`, `PortalTokenStore.cs`·`PortalTokenProvider.cs`·`PortalAuthorization.cs`, `AgentWorker.cs`의 종료 부분, `docs/rpc-websocket-protocol.md`를 읽고 같은 동작은 원본 글자를 따름. 지금 코드의 설정 키(포털 키 없음, D-45), 모르는 키 경고 문구, 상태 사유 모음과 자리 순서·실제 사유 글자, 처리 수·유실 누적 수, 메모리 큐, 호스트 조립(두 잠금이 모두 거절하면 서비스 모드 부품을 등록하지 않음)과 시작·멈춤 순서를 읽고 맞춤 | PRD 16장 Phase 5, 기획 입력 `artifacts/phase5/00-input.md`, D-46 |
| 2026-11-19 | clean-room 예외 기록: 사용자가 "포털 통신은 PRD가 원본과 같은 부분에 한해 원본 소스를 가져와 써도 된다"고 허용함. 가져와도 되는 부분과 새로 만들 부분, 가져온 코드도 금지어·이름 교체·300줄·파라미터 3개·A1~A12를 지켜야 함을 7.1절에 적음. 실제로 가져온 파일과 범위는 구현할 때 이 표에 파일 단위로 더함 | 사용자 허용(2026-11-19) |
| 2026-11-19 | **승인(approved)**. 사용자 위임(2026-11-04)에 따라 메인 세션이 9절 질문 Q1~Q23을 모두 권장안대로 결정함. Q1은 포털 목록을 세어 14개로 확정하고 PRD D-46의 "15개"를 14개로 고침. Q2는 `tools/check-spec-trace.ps1`·`tools/integration/IntegrationCore.ps1`의 스펙 ID 형식을 `[A-Z]{2,6}`으로 넓히고 `Test-CheckSpecTrace.ps1`에 사례 3개를 더함(통과 45). Q3·Q4·Q5·Q8~Q21·Q23은 권장안 그대로. Q22(원본 이름을 금지어 목록에 더하기)는 가져온 이름을 바꾼 뒤 구현 단계에서 목록에 더함. 안전 방향 6가지는 최종 보고 "사람 확인 권장"에 올림. 8절 5·6 결정은 그대로 | 승인 위임, 스펙 승인 절차 |
| 2026-11-24 | **구현 완료(implemented)**. 구현·게이트 기준(코드 리뷰 전). 원본 소스는 가져오지 않았음. 어긋남 보고: 선적재에서 CA 파일을 못 읽으면 재시도 없이 디스크 규칙으로 진행(PORTAL-002 D7), 느린 연결 실패의 기준 시각은 시도 시작(BR-24는 핸드셰이크 시간 초과만 30초 뒤 대기). JSON 표기는 `"`를 .NET 기본 인코더로 적음(`"`로 쓰는 곳이 있어 contracts 예시에는 따옴표가 든 값이 없음). 문서 반영(PRD, 운영 문서, 용어집, 계약 표, 하네스 매핑, 금지어)을 마침 | Phase 5 구현·게이트 통과, 문서·하네스 반영 |
| 2026-11-30 | PIPE-001 승인 반영: BR-52 5번(WAL에 들어간 이벤트는 세지 않고 잃은 이벤트만 셈, PIPE-001 BR-40)과 BR-53(`pendingQueueCount` = 메모리 큐 + 쓰기 대기열 + WAL 못 보낸 수, PIPE-001 BR-39)에 "PIPE-001로 바뀜"을 적음. 테스트 입력 변경: S-56의 "전송 창구 예외 1건"을 "전송 창구가 보낼 수 없음을 돌려줘 1건"으로 바꿈(예외는 이제 WAL로 가서 유실이 아님). 기대값 7은 그대로. S-57은 WAL이 비어 있는 경우라 기대값 그대로 | PIPE-001 10절 |
| 2026-12-05 | INS-003 승인 반영: 1.2절 범위 밖 행, BR-58, Q15에 "제거 중" 입력의 출처가 `<ProgramData>\uninstall-pending.flag`임을 적음(INS-003 BR-7). 보내기 동작과 이 스펙의 시나리오 기대값은 그대로 | INS-003 10절 |
| 2026-12-08 | PORTAL-004 승인 반영: BR-47에 상태 `warn`을 더함. 시나리오 기대값은 바뀌지 않음 | PORTAL-004 10절(바뀌는 기존 규칙·시나리오) |
| 2026-12-10 | 사용자 지시("TLS 관련 통신 로직이 다른 점이 있으면 원본소스와 동일하도록")로 BR-1 `PortalInsecureSkipVerify` 기본값 `true`, BR-13 사설 CA의 이름 불일치 수락, BR-15 클라이언트 인증서와 `PortalTls` 동작을 원본과 같게 바꿈. Q9·Q10과 5절의 해당 결정을 대체함. 인증서 검증이 약해지므로 사람 확인 권장 |
