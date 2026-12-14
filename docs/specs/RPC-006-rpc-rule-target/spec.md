# RPC-006 RPC 규칙 파일 하나와 규칙별 `target`

상태: implemented

**쉽게 말하면**: 지금 RPC 규칙은 파일 두 개로 나뉩니다. `rpc-rules.json`(`kind: RpcRuleSet`)은 RPC DLL(`purplex-rpc.dll`)이 판정하고, `rpc-platform-filters.json`(`kind: RpcPlatformFilterSet`)은 에이전트가 Windows 내장 RPC 필터로 옮깁니다. 이 스펙은 두 파일을 `rpc-rules.json` 하나로 합치고, 규칙마다 새 키 `target`으로 "어느 층이 이 규칙을 쓰는지"(`dll`, `platform`, `both`)를 적게 합니다. `target`을 적지 않은 지금의 `rpc-rules.json`은 바이트와 해시까지 그대로 동작하고, `RpcPlatformFilterSet` 문서 종류와 설정 키 `RpcPlatformFiltersPath`는 없어집니다.

- 배경: 사용자 요청(2026-12-14, `artifacts/rpc-target/00-input.md`). 메인 세션이 사용자 위임(2026-11-04)으로 정한 결정 D1~D11을 동작 규칙으로 옮겼습니다. 이 스펙은 결정을 다시 하지 않습니다. 결정이 말하지 않은 세부(키 위치, 오류 문구 등)만 9절에 권장안과 함께 적었습니다.
- 선행 스펙: RULE-001(검증·정규화·오류 문구), RULE-002(정책 컴파일과 허용 우선), RPC-004(`rpc-rules.json` 감시), RPC-005(Windows 내장 RPC 필터), PORTAL-002(포털 배포·조회), INS-002(설치 예시 규칙), LDAP-008(`platform-input-limits` 예시).
- 관련 기준 문서: PRD 5.3·5.3.5절, FR-RPC-04·05·06, FR-RULE-19, 부록 A.5·B.3; `docs/dev/rule-format.md`, `docs/dev/rules-abi.md`, `docs/dev/rule-semantics.md`, `docs/operations.md`.

## 1. 목표 / 범위 밖

목표는 (1) `RpcRuleSet` 규칙의 `target` 키와 검증·정규화, (2) DLL 판정에서 `platform` 전용 규칙 빼기, (3) Windows 필터 계획에 `platform`·`both` 규칙만 쓰기, (4) 파일·설정 키·문서 종류 하나로 줄이기, (5) 포털 배포와 업그레이드에서 달라지는 결과를 정하는 것입니다.

| 범위 밖 | 이유 |
| --- | --- |
| 옛 `rpc-platform-filters.json`을 읽거나 옮겨 주는 코드 | 정식 출시 전이라 호환 코드를 두지 않습니다(D10). 옮기는 방법은 운영 문서에 적습니다 |
| 포털 메시지 형식, 공유 메모리·이벤트 파이프 형식, hook 껍데기(`purplex-rpc/host`) | 바뀌지 않습니다. DLL은 지금처럼 정규화 문서를 받아 `purplex-rules`로 컴파일합니다 |
| Windows 필터 적용 방식(트랜잭션, 가중치, 조건 옮기기, `filters` 명령) | RPC-005 그대로입니다 |
| `LdapRuleSet`의 층 나누기 | LDAP에는 Windows 층이 없습니다(D2) |

## 2. 용어

- **층**: RPC 호출을 판정하는 자리입니다. "DLL 층"은 RPC 프로세스에 주입된 `purplex-rpc.dll`이고, "Windows 층"은 에이전트가 만든 Windows 내장 RPC 필터입니다(RPC-005 2절의 WFP).
- **`target`**: 규칙 하나가 어느 층에 쓰이는지 적는 키입니다. `dll`은 DLL 층만, `platform`은 Windows 층만, `both`는 두 층 모두입니다.
- **Windows 대상 규칙**: `target`이 `platform`이나 `both`인 규칙입니다. **DLL 대상 규칙**은 `target`이 `dll`(생략 포함)이나 `both`인 규칙입니다.

## 3. 동작 규칙

### 3.1 문서 형식 (purplex-rules)

- BR-1: `purplex-rules`는 `RpcRuleSet` 규칙에서 선택 키 `target`을 받습니다. 값은 `dll`, `platform`, `both`이고 `action`처럼 대소문자를 가리지 않습니다(`"Both"`도 받음). 생략하면 `dll`입니다(D2).
- BR-2: `target`이 문자열인데 세 값이 아니면(빈 문자열 포함) 오류 `rules[<i>].target: dll, platform, both 중 하나여야 합니다 (<값>)`입니다. 문자열이 아니거나 `null`이면 RULE-001 BR-19의 타입 오류 `rules[<i>].target: 타입이 맞지 않습니다 (기대 문자열, 실제 <타입>)`입니다.
- BR-3: `LdapRuleSet` 규칙의 `target`은 RULE-001 BR-17대로 `rules[<i>].target: LdapRuleSet에서는 사용할 수 없는 키입니다` 오류입니다.
- BR-4: `purplex-rules`는 Windows 대상 규칙의 `protocol`에 옛 `RpcPlatformFilterSet` 검증을 씁니다. 곧 `ncacn_ip_tcp`, `ncacn_np`, `ncacn_http`, `ncalrpc`, `remote`만 받고, 그 밖은 `rules[<i>].match.protocol: ncacn_ip_tcp, ncacn_np, ncacn_http, ncalrpc, remote 중 하나여야 합니다 (<값>)` 오류입니다. `dll` 규칙의 `protocol`은 지금처럼 형식을 따지지 않고 소문자로 적습니다(D3).
  - 규칙 안에서 `target`이 `match`보다 뒤에 있어도 결과가 같습니다.
  - `target` 값이 틀린 규칙은 BR-2 오류 하나만 내고 `protocol`은 `dll` 규칙처럼 봅니다. 오류 하나가 다른 오류를 줄줄이 만들지 않게 하려는 것입니다.
- BR-5: `target`이 `both`인 규칙의 `protocol`이 `remote`이면 오류 `rules[<i>].match.protocol: target이 both인 규칙에는 remote를 쓸 수 없습니다 (platform으로 쓰세요)`입니다. DLL은 프로토콜 이름에 글자가 들어 있는지로 비교하므로(PRD A.5.1) `remote`에 맞는 호출이 없어, 운영자가 모르는 사이에 DLL 층 보호가 빠지기 때문입니다(D3).
- BR-6: `verbose`는 모든 `target`에서 받고, 정규화 문서에 지금처럼 늘 적습니다. DLL만 이 값을 쓰고 Windows 층은 무시합니다(D3).
- BR-7: 그 밖의 검증(조건 없는 allow 거부, SDDL 별칭 조회, 규칙 수 상한 등)은 `target`과 관계없이 RULE-001 그대로입니다.
- BR-8: 정규화 문서는 `target`이 `dll`이 아닐 때만 `"target":"platform"` 또는 `"target":"both"`를 적습니다. 자리는 규칙의 `verbose` 바로 뒤, `match` 앞입니다(Q1). 그래서 `target`이 없거나 `dll`인 문서는 지금과 바이트·해시가 같습니다(D6).
  - 예: `{"action":"Block","target":"PLATFORM","match":{"uuid":"…"}}` → `{"action":"block","audit":true,"verbose":false,"target":"platform","match":{"uuid":"…"}}`. `"target":"dll"`을 적은 규칙은 키가 빠집니다.
- BR-9: 문서 종류 `RpcPlatformFilterSet`은 없어집니다(D1). 이 `kind`를 쓴 문서는 `kind: 알 수 없는 문서 종류입니다 (RpcPlatformFilterSet)`로 거부됩니다. C 상수 `PURPLEX_RULES_KIND_RPC_PLATFORM_FILTER_SET`(3)을 지우고, 기대 kind 3을 넘긴 `purplex_rules_validate`·`purplex_rules_normalize`는 인수 오류(-1)입니다. ABI 버전은 1 그대로입니다(Q2).

### 3.2 DLL 층 판정

- BR-10: `purplex_rules_policy_compile`은 `target`이 `platform`인 규칙을 allow 묶음에도 block 묶음에도 넣지 않습니다(D5). 그래서 그 규칙은 어떤 호출에도 맞지 않고, 판정의 대표 규칙(`matched_rule`)이나 면제 규칙이 되지 않습니다. 허용 우선(RULE-002)은 DLL 대상 규칙끼리만 따집니다(D4).
  - 예: (0) `platform` allow `uuid=REG, ip=10.0.70.5`, (1) `dll` block `uuid=REG`이면, 10.0.70.5의 REG 호출은 DLL에서 block이고 대표 규칙은 1입니다.
- BR-11: 규칙 번호는 파일 위치 그대로입니다. `purplex_rules_policy_rule_count`는 모든 규칙 수이고, `purplex_rules_policy_rule_name(i)`은 파일의 `rules[i]` 이름입니다. 그래서 RPC 이벤트의 규칙 이름이 어긋나지 않고, C ABI 판정 함수와 DLL이 같은 결과를 냅니다(D5).
- BR-12: `both`인 조건 없는 block은 DLL 층에서 지금처럼 적용됩니다. Windows 층에서만 빠집니다(BR-15).

### 3.3 Windows 층 (에이전트)

- BR-13: 에이전트는 Windows 필터 처리에서 `RpcRulesPath` 파일을 기대 kind 2(`RpcRuleSet`)로 검증·정규화합니다. RPC-005 BR-1의 파일과 kind를 바꾸는 것이고, 검증 오류·로그·상태 사유 처리는 RPC-005 그대로입니다(D1).
- BR-14: 에이전트는 정규화 문서에서 규칙마다 `target`을 읽습니다. 키가 없으면 `dll`입니다. `dll`·`platform`·`both`가 아니거나 문자열이 아니면 RPC-005 BR-3의 "정규화 문서를 읽지 못함"이고 위치는 `rules[<i>].target`입니다. `dll` 규칙은 `target` 말고 다른 자리를 읽지 않습니다. `dll` 규칙의 `protocol`은 아무 글자나 될 수 있기 때문입니다.
- BR-15: 필터 계획은 Windows 대상 규칙만 씁니다(D7). 규칙 위치 `rules[<i>]`와 표시 이름은 파일 속 위치 그대로입니다. `dll` 규칙은 판정·기록 필터에도, 만들지 않은 규칙 목록에도 들지 않습니다. 조건 없는 block과 Windows가 받지 않는 opnum 규칙은 RPC-005 BR-8·BR-9대로 Windows 층에서만 빠집니다.
  - 예: (0) `dll` "DCSync 차단", (1) `platform` block EFS, (2) `both` allow REG `ip=10.0.70.5`, (3) `both` block REG TCP이면 계획은 `allow 3 …| 원격 레지스트리 허용 - 관리 서버`(설명 `rules[2]`), `block 2 …`(`rules[1]`), `block 1 …`(`rules[3]`)입니다.
- BR-16: 정상 문서에 Windows 대상 규칙이 하나도 없으면(`rules: []` 포함) 에이전트는 RPC-005의 `rules: []`처럼 우리 필터를 지우고 로그 L4의 원인은 `규칙 없음`입니다. 파일 없음은 지우고, 깨진 파일은 이전 필터를 둡니다(RPC-005 BR-21 그대로).
- BR-17: 로그 L1의 `<r>`은 Windows 대상 규칙 수입니다. `<h>`는 지금처럼 정규화 문서 전체의 해시입니다. 그 밖의 로그 L1~L12와 사유 R1~R5의 글자는 바뀌지 않습니다(Q3).

### 3.4 파일, 설정, 배포, 설치

- BR-18: DLL용 처리(RPC-004 BR-17)와 Windows 필터 처리(RPC-005 BR-23~27)는 지금처럼 따로 돌고, 같은 `RpcRulesPath` 파일을 각자 감시합니다(D8). 서로의 처리를 부르지 않고, 비교 기준(같은 바이트면 건너뜀)도 각자 둡니다. 그래서 `dll` 규칙만 바뀌어도 Windows 층은 같은 계획을 한 트랜잭션으로 다시 적용합니다. 보호가 비는 순간은 없습니다.
- BR-19: 설정 키 `RpcPlatformFiltersPath`는 없어집니다(D1). 설정 파일에 이 키가 남아 있으면 에이전트는 지금의 알 수 없는 키 처리대로 경고 `알 수 없는 설정 키를 무시합니다: Agent:RpcPlatformFiltersPath`를 남기고 계속합니다.
- BR-20: 에이전트는 옛 `rpc-platform-filters.json`을 읽지도, 지우지도, 바꾸지도 않습니다(D10). 업그레이드 뒤 첫 시작에서 `rpc-rules.json`에 Windows 대상 규칙이 없으면 BR-16대로 이전 버전이 만든 우리 필터가 지워집니다.
- BR-21: 포털 RPC 배포는 `rpc-rules.json` 전체를 바꿉니다. 배포 뒤의 Windows 필터 다시 처리(PORTAL-002 BR-17)는 이제 배포한 그 파일을 읽습니다. 배포 문서에 Windows 대상 규칙이 없으면 우리 필터가 지워지고 응답은 성공(M2)입니다(PORTAL-002 BR-18의 "지우기 성공은 성공", D9). 뒤따르는 파일 감시 알림은 같은 바이트라 건너뜁니다(RPC-005 BR-25).
- BR-22: 포털 조회 응답은 파일 내용 그대로라 `target`도 함께 갑니다. 포털 메시지 형식은 바뀌지 않습니다(D9).
- BR-23: `setup`은 바뀌지 않습니다. 예시 규칙은 19개 그대로이고, `samples\b3.json`의 내용만 4.3절대로 바뀝니다(D11).

## 4. 경계 계약

### 4.1 계약 목록

| 계약 | 쓰는 쪽 | 읽는 쪽 | 변경 |
| --- | --- | --- | --- |
| 규칙 JSON `RpcRuleSet`의 `target` | 운영자·포털 | `purplex-rules/core`(`rule_reader.cpp`, `rpc_conditions.cpp`) | 새 키(BR-1~BR-7) |
| 정규화 `RpcRuleSet` 바이트 | `purplex-rules/core/canonical_writer.cpp` | `purplex-rpc.dll`(공유 메모리 `Global\PurplexRpcRules`, 재읽기·컴파일), 에이전트 Core `PlatformFilters/`(계획) | 규칙에 `target`(BR-8). 기존 문서 바이트 그대로 |
| `purplex-rules.dll` C 내보내기 | `purplex-rules/core/purplex_rules.h`, `rules_exports.cpp`, `policy_compile.cpp` | 에이전트 `Purplex.Agent.Core/Rules`(P/Invoke), `purplex-rpc/core/rpc_policy.cpp` | kind 3 상수 삭제, 기대 kind 0~2, 컴파일이 `platform` 규칙을 뺌(BR-9~BR-11) |
| 설정 키 `RpcPlatformFiltersPath` | 운영자 | 에이전트 `Purplex.Agent.Core/Settings` | 삭제(BR-19) |
| 예시 `contracts/rules/` | test-engineer | `purplex-rules-tests`, `Purplex.Agent.Core.Tests` | 4.3절 |

- 공유 메모리 머리말, 이벤트 NDJSON, 포털 메시지, `filters` 출력, `injection` 출력은 바뀌지 않습니다.

### 4.2 새 오류 문구와 없어지는 문구 (글자 그대로)

| 구분 | 위치 | 문구 |
| --- | --- | --- |
| 새 | `rules[<i>].target` | `dll, platform, both 중 하나여야 합니다 (<값>)` |
| 새 | `rules[<i>].match.protocol` | `target이 both인 규칙에는 remote를 쓸 수 없습니다 (platform으로 쓰세요)` |
| 없어짐 | `kind` | `Windows 내장 RPC 필터 파일에는 RpcPlatformFilterSet 문서가 필요합니다 (<kind>)` |

### 4.3 예시 파일

- `appendix-b/b3.json`: `kind`를 `RpcRuleSet`으로, 세 규칙에 `"target": "platform"`, `metadata.description`을 `DLL 주입과 무관하게 Windows가 직접 막는 필터`로 바꿉니다(Q4). `manifest.tsv`는 `b3	0	accepted` 그대로입니다.
- `appendix-b/b3.canonical.json`(한 줄): `{"apiVersion":"purplex/v1","kind":"RpcRuleSet","metadata":{"version":null,"updatedAt":"2026-11-04T00:00:00Z","description":"DLL 주입과 무관하게 Windows가 직접 막는 필터"},"rules":[{"name":"EFSRPC 원격 호출 차단","action":"block","audit":true,"verbose":false,"target":"platform","match":{"uuid":"df1941c5-fe89-4e79-bf10-463657acf44d","protocol":"remote"}},{"name":"원격 레지스트리 허용 - 관리 서버","action":"allow","audit":true,"verbose":false,"target":"platform","match":{"uuid":"338cd001-2244-31f1-aaaa-900038001003","ip":"10.0.70.5"}},{"name":"원격 레지스트리 차단 - TCP","action":"block","audit":true,"verbose":false,"target":"platform","match":{"uuid":"338cd001-2244-31f1-aaaa-900038001003","protocol":"ncacn_ip_tcp"}}]}`. `b3.hash`는 새 바이트의 해시, `b3.summary.txt`는 `kind=RpcRuleSet`. `b3.lookups.txt`·`b3.warnings.txt`는 그대로입니다.
- 새 `extra/rpc-target-mixed.json`·`.canonical.json`·`.hash`(설치하지 않음, Q4): BR-15 예의 규칙 4개입니다. (0) "DCSync 차단" block `target` 없음 `uuid=DRS, opnum=3`, (1) "EFSRPC 원격 호출 차단" block `platform` `uuid=EFS, protocol=remote`, (2) "원격 레지스트리 허용 - 관리 서버" allow `both` `uuid=REG, ip=10.0.70.5`, (3) "원격 레지스트리 차단 - TCP" block `both` `uuid=REG, protocol=ncacn_ip_tcp`. 정규화 문서의 0번 규칙에는 `target` 키가 없습니다.
- `extra/platform-input-limits.json`·`.errors.txt`는 지웁니다(문서 종류가 없어짐, LDAP-008 S-06·S-10). 지우기는 사람 확인을 받습니다.

## 5. 비기능·안전

- **포털 배포가 Windows 층을 지울 수 있음(D9)**: 배포 문서에 Windows 대상 규칙이 없으면 우리 Windows 필터가 사라집니다. FR-RPC-05의 "포털 배포와 무관하게 유지"를 뒤집는 안전 방향 변경입니다(8절).
- **업그레이드 때 Windows 층이 빌 수 있음(D10)**: 옛 파일을 읽지 않으므로, 운영자가 규칙을 `rpc-rules.json`으로 옮기기 전까지 Windows 층 보호가 없습니다. 운영 문서에 업그레이드 전 옮기는 절차를 적습니다.
- **재부팅 전의 옛 DLL**: 업그레이드한 서버는 재부팅 전까지 RPC 프로세스에 옛 `purplex-rpc.dll`이 남습니다. 옛 DLL은 `target`이 든 문서를 알 수 없는 키로 거부하고 이전 정책을 둡니다. 에이전트 상태는 `warn`입니다. 운영 문서에 재부팅 순서를 적습니다.
- **깨진 파일**: `rpc-rules.json`이 검증에 실패하면 두 층 모두 이전 상태를 유지합니다(RPC-004 BR-17, RPC-005 BR-21). 한 파일의 오류가 두 층의 갱신을 함께 막습니다.
- **판정 경로**: DLL의 판정 코드는 바뀌지 않고 컴파일 결과만 달라집니다. hook 경로의 할당·잠금은 그대로입니다.
- **비밀**: 이 경로에 포털 토큰이 없습니다. 로그는 RPC-005 BR-43 그대로입니다.

## 6. 수락 기준

- AC-1: `target`이 세 값을 대소문자 없이 받고, `dll`이 아닐 때만 `verbose` 뒤에 소문자로 정규화되며, 기존 `RpcRuleSet` 예시의 바이트·해시가 그대로입니다 → S-01, S-05
- AC-2: 틀린 `target`, `LdapRuleSet`의 `target`, Windows 대상 규칙의 틀린 `protocol`, `both`의 `remote`가 4.2절 문구로 거부됩니다 → S-02, S-03
- AC-3: `RpcPlatformFilterSet` 문서와 기대 kind 3이 거부됩니다 → S-04
- AC-4: DLL 판정은 `platform` 규칙을 보지 않고 규칙 번호·이름은 파일 위치 그대로입니다 → S-06, S-07, S-09
- AC-5: Windows 필터 계획은 Windows 대상 규칙만 파일 위치로 쓰고, `b3`·섞은 예시를 C#과 C++가 같게 읽습니다 → S-08, S-09, S-10, S-11
- AC-6: 에이전트가 정규화 문서의 `target`을 읽고 틀린 값은 위치 `rules[<i>].target`으로 알립니다 → S-12
- AC-7: Windows 대상 규칙이 없으면 우리 필터를 지우고(`규칙 없음`), L1의 규칙 수는 Windows 대상 규칙 수입니다 → S-13, S-14
- AC-8: 두 처리가 같은 `rpc-rules.json`을 따로 읽고, 옛 설정 키·옛 파일은 쓰이지 않습니다 → S-15, S-16, S-17, S-18
- AC-9: 포털 배포는 Windows 대상 규칙을 반영하거나 지우고 성공으로 답하며, 조회에 `target`이 그대로 보입니다 → S-19, S-20
- AC-10: 테스트 DC에서 섞은 파일, 업그레이드, 포털 배포가 위 규칙대로 동작합니다 → S-21, S-22, S-23

## 7. 영향 경계와 담당

| 경계 | 담당 | 테스트 프로젝트 |
| --- | --- | --- |
| 규칙 코어: `target` 검증·정규화, kind 3 삭제, 컴파일 제외 | native-engineer | `purplex-rules-tests`(S-01~S-07), 계약 S-08·S-09 |
| Core: 정규화 문서 읽기·계획·파일 상태·L1, `RuleKind`, 설정 키 | core-engineer | `Purplex.Agent.Core.Tests`(S-10~S-15) |
| Infrastructure·Service: 파일 읽기·감시 경로, 조립 | adapter-engineer | `Purplex.Agent.Service.Tests`(S-16~S-20, 컴파일만, 실행은 사용자 요청 때) |
| 테스트 DC | 사람 | `docs/e2e-test-scenario.md`(S-21~S-23) |

역할별로 고칠 파일(예상)입니다. 범위 밖 파일이 더 필요하면 메인 세션에 알립니다.

- **test-engineer**: 4.3절 예시 파일, `contracts/rules/README.md`; 네이티브 `purplex-rules/tests/`의 `rule_text.h`, `document_head_tests.cpp`, `structure_tests.cpp`, `rpc_value_tests.cpp`, `policy_tests.cpp`, `policy_compile_tests.cpp`, `invalid_argument_tests.cpp`, `input_limit_document_tests.cpp`, `summary_lookup_tests.cpp`와 새 `target` 시험; C# `Core.Tests`의 `PlatformFilters/PlatformDocuments.cs`, `PlatformFilterContractTests.cs`, `PlatformFilterConversionTests.cs`, `PlatformFilterPlanTests.cs`, `Settings/AgentSettingsDefaultsTests.cs`, `Contracts/InputLimitContractTests.cs`; `Service.Tests`의 `Support/PlatformFilterRig.cs`, `PlatformFilterFiles.cs`, `StartPathRig.cs`, `Fakes/FakePlatformFilterEngine.cs`, `Features/PlatformFilter*Feature.cs`(파일 경로·`kind`만), `InstallSetupFeature.cs`(82행), `ValidateWarningsFeature.cs`(b3 확인); `Integration.Tests/PlatformFilters/PlatformFilterSupport.cs`.
- **native-engineer**: `purplex-rules/core/`의 `purplex_rules.h`, `rule_kinds.h`, `document_head.cpp`, `rules_exports.cpp`, `rule_model.h`, `rule_reader.cpp`, `condition_reader.h`, `rpc_conditions.cpp`, `canonical_writer.cpp`, `policy_compile.cpp`. `purplex-rpc`는 바뀌지 않습니다.
- **core-engineer**: `Purplex.Agent.Core/Rules/RuleKind.cs`, `PlatformFilters/`의 `CanonicalRuleReader.cs`, `PlatformFilterDocumentLoader.cs`, `PlatformFilterChangeProcessor.cs`, `PlatformFilterPlanner.cs`, `PlatformFilterReporter.cs`, `Settings/`의 `SettingKeys.cs`, `AgentSettings.cs`, `AgentSettingDefaults.cs`, `AgentSettingsFactory.cs`.
- **adapter-engineer**: `Purplex.Agent.Infrastructure/PlatformFilters/PlatformFilterFileAccess.cs`, `Purplex.Agent.Service/Bootstrap/PlatformFilterWiring.cs`(필요하면).
- **문서(메인 세션)**: 10.2절 목록.

## 8. 승인 지점

1. 스펙 승인(사용자 위임). 9절 질문은 권장안으로 정하고 변경 이력에 남깁니다.
2. **안전 방향 — 사람 확인 권장**: D9(포털 배포로 Windows 층 보호가 사라질 수 있음, BR-21), D10(업그레이드 때 옛 파일을 읽지 않아 Windows 층이 빌 수 있음, BR-20).
3. 경계 계약 변경: 규칙 JSON 키, 정규화 바이트, C ABI 상수 삭제, 설정 키 삭제(4절). 양쪽을 한 변경에서 고칩니다.
4. 파일 삭제: `contracts/rules/extra/platform-input-limits.*`(guard가 확인을 받음).
5. 멈추는 관문: S-21~S-23은 사람이 합니다. 커밋·push는 요청할 때만 합니다.

## 9. 확인 필요 질문

- **Q1. 정규화 문서에서 `target`의 자리?** 권장: `verbose` 바로 뒤, `match` 앞(BR-8). 규칙의 성질을 적는 키들 뒤, 조건 앞이라 읽기 쉽습니다. 대안: 규칙의 맨 끝. 어느 쪽도 기존 바이트는 바뀌지 않습니다.
- **Q2. ABI 버전을 올릴까?** 권장: 1 그대로(BR-9). COLL-001이 함수를 지울 때와 같이, 세 DLL이 한 MSI로 함께 바뀌고 에이전트는 kind 3을 더 넘기지 않습니다. 대안: 2로 올림. 남은 옛 DLL을 바로 드러내지만 버전 검사가 바뀝니다.
- **Q3. 로그·사유의 "Windows 내장 RPC 필터 파일" 글자를 바꿀까?** 권장: 그대로(BR-17). 상태 사유는 포털 응답 M13에도 들어가는 계약이라 바꾸면 영향이 넓습니다. 대안: "RPC 규칙 파일"로 바꿈.
- **Q4. 섞은 예시를 어디에 둘까?** 권장: `contracts/rules/extra/rpc-target-mixed.*`(설치하지 않음), `b3`는 모두 `platform`(4.3절). 예시 규칙 19개와 설치 시험(INS-002)이 그대로입니다. 대안: `b3` 자체를 섞은 예시로 바꿈. 설치 예시 하나로 두 층을 보여 주지만 RPC-005 시험의 b3 기대값이 모두 바뀝니다. `b3`의 `description`은 "운영자 직접 관리"가 더는 맞지 않아 4.3절대로 바꿉니다.

## 10. 바뀌는 기존 스펙과 기준 문서

### 10.1 대체되는 기존 규칙·시나리오

승인 뒤 메인 세션이 각 스펙의 변경 이력에 "RPC-006으로 대체"를 남깁니다.

| 스펙 | 대체되는 규칙·시나리오 | 새 내용 |
| --- | --- | --- |
| RPC-005 | BR-1(파일 `RpcPlatformFiltersPath`, 기대 kind 3), BR-3(읽는 자리), 4.1절 설정 키·`RpcPlatformFilterSet` 행 | BR-13, BR-14, BR-19 |
| RPC-005 | BR-21 표의 `rules: []` 행, 4.4절 L1의 `<r>` | BR-16, BR-17 |
| RPC-005 | BR-22 셋째 줄(운영자만 편집, `.bak` 없음), BR-24(세 파일 감시), BR-28 | BR-18, BR-21. 이 파일은 포털도 쓰고 `.bak`도 생김 |
| RPC-005 | S-01·S-47(b3 내용), S-10~S-39의 시험 파일(경로·`kind`만, 기대값 그대로) | S-08, S-16 |
| RULE-001 | BR-14·BR-15(kind 셋, 기대 kind 1~3), 3.4절 표의 `RpcPlatformFilterSet` 열, BR-44(kind별 `protocol`), 4.3절 규칙 키 순서, 4.4.2절 kind 3 문구, 4.5절 `manifest.tsv` 기대 kind 0~3, Q9 | BR-1~BR-9 |
| RULE-001 | S-04의 기대 kind 3 두 행, S-05·S-14·S-16의 `FILTER[…]` 행, S-21의 b3 행(kind 3 → 2, `RpcRuleSet`), S-44의 b3 | `RPC[…]`+`"target":"platform"`으로 바꿈, S-01~S-04·S-08 |
| RULE-002 | Q16(kind 3 컴파일 안 함), 허용 우선 대상 규칙, S-03의 b3 행 | BR-10·BR-11. S-03 행은 `kind`가 `RpcPlatformFilterSet`인 정규화 모양 → `kind: 알 수 없는 문서 종류입니다 (RpcPlatformFilterSet)` |
| PORTAL-002 | 1절 범위 밖 "`rpc-platform-filters.json` 배포 안 함", BR-17(파일 이름, "서로 다른 파일" 줄), S-62(옛 파일) | BR-21, BR-22, S-23 |
| INS-002 | 1.2절 "`rpc-platform-filters.json` 빈 파일" 행, BR-32의 옛 파일, BR-46의 b3 설명, S-18의 "rpc-platform-filters.json은 없다" 줄(지움) | BR-20, BR-23 |
| LDAP-008 | BR-10·AC-5의 `RpcPlatformFilterSet`, 4.3절 `platform-input-limits` 행, S-06의 `RpcPlatformFilterSet` 행, S-10의 `platform-input-limits` 행(지움) | BR-9 |
| RPC-004 | BR-17의 "세 번째 파일" 줄 | BR-18 |

### 10.2 함께 고칠 기준 문서

- PRD: 4장 그림의 규칙 파일, FR-RPC-04·05(D9로 "포털 배포와 무관"을 지움)·06, FR-RULE-19(파일 두 개), 5.3절 kind 목록, 5.3.5절(`target`으로), 원본 비교 표, 설정 표(`RpcPlatformFiltersPath` 삭제), 7장 계약 표, 폴더 표, 14장 이름 표, 16장 Phase 4 행, A.1 `kind`, A.4·A.5(`target`, `both`+`remote`), B.3(4.3절), 결정 표에 새 D 번호(D1~D11 요약).
- `docs/operations.md`(설정 표, Windows 필터 절, 업그레이드 때 옮기는 절차, D9 주의), `docs/dev/rule-format.md`, `docs/dev/rules-abi.md`(kind 3, 컴파일 제외), `docs/dev/rule-semantics.md`, `docs/glossary.md`(`target`, 층), `AGENTS.md` 계약 표, `contracts/README.md`, `docs/e2e-test-scenario.md`(S-21~S-23), AGT-001 설정 키 표.

## 변경 이력

| 날짜 | 변경 | 사유 |
| --- | --- | --- |
| 2026-12-14 | 초안 작성(draft). 결정 D1~D11을 옮기고 세부 Q1~Q4를 권장안으로 적음 | 사용자 요청, `artifacts/rpc-target/00-input.md` |
| 2026-12-14 | **승인(approved)**. 사용자 위임(2026-11-04)에 따라 메인 세션이 검토하고 Q1~Q4를 모두 권장안대로 결정함(target은 verbose 뒤, ABI 버전 1 유지, 로그·사유 글자 유지, 섞은 예시는 extra/). D9·D10(안전 방향)은 사용자 요청의 "파일 하나"와 원본 동작을 따른 결정이며 최종 보고 "사람 확인 권장"에 올림 | 승인 위임, 스펙 승인 절차 |
| 2026-12-14 | 구현 완료(implemented). 게이트 23/23 통과. functional 테스트와 @manual S-21~S-23은 하지 않음 | `artifacts/rpc-target/final/summary.md` |
