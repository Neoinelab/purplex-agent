# Purplex Agent 제품 요구사항 정의서 (PRD)

| 항목 | 내용 |
| --- | --- |
| 문서 버전 | 0.1 (초안) |
| 작성일 | 2026-11-02 |
| 상태 | Draft — 검토 전 |
| 작성 방식 | 레퍼런스 구현 `ldapfw-agent-new`(Product 1.1.0, develop 브랜치 2026-11-02 기준)의 `docs/`·소스·proto·설치 스크립트를 역분석(reverse engineering)하여 요구사항으로 재구성 |
| 대상 독자 | 제품 관리자, 아키텍트, Agent(C#)·Native(C++) 개발자, 설치 패키지 담당자, QA, 운영 담당자 |

> 이 문서는 "레퍼런스가 실제로 하는 일"을 요구사항 언어로 옮긴 것입니다. 레퍼런스의 설계 결정 가운데 새 제품에서 다시 결정해야 할 항목은 **[결정 필요]**, 레퍼런스에서 미해결로 남은 항목은 **[미결]**로 표시했습니다. 제품명·서비스명·경로는 레퍼런스 값을 인용하되 새 제품의 명명은 14장에서 별도로 결정합니다.

---

## 1. 개요

### 1.1 제품 한 줄 정의

Purplex Agent는 **Windows 도메인 컨트롤러(DC)에 설치되어 LSASS 내부의 LDAP 요청과 RPC 호스트 프로세스의 RPC 호출을 가로채, 중앙 포털에서 배포한 규칙으로 그 자리에서 허용/차단을 판정하고, 판정 결과를 감사 이벤트로 Collector 클러스터에 스트리밍하는 보안 에이전트**이다.

### 1.2 배경

- Active Directory를 노리는 공격(BloodHound/SharpHound 정찰, DCSync, Kerberoasting, Shadow Credentials, LAPS 비밀번호 탈취, DACL 남용, PetitPotam/PrintNightmare 등)은 대부분 **LDAP 또는 RPC** 위에서 일어난다.
- 오픈소스 LDAP Firewall / RPC Firewall(zeronetworks)은 DC 안에서 이 두 프로토콜을 가로채는 검증된 기술을 제공하지만, 단일 서버용 CLI 도구이며 중앙 관리·수집·운영 기능이 없다.
- 레퍼런스 제품은 이 두 네이티브 방화벽을 **.NET 8 Windows 서비스 에이전트**로 감싸 포털(규칙 배포·제어)과 Collector(이벤트 수집)에 연결했다. Purplex Agent는 같은 역할을 하는 차세대 에이전트이다.

### 1.3 목적과 성공 기준

| 목표 | 성공 지표 |
| --- | --- |
| DC 안에서 LDAP·RPC 공격을 **실시간으로 차단**한다 | block 규칙에 맞는 요청이 클라이언트에 도달하기 전에 거부된다(LDAP: 결과 0건 또는 LDAP 오류 50, RPC: ACCESS_DENIED) |
| 차단·허용 판정을 **빠짐없이 감사**한다 | 어느 규칙에도 맞지 않는 요청도 허용 + 감사되며, Collector 장애 중에도 디스크 한도 안에서 유실 0 |
| 규칙을 **포털에서 중앙 배포**한다 | 포털 push 후 LDAP은 10초 이내, RPC는 10초 이내에 DLL에 반영된다 |
| DC를 **절대 멈추지 않는다** | hook 내부 예외는 fail-open, 낡은 오프셋에는 주입하지 않음(fail-closed), 반복 재부팅·LSASS 크래시 0건 |
| 판정 비용이 규칙 수에 **거의 비례하지 않는다** | 규칙 8,192개에서 LDAP 요청당 판정 ≤ 10µs, RPC 호출당 ≤ 1µs (개발 PC 기준) |
| 운영자가 설치 후 **단독으로 인수·장애 대응**할 수 있다 | 운영 가이드 체크리스트만으로 인수 점검·장애 런북·진단 수집이 가능 |

---

## 2. 대상 사용자

| 페르소나 | 역할 | 주요 관심사 |
| --- | --- | --- |
| 보안 관리자 | 포털에서 규칙을 만들고 배포하며 이벤트를 분석 | 규칙이 의도대로 적용됐는지(이벤트의 matched_rule_name), 보호 공백(주입되지 않은 프로세스) 유무 |
| AD/DC 운영자 | DC에 에이전트를 설치·업그레이드·제거하고 서비스를 운영 | 무인 설치, 재부팅 억제, 큐·디스크·인증서 관리, 장애 런북 |
| SOC 분석가 | Collector/포털 UI에서 이벤트를 검색·알림 구성 | 이벤트 필드의 정확성, event_type·level 분류 |
| Agent 개발자(C#) | 서비스·통신·큐·설정 구현 | 포트/어댑터 경계, 테스트 가능성 |
| Native 개발자(C++) | LSASS/RPC 호스트 안에서 도는 hook·판정 엔진 구현 | hook 안전 규칙, 순수 로직 분리, 경계 계약 |
| 릴리스 엔지니어 | MSI 빌드·서명·버전 관리 | 단일 빌드 스크립트, 코드 서명, WDAC 호환 |

---

## 3. 범위

### 3.1 포함(In Scope)

1. LDAP 방화벽: LSASS 주입, ntdsai.dll hook, 규칙 판정, 감사 이벤트
2. RPC 방화벽: RPC 호스트 프로세스 주입(매니저 서비스), `RpcFw.conf` 기반 규칙, WFP RPC Filters(`flt:`), 주입 가시성
3. 규칙 모델과 판정 의미론(LDAP·RPC 공통 원칙)
4. 포털 제어 채널(WebSocket + REST): 등록, 하트비트, 헬스, 규칙 push/pull, 로그 제어
5. Collector 이벤트 전송(gRPC client streaming, 클러스터 발견, 부하분산, mTLS)
6. 이벤트 파이프라인과 내구성(Named Pipe → 버퍼 → 메모리 큐 → WAL 폴백)
7. 헬스 판정·메트릭·로깅·로그 유지보수
8. 설정 계층과 설정 키
9. MSI 설치·업그레이드·제거, 서비스 등록, 코드 서명
10. 수명주기(기동·종료·언인스톨·업그레이드) 및 실패 동작

### 3.2 제외(Out of Scope)

- 관리 포털과 Collector 서버 자체(별도 제품). 이 문서는 에이전트가 지켜야 할 **계약**만 정의한다.
- 주입되지 않은 RPC 프로세스에 대한 **주입 재시도** (레퍼런스가 가시성만 구현하고 재시도는 별도 결정으로 미룸) **[미결]**
- LSA 보호(RunAsPPL)가 켜진 LSASS에 대한 주입(일반 코드 서명으로 불가)
- Linux/비-Windows 플랫폼

---

## 4. 시스템 컨텍스트

```
┌──────────────────────── 도메인 컨트롤러 (Windows Server 2016/2019/2022) ────────────────────────┐
│                                                                                                  │
│  lsass.exe (SYSTEM)                       RPC 호스트 프로세스들 (spoolsv, svchost, lsass …)       │
│  ├─ ntdsai.dll (AD DS)                    ├─ rpcrt4.dll                                           │
│  ├─ ldapFW.dll  ── Detours hook           ├─ rpcFireWall.dll ── NdrStubCall* hook                 │
│  │   · 정책 스냅샷 · 판정 · 집행           │   · 공유 메모리 규칙(Global\RpcFwRules) · 판정 · 집행  │
│  └─ ldapMessages.dll ── 이벤트 JSON        └─ rpcMessages.dll ── 이벤트 JSON                      │
│        │ \\.\pipe\LdapFwAgentPipe                │ \\.\pipe\RpcFwAgentPipe                        │
│        ▼                                         ▼                                                │
│  ┌──────────────────────── Agent Windows Service (.NET 8, LocalSystem) ──────────────────────┐  │
│  │ 주입·오프셋 계산 · 설정 파이프(\\.\pipe\LDAPFW) · 이벤트 파이프라인 · 하이브리드 큐/WAL     │  │
│  │ 규칙 검증·저장(config.json / RpcFw.conf) · 헬스 판정 · 로그 · Prometheus                    │  │
│  └───────────┬────────────────────────────────────────┬─────────────────────────┬──────────────┘  │
│              │ rpcFwManager.exe /update all, /injection │                         │                 │
│              ▼                                          │                         │                 │
│  rpcFwManager.exe (서비스: 주입·WFP 필터·공유메모리)     │                         │                 │
└─────────────────────────────────────────────────────────┼─────────────────────────┼─────────────────┘
                                                          │ WebSocket wss://…/ws/agent + REST (Bearer 토큰)
                                                          ▼                         │ gRPC client streaming (mTLS 선택)
                                                   관리 포털                         ▼
                                                   (규칙 배포·제어·상태)        Collector 클러스터 (N 노드, 라운드 로빈)
```

실행 단위는 **세 프로세스**이다: Agent 서비스, Agent가 DLL을 주입하는 LSASS, 그리고 RPC 주입·WFP를 맡는 RPC 매니저 서비스. 판정은 **전적으로 네이티브 DLL이 호스트 프로세스 안에서** 하고, Agent는 주입·규칙 공급·이벤트 운반·운영만 맡는다. Agent는 규칙을 재평가하지 않는다.

---

## 5. 기능 요구사항

표기: `FR-<영역>-<번호>`. 우선순위 **M**(Must, 레퍼런스에 구현되어 있고 제품 핵심) / **S**(Should) / **C**(Could).

### 5.1 LDAP 방화벽 (FR-LDAP)

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-LDAP-01 | Agent는 서비스 시작마다 현재 `C:\Windows\System32\ntdsai.dll`에서 hook 대상 함수의 RVA를 **다시 계산**한다. PE export(`GetProcAddress`)로 먼저 찾고, 못 찾은 함수는 DbgHelp(`SymFromName`, 심볼 경로 `srv*C:\Symbols*https://msdl.microsoft.com/download/symbols`)로 구한다. 프로세스 수명 동안은 캐시한다. | M |
| FR-LDAP-02 | 필수 오프셋 16개(addRequest, delRequest, modifyRequest, modifyDNRequest, compareRequest, searchRequest(+version), extendedRequest(+version), init, cleanup, setSecurityContextAtts, getUserNameA, getUserSIDFromCurrentToken, impersonateAnyClient, unImpersonateAnyClient) 중 **하나라도 구하지 못하면 주입하지 않는다**(fail-closed). 누락 함수 이름을 로그에 남기고 서비스는 계속 실행한다. | M |
| FR-LDAP-03 | SearchRequest 시그니처 버전(v1/v2: 맹글링 이름에 `_SEARCH_LOGGING` 포함 여부)과 ExtendedRequest 버전(v4/v5: `PEAPEAUControls_` 포함 여부)을 실제로 맞은 맹글링 이름으로 결정해 DLL에 전달한다. | M |
| FR-LDAP-04 | Agent는 Classic DLL injection(OpenProcess → VirtualAllocEx → WriteProcessMemory → CreateRemoteThread(LoadLibraryA))으로 LSASS에 LDAP hook DLL을 로드한다. 주입 실패(InvalidOperationException)는 5초 간격 최대 3회 재시도한다. | M |
| FR-LDAP-05 | 주입 전에 keep-alive 이벤트 `Global\LdapFwUninstalledEvent`(ManualReset)를 생성·Reset하고, 이벤트 파이프 서버를 먼저 열어 둔다. DLL이 30초 안에 이벤트 파이프에 붙으면 주입 성공(`DllInjected=true`)으로 본다. | M |
| FR-LDAP-06 | LSASS에 DLL이 **이미 로드되어 있으면**(서비스 재시작 경로) 주입을 생략하고 설정 파이프 루프만 시작한 뒤 이벤트 파이프 재연결을 30초 기다린다. | M |
| FR-LDAP-07 | 설정 파이프 `\\.\pipe\LDAPFW`(서버: Agent, 클라이언트: DLL, SYSTEM 전용 ACL). DLL이 연결하면 Agent는 규칙+오프셋 JSON을 쓰고 끊는다(EOF가 메시지 끝). 직전 전송과 같은 내용이면 0바이트로 끊어 "변경 없음"을 알린다. 1MB를 넘는 설정은 보내지 않고 경고한다. | M |
| FR-LDAP-08 | DLL은 10초 주기로 설정 파이프를 폴링한다. 첫 로드에서는 오프셋을 포함한 전체 설정을 적용해 hook을 걸고, 이후 갱신에서는 규칙과 debug만 바꾼다(오프셋은 첫 값 유지). 파싱·적용 실패 시 **이전 정책을 유지**한다. | M |
| FR-LDAP-09 | 설정 JSON의 "조건 없음"은 Agent가 명시적으로 정규화해 보낸다: 배열의 null/[] → `["*"]`, 문자열의 null/`"*"` → `""`, scope → base/one level/subtree/`""`. | M |
| FR-LDAP-10 | DLL은 Microsoft Detours로 7종 요청 함수(Add, Delete, Modify, ModifyDN, Compare, Search v1/v2, Extended v4/v5)와 연결 수명 함수 3종(Init, Cleanup, SetSecurityContextAtts)을 hook한다. 하나가 실패해도 나머지를 계속 걸고, 최종 성공 여부는 DetourTransactionCommit 결과로 정한다. 성공 시 `protection_added` 이벤트를 보낸다. | M |
| FR-LDAP-11 | 요청 하나의 처리 흐름은 모든 종류에서 동일하다: 정보 수집(populate) → 판정(evaluate) → 집행(allow면 원래 함수 호출, block이면 차단) → 감사(큐에 넣기만, 논블로킹). | M |
| FR-LDAP-12 | 차단 방법: Search는 필터를 빈 presence 필터로 바꿔 원래 함수를 호출해 결과 0건을 만든다. Add/Delete/Modify/ModifyDN/Compare/Extended는 원래 함수를 부르지 않고 `LDAP_INSUFFICIENT_ACCESS(50)`을 반환한다. | M |
| FR-LDAP-13 | 요청자 식별: IP·포트는 Init hook이 연결 객체별로 기록한 값, 사용자는 bind 시 SetSecurityContextAtts hook이 기록한 이름(없으면 요청 스레드 토큰 SID → `DOMAIN\user`, 그것도 없으면 SID 문자열), 그룹은 임퍼스네이션 토큰의 켜진 그룹 SID(deny-only 제외)이며 groups 조건에 도달했을 때만 요청당 최대 1회 조회한다. | M |
| FR-LDAP-14 | 정책은 `std::atomic<std::shared_ptr<const PolicySnapshot>>`로 통째로 교체한다. 스냅샷에는 원본 규칙, 그룹 이름을 SID로 바꾼 사본, 규칙별 매칭 JSON, 컴파일된 판정 표, 룰셋 해시가 들어 있다. hook 경로에는 잠금·LSA 조회·I/O가 없다. | M |
| FR-LDAP-15 | 모든 detoured 함수 본문은 공용 예외 경계(`hookGuard`)를 통과한다: 판정 전 예외/접근 위반 → 원래 함수 호출(fail-open), 판정 후 예외 → 판정 유지, 원래 함수 자신의 예외 → 그대로 통과, 하드웨어 오류가 아닌 SEH 코드(RpcRaiseException 등) → 통과. | M |
| FR-LDAP-16 | ntdsai 내부 구조체 읽기는 길이 상한(문자열 1MiB), 필터 트리 깊이 상한을 두어 조작된 요청이 LSASS 스택을 넘치지 않게 한다. 속성이 1,024개를 넘는 이벤트는 버린다. | M |
| FR-LDAP-17 | DLL 언로드: `Global\LdapFwUninstalledEvent`가 시그널되면 10초 안에 대기 루프를 끝내고 hook을 풀고(`protection_removed`) 스스로 언로드한다. Agent는 **언인스톨 때만** 이 신호를 보내고, 재시작·업그레이드·재부팅 전 종료에서는 보내지 않는다(DLL은 LSASS에 남아 마지막 규칙으로 계속 집행). | M |
| FR-LDAP-18 | DLL 파일이 교체되어도 LSASS에 이미 로드된 DLL이 계속 돈다. 새 DLL 적용에는 재부팅이 필요하며 MSI는 이를 3010으로 알린다. | M |

### 5.2 RPC 방화벽 (FR-RPC)

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-RPC-01 | RPC 매니저(`rpcFwManager.exe`)는 Windows 서비스로 등록되어(`/install`, `/start all`) `rpcrt4.dll`을 로드한 프로세스에 RPC 방화벽 DLL을 주입하고(시작 시 전체 스캔 + WMI 프로세스 생성 이벤트), `flt:` 줄로 WFP RPC Filters를 만든다. | M |
| FR-RPC-02 | RPC 규칙의 **유일한 영속 정본**은 매니저 옆의 `RpcFw.conf` 평문 파일이다(별도 구조화 JSON 저장 없음). Agent는 이 파일에 원자적으로 쓰고 `rpcFwManager.exe /update all`을 실행한다. 매니저는 파일 전체를 공유 메모리 `Global\RpcFwRules`에 옮기고 WFP 필터를 모두 지우고 다시 만든다. | M |
| FR-RPC-03 | RPC 방화벽 DLL은 공유 메모리의 `fw:` 줄을 최대 10초 안에 다시 읽어 적용한다. `; name: …` 주석 줄은 바로 뒤 규칙의 이름으로 읽어 판정 결과의 `MatchedRuleName`에 싣는다. 메타 줄 등 `;`로 시작하는 그 밖의 줄과 `fw:`/`flt:`로 시작하지 않는 줄은 무시한다. 규칙 줄은 줄 **맨 앞**이 `fw:`여야 한다. | M |
| FR-RPC-04 | `RpcFw.conf` 첫 줄에 `; meta version=<v> updatedAt=<UTC Z>` 메타 줄로 포털의 version/updatedAt을 저장한다. version 값에서는 공백과 `fw:`/`flt:` 표식을 남지 않을 때까지 제거한다(메타 줄이 조건 없는 WFP 허용 필터가 되는 것을 방지). | M |
| FR-RPC-05 | `rpc_config_push`를 받으면 기존 메타 줄을 새 값으로 교체한다. version 생략 → null, updatedAt 생략 → 수신 시각(UTC). 서비스 재시작 시의 내부 재적용(`LoadAsync`)은 메타 줄을 보존한다. | M |
| FR-RPC-06 | 규칙 이름은 받은 그대로(정제 없이) `; name:` 줄에 쓴다. 이름에 줄바꿈이 있으면 첫 줄만 이름으로 읽힌다. | M |
| FR-RPC-07 | Agent가 쓰는 `fw:` 줄의 `action`/`audit` 값은 항상 소문자로 정규화한다(DLL 파서가 대소문자를 구분하는 부분 문자열 검색을 쓰므로). | M |
| FR-RPC-08 | `RpcFw.conf`를 운영자가 직접 편집한 경우 자동 감지는 없다. `rpcFwManager.exe /update all`을 직접 실행하거나 Agent 서비스를 재시작하면 반영된다. Agent는 시작 시 파일을 읽어 한 번 재적용하며, 이때 실패는 서비스를 멈추지 않고 경고만 남긴다. | M |
| FR-RPC-09 | `flt:` 줄(WFP RPC Filters)은 포털 배포로 만들 수 없고 직접 편집으로만 넣는다. 포털이 `rpc_config_push`를 보내면 파일이 포털 규칙만으로 다시 써지므로 직접 넣은 `flt:` 줄은 사라진다. | M |
| FR-RPC-10 | `flt:` 줄도 `fw:`와 같은 문법·같은 판정(allow 우선, 미매칭 원격 호출은 허용 + 감사)을 따른다. 매니저의 필터 계획기가 판정 서브레이어(allow 필터를 모두 block 위에)와 감사 서브레이어(모두 permit: Overrode → 규칙별 audit → 원격 호출 전체 감사)로 배치한다. `flt:` 줄이 없으면 필터를 만들지 않는다. prot은 정확한 이름(ncacn_ip_tcp, ncacn_np, ncacn_http, ncalrpc, remote)만 쓰고, opnum 조건은 지원하는 Windows에서만 필터를 만든다. | S |
| FR-RPC-11 | RPC 이벤트는 RPC 방화벽 DLL이 Named Pipe `\\.\pipe\RpcFwAgentPipe`로 JSON 한 줄씩 보낸다. 여러 프로세스가 동시에 접속하므로 Agent는 다중 인스턴스 파이프 서버(기본 32 인스턴스)를 운영한다. | M |
| FR-RPC-12 | 차단된 RPC 호출은 클라이언트에 `ERROR_ACCESS_DENIED`로 끝난다. | M |
| FR-RPC-13 | **주입 가시성**: Agent는 `RpcInjectionProbeIntervalSec`(기본 60초, 0 이하면 끔) 주기로 `rpcFwManager.exe /injection`을 실행해 출력을 해석한다. 같은 PID·이름이 **두 번 연속** 비어 있을 때만 확정 공백으로 보고, 헬스 fail 사유 `RPC firewall not injected: <name>(<pid>), …`(PID 오름차순 5개 + `(+n more)`)를 낸다. 조사 자체가 실패하면(exe 없음, 종료 코드 ≠ 0, 시간 초과, 해석 실패) `RPC injection status unknown: <error>`를 낸다. PPL 보호 프로세스와 모듈 목록을 읽지 못한 프로세스는 fail이 아니다. FirewallMode=Ldap이면 조사하지 않는다. | M |
| FR-RPC-14 | `/injection` 출력 계약: 첫 줄 `injection: injected=<n> missing=<n> protected=<n> unreadable=<n>`, 이어서 `missing: <pid> <name>`, `protected: <pid> <name>`. 종료 코드는 항상 0. 모르는 줄은 무시한다. 매니저 자신은 셈에서 뺀다. | M |
| FR-RPC-15 | 헬스 계산 경로는 프로세스를 띄우지 않는다. 조사 결과는 주기 루프가 미리 만들어 둔 값(캐시)을 쓴다. | M |

### 5.3 규칙 모델과 판정 의미론 (FR-RULE)

#### 5.3.1 공통 판정 원칙 (LDAP·RPC·WFP `flt:` 동일)

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-RULE-01 | **allow가 항상 이긴다.** 맞은 allow 규칙이 하나라도 있으면 목록 위치와 무관하게 허용한다(First-Match-Wins 아님). | M |
| FR-RULE-02 | 맞은 allow가 없고 block이 맞으면 차단한다. | M |
| FR-RULE-03 | 어느 규칙에도 맞지 않으면 **허용하고 감사**한다. 따라서 "나머지는 모두 허용" 규칙은 필요 없고, 규칙이 하나도 없으면 모든 요청이 허용 + 감사된다. | M |
| FR-RULE-04 | 같은 쪽(allow끼리 또는 block끼리)에서 여러 규칙이 맞으면 **목록 앞쪽** 규칙이 대표 규칙으로 이벤트에 실린다. 순서가 영향을 주는 곳은 이것뿐이다. | M |
| FR-RULE-05 | 규칙 안의 조건 종류는 AND, 한 조건 안의 여러 값은 OR이다. | M |
| FR-RULE-06 | **audit는 action과 독립**이다. block + audit:off는 기록 없이 차단한다. 단, allow가 같은 요청에 맞은 block을 이긴 경우(Overrode)와 except로 면제된 경우는 audit 설정과 무관하게 **항상 기록**한다. 감사 결정식: `audit == on || Overrode || ExemptedRuleIndex >= 0`. | M |
| FR-RULE-07 | 조건 없는 allow(catch-all allow)는 둘 수 없다. 포털 push에 포함되면 push 전체를 검증 오류로 거부하고 기존 규칙을 유지한다. LDAP은 users·groups·ips 중 하나 이상에 실제 값이 있어야 allow로 인정하고, RPC는 uuid·opnum·addr·prot·sid 중 하나만 있으면 된다. action을 생략한 규칙은 allow로 본다. | M |
| FR-RULE-08 | 조건 없는 block("명시적으로 허용한 것만 통과")은 허용한다. | M |
| FR-RULE-09 | 규칙 하나만 잘못돼도 그 배포 전체를 적용하지 않는다(부분 적용 없음). | M |
| FR-RULE-10 | 판정 엔진은 Win32·Detours에 의존하지 않는 **순수 로직**으로 분리되어 네이티브 테스트 exe가 직접 링크해 검증할 수 있어야 한다. | M |

#### 5.3.2 LDAP 규칙 (config.json)

| 필드 | 값/형식 | 의미 |
| --- | --- | --- |
| `name` | 문자열(고유 권장) | 식별용. 매칭에는 쓰지 않고 이벤트의 `matched_rule_name`으로 전송 |
| `operations` | add, delete, modify, modifydn, search, compare, extended, `*` | LDAP 작업 유형 |
| `ips` | 단일 IP, IPv4/IPv6 CIDR, `*` | 요청 클라이언트 주소(완전 일치 또는 CIDR 범위) |
| `users` | `DOMAIN\User`, `*` | 요청 사용자, 대소문자 무시, 완전 일치 |
| `groups` | `DOMAIN\Group`, `*` | 요청자 토큰의 그룹(중첩 포함)을 SID로 비교. 이름은 정책 수신 시 1회 SID로 변환, 못 찾은 이름은 로그 후 아무에게도 안 맞음 |
| `dn` | DN 접미사, `*` | 대상 DN이 이 값으로 끝나는지(대소문자 무시). ModifyDN은 old DN, Search는 base DN |
| `attributes` | 속성 이름 배열 | 요청 속성 중 하나라도 일치. delete·extended는 빈 목록(전부 통과), 속성 없는 검색은 와일드카드 규칙만 통과 |
| `oid` | Extended Operation OID | 완전 일치 |
| `filter` | RFC 4515 필터 | **의미 기반 포함 비교**: 파싱 → 정규화(평탄화·정렬·중복 제거·소문자) 후 규칙 필터 트리가 요청 필터 트리 안에 들어 있으면 매칭. 해석 실패 시에만 소문자 부분 문자열 비교로 대체 |
| `scope` | base, one, subtree | 검색 범위. 요청 scope가 비면 통과 |
| `action` | allow, block | `deny`는 block으로 정규화 |
| `audit` | on, off | 생략 시 on |
| `info` | 자유 텍스트 | 설명. 매칭에 사용하지 않음 |
| `except` | `{"users":[…],"groups":[…],"ips":[…]}` | 이 규칙 하나에서만 면제. 지정한 항목끼리 AND, 각 배열 안은 OR. 아무것도 지정하지 않거나 `*`뿐이면 아무도 면제하지 않음. except 값은 allow의 조건으로 치지 않음 |

추가 규칙:

- "조건 없음" 표기 동치: 배열 조건은 생략·null·`[]`·`["*"]`, 문자열 조건(dn/oid/filter)은 생략·null·`""`·`"*"`.
- 배열 안의 빈 문자열(`[""]`)은 검증에서 거부한다.
- 파일 최상위에 `version`, `updatedAt`, `debug`, `rules`를 둔다.
- 필터 파서 상한: 깊이 32, 노드 512.

#### 5.3.3 RPC 규칙 (JSON ↔ `RpcFw.conf`)

| 필드 | 타입 | 기본값 | 의미 / `fw:` 토큰 |
| --- | --- | --- | --- |
| `name` | string?/null | null | `; name: …` 주석 줄. 매칭에 관여하지 않음 |
| `uuid` | string?/null | 조건 없음 | 인터페이스 UUID, 8-4-4-4-12(중괄호 허용), 대소문자 무관, 정확히 일치 → `uuid:` |
| `opNum` | int?/null | 조건 없음 | 0~65535 → `opnum:` |
| `addr` | string?/null | 조건 없음 | 단일 IP 또는 CIDR(IPv4/IPv6) → `addr:` |
| `protocol` | string?/null | 조건 없음 | 요청 프로토콜 이름에 포함되면 매칭 → `prot:` |
| `sid` | string?/null | 조건 없음 | 전체 SID 또는 SDDL 별칭(BA, DA 등; 설정 수신 시 표준 SID로 해석) → `sid:` |
| `action` | string | allow | allow/block, 소문자 정규화 → `action:` |
| `audit` | bool | true | → `audit:` |
| `verbose` | bool | false | DLL 상세 디버그 출력 → `verbose:true` |

추가 규칙:

- 해석할 수 없는 값(uuid/opnum/addr 형식 오류, allow/block이 아닌 action, 값 안의 공백)이 든 규칙은 push에서 거부하고, 직접 편집한 파일에서는 DLL이 **그 줄을 통째로 버린다**(조건만 빼면 규칙이 조용히 넓어지므로).
- 발신지 IP를 알 수 없는 호출(named pipe 등)에서 `addr` 조건은 **차단 쪽으로** 판정한다: block 규칙에는 맞고 allow 규칙에는 맞지 않는다. (WFP `flt:`는 Windows 동작상 둘 다 맞지 않음.)
- sid 조건은 다른 조건이 모두 맞은 규칙에서만, 호출당 최대 한 번 토큰을 읽는다.
- `rules`가 빈 배열이면 규칙이 모두 지워지고 "미매칭 → 허용 + 감사" 기본 동작만 남는다.
- 256자를 초과하는 줄 뒤의 규칙이 사라지지 않아야 한다(레퍼런스가 고친 결함).

#### 5.3.4 판정 성능 알고리즘 (설계 제약)

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-RULE-11 | 설정이 바뀔 때 한 번 컴파일한다: 규칙을 allow/block 티어로 나누고, 표로 찾을 수 있는 축(LDAP: operations·users·oid·scope·attributes·groups·ips, RPC: uuid·opnum·단일 IP)마다 `ByValue[axis][값]`과 `NotSpecified[axis]` 비트셋을 만든다. dn·filter·CIDR은 직접 확인 전용. | M |
| FR-RULE-12 | 요청마다 축 순서(걸러내는 힘 내림차순, groups는 비용 때문에 맨 끝)로 후보를 좁히고, 후보가 8개 이하가 되면 직접 확인으로 넘어간다. **직접 확인이 진실의 근원**이고 표는 최적화일 뿐이다(9개 조건을 전부 다시 본다). | M |
| FR-RULE-13 | 규칙 256개까지는 비트셋을 힙 할당 없이 객체 안에 둔다. 규칙 8,192개에서 LDAP 판정 ≤ 10µs, RPC ≤ 1µs를 목표로 한다. | S |
| FR-RULE-14 | 요청마다 비싼 값(요청자 그룹 SID, 요청 필터 트리)은 처음 필요할 때 한 번만 계산해 캐시한다. | M |

### 5.4 포털 제어 채널 (FR-PORTAL)

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-PORTAL-01 | Agent는 `ServerPortalUrl` + `WebSocketPath`(기본 `/ws/agent`)에 WebSocket으로 연결한다(http→ws, https→wss). 연결 직후 `register`를 보내고, 지수 백오프(초기 1초, 최대 60초)로 **횟수 제한 없이** 재연결한다. | M |
| FR-PORTAL-02 | 메시지 봉투: Agent→Server `{messageType, agentId, agentIp, payload}`, Server→Agent `{messageType, data}`(data가 없으면 최상위 전체를 data로 취급). 응답은 요청과 **같은 messageType**으로 보낸다(`_response` 접미사 없음). payload 안에 messageType을 다시 넣지 않는다. | M |
| FR-PORTAL-03 | 포털 인증: 설치 프로그램이 고정 토큰을 DPAPI(LocalMachine)로 암호화해 숨김 파일(`<ProgramData>\.portal-token`, SYSTEM·Administrators만 접근)에 저장하고, Agent는 시작 시 한 번 읽어 WebSocket·포털 REST 호출에 `Authorization: Bearer <token>`을 붙인다. Collector gRPC에는 쓰지 않는다. 토큰 값은 어떤 로그에도 남기지 않는다. 파일이 없으면 경고 1회 후 기동하며 포털은 401로 거부한다. | M |
| FR-PORTAL-04 | 지원 메시지(수신 → 응답): `register`(Agent→Server, `{status:"running", startedAt}`), `unregister`(언인스톨 때만, 빈 payload), `heartbeat`(주기 전송), `health`/`health_request`, `log_level_change`, `ldap_config_push`, `ldap_config_pull`, `rpc_config_push`, `rpc_config_pull`, `rule_config_pull`/`config_pull`/`config_request`(하위 호환, LDAP 규칙 응답), `log_runtime`/`log_download`, `log_runtime_stop`, `log_file_list`, `log_file_download`. 알 수 없는 타입(폐기된 `rule_config_push`/`config_push` 포함)은 경고 로그 후 무시한다(응답 없음). | M |
| FR-PORTAL-05 | `heartbeat` payload: `{status, startedAt, message, eventsPerSecond, eventsPerMinute, eventsPerHour, acceptedPerDay, failedCount, pendingQueueCount}`. message는 status가 fail/off일 때만 채운다. `droppedCount` 필드는 없다(모든 유실은 24시간 윈도우의 failedCount 하나로 보고). 주기 `HeartbeatIntervalSec`(기본 30초). | M |
| FR-PORTAL-06 | `health` 응답 payload: heartbeat 필드 + `cpuUsage, diskUsage, memoryUsage` + `header{success,message}`. | M |
| FR-PORTAL-07 | `ldap_config_push` data: `{rules, version?, updatedAt?, debug?}`. 처리: 버전 비교 → DLL용 정규화 → 검증(FR-RULE-07 포함) → `config.json` 원자적 저장(.bak) → 메모리 갱신. 응답 `{header{success,message}, validation_errors?}`. `rpcRules` 필드는 무시한다. | M |
| FR-PORTAL-08 | `ldap_config_pull` 응답: `{header, rules, version, updatedAt(UTC Z), debug, dllUpdated}`. `dllUpdated`는 적용 이력(config-apply-history)으로 DLL이 해당 updatedAt의 설정을 실제 적용했는지를 나타낸다(폴링이므로 push 직후 false일 수 있음). | M |
| FR-PORTAL-09 | `rpc_config_push` data: `{rules(필수), version?, updatedAt?}`. 처리: 역직렬화 → RPC 검증 → `RpcFw.conf` 저장 → `rpcFwManager.exe /update all`. 실패 메시지는 원인별로 구분한다: RPC 비활성(`FirewallMode=Ldap`), 역직렬화 실패, 검증 실패(+validation_errors), 파일 쓰기 실패, 매니저 exe 없음, 매니저 종료 코드 ≠ 0(stderr 포함). 뒤의 두 경우 파일은 이미 저장된 상태임을 메시지에 명시한다. | M |
| FR-PORTAL-10 | `rpc_config_pull`은 DLL 상태가 아니라 **`RpcFw.conf` 파일**을 다시 파싱해 push와 동일 스키마로 응답한다. 미지정 필드는 null. 메타 줄이 없으면 version/updatedAt도 null. | M |
| FR-PORTAL-11 | 로그 제어: `log_level_change`(런타임 로그 수준 변경), `log_runtime`(최근 로그 줄 반환 + 실시간 스트리밍 시작, 추가분은 `log_runtime_appended`로 push), `log_runtime_stop`, `log_file_list`(로그 파일 목록), `log_file_download`(파일 전송, 분할 가능). 모두 `header{success,message}`로 응답한다. | M |
| FR-PORTAL-12 | 기동 시 REST 사전 조회: `GET <portal>/api/rule/config/export?agent_id=<id>`로 LDAP 규칙을 받아 같은 검증을 거쳐 적용한다. 실패 시 5초 간격 3회 재시도 후 캐시(디스크 config.json) 규칙으로 진행한다. 검증에 실패한 규칙(대상 없는 allow 등)은 거부하고 캐시 규칙을 유지한다. | M |
| FR-PORTAL-13 | Collector 목록 조회: `GET <portal>/api/cluster/collectors/running`. 포털 TLS 정책(`PortalTls`, `PortalInsecureSkipVerify`, `TlsCaCertPath`)으로 접속한다(gRPC TLS 설정과 분리). RUNNING 노드가 없거나 status가 누락되면 경고. | M |
| FR-PORTAL-14 | 포털이 모르는 HealthInfo 필드를 무시한다고 가정하고 필드를 추가한다(System.Text.Json). 기존 필드 이름·사유 문구·순서는 바꾸지 않는다. | M |

### 5.5 Collector 이벤트 전송 (FR-COLLECT)

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-COLLECT-01 | Collector 주소는 설치 입력·override 설정에 두지 않는다. Agent가 포털 REST에서 받은 목록으로 런타임 `ServerGrpcUrls`를 채우고 LDAP·RPC가 공통으로 쓴다. 레거시 `LdapfwGrpcUrls`/`RpcfwGrpcUrls`는 폴백 호환 필드로만 남긴다. 포털 다운 시 직전 목록 또는 Collector gRPC `AgentClusterService.GetClusterMembers` 폴백을 쓴다. | M |
| FR-COLLECT-02 | 정상 연결 중에도 `ClusterDiscoveryIntervalSec`(기본 10초, 0 이하 끔, 5 미만은 5로 보정)마다 목록을 재조회하고 변경될 때만 Info 로그를 남긴다. 실제 스트림 노드 집합은 `TopologyRefreshIntervalSec`(기본 60초) 안에 반영된다. | M |
| FR-COLLECT-03 | LDAP 이벤트는 `LdapfwCollectorService.IngestEvents(stream LdapFwEvent)`, RPC 이벤트는 `RpcfwCollectorService.IngestRpcEvents(stream RpcEvent)`로 **client streaming** 전송한다. 두 스트림은 같은 채널(포트)을 공유한다. 스트림 종료 시 서버가 `accepted_count/failed_count`를 응답한다. | M |
| FR-COLLECT-04 | 노드 분산: 라운드 로빈 + 실패 시 다음 노드. 한 노드 프로세스 kill(RST) 또는 무응답(타임아웃)이면 다른 노드로 failover한다. 3회 연속 연결 실패는 헬스 fail 사유 `Collector disconnected after 3 consecutive attempts: <LDAP/RPC gRPC> - <error>`가 된다(circuit breaker). | M |
| FR-COLLECT-05 | 스트림 로테이션: `GrpcStreamMaxMessages`(기본 10,000) 또는 `GrpcStreamMaxAgeMinutes`(기본 60분)에 도달하면 스트림을 새로 연다. gRPC 오류면 스트림을 버리고 다음 전송에서 새로 연다. | M |
| FR-COLLECT-06 | TLS: `GrpcTls`가 true면 https(TLS/mTLS). 클라이언트 인증서·키·CA 경로(`GrpcTlsCertPath/KeyPath/CaCertPath`, 기본 `<ProgramData>\certs\client.crt/client.key/collector-ca.crt`)를 쓰고, `GrpcInsecureSkipVerify`는 기본 false. 인증서가 없거나 경로가 비면 명확한 오류("mTLS 클라이언트 인증서가 설정되지 않았습니다…")를 남긴다. 우회 없이 재연결한다. | M |
| FR-COLLECT-07 | LDAP 이벤트 매핑(`GrpcOutputMode`): `enriched`(기본)는 메타 5개(message_id UUID v4, event_type, agent_id, agent_ip, timestamp) + DLL 원본 12개 + matched_rule_json/matched_rule_name을 채우고, `raw`는 DLL 원본만 채운다. source_ip는 IPv4로 정규화한다. | M |
| FR-COLLECT-08 | `matched_rule_name`(LDAP·RPC)과 `matched_rule_json`(LDAP만)은 맞은 규칙이 있으면 **allow·block 무관하게** DLL이 보낸 값 그대로 채우고, 미매칭이면 빈 문자열이다. Agent는 재계산하지 않는다. | M |
| FR-COLLECT-09 | event_type 매핑(LDAP): search→LDAP_SEARCH_CALL, add→LDAP_ADD_CALL, delete→LDAP_DELETE_CALL, modify→LDAP_MODIFY_CALL, modifydn→LDAP_MODIFYDN_CALL, compare→LDAP_COMPARE_CALL, extended→LDAP_EXTENDED_CALL, config_updated→CONFIG_UPDATED, protection_added/removed→PROTECTION_ADDED/REMOVED (EventId 257~266). RPC는 RPC_CALL 등. | M |
| FR-COLLECT-10 | RPC `level`: allow→Information, block→Warning. LDAP도 block이면 Warning, 아니면 Information. | M |
| FR-COLLECT-11 | protobuf 호환성: 기존 field number를 재사용·변경하지 않고, 삭제 필드는 reserved 처리한다. proto 변경은 Collector/포털 계약 호환 시험을 포함해야 완료다. | M |
| FR-COLLECT-12 | 전송 성공 증적(`SentEventLogEnabled`, 기본 false)을 켜면 Collector로 실제 전송된 이벤트를 `rpc-logs\ldap-sent-YYYYMMDD.log / rpc-sent-YYYYMMDD.log`에 남긴다. | S |

### 5.6 이벤트 파이프라인과 내구성 (FR-PIPE)

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-PIPE-01 | 네이티브 측(LSASS·RPC 호스트) 전송은 hook 스레드를 막지 않는다: hook 스레드는 상한 있는 FIFO 큐(8,192줄·64MB)에 TryPush만 하고, 별도 전송 스레드가 overlapped WriteFile(500ms 제한)로 파이프에 쓴다. 성공해야 pop(at-least-once에 가깝게). 재시도 간격 100ms→두 배씩 최대 5초. 큐가 넘치면 감사 이벤트만 잃고 판정·집행에는 영향이 없다. | M |
| FR-PIPE-02 | `NativeEventId`와 `Timestamp`(Unix ms)는 큐에 넣기 전에 찍어 재전송해도 같은 값이다. | M |
| FR-PIPE-03 | 전송 스레드는 시작 시 자기 모듈 참조를 잡고 종료 시 `FreeLibraryAndExitThread`로 놓아 DLL이 스레드 밑에서 언매핑되지 않게 한다. Shutdown은 플래그·이벤트만 세팅해 loader lock 안에서도 안전하다. | M |
| FR-PIPE-04 | Agent 수신: 파이프 읽기(NDJSON → 모델)와 처리를 bounded 채널(`PipeEventBufferCapacity` 8,192 / `RpcEventBufferCapacity` 10,000)로 분리한다. 가득 차면 드롭 + 실패 집계 + "Queue full" latch(헬스 fail), `QueueFullRecoveryRatio`로 복귀한다. | M |
| FR-PIPE-05 | LDAP 처리 단계: 정규화(AgentId, EventId, Action "Blocked"/"Allowed"→"block"/"allow") → 처리량 제한(`MaxEventsPerSecond`, 기본 0=없음; 초과분은 실패로 집계) → 관리 이벤트 처리(config_updated는 적용 이력 기록, protection_*에 보호 상태 첨부) → 룰셋 해시 감사(최근 전송 설정 해시 3개 중 하나인지, 아니면 경고만) → AD 보강(delete: objectClass·하위 수, modify/modifydn/compare: objectClass; search는 생략) → 싱크(큐 → Windows 이벤트 로그 → recent-events). | M |
| FR-PIPE-06 | **하이브리드 큐**(LDAP·RPC 공용): 메모리 채널(`MaxQueueItems` 100,000, DropOldest, 생산자는 절대 막히지 않음) 우선. 전용 Send Consumer가 직접 전송하고, **전송 실패분만** FasterLog WAL에 보존한다(첫 실패 때 지연 초기화, 3회 시도 후에도 실패하면 유실 집계). WAL consumer는 재전송에 성공한 레코드만 truncate한다. 이전 실행이 남긴 WAL은 시작 시 즉시 열어 복구하고, 손상이 있어도 resync로 계속 소비한다. | M |
| FR-PIPE-07 | 순서는 보존하지 않는다(이벤트마다 타임스탬프가 있어 수신 측이 정렬). 즉시 전송이 가능하면 WAL 백로그를 기다리지 않는다. | M |
| FR-PIPE-08 | WAL 레코드 상한 `FasterLogMaxRecordBytes`(500B). 큰 이벤트(2,000자 넘는 필터 등)는 연속 레코드로 분할하고 consumer가 재조립하며, 분할 기록 중인 레코드를 유실로 처리하지 않는다. | M |
| FR-PIPE-09 | 미소비 WAL 레코드가 `FasterLogFailurePendingThreshold`(10,000)를 초과하면 헬스 fail 사유 `agent-fail: unconsumed WAL records N exceed T`, 이하로 회복되면 running으로 자동 복귀한다. | M |
| FR-PIPE-10 | 디스크 보호: 예상 쓰기 후 드라이브 사용률이 `MaxDiskUsagePercent`(95%)에 도달하면 새 WAL 저장을 차단한다. 이 상태에서 Collector 다운이면 3회 확인 후 failedCount에 반영하고 Critical 로그를 남긴다. | M |
| FR-PIPE-11 | Graceful shutdown 시 메모리 잔여분을 WAL로 flush하고, 종료 예산(ShutdownBudget) 안에 상태 전송을 마친다. 재시작 후 큐가 이어진다. | M |
| FR-PIPE-12 | 최근 LDAP 이벤트를 로컬 `recent-events.jsonl`에 남긴다(약 2,000줄에서 최근 1,000줄 유지). | S |
| FR-PIPE-13 | `WriteToEventLog`(기본 false)가 켜지면 Agent Warning 이상을 Application 이벤트 로그(Source=에이전트 서비스명)에 기록한다. | S |

### 5.7 헬스·상태·메트릭 (FR-HEALTH)

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-HEALTH-01 | `HealthCheckIntervalSec`(30초)마다 스냅샷을 만들고 상태를 판정한다. 사유가 하나라도 있으면 `fail`, 없으면 `running`. 사유는 `; `로 이어 붙인다. | M |
| FR-HEALTH-02 | fail 사유 목록과 순서(기존 순서 유지): `AD server down: LSASS process not found` / `AD server down: port 445 unreachable` / `DLL not injected into LSASS` / `Collector disconnected after 3 consecutive attempts: <채널>[ - <error>]` / `Collector disconnected: WebSocket` / `LDAP queue failure: …` / `RPC queue failure: …` / `agent-fail: unconsumed WAL records N exceed T` / `[RPC ]Queue full 상태로 데이터 전송 불가` / `RPC injection status unknown: …` / `RPC firewall not injected: …`. | M |
| FR-HEALTH-03 | HealthInfo 필드: PendingQueueCount, QueueSizeMB, ActiveRuleCount, ConfigVersion, Memory/Cpu/Disk 사용률, DebugMode, EventsPerSecond/Minute/Hour, AllowedCount, BlockedCount, TotalEventsProcessed, AcceptedPerDay, FailedCount(24시간 시간 단위 버킷 윈도우, 재시작 시 0), LastConfigPushTime, LastEventTime, Status, StatusMessage, AgentId, Timestamp, Uptime, DllInjected, GrpcConnected, TcpConnected, RpcInjectedProcessCount, RpcUninjectedProcessCount. | M |
| FR-HEALTH-04 | RPC 처리 건수는 rate limit을 통과한 이벤트만 센다(LDAP과 같은 시점). | M |
| FR-HEALTH-05 | Prometheus 메트릭 HTTP 엔드포인트(`MetricsPort`, Local/Dev 프로필 9101, Production 0=비활성): `ldapfw_queue_pending`, `ldapfw_queue_size_mb`, `ldapfw_queue_write_errors_total`, `ldapfw_rpc_queue_pending`. 핵심 처리에 영향을 주지 않는다. **[결정 필요: 메트릭 이름 접두어]** | S |
| FR-HEALTH-06 | 장애 해소 후 fail 상태는 자동으로 running으로 돌아온다(consumer 에러 자동 해제). | M |

### 5.8 로깅과 로그 유지보수 (FR-LOG)

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-LOG-01 | 주 로그는 Serilog 일별 롤링 파일(`LogPath`, 예 `agent-YYYYMMDD.log`). 수준은 `LogLevel`(Debug/Information/Warning/Error)이며 포털 `log_level_change`로 런타임 변경 가능. | M |
| FR-LOG-02 | 보존: `LogRetentionDays`(30일) 후 삭제, `LogCompressAfterDays`(7일) 후 gzip 압축. 드라이브 사용률이 `LogDiskThresholdPercent`(95%)에 도달하면 압축·삭제를 강화하고, 삭제 후 사용률을 다시 확인한다. | M |
| FR-LOG-03 | LDAP hook 상세 로그는 debug 설정이 켜졌을 때만 `<ProgramData>\ldapfw-hook.log`에 기록한다(민감 쿼리 포함 가능). | S |
| FR-LOG-04 | 사용자 대상 로그·문서·주석은 한국어, 식별자·커밋 제목의 기술 용어는 영어를 허용한다. | S |
| FR-LOG-05 | 토큰, 개인키, 큐 이벤트 본문은 로그·진단 수집에 포함하지 않는다. | M |

### 5.9 설정 (FR-CONFIG)

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-CONFIG-01 | 설정 계층(뒤가 앞을 덮음): `appsettings.json` → `appsettings.{PROFILE}.json` → `appsettings.override.json` → 환경 변수 → 명령줄. 프로필 환경 변수는 다른 .NET 설정과 충돌하지 않는 전용 이름(레퍼런스 `LDAPFW_PROFILE`, 기본 Local)을 쓴다. **[결정 필요: 환경 변수명]** | M |
| FR-CONFIG-02 | 프로필(Local/Dev/Production)은 `MetricsPort`만 제어한다(Local/Dev 9101, Production 0). 서버 주소·TLS·모드·경로는 설치 프로그램이 생성한 override에서 관리한다. | M |
| FR-CONFIG-03 | 기본 appsettings에 고객 URL·인증서를 넣지 않는다. 환경별 값은 override와 설치 속성으로만 다룬다. | M |
| FR-CONFIG-04 | 설정 키와 기본값은 아래 표를 따른다. 키 추가·기본값 변경 시 운영 가이드 설정 표와 기본값 테스트를 함께 갱신한다. | M |

설정 키(Agent 섹션):

| 키 | 기본값 | 의미 |
| --- | --- | --- |
| AgentId | auto | 포털·Collector가 식별하는 ID. auto면 컴퓨터 이름 |
| ServerPortalUrl | https://mgmt-server:443 | 포털 URL |
| WebSocketPath | /ws/agent | 제어 채널 경로 |
| ServerGrpcUrls | [] | 런타임에 포털에서 채움. 설정하지 않음 |
| LdapfwGrpcUrls / RpcfwGrpcUrls | null | 레거시 폴백 |
| FirewallMode | Both | Ldap / Rpc / Both |
| ConfigFilePath | `<ProgramData>\config.json` | LDAP 정책 파일 |
| HookDllPath | `<ProgramFiles>\ldapFW.dll` | LDAP hook DLL |
| RpcHookDllPath | `<ProgramFiles>\rpcFireWall.dll` | RPC DLL. 이 디렉터리가 RpcFw.conf·매니저 기준 |
| QueueDirectory / RpcQueueDirectory | `<ProgramData>\ldap-queue` / `rpc-queue` | WAL 디렉터리 |
| MaxQueueItems / RpcMaxQueueItems | 100,000 | 메모리 큐 용량 |
| PipeEventBufferCapacity / RpcEventBufferCapacity | 8,192 / 10,000 | 파이프 수신 버퍼 |
| RpcPipeMaxInstances | 32 | RPC 파이프 서버 인스턴스 수 |
| MaxEventsPerSecond | 0 | 처리량 제한(0=없음) |
| MaxDiskUsagePercent | 95 | WAL 저장 차단 임계값 |
| FasterLogProducerCapacity / CommitBatchSize / CommitIntervalMs / MaxRecordBytes / FailurePendingThreshold / PageSizeMB / MemorySizeMB / SegmentSizeMB / ConsumerRetryMs | 32768 / 256 / 20 / 500 / 10000 / 1 / 64 / 1024 / 1000 | WAL 튜닝 |
| GrpcOutputMode | enriched | raw / enriched |
| GrpcStreamMaxMessages / GrpcStreamMaxAgeMinutes | 10,000 / 60 | 스트림 로테이션 |
| GrpcTls / PortalTls | false / true | TLS 사용 |
| GrpcTlsCertPath / GrpcTlsKeyPath / GrpcTlsCaCertPath | "" (설치 시 certs 경로) | mTLS 파일 |
| GrpcInsecureSkipVerify / PortalInsecureSkipVerify | false / null | 검증 생략(운영 금지) |
| TlsCertPath / TlsKeyPath / TlsCaCertPath / InsecureSkipVerify | "" / "" / "" / true | 포털 TLS 레거시 키 |
| HeartbeatIntervalSec / HealthCheckIntervalSec / RestHeartbeatIntervalSec | 30 / 30 / 5 | 주기 |
| RpcInjectionProbeIntervalSec | 60 | RPC 주입 조사 주기(0 이하 끔) |
| TopologyRefreshIntervalSec / ClusterDiscoveryIntervalSec | 60 / 10 | 노드 집합 갱신 / 목록 재조회 |
| ReconnectInitialDelaySec / ReconnectMaxDelaySec | 1 / 60 | 재연결 백오프 |
| LogLevel / LogPath / LogRetentionDays / LogCompressAfterDays / LogDiskThresholdPercent | Information / `…\logs\agent-.log` / 30 / 7 / 95 | 로그 |
| SentEventLogEnabled / WriteToEventLog / EnableLogStreaming | false / false / false | 선택 기능 |
| MetricsPort | 9101 (Production 0) | Prometheus |
| NtdsaiOffsets | 설치 시 추출값 | 진단 기록용. 런타임 hook에는 쓰지 않음 |

### 5.10 설치·배포 (FR-INSTALL)

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-INSTALL-01 | 단일 x64 MSI(WiX)로 Agent 서비스(.NET self-contained single-file win-x64), 네이티브 DLL 4종(ldapFW, ldapMessages, rpcFireWall, rpcMessages), RPC 매니저 exe, 오프셋 진단 스크립트, symsrv.dll, 설정 기본값, 인증서 샘플을 설치한다. | M |
| FR-INSTALL-02 | 설치 대상: `ProgramFiles64\<Product>`(Agent, 설정, 네이티브 복사본, 도구, RpcFw.conf), `CommonAppData\<Product>`(config, queues, certs, logs, .portal-token), `System32`(LSASS/RPC가 로드하는 네이티브 DLL; 정적 CRT(/MT)로 빌드해 VC++ 런타임을 배포하지 않음). | M |
| FR-INSTALL-03 | 공개 MSI 속성: `SERVER_PORTAL_URL`, `FIREWALL_MODE`(Ldap/Rpc/Both), `AGENT_PROFILE`(Local/Dev/Production 콤보박스), `AGENT_ID`, `USE_TLS`(포털), `GRPC_TLS`, `TLS_CERT_DIR`, `RUN_OFFSET_EXTRACTION`, `REBOOT`. GUI와 `/qn` 무인 설치가 같은 속성을 쓴다. Collector URL 입력란은 없으며 옛 `SERVER_GRPC_URLS` 인자는 에러 없이 무시한다. | M |
| FR-INSTALL-04 | Custom Action 순서: InstallFiles → GenerateOverrideConfig → SavePortalToken(고정 토큰 DPAPI 암호화 저장, 설치·재설치·업그레이드마다 덮어씀) → CreateDefaultConfig → ExtractNtdsaiOffsets(선택, 실패해도 설치 계속) → CreateRpcFwConf(빈 파일, 없을 때만) → StartServices → RpcFwManager install/start(Rpc/Both 모드). | M |
| FR-INSTALL-05 | Windows 서비스: 이름 `<ServiceName>`, 표시 이름, LocalSystem, 자동(지연) 시작, 복구 정책 1·2·3차 모두 재시작(지연 5초, 실패 횟수 초기화 1일). | M |
| FR-INSTALL-06 | `REBOOT=ReallySuppress`로 DC 자동 재부팅을 금지한다. 잠긴 LSASS DLL은 PendingFileRenameOperations로 다음 부팅에 교체되고 MSI는 3010을 반환할 수 있다. | M |
| FR-INSTALL-07 | 재설치·업그레이드 시 설정 화면에 이전 값(레지스트리 `HKLM\Software\<Vendor>\<Product>\Settings`)을 미리 채운다. 인증서 3종은 설치 때마다 덮어쓴다. **[결정 필요: 고객 인증서 보존 정책 — 레퍼런스는 I-4에서 덮어쓰기]** | M |
| FR-INSTALL-08 | 제거: 두 서비스 제거, hook 해제(언인스톨 마커 → DLL 언로드 신호 → 포털 `unregister`), 데이터 폴더와 .portal-token 삭제. MSI가 만든 RpcFw.conf는 함께 삭제. System32 네이티브 DLL·ProgramData 데이터·인증서는 Permanent/NeverOverwrite 정책에 따라 보존될 수 있다. | M |
| FR-INSTALL-09 | MSI major upgrade. 릴리스마다 MSI ProductVersion·.NET Version·AssemblyVersion·FileVersion을 의도적으로 올린다. 같은 버전으로 다시 만든 MSI는 정식 업그레이드에 쓰지 않는다. | M |
| FR-INSTALL-10 | 빌드는 단일 PowerShell 스크립트가 끝에서 끝까지 수행한다: LDAP 네이티브 → RPC 네이티브 → .NET publish → payload staging → 코드 서명 → WiX MSI → MSI 서명. Visual Studio에서는 wrapper 프로젝트가 같은 스크립트를 호출한다. | M |
| FR-INSTALL-11 | 코드 서명: 네이티브 DLL 4종, 매니저 exe, 서비스 exe, MSI에 SHA256 서명 + RFC 3161 타임스탬프. 서명 인수가 없으면 경고만 내고 서명 없이 빌드한다. WDAC/Code Integrity 환경에서는 서명자 또는 파일 해시 허용 규칙이 필요하다. | M |
| FR-INSTALL-12 | 지원 OS: Windows Server 2016 / 2019 / 2022 DC. 설치 후 5회 이상 재부팅에서 lsass.exe 크래시(Application 이벤트 1000)와 자동 재부팅이 없어야 한다. | M |

### 5.11 수명주기와 실패 동작 (FR-LIFE)

| 상황 | Agent | 네이티브 DLL |
| --- | --- | --- |
| 서비스 시작 | 토큰 로드 → 오프셋 계산 → 포털 REST 규칙 사전 조회 → 주입(또는 재연결) → WebSocket register → Collector 발견 → 파이프라인·헬스·주입 조사 루프 시작. 주입 실패해도 서비스는 계속 돈다 | 첫 설정 수신 → hook 설치 → protection_added |
| 서비스 재시작·업그레이드·재부팅 전 종료 | 파이프·핸들만 정리, 언로드 신호 없음, down heartbeat 전송, 메모리 큐 → WAL flush | LSASS에 남아 마지막 규칙으로 계속 집행. 이벤트는 큐에 쌓이다 재연결 후 전송 |
| 언인스톨 | MSI 마커 감지 → 언로드 신호 → unregister | 10초 안에 hook 해제 → protection_removed → 언로드 |
| 포털 장기 다운 | 횟수 제한 없는 재연결, gRPC 이벤트 전송은 유지 | 영향 없음 |
| Collector 전체 다운 | WAL에 보존, pendingCount 증가, 복구 후 재전송 | 영향 없음 |
| 네트워크 blackhole(RST 없음) | keepalive 구간 동안 "전송 성공"으로 오인될 수 있음 **[미결 Q-1: Collector ACK 도입 또는 keepalive 조정]** | — |

실패 시 기본 동작(fail-open / fail-closed):

| 실패 | 동작 | 방향 |
| --- | --- | --- |
| ntdsai 오프셋 하나라도 못 구함 | 주입하지 않음, Agent는 계속 실행 | fail-closed(주입) |
| DLL 첫 설정 수신 실패·오프셋 누락 | protection_removed 후 스스로 언로드 | 보호 없음(로그) |
| 설정 갱신 파싱·적용 실패 | 이전 정책 유지 | 마지막 정상 규칙 |
| 정책 발행 전 요청 | 빈 정책 = 전부 허용 + 감사 | fail-open |
| hook 본문 예외·접근 위반 | 판정 전이면 원래 함수, 후면 판정 유지 | fail-open / 판정 보존 |
| 요청자 토큰 못 엶 | 그룹 없음으로 처리 | 그룹 allow·면제 미적용 |
| 그룹 이름 SID 변환 실패 | 그 이름의 조건은 아무에게도 안 맞음 | 로그 |
| 규칙 필터 비표준 문법 | 부분 문자열 비교로 대체 | 로그 |
| LSASS/RPC 이벤트 큐 가득 | 이벤트 거부 + 카운터, 요청 처리는 그대로 | 감사 유실 |
| Agent 버퍼·메모리 큐 가득 | 드롭 + 실패 집계 / DropOldest | 감사 유실 |
| Collector 장애 | WAL 보존 후 재전송 | 유실 없음(디스크 한도 내) |
| RPC 매니저 exe 없음·실패 | 파일은 저장, 포털에 실패 응답, 재시작 시 재시도 | 로그 |

> fail-open/fail-closed 방향을 바꾸는 변경은 사람 승인을 요구하는 안전 관문으로 둔다.

---

## 6. 비기능 요구사항

| ID | 범주 | 요구사항 |
| --- | --- | --- |
| NFR-01 | 안전성 | LSASS·RPC 호스트 안에서 도는 코드는 블로킹 I/O·장시간 대기·재귀 LDAP 조회·무제한 큐잉을 금지한다. hook 본문은 예외 경계를 반드시 통과한다. 공유 상태는 원자 스냅샷 교체와 mutex로 보호되는 연결 레지스트리뿐이다. |
| NFR-02 | 성능 | 판정은 규칙 수에 거의 비례하지 않는다(5.3.4). 정상 경로의 Agent 큐는 디스크 I/O 0(WAL 미초기화). 미매칭 요청도 감사되므로 늘어난 이벤트 양을 큐·파이프·gRPC가 감당해야 한다. |
| NFR-03 | 내구성 | Collector 장애 중 이벤트 유실 0(디스크 한도 내). 서비스 kill·VM 전원 차단 후 재시작에서 WAL 손상이 있어도 resync로 계속 소비한다. |
| NFR-04 | 보안 | Named Pipe는 SYSTEM 전용 ACL. 포털 토큰은 DPAPI 암호화·숨김·ACL 제한, 로그 금지. 개인키 반출 금지, 운영에서 인증서 검증 우회 금지. 규칙 이름·버전 문자열로 WFP 필터 주입(`flt:`)이 불가능해야 한다. |
| NFR-05 | 호환성 | Windows Server 2016/2019/2022. VC++ 재배포 패키지 없는 서버에서 동작(정적 CRT). WDAC 환경은 서명 빌드. RunAsPPL LSASS는 지원 범위 밖이며 원인을 로그에 명확히 남긴다. |
| NFR-06 | 운영성 | 설치 후 운영자가 운영 가이드만으로 인수 점검, 설정 변경, 인증서 교체, 큐·디스크 점검, 장애 런북, 진단 수집(개인키·이벤트 본문 제외, 마스킹)을 수행할 수 있다. |
| NFR-07 | 관측성 | 하트비트·헬스에 fail 사유가 사람이 읽는 문장으로 실린다. 이벤트에 룰셋 해시가 실려 어떤 설정으로 판정했는지 추적할 수 있다. config-apply-history로 포털 배포 적용 여부를 증명한다. |
| NFR-08 | 테스트 가능성 | 순수 결정 로직(판정·정규화·매핑·파싱)은 I/O와 분리되어 xUnit 또는 네이티브 테스트 exe가 직접 호출한다. C#↔C++ 경계 형식은 저장소의 공용 fixture를 양쪽 테스트가 읽는다. hook 본체는 자동 테스트가 없으므로 빌드 + 리뷰 + E2E로 검증한다. |
| NFR-09 | 유지보수성 | C# 프로젝트 의존 방향: Core(모델·포트·검증) ← Infrastructure / Communication / Injection ← Service(DI 조립). 바깥 프로젝트끼리 참조하지 않는다. 구조 제한(파일 300줄, 파라미터 3개, 주석 비율 70%)과 설계 4원칙(응집도·결합도·SRP·가독성)을 기계 검사한다. **[결정 필요: 레퍼런스 하네스(게이트·역할 Agent) 채택 범위]** |
| NFR-10 | 국제화 | 문서·로그·주석은 한국어. 포털 메시지 중 일부(`RPC firewall이 비활성화되어 있습니다(FirewallMode).` 등)는 계약이므로 문구를 유지한다. |

---

## 7. 외부 인터페이스 계약

새 제품이 포털·Collector·네이티브 DLL과 호환되려면 아래 계약을 지켜야 한다. 계약을 바꾸면 양쪽을 같은 변경에서 고친다.

| 계약 | 쓰는 쪽 → 읽는 쪽 | 형식 요약 |
| --- | --- | --- |
| LDAP 이벤트 파이프 | ldapMessages.dll → Agent | NDJSON 한 줄: Operation, SourceIp, SourcePort, User, Dn, Filter, Scope, Oid, Attributes[], Action("Allowed"/"Blocked"), MatchedRuleName, Overrode, RulesetHash(FNV-1a 64), MatchedRuleJson, ExemptedRuleIndex, ExemptedRuleName, NativeEventId, Timestamp(ms). 관리 이벤트(protection_added/removed, config_updated) 포함 |
| RPC 이벤트 파이프 | rpcMessages.dll → Agent | NDJSON 한 줄: FunctionName, ProcessID, ProcessName, Protocol, Endpoint, SourceAddress, UuidString, OpNum, ClientName, AuthnLevel, AuthnSvc, SrcPort, DestAddress, DstPort, ClientSID, Action, MatchedRuleName, NativeEventId, Timestamp (fixture `contracts/rpc-event/allow-full.jsonl`) |
| LDAP 설정 파이프 | Agent → ldapFW.dll | `{rules[], debug, logPath, offsets{…}}` JSON, 조건 없음은 명시 표기(5.1 FR-LDAP-09) |
| RPC 공유 메모리 | rpcFwManager.exe → rpcFireWall.dll | `Global\RpcFwRules`, `ver:`/`hash:`/`!start!`…`!end!` 레이아웃, 파일 내용 그대로 |
| `RpcFw.conf` | Agent ↔ rpcFwManager.exe / rpcFireWall.dll | `; meta …` 첫 줄, `; name: …` + `fw:…` 블록, `flt:…` 줄 |
| `/injection` 출력 | rpcFwManager.exe → Agent | 5.2 FR-RPC-14 (fixture `contracts/rpc-injection/sample-scan.txt`) |
| Collector gRPC | Agent → Collector | `LdapfwCollectorService.IngestEvents(stream LdapFwEvent)`, `RpcfwCollectorService.IngestRpcEvents(stream RpcEvent)`, `AgentClusterService.GetClusterMembers`. LdapFwEvent: 1~5 메타, 10~21 DLL 원본, 30 matched_rule_json, 31 matched_rule_name. RpcEvent: 1~5 메타, 11~23 DLL 원본, 30 action, 31 level, 32 matched_rule_name |
| 포털 WebSocket | Agent ↔ 포털 | 5.4 FR-PORTAL-02 봉투, FR-PORTAL-04 메시지 타입 |
| 포털 REST | Agent → 포털 | `GET /api/rule/config/export?agent_id=…`, `GET /api/cluster/collectors/running`, Bearer 토큰 |
| 언인스톨 신호 | Agent → ldapFW.dll | `Global\LdapFwUninstalledEvent` (ManualReset) |

---

## 8. 데이터·파일 레이아웃 (레퍼런스 값)

| 위치 | 내용 |
| --- | --- |
| `C:\Program Files\<Product>\` | 서비스 exe, appsettings*.json, appsettings.override.json, ldapFW.dll, ldapMessages.dll, rpcFireWall.dll, rpcMessages.dll, rpcFwManager.exe, RpcFw.conf, Get-NtdsaiOffsets.ps1, Fix-NtdsaiOffsets-Local.ps1, symsrv.dll |
| `C:\ProgramData\<Product>\` | config.json, config.json.bak, config-apply-history.json, logs\, ldapfw-hook.log, recent-events.jsonl, ldap-queue\, rpc-queue\, rpc-logs\, certs\(client.crt, client.key, collector-ca.crt), .portal-token(숨김) |
| `C:\Windows\System32\` | ldapMessages.dll, ldapFW.dll, rpcFireWall.dll, rpcMessages.dll |
| 레지스트리 | `HKLM\Software\<Vendor>\<Product>\Settings`(설치 입력값), 머신 환경 변수 `<PREFIX>_PROFILE` |
| Named Pipe | `\\.\pipe\LDAPFW`(설정), `\\.\pipe\LdapFwAgentPipe`(LDAP 이벤트), `\\.\pipe\RpcFwAgentPipe`(RPC 이벤트) |
| 커널 객체 | `Global\LdapFwUninstalledEvent`, `Global\RpcFwRules` |

---

## 9. 검증과 수용 기준

### 9.1 자동 검증

- C# 단위·아키텍처 테스트(Core, Infrastructure 경유 Core.Tests, Communication, Injection, Service, Architecture), 네이티브 테스트 exe(LDAP 공통 로직, LDAP hook 가드·이벤트 JSON·재시도 큐, RPC 정책·필터 계획·공유 메모리 헤더·명령줄·주입 보고, RPC 메시지 JSON).
- 경계 계약 fixture를 양쪽 테스트가 읽는다.
- 구조 제한·네이티브 설계(hook 가드, 쌍둥이 파일, 인코딩)·스펙 추적·테스트 무결성 게이트. **[결정 필요: 채택 범위]**

### 9.2 E2E 수용 시나리오 (레퍼런스 60개 시나리오의 범주)

| 영역 | 핵심 수용 기준 |
| --- | --- |
| 설치·재설치·제거 | 포털 URL만 묻는 신규 설치, 토큰 파일 ACL·DPAPI, 이전 값 프리필, RpcFw.conf 위치, VC++ 없는 서버 주입, 옛 인자 무시, 완전 제거, WDAC 서버에서 CodeIntegrity 3033 없음 |
| 기동·LSASS 주입 안정성 | OS별 5회 재부팅 무크래시, WS2022 시그니처 버전 정확, 잘못된/거대 설정 push에도 LSASS 생존, null 값 요청 처리, RunAsPPL·hook 실패 원인 로그 |
| 포털 연결·인증 | 세 경로 모두 Bearer, 토큰 삭제 시 401 + 캐시 규칙 진행, 자체 서명 포털 TLS 정책 분리, 장기 다운 후 자동 복구 |
| Collector 발견·mTLS | 기동 시 목록 로그 1회, 10초 내 변경 감지, 포털 다운 폴백, 주기 보정, 인증서 누락 오류, RUNNING 없음 경고 |
| 이벤트 파이프라인·장애 내성 | DLL 값 그대로 전달, 다중 프로세스 RPC 파이프, 노드 kill/무응답 failover, 전체 다운 시 WAL 증가·복구 후 감소, blackhole 측정, 디스크 95% 시 Critical, 전원 차단 후 resync, 긴 필터 분할 조립, 버퍼 full·rate limit 복귀, 부하 |
| 하트비트·상태 | droppedCount 없음, 24시간 failedCount, 장애 해소 후 복귀, RPC 처리 건수 시점 |
| 규칙 push/pull | 정상 push·pull, 대상 없는 allow 거부 + 기존 유지, 메타 줄 UTC, RPC 실패 원인별 메시지, `flt:` 주입 방지, 폐기 메시지 무시, pull 응답 UTC, 기동 REST 규칙 거부 |
| 실제 트래픽 판정 | allow 우선 + Overrode, 미매칭 허용 + 감사, except 면제, filter·scope·그룹·`*`/null/[] 표기, RPC block → ACCESS_DENIED, `flt:` allow 우선·opnum, verbose |
| 운영 기능 | 로그 제어 5종, 로그 디스크 보호·보존, graceful shutdown 상태 전송과 큐 연속성 |

---

## 10. 제약과 가정

1. 포털과 Collector 코드는 이 저장소 밖에 있다. 포털이 모르는 HealthInfo 필드를 무시하는지, `droppedCount` 제거와 `rule_config_pull` 별칭 응답을 처리하는지는 포털 담당 확인이 필요하다 **[미결 Q-3]**.
2. ntdsai.dll의 내부 구조체 레이아웃은 문서화되지 않았다. Windows 업데이트로 레이아웃이 바뀌면 hook이 깨질 수 있으므로 오프셋 재계산과 fail-closed 주입이 필수다.
3. 폐쇄망 DC는 심볼 서버에 닿지 못하므로 symsrv.dll과 사전 심볼 캐시(C:\Symbols)가 있어야 주입된다.
4. RPC WFP 필터는 named pipe 호출의 발신지 IP를 알 수 없고, opnum 조건은 일부 Windows 버전에서만 지원된다.
5. 포털 화면에는 audit 설정이 없어 포털에서 만든 규칙은 모두 audit:on으로 배포된다.

---

## 11. 미결 사항 (레퍼런스에서 이월)

| ID | 결정할 내용 | 판단 근거 |
| --- | --- | --- |
| Q-1 | ACK 부재 유실 대응: Collector ACK 도입 또는 keepalive 조정 | blackhole 측정 결과 |
| Q-2 | gRPC sender가 RpcException 외 예외에서 죽은 스트림을 닫지 않는 문제 수정 여부 | 죽은 노드 재시도 빈도 |
| Q-3 | 포털의 droppedCount 제거·`rule_config_pull` 별칭 처리 여부 | 포털 담당 확인 |
| Q-4 | `ips: ["0.0.0.0/0"]`처럼 사실상 전체를 뜻하는 allow 차단 여부 | 운영 정책 |
| Q-5 | operations만 있는 관찰용 allow 거부가 운영 규칙에 문제없는지 | 운영 규칙 점검 |
| Q-6 | 코드 서명 인증서(OV, USB 토큰/클라우드 HSM) 확보와 고객 WDAC 정책 등록 | 설치 검증 결과 |
| Q-7 | 디스크 config.json에 직접 삽입된 대상 없는 allow를 경고만 하고 적용하는 현재 동작 수용 여부 | 운영 정책 |
| Q-8 | 주입되지 않은 RPC 프로세스에 대한 주입 재시도 도입 | 주입 가시성 운영 데이터 |
| Q-9 | LDAP의 Overrode·except 면제 정보를 Collector 이벤트에 싣을지(현재 Agent까지만 전달) | 포털/Collector 요구 |
| Q-10 | `health` 응답에 RPC 전용 통계(큐·연결)를 추가할지 | 포털 요구 |

---

## 12. 레퍼런스 대비 새 제품에서 재검토할 설계 결정

레퍼런스가 내린 결정 가운데 Purplex Agent에서 **그대로 승계할지** 결정이 필요한 항목이다. 승계를 기본으로 하되 변경하려면 근거와 영향(계약·포털·Collector)을 적는다.

| # | 레퍼런스 결정 | 승계 시 영향 | 변경 시 고려 |
| --- | --- | --- | --- |
| D-1 | 판정은 네이티브 DLL만, Agent는 재평가하지 않음 | C#은 검증·정규화만 | Agent 재평가를 넣으면 룰셋 해시 감사·matched_rule 계약이 바뀜 |
| D-2 | allow 우선(First-Match-Wins 폐기) | 포털 검증 규칙과 일치 | 변경 시 포털·문서·테스트 전면 수정 |
| D-3 | RPC 정본 = RpcFw.conf 평문 하나 | 매니저·DLL 수정 없음 | JSON 정본 도입 시 매니저 파서 변경(레퍼런스에 "RPC 규칙 JSON 전환 계획" 설계안 존재) |
| D-4 | Collector 주소를 포털에서만 받음 | 설치 입력 단순화 | 포털 없는 환경 지원 시 설치 속성 복원 필요 |
| D-5 | 고정 포털 토큰을 MSI에 내장 | 토큰 변경 = MSI 재빌드 | 설치 시 토큰 입력 또는 등록 API 도입 검토 |
| D-6 | 메모리 우선 + WAL 폴백(순서 비보존) | 정상 시 디스크 I/O 0 | 순서 보장이 필요하면 WAL 상시 경로로 회귀 |
| D-7 | 하트비트에 droppedCount 없음, failedCount 24h 윈도우 | 포털 호환 확인 필요(Q-3) | — |
| D-8 | 인증서를 설치 때마다 덮어씀 | 고객 인증서 유실 위험 | NeverOverwrite 또는 TLS_CERT_DIR 외부 참조 |
| D-9 | 네이티브 DLL을 System32에도 설치 | 제거 후 잔존 가능 | 설치 폴더 단일화 가능성 검토 |
| D-10 | 개발 하네스(스펙→시나리오→TDD, 게이트, 역할 Agent) | 품질 보증 비용 | 새 저장소에서 채택 범위 결정(NFR-09) |

---

## 13. 용어집

| 용어 | 뜻 |
| --- | --- |
| DC | Domain Controller, Active Directory 도메인 컨트롤러 |
| LSASS | Local Security Authority Subsystem Service. AD DS(ntdsai.dll)가 이 프로세스 안에서 LDAP를 처리 |
| Detours | Microsoft 인라인 hook 라이브러리 |
| hook / detour | 함수 입구를 가로채 우리 코드로 돌리는 것. 원래 함수는 trampoline으로 호출 |
| 오프셋(RVA) | ntdsai.dll 모듈 베이스 기준 함수 주소. Windows 업데이트마다 바뀜 |
| 정책 스냅샷 | 규칙·컴파일 표·해시를 한 덩어리로 원자 교체하는 불변 객체 |
| allow 우선 | 맞은 allow가 하나라도 있으면 허용하는 판정 원칙 |
| Overrode | allow가 같은 요청에 맞은 block을 이긴 상태. 항상 감사 |
| except | 규칙 하나에서만 특정 사용자·그룹·IP를 면제하는 조건 |
| fail-open / fail-closed | 실패 시 허용으로 기우는가(hook 예외) / 동작하지 않는 쪽으로 기우는가(주입) |
| Named Pipe | 프로세스 간 통신. 설정(LDAPFW), LDAP 이벤트(LdapFwAgentPipe), RPC 이벤트(RpcFwAgentPipe) |
| WAL | Write-Ahead Log. FASTER Log 기반 디스크 큐, 전송 실패분만 보존 |
| 하이브리드 큐 | 메모리 채널 우선, 실패분만 WAL로 보내는 큐 |
| Collector | gRPC로 이벤트를 받는 수집 서버(클러스터) |
| 포털 | 규칙 배포·제어·상태를 담당하는 관리 서버(WebSocket + REST) |
| RpcFw.conf | RPC 규칙 평문 파일. `fw:`(DLL 규칙), `flt:`(WFP 필터), `; name:`, `; meta` |
| WFP RPC Filters | Windows Filtering Platform의 RPC 필터. rpcFwManager가 `flt:` 줄로 생성 |
| 주입 가시성 | 방화벽 DLL이 빠진 RPC 프로세스를 `/injection`으로 찾아 헬스에 보고하는 기능 |
| PPL | Protected Process Light. 주입할 수 없는 보호 프로세스(lsass(RunAsPPL), csrss 등) |
| 룰셋 해시 | DLL이 판정에 쓴 설정 JSON의 FNV-1a 64 해시. 이벤트마다 실림 |
| DPAPI | Windows 데이터 보호 API. 포털 토큰 암호화에 사용 |
| WDAC | Windows Defender Application Control. 서명되지 않은 DLL 로드를 차단 |

---

## 14. 명명·경로 결정 목록 **[결정 필요]**

레퍼런스 이름을 그대로 쓰지 않을 경우 아래를 함께 정한다. 괄호 안은 레퍼런스 값.

- 제품/설치 폴더 이름 (`LdapFwAgent`)
- Windows 서비스 이름·표시 이름 (`LdapFirewallAgent` / `LDAP Firewall Agent`)
- RPC 매니저 서비스·exe 이름 (`rpcFwManager.exe`)
- 프로필 환경 변수 (`LDAPFW_PROFILE`)
- 레지스트리 벤더/제품 키 (`HKLM\Software\Neoine\LdapFwAgent\Settings`)
- Named Pipe 이름 3종 (`LDAPFW`, `LdapFwAgentPipe`, `RpcFwAgentPipe`) — DLL과 함께 바꿔야 함
- 커널 객체 이름 (`Global\LdapFwUninstalledEvent`, `Global\RpcFwRules`) — DLL·매니저와 함께 바꿔야 함
- Prometheus 메트릭 접두어 (`ldapfw_`)
- Windows 이벤트 로그 소스 (`LdapFirewallAgent`, `RPCFW`)
- protobuf 패키지·C# 네임스페이스 (`com.neoine.collector.grpc.proto`, `LdapFwAgent.Grpc`) — Collector와 함께 바꿔야 함
- MSI 파일명·UpgradeCode (`LdapFwAgent.Installer.msi`)

---

## 15. 참고한 레퍼런스 자료

| 자료 | 이 문서에 반영한 내용 |
| --- | --- |
| `README.md`, `AGENTS.md`, `CLAUDE.md` | 워크스페이스 구조, 빌드 규칙, payload 매핑, 경계 계약 목록, 설계 원칙·구조 제한, 테스트 매핑 |
| `docs/agent-operation-guide.html` | 설치 속성, 파일 인벤토리, 서비스 운영, 설정 키 표, 정책 파일, 로그, 통신·인증서, 큐·디스크, 장애 런북 |
| `docs/agent-dev-guide.html` | 런타임 아키텍처, 프로젝트 책임, 빌드·서명, MSI payload, 설정 로딩, 규칙 평가 요약, proto 계약, Installer 구현, 버전, 회귀 시나리오 |
| `docs/core-code-analysis.html` | 주입 순서, 오프셋 알고리즘, 설정 파이프 프로토콜, hook 목록·차단 방법, hookGuard, 판정 알고리즘(compile/evaluate/직접 확인/필터 포함), 이벤트 JSON, pipeTransport, 하이브리드 큐, 수명·실패 동작 |
| `docs/rule-matching-redesign-user-guide.html` | allow 우선, 미매칭 허용+감사, audit 독립, LDAP except·조건 없음·groups·filter, RPC fw:/flt: 변경점, 포털 검증 단계, 성능 수치 |
| `docs/rpc-config-reference.md`, `docs/rpc-websocket-protocol.md` | RPC 규칙 필드, RpcFw.conf 포맷, 메타 줄·이름 줄, push/pull 메시지와 실패 메시지, 봉투 형식 |
| `docs/renew/rpc-injection-visibility.html` | `/injection` 계약, 분류 규칙, 디바운스·판정, HealthInfo 필드, BDD 시나리오 |
| `docs/improve-plan.html` | 메모리 우선 + WAL 폴백 큐 설계 |
| `docs/e2e-test-scenario.html` | 9개 영역 60개 E2E 시나리오, 미결 항목 Q-1~Q-6 |
| `docs/harness-guide.html`, `docs/specs/README.md` | 개발 하네스(SDD→BDD→TDD), 검증 강도, 게이트 |
| `agent/proto/*.proto` | LdapFwEvent·RpcEvent 필드 번호, 서비스 정의, event_type, 클러스터 조회 |
| `agent/src/**` (AgentOptions, HealthInfo, WebSocket 핸들러·페이로드, 모델) | 설정 키 전체와 기본값, 헬스 필드, 메시지 타입 목록, 하트비트·헬스 payload, fail 사유 문구 |
| `contracts/` | RPC 이벤트 JSON·`/injection` 출력 fixture |
| `install/LdapFwAgent.Installer/Package.wxs` | MSI 공개 속성, 서비스 등록, REBOOT 억제 |
| `ldapfw/README.md`, `rpcfw/README.md` | 원본 오픈소스(zeronetworks LDAP Firewall / RPC Firewall)의 목적과 구성 요소 |
