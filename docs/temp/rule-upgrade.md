# LDAP·RPC 방화벽 규칙 확장 기획안

이 문서는 LDAP·RPC 규칙에 어떤 조건과 기능을 더할지 모은 기획 초안입니다. 기존 제품의 코드를 분석해서 썼기 때문에 `FirewallRule`, `RpcFw.conf` 같은 기존 제품의 이름이 나옵니다. 이 이름은 기존 코드를 가리킬 뿐이며 새 코드에는 쓰지 않습니다.

- 작성일: 2026-11-02
- 기준 코드: `ldapfw-agent-new` `develop` (`c4eb134`)
- 성격: 제품 기획 초안입니다. 각 항목은 구현하기 전에 `docs/specs/<ID>/`에 스펙(SDD)과 시나리오(BDD)를 쓰고 승인을 받습니다.

## 1. 현재 규칙 모델

아래 표는 기존 코드의 규칙이 지금 쓸 수 있는 조건을 정리한 것입니다. "조건"은 규칙이 요청과 비교하는 값이고, "처리"는 규칙이 맞았을 때 하는 일입니다.

| 영역 | 조건 | 처리 |
|---|---|---|
| LDAP (`FirewallRule`, `ldapCommon/rules.h`) | operations, ips(IPv4 CIDR), users, groups(SID), dn(접미사), attributes, oid, filter(RFC 4515 구조 비교), scope | action allow/block, audit on/off, except(users/groups/ips, 규칙 하나만 면제) |
| RPC (`RpcFirewallRule`, `rpcPolicy.h`) | uuid, opnum(단일), addr(IPv4/IPv6 CIDR), protocol(부분 문자열), sid | action allow/block, audit, verbose |

표의 CIDR은 IP 주소 범위를 적는 표기입니다. SID는 Windows가 사용자와 그룹을 구분하는 고유 번호입니다. RPC의 uuid는 어떤 RPC 인터페이스인지를 나타내고, opnum은 그 인터페이스 안의 함수 번호입니다.

공통 동작 규칙은 다음과 같습니다(`docs/rule-matching-redesign.html`). 규칙이 맞았다는 것은 요청이 그 규칙의 조건을 모두 만족했다는 뜻입니다.

- allow가 우선합니다. 맞은 allow가 하나라도 있으면 목록 순서와 상관없이 허용합니다.
- 맞은 allow가 없고 block이 맞으면 차단합니다.
- 어느 규칙에도 맞지 않으면 허용하고 감사 기록을 남깁니다. 조건 없는 allow는 거부합니다.
- audit은 action과 독립입니다. allow가 block을 이긴 경우(Overrode)와 except 면제는 항상 이벤트로 남깁니다.

아래 확장안은 이 전제를 바꾸지 않습니다.

## 2. 확장 기획안

확장안은 비용과 위험이 낮은 것부터 세 단계로 나눕니다. 함께 묶을 운영 기능은 2.4절에 따로 적습니다.

### 2.1 1차 — 이벤트에는 있지만 규칙에는 못 쓰는 필드를 조건으로 올리기

DLL이 이미 값을 가지고 있어서 비용과 위험이 가장 낮습니다. 조건 하나를 더할 때 바꿀 곳은 정해져 있습니다. 네이티브 조건 함수 하나, C# 모델과 Validator, 파이프 JSON 또는 `RpcFw.conf` 포맷, 양쪽 테스트와 `contracts/` fixture(양쪽 테스트가 함께 읽는 예시 파일)입니다.

| # | 항목 | 영역 | 내용 | 비고 |
|---|---|---|---|---|
| 1-1 | `authnLevel` 최소값 | RPC | RPC 호출의 인증 수준이 `PKT_PRIVACY`(내용까지 암호화) 미만이면 차단합니다. 인터페이스별로 암호화와 무결성을 강제합니다 | 이벤트 `AuthnLevel`이 소스 |
| 1-2 | `authnSvc` 허용 목록 | RPC | Kerberos만 허용하고 NTLM을 차단합니다 | NTLM 릴레이(가로챈 인증을 다른 서버에 쓰는 공격)·코어시브 인증(서버가 공격자에게 인증하게 만드는 공격) 대응 |
| 1-3 | `endpoint` / `processName` | RPC | named pipe 이름(`\pipe\spoolss`, `\pipe\efsrpc`)이나 호스트 프로세스(`spoolsv.exe`)로 규칙의 범위를 지정합니다 | 같은 UUID가 여러 프로세스에 뜰 때 필요 |
| 1-4 | `opnum` 목록·범위 | RPC | 지금은 단일값만 씁니다. SAMR(계정 관리 RPC 인터페이스)의 쓰기 계열 opnum을 한 규칙에 묶습니다 | conf 줄이 공백 구분이라 쉼표 구분자 도입 필요 |
| 1-5 | modify 변경 종류·값 조건 | LDAP | `userAccountControl`의 `DONT_REQ_PREAUTH`(AS-REP roasting 공격에 쓰임), `TRUSTED_FOR_DELEGATION` 비트 설정을 탐지합니다. `msDS-AllowedToActOnBehalfOfOtherIdentity`·`servicePrincipalName`·`scriptPath` 값 쓰기도 탐지합니다 | wire 구조(`ldapWireTypes.h`, 네트워크로 오가는 형식)에 값이 이미 있음. 지정 속성·크기 상한 안에서만 읽고 `unicodePwd` 등 비밀값은 제외 목록 |
| 1-6 | modifydn 목적지(`newDn`) | LDAP | 객체를 OU(AD에서 객체를 묶는 조직 단위) 밖으로 이동시키는 요청을 차단합니다 | 현재 dn 조건은 원본 DN만 봄 |
| 1-7 | 요청 속성 전체(`*`) 조건 | LDAP | 속성을 지정하지 않은 검색(정찰 도구의 특성)을 조건으로 씁니다 | 현재 Attributes는 "하나라도 있으면"이라 표현 불가 |
| 1-8 | IPv6 CIDR | LDAP | `isIPInSubnet`이 IPv4만 지원합니다. RPC 파서(`parseAddressRange`)와 맞춥니다 | 파서 수준 변경 |

### 2.2 2차 — 규칙에 상태나 시간을 더하는 새 종류

"네이티브 변경" 칸은 C++ DLL을 고쳐야 하는지를 뜻합니다. 표의 DCSync는 DC인 척하며 계정의 비밀번호 해시를 복제해 가는 공격이고, BloodHound는 LDAP으로 AD를 훑는 정찰 도구입니다.

| # | 항목 | 내용 | 네이티브 변경 | 주의 |
|---|---|---|---|---|
| 2-1 | 빈도 규칙(rate) | 같은 (주체, IP)가 N초 안에 M회 나타나면 차단하거나 경보를 냅니다. DCSync 반복, BloodHound식 subtree 검색 폭주를 탐지합니다 | 있음 (상한 있는 카운터 표) | hook 경로(요청마다 hook 안에서 도는 코드) 규칙: 힙 할당 없음, 상한, 넘칠 때 드롭 정책을 스펙에 명시 |
| 2-2 | 시간 창(schedule) | 업무 시간 외에만 block, 점검 창에만 allow | 있음 (조건 하나) | 시계 소스·시간대를 경계 계약으로 정함 |
| 2-3 | 만료(expires) | 임시 allow가 지정 시각에 자동으로 사라집니다 | 없음 (에이전트가 만료 규칙을 DLL에 보내지 않음) | allow 우선 구조에서 잊힌 allow가 가장 큰 구멍 |
| 2-4 | dry-run(모의 차단) | `action: block, mode: simulate`이면 실제로는 허용하고 이벤트에 "차단됐을 것"으로 표시합니다 | 있음 (판정 결과 플래그) | 배포 전 영향 평가. Overrode와 같은 전달 경로 |
| 2-5 | 부정 조건 | `not_users`, `not_ips` 등 "이것 빼고" 조건입니다 | 있음 | except(규칙 하나 면제)를 정식 부정 조건으로 일반화 |
| 2-6 | 이름 있는 집합(named sets) | `@Tier0Admins`, `@DomainControllers`, `@JumpHosts`를 한 번 정의해 여러 규칙에서 참조합니다 | 없음 (에이전트가 전개해 DLL에 전달) | 운영 오류 감소 효과 큼 |
| 2-7 | LDAP 바인드 보안 조건 | 바인드(LDAP 연결의 인증 단계)를 조건으로 씁니다. 서명 없는 바인드, simple bind 평문, 채널 바인딩 없음이 대상입니다 | 있음 | `SetSecurityContextAtts` hook에서 연결 속성을 `ConnectionRegistry`에 기록. 조사 선행 |

### 2.3 3차 — 공격 패턴 수준 규칙

효과는 가장 크지만 위험과 비용도 가장 큽니다. 그래서 `docs/renew/`에 설계 문서부터 씁니다.

| # | 항목 | 내용 | 위치 | 위험 |
|---|---|---|---|---|
| 3-1 | 시퀀스·상관 규칙 | LDAP·RPC를 가로지르는 패턴을 잡습니다. DCShadow(nTDSDSA add 뒤 SPN modify), PetitPotam(EFSRPC 호출 뒤 NTLM 인증)이 대상입니다 | 에이전트가 이벤트 스트림에서 판정해 경보를 내거나 후속 규칙을 push | DLL 변경 없음. 지연 탐지라 차단보다 경보에 적합 |
| 3-2 | RPC 인자 검사 | `DRSGetNCChanges` 대상 NC, EFSRPC 경로의 UNC 유무 등 NDR(RPC 인자의 바이트 형식) 인자를 해석합니다 | DLL (인터페이스별 파서) | RPC 호스트 안에서 동작. 극소수 opnum만 선별 |
| 3-3 | 응답 필드 가림(redaction) | 검색은 허용하되 `ms-Mcs-AdmPwd`, `msDS-ManagedPassword`만 응답에서 제거합니다 | DLL (응답 경로 hook 신규) | 현재 아키텍처에서 가장 먼 항목 |

### 2.4 함께 묶을 운영 기능

- 규칙별 심각도 태그: 이벤트 `Level`을 규칙이 정합니다. 지금은 block이면 Warning으로 고정입니다.
- 규칙 히트 카운터: 한 번도 맞지 않은 규칙을 포털에서 표시합니다.
- 템플릿 프로필: "DCSync 보호", "정찰 탐지", "NTLM 제거" 같은 규칙 묶음을 한 번에 배포합니다(`rpcfw/Configuration_templates/`가 출발점입니다).
- 오프라인 충돌 분석기: 도달할 수 없는 규칙, 서로 가리는 규칙, 예외가 뚫는 범위를 추론합니다(`rule-matching-redesign.html`에 CLIPS 활용으로 언급되어 있습니다).

## 3. 권장 순서와 주의점

권장 순서는 다음과 같습니다.

1. **1차 전체**를 먼저 합니다. 항목별 변경 범위가 닫혀 있고, 템플릿 품질이 바로 올라갑니다.
2. **2-3 만료, 2-6 named sets, 2-4 dry-run**은 에이전트 쪽 변경이 대부분이라 1차와 병행합니다.
3. **2-1 빈도 규칙, 2-7 바인드 보안 조건**은 hook 경로에 상태가 들어갑니다. 그래서 `native-hook-safety` 기준으로 스펙 단계에서 fail-open(문제가 생기면 요청을 허용하는 동작) 정책을 먼저 정합니다.
4. **3차**는 별도 설계 문서부터 시작합니다.

공통 주의점:

- 모든 항목이 C#↔C++ 경계(파이프 JSON, `RpcFw.conf` 줄 형식, 공유 메모리, 규칙의 뜻)를 건드립니다. 양쪽을 한 변경에서 고치고 `contracts/` fixture를 함께 갱신합니다.
- 부정 조건과 요구 조건(authnLevel 최소값 등)은 allow 우선 구조와 어떻게 맞물리는지 스펙에 명시합니다. 예: "PKT_PRIVACY 미만 차단"은 block 규칙으로 표현해야 allow가 이기는 구조와 충돌하지 않습니다.
- 새 조건은 찾아보기표(`policyIndex`, `rpcPolicyIndex`)에 넣지 않고 직접 확인 단계에만 두는 것으로 시작합니다. 찾아보기표는 비교할 후보를 빼기만 하므로 판정 정확성에 영향이 없습니다.
