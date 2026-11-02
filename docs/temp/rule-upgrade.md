# LDAP·RPC 방화벽 규칙 확장 기획안

- 작성일: 2026-11-02
- 기준 코드: `ldapfw-agent-new` `develop` (`c4eb134`)
- 성격: 제품 기획 초안. 구현 전 각 항목은 `docs/specs/<ID>/`에 스펙(SDD)·시나리오(BDD)를 쓰고 승인을 받는다.

## 1. 현재 규칙 모델

| 영역 | 조건 | 처리 |
|---|---|---|
| LDAP (`FirewallRule`, `ldapCommon/rules.h`) | operations, ips(IPv4 CIDR), users, groups(SID), dn(접미사), attributes, oid, filter(RFC 4515 구조 비교), scope | action allow/block, audit on/off, except(users/groups/ips, 규칙 하나만 면제) |
| RPC (`RpcFirewallRule`, `rpcPolicy.h`) | uuid, opnum(단일), addr(IPv4/IPv6 CIDR), protocol(부분 문자열), sid | action allow/block, audit, verbose |

공통 의미론(`docs/rule-matching-redesign.html`):

- allow 우선. 맞은 allow가 하나라도 있으면 목록 순서와 무관하게 허용한다.
- 맞은 allow가 없고 block이 맞으면 차단한다.
- 어느 규칙에도 맞지 않으면 허용 + 감사한다. 조건 없는 allow는 거부한다.
- audit은 action과 독립이다. allow가 block을 이긴 경우(Overrode)와 except 면제는 항상 이벤트로 남긴다.

아래 확장안은 이 전제를 바꾸지 않는다.

## 2. 확장 기획안

### 2.1 1차 — 이벤트에는 있지만 규칙에는 못 쓰는 필드를 조건으로 승격

DLL이 이미 값을 가지고 있어 비용과 위험이 가장 낮다. 조건 하나당 변경 범위가 정해져 있다:
네이티브 조건 함수 하나, C# 모델·Validator, 파이프 JSON 또는 `RpcFw.conf` 포맷, 양쪽 테스트와 `contracts/` fixture.

| # | 항목 | 영역 | 내용 | 비고 |
|---|---|---|---|---|
| 1-1 | `authnLevel` 최소값 | RPC | `PKT_PRIVACY` 미만 호출 차단. 인터페이스별로 암호화·무결성 강제 | 이벤트 `AuthnLevel`이 소스 |
| 1-2 | `authnSvc` 허용 목록 | RPC | Kerberos만 허용, NTLM 차단 | NTLM 릴레이·코어시브 인증 대응 |
| 1-3 | `endpoint` / `processName` | RPC | named pipe 이름(`\pipe\spoolss`, `\pipe\efsrpc`)·호스트 프로세스(`spoolsv.exe`)로 범위 지정 | 같은 UUID가 여러 프로세스에 뜰 때 필요 |
| 1-4 | `opnum` 목록·범위 | RPC | 지금은 단일값. SAMR 쓰기 계열 opnum을 한 규칙에 묶기 | conf 줄이 공백 구분이라 쉼표 구분자 도입 필요 |
| 1-5 | modify 변경 종류·값 조건 | LDAP | `userAccountControl`의 `DONT_REQ_PREAUTH`(AS-REP roasting), `TRUSTED_FOR_DELEGATION` 비트 설정, `msDS-AllowedToActOnBehalfOfOtherIdentity`·`servicePrincipalName`·`scriptPath` 값 쓰기 탐지 | wire 구조(`ldapWireTypes.h`)에 값이 이미 있음. 지정 속성·크기 상한 안에서만 읽고 `unicodePwd` 등 비밀값은 제외 목록 |
| 1-6 | modifydn 목적지(`newDn`) | LDAP | 객체를 OU 밖으로 이동시키는 요청 차단 | 현재 dn 조건은 원본 DN만 봄 |
| 1-7 | 요청 속성 전체(`*`) 조건 | LDAP | 속성 미지정 검색(정찰 도구 특성)을 조건으로 | 현재 Attributes는 "하나라도 있으면"이라 표현 불가 |
| 1-8 | IPv6 CIDR | LDAP | `isIPInSubnet`이 IPv4만 지원. RPC 파서(`parseAddressRange`)와 맞추기 | 파서 수준 변경 |

### 2.2 2차 — 규칙에 상태나 시간을 더하는 새 종류

| # | 항목 | 내용 | 네이티브 변경 | 주의 |
|---|---|---|---|---|
| 2-1 | 빈도 규칙(rate) | 같은 (주체, IP)가 N초 안에 M회 → 차단 또는 경보. DCSync 반복, BloodHound식 subtree 검색 폭주 탐지 | 있음 (상한 있는 카운터 표) | hook 경로 규칙: 힙 할당 없음, 상한, 넘칠 때 드롭 정책을 스펙에 명시 |
| 2-2 | 시간 창(schedule) | 업무 시간 외에만 block, 점검 창에만 allow | 있음 (조건 하나) | 시계 소스·시간대를 경계 계약으로 정함 |
| 2-3 | 만료(expires) | 임시 allow가 지정 시각에 자동 소멸 | 없음 (에이전트가 만료 규칙을 DLL에 보내지 않음) | allow 우선 구조에서 잊힌 allow가 가장 큰 구멍 |
| 2-4 | dry-run(모의 차단) | `action: block, mode: simulate` → 실제 허용, 이벤트에 "차단됐을 것" 표시 | 있음 (판정 결과 플래그) | 배포 전 영향 평가. Overrode와 같은 전달 경로 |
| 2-5 | 부정 조건 | `not_users`, `not_ips` 등 "이것 빼고" | 있음 | except(규칙 하나 면제)를 정식 부정 조건으로 일반화 |
| 2-6 | 이름 있는 집합(named sets) | `@Tier0Admins`, `@DomainControllers`, `@JumpHosts`를 한 번 정의해 여러 규칙에서 참조 | 없음 (에이전트가 전개해 DLL에 전달) | 운영 오류 감소 효과 큼 |
| 2-7 | LDAP 바인드 보안 조건 | 서명 없는 바인드, simple bind 평문, 채널 바인딩 없음 | 있음 | `SetSecurityContextAtts` hook에서 연결 속성을 `ConnectionRegistry`에 기록. 조사 선행 |

### 2.3 3차 — 공격 패턴 수준 규칙

효과는 가장 크지만 위험과 비용도 가장 크다. `docs/renew/`에 설계 문서부터 쓴다.

| # | 항목 | 내용 | 위치 | 위험 |
|---|---|---|---|---|
| 3-1 | 시퀀스·상관 규칙 | LDAP·RPC를 가로지르는 패턴. DCShadow(nTDSDSA add 뒤 SPN modify), PetitPotam(EFSRPC 호출 뒤 NTLM 인증) | 에이전트가 이벤트 스트림에서 판정, 경보 또는 후속 규칙 push | DLL 변경 없음. 지연 탐지라 차단보다 경보에 적합 |
| 3-2 | RPC 인자 검사 | `DRSGetNCChanges` 대상 NC, EFSRPC 경로의 UNC 유무 등 NDR 인자 해석 | DLL (인터페이스별 파서) | RPC 호스트 안에서 동작. 극소수 opnum만 선별 |
| 3-3 | 응답 필드 가림(redaction) | 검색은 허용하되 `ms-Mcs-AdmPwd`, `msDS-ManagedPassword`만 응답에서 제거 | DLL (응답 경로 hook 신규) | 현재 아키텍처에서 가장 먼 항목 |

### 2.4 함께 묶을 운영 기능

- 규칙별 심각도 태그: 이벤트 `Level`을 규칙이 정한다(지금은 block이면 Warning 고정).
- 규칙 히트 카운터: 한 번도 맞지 않은 규칙을 포털에서 표시한다.
- 템플릿 프로필: "DCSync 보호", "정찰 탐지", "NTLM 제거" 같은 규칙 묶음을 한 번에 배포한다 (`rpcfw/Configuration_templates/`가 출발점).
- 오프라인 충돌 분석기: 도달 불가 규칙, 서로 가리는 규칙, 예외가 뚫는 범위 추론 (`rule-matching-redesign.html`에 CLIPS 활용으로 언급됨).

## 3. 권장 순서와 주의점

1. **1차 전체**를 먼저 한다. 항목별 변경 범위가 닫혀 있고, 템플릿 품질이 바로 올라간다.
2. **2-3 만료, 2-6 named sets, 2-4 dry-run**은 에이전트 쪽 변경이 대부분이라 1차와 병행한다.
3. **2-1 빈도 규칙, 2-7 바인드 보안 조건**은 hook 경로에 상태가 들어간다. `native-hook-safety` 기준으로 스펙 단계에서 fail-open 정책을 먼저 정한다.
4. **3차**는 별도 설계 문서부터 시작한다.

공통 주의점:

- 모든 항목이 C#↔C++ 경계(파이프 JSON, `RpcFw.conf` 줄 형식, 공유 메모리, 규칙 의미론)를 건드린다. 양쪽을 한 변경에서 고치고 `contracts/` fixture를 함께 갱신한다.
- 부정 조건·요구 조건(authnLevel 최소값 등)은 allow 우선 구조와의 상호작용을 스펙에 명시한다. 예: "PKT_PRIVACY 미만 차단"은 block 규칙으로 표현해야 allow가 이기는 구조와 충돌하지 않는다.
- 새 조건은 찾아보기표(`policyIndex`, `rpcPolicyIndex`)에 넣지 않고 직접 확인 단계에만 두는 것으로 시작한다. 표는 후보를 빼기만 하므로 판정 정확성에 영향이 없다.
