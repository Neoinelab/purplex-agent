# RULE-002 규칙 판정 엔진 (purplex-rules, Phase 1 후반)

상태: implemented

**쉽게 말하면**: 이 스펙은 LDAP 요청이나 RPC 호출이 들어올 때 규칙들과 비교해 허용할지 차단할지 정하는 판정 엔진을 만듭니다. 판정은 서버의 핵심 프로세스 안에서 요청마다 돌기 때문에 빠르고, 잠금이나 파일 읽기 없이 안전해야 합니다. 이 스펙으로 `purplex-rules.dll`에 판정 함수가 생기고, 다음 개발 단계(Phase 2·3)에서 만드는 후킹 DLL(서버 프로세스 안에서 요청을 가로채는 DLL)이 이 함수의 결과대로 요청을 허용하거나 막습니다.

- 배경: 이 스펙은 PRD 16.2 Phase 1(규칙 코어)의 두 번째 절반입니다. RULE-001이 만든 **정규화 문서**(표기만 다르면 언제나 같은 바이트가 되도록 표기를 맞춘 규칙 문서)를 받아 **변하지 않는 컴파일된 정책(스냅샷)**으로 바꿉니다. 정책은 판정하기 좋게 바꾼 메모리 안의 데이터이고, 스냅샷은 다 만든 뒤에는 바뀌지 않는 데이터라는 뜻입니다. 그리고 LDAP 요청이나 RPC 호출 하나마다 허용/차단, 기록 여부, 대표 규칙을 정합니다. 이 코드는 후킹 DLL(Phase 2·3)이 LSASS(도메인 컨트롤러에서 로그인을 처리하는 프로세스)와 RPC 프로세스 안에서 요청마다 부릅니다. 그래서 판정 경로에는 잠금, I/O, 외부 조회가 없어야 합니다(FR-LDAP-14). 에이전트(C#)는 판정하지 않습니다(D-1).
- 크기: **대**입니다. 변경 크기는 소·중·대로 나눕니다. 대는 C#과 C++ 사이의 약속, hook 경로, 설치를 건드리는 변경입니다(`docs/harness-guide.md` 5.4절). `purplex-rules.dll`의 C ABI(컴파일된 프로그램끼리 함수를 부르는 약속)에 판정 함수와 요청 구조체를 더합니다(4.1절). 판정 규칙(3장)은 후킹 DLL이 요청을 실제로 막거나 통과시키는 결과(집행)를 정합니다. 안전 방향(문제가 생기면 허용하는 fail-open과 차단하는 fail-closed)에 닿는 규칙이 여럿입니다(8장).
- 의존: 이 스펙은 **RULE-001**(엄격 읽기, 정규화, 재읽기, IP/UUID/SID/검색 조건식 문법 해석)에 의존합니다. RULE-001이 `approved`가 된 뒤에 구현을 시작합니다. RULE-001의 정규화 형식(4.3절)과 재읽기(3.9절)를 그대로 씁니다. 재읽기는 DLL이 받은 정규화 문서를 다시 해석해 안전한지 확인하는 일입니다.
- 관련 기준 문서: PRD 5.3.1(FR-RULE-01~10), 5.3.3·5.3.4(비교 방법), 5.3.6(FR-RULE-23~26), 5.3.7(같은 것·달라지는 것), 5.3.8(FR-RULE-33·35), FR-LDAP-13·14·16, FR-COLLECT-08, 5.11 "실패했을 때 기본 동작", 9.1 "판정 범위 유지 테스트", 12장 D-1·D-11·D-24·D-25·D-26, 부록 A.4·A.5, 부록 B.1·B.2.
- **implemented 때 채울 기준 문서**: `docs/dev/rule-semantics.md`(판정 원칙, 조건별 비교, 면제, IP를 모르는 요청, 검색 조건식 포함 비교, 실패 방향), `docs/dev/rules-abi.md`(4.1절 판정 ABI).
- clean-room: 기존 제품(원본)을 베끼지 않고 새로 설계하는 규칙입니다. 원본과 대조해 확인한 것은 동작(판정 범위, 곧 어떤 요청에 어떤 판정이 나는지)뿐입니다. 이 스펙의 이름은 PRD 14장의 새 이름이거나 여기서 새로 정한 것입니다. 색인과 비교의 내부 구조는 이 스펙이 정하지 않고 구현이 새로 설계합니다.

## 1. 목표 / 범위 밖

### 목표

1. **정책 컴파일**: 정규화 문서의 바이트를 RULE-001 재읽기로 확인한 뒤, 만든 뒤 바뀌지 않는 정책으로 바꿉니다. 정책에는 다음이 들어 있습니다.
   - 규칙별 비교용 값(IP 숫자, UUID 바이트, SID 이진값, 검색 조건식 트리)
   - ~~규칙별 "맞은 규칙 JSON 한 줄"(FR-LDAP-14, FR-COLLECT-08)~~ → COLL-001로 없앰(2026-11-30, PRD D-47)
   - 이름, `verbose`, 문서의 `settings.debug`, 해시
2. **판정 원칙**(FR-RULE-01~06, 용어는 2장): allow가 이깁니다. 대표 규칙은 목록 앞쪽 규칙입니다. 규칙이 안 맞으면 허용하고 기록합니다. 기록 여부는 `기록 = audit || Overrode || 면제됨`이며, 셋 중 하나라도 참이면 기록한다는 뜻입니다.
3. **LDAP 조건 9가지와 `except`**: 조건은 operations, ips, users, groups, dn, attributes(FR-RULE-35·D-26), oid, filter(뜻 비교, 깊이 32·항목 512), scope입니다.
4. **RPC 조건 5가지**: 조건은 uuid, opnum, ip, protocol, sid입니다. ip는 IP를 모르는 호출을 차단 쪽으로 다룹니다. protocol은 부분 일치로 비교합니다. sid는 사용자 SID와 켜진 그룹 SID로 비교하며 차단 전용 그룹은 뺍니다.
5. **IP 숫자 비교**(FR-RULE-33·D-24): 요청 주소가 IPv4 대응 IPv6이면 IPv4로 바꿉니다. 숫자로 못 바꾸면 "IP를 모르는 요청"으로 다룹니다.
6. **비싼 값은 한 번만, 맨 나중에**(FR-RULE-24·26, FR-LDAP-13): 판정은 요청자 SID 목록을 호출자가 넘겨 준 SID 제공 콜백 함수로 읽습니다. 요청당 최대 한 번, 다른 조건이 모두 맞은 뒤에만 읽습니다.
7. **성능·색인**(FR-RULE-23~25): 규칙 8,192개에서 LDAP 10µs, RPC 1µs를 목표로 합니다. 판정 경로에는 힙 할당이 없습니다.
8. **판정 범위 유지 테스트**(9.1): 판정을 표로 확인합니다. 원본과 같은 판정은 "유지", PRD가 일부러 바꾼 판정(D-24·D-25·D-26, FR-RULE-14 등)은 "변경"으로 표시합니다.

### 범위 밖

아래 일은 이 스펙이 하지 않습니다. 오른쪽 칸이 그 일을 맡는 곳입니다.

| 항목 | 들어갈 곳 |
| --- | --- |
| 문서 해석·검증·정규화·재읽기, IP/UUID/SID/조건식 **문법** 해석 | RULE-001 |
| 공유 메모리 수신, 정책을 한 번에 통째로 교체(스냅샷 포인터 교체), `config_updated`/`config_rejected` | Phase 2·3 (`purplex-ldap/host`·`purplex-rpc/host`, `purplex-hostkit`) |
| 요청 정보 모으기(연결 주소에서 포트 떼기, bind 이름, 토큰 열기, LSASS 검색 조건 구조를 글자로 바꾸기) | Phase 2·3 hook 껍데기. 이 스펙은 그 결과를 **입력**으로 받음 |
| 집행(판정 결과를 실제로 적용하는 일: 검색 조건 바꾸기, 오류 코드 50, ERROR_ACCESS_DENIED)과 이벤트 JSON | Phase 2·3 |
| `verbose`·`settings.debug`에 따른 진단 출력 | Phase 2·3 (이 스펙은 값만 노출) |
| `RpcPlatformFilterSet` 판정(Windows가 판정) | Phase 4 WFP 필터 생성 |
| C# 판정 호출 | 하지 않음(D-1) |

## 2. 용어

판정을 이해하려면 아래 말의 차이를 먼저 알아야 합니다. 특히 맞음, 면제됨, 유효 규칙을 구분합니다.

- **정책**: 정규화 문서를 컴파일한 결과입니다. 판정하기 좋게 바꾼 메모리 안의 데이터이며, 소스 코드 컴파일과는 다른 말입니다. 만든 뒤 바뀌지 않고, 안을 들여다볼 수 없는 개체입니다. 여러 스레드가 동시에 판정에 써도 됩니다.
- **규칙 번호**: 정규화 문서 `rules` 배열에서 규칙의 위치이며 0부터 셉니다. 판정 결과와 이름·JSON 조회가 모두 이 번호를 씁니다.
- **맞음**: 규칙의 `match`에 남은 조건이 모두 요청에 맞는 상태입니다. 남은 조건이 없으면 언제나 맞습니다.
- **면제됨**: 규칙이 맞았고, 그 규칙의 `except`에 남은 항목이 있으며 그 항목도 모두 맞아서 그 규칙을 건너뛴 상태입니다. LDAP block 규칙에만 있습니다(RULE-001 BR-47).
- **유효 규칙**: 맞았고 면제되지 않은 규칙입니다.
- **대표 규칙**: 판정을 대표해 결과에 적는 규칙입니다. 판정이 allow이면 유효한 allow 중에서, block이면 유효한 block 중에서 번호가 가장 작은 규칙입니다. 유효 규칙이 없으면 대표 규칙도 없습니다(-1).
- **Overrode**: 유효한 allow와 유효한 block이 함께 있는 상태입니다. 이때 allow가 block을 이깁니다.
- **요청자 SID 목록**: SID 제공 콜백 함수가 돌려준 사용자 SID와 그룹 SID입니다. 각 SID에는 속성 비트가 함께 들어 있습니다. LDAP `groups`·`except.groups`와 RPC `sid`에만 씁니다. SID는 Windows가 사용자와 그룹을 구분하는 고유 번호이고, SID 제공 콜백 함수는 호출자가 판정 함수에 넘겨 주는 함수입니다.
- **켜진 그룹**: 속성에 `SE_GROUP_ENABLED`(0x4)가 있고 `SE_GROUP_USE_FOR_DENY_ONLY`(0x10)가 없는 그룹입니다. `SE_GROUP_USE_FOR_DENY_ONLY`가 있는 그룹은 "차단 전용" 그룹이라고 부릅니다.
- **IP를 모르는 요청**: 요청 주소가 비었거나 4.2절 규칙으로 숫자로 바꿀 수 없는 요청입니다.
- **글자 접기**: 대소문자를 무시하고 비교하려고 글자를 한 가지 모양으로 바꾸는 변환입니다(Q8 권장: Unicode 단순 대소문자 접기).

## 3. 동작 규칙

이 장은 판정 엔진의 동작을 규칙으로 정합니다. 구현과 테스트는 이 규칙을 기준으로 합니다.

### 3.1 정책 컴파일

정책 컴파일은 정규화 문서를 판정에 바로 쓸 수 있는 메모리 안의 데이터로 바꾸는 일입니다.

- BR-1: 컴파일의 입력은 두 가지입니다. 정규화 문서의 바이트와, 그 문서가 어떤 종류여야 하는지 알려 주는 기대 kind(1 = LdapRuleSet, 2 = RpcRuleSet)입니다. 컴파일은 먼저 RULE-001 재읽기(RULE-001 BR-60~63)를 합니다. 재읽기 결과가 적용 불가이면 정책을 만들지 않고, 결과의 오류는 재읽기 이유입니다. 이때 문서 전체가 거부됩니다(FR-RULE-28 (4)).
- BR-2: 재읽기 결과가 적용 가능이면 컴파일은 정책을 만듭니다. 이때 돌려주는 결과는 다음과 같습니다.
  - 결과는 통과입니다.
  - 경고는 재읽기에서 한 정규화의 경고입니다(SID로 못 바꾼 그룹, 조건식 해석 실패).
  - 요약(kind·version·규칙 수)과 해시는 RULE-001과 같습니다.
  - 결과의 정규화 바이트는 NULL·0입니다.
- BR-3: 정책 해시는 입력 바이트 전체의 FNV-1a 64(RULE-001 BR-59)입니다. 그래서 에이전트가 정규화 결과에서 받은 해시와 같습니다(FR-RULE-30·31).
- BR-4: 정책은 입력 바이트와 결과 개체를 가리키지 않습니다. 컴파일이 끝나면 호출자가 입력 버퍼와 결과를 해제해도 정책은 그대로 쓸 수 있습니다. 정책끼리도 서로 독립입니다.
- BR-5: 컴파일은 규칙의 값을 판정에 쓰기 좋게 미리 바꿉니다.
  - IP·CIDR(`10.0.0.0/8`처럼 쓴 IP 범위)은 숫자와 접두 길이로 바꿉니다.
  - UUID는 GUID 메모리 배치 16바이트로 바꿉니다(4.1절).
  - SID 문자열은 SID 이진값으로 바꿉니다.
  - 검색 조건식은 정규화 트리로 바꿉니다(3.6절). 해석에 실패한 조건식은 글자 비교에 쓸 접힌 글자로 둡니다.
  - LDAP `groups`·`except.groups`의 값 중 SID 문자열이 아닌 값(RULE-001에서 SID로 못 바꾼 그룹 이름)은 **어떤 요청에도 맞지 않는 값**으로 둡니다(FR-RULE-34).
- BR-6: ~~컴파일은 규칙마다 "맞은 규칙 JSON"을 만듭니다. 이 값은 정규화 문서에 있는 그 규칙 객체의 바이트 그대로이며 NUL로 끝납니다. 한 줄이고, RULE-001 4.3절 형식을 따르며, `name`이 있으면 맨 앞에 옵니다.~~ 맞은 규칙 JSON과 이를 돌려주던 `purplex_rules_policy_rule_json`은 COLL-001로 없앴습니다(COLL-001 BR-6, PRD D-47). 규칙 이름은 `name` 값이고, `name`이 없으면 빈 문자열입니다.

### 3.2 판정 원칙 (LDAP·RPC 공통)

판정은 유효 규칙으로만 합니다. 핵심은 세 가지입니다. allow가 block을 이기고, 같은 쪽에서는 번호가 가장 작은 규칙이 대표가 되며, 유효 규칙이 없으면 허용하고 기록합니다. 대표 규칙은 판정 결과를 대표해 이벤트에 적는 규칙 하나입니다.

- BR-7: 판정은 규칙을 모두 본 것과 같은 결과를 냅니다. 색인은 속도를 위한 보조이며 결과를 바꾸지 않습니다(FR-RULE-24).
- BR-8: 유효한 allow가 하나라도 있으면 판정은 **allow**이고, 대표는 번호가 가장 작은 유효한 allow입니다. Overrode는 유효한 block이 있을 때 참입니다(FR-RULE-01·04).
  - 예: 0번 block 규칙과 1번 allow 규칙이 한 요청에 둘 다 유효하면 판정은 allow, 대표는 1번, Overrode는 참입니다(S-07).
- BR-9: 유효한 allow가 없고 유효한 block이 있으면 판정은 **block**이고, 대표는 번호가 가장 작은 유효한 block입니다(FR-RULE-02·04).
- BR-10: 유효 규칙이 없으면 판정은 **allow**, 대표는 없음(-1), **기록 1**입니다(FR-RULE-03). 빈 정책(`rules: []`)도 같습니다.
- BR-11: 기록은 `대표 규칙의 audit || Overrode || 면제된 규칙이 하나라도 있음`입니다(FR-RULE-06). 대표 규칙에 `audit`이 켜져 있을 때, Overrode일 때, 면제된 규칙이 하나라도 있을 때 중 하나라도 참이면 기록합니다. BR-10의 경우는 언제나 1입니다.
- BR-12: 면제 대표(`exempted_rule`)는 면제된 규칙 중 번호가 가장 작은 규칙이고, 없으면 -1입니다(Q3). 면제는 block 규칙에만 있으므로 면제된 규칙은 언제나 block입니다. 면제된 규칙은 유효 규칙이 아니므로 Overrode를 만들지 않습니다.
- BR-13: 한 규칙 안의 조건 종류끼리는 모두 맞아야 합니다(AND). 목록 조건 안의 값은 하나만 맞으면 됩니다(OR)(FR-RULE-05). `except`도 항목끼리는 AND이고, 각 목록 안은 OR입니다(A.4.2). `except`는 규칙의 `match`가 모두 맞았을 때만 봅니다.
  - 예: `operations`가 `search`·`compare`이고 `users`가 `CORP\a`·`CORP\b`인 규칙은 `op=search user=CORP\a`에 맞습니다. `op=search user=CORP\c`와 `op=modify user=CORP\a`에는 맞지 않습니다(S-11).

### 3.3 대소문자 무시 비교

조건마다 글자를 비교하는 방법이 다릅니다. 이 절은 대소문자를 무시하는 조건과 정확히 비교하는 조건을 나눕니다.

- BR-14: "대소문자 무시"(dn, attributes, 검색 조건식, RPC protocol)는 양쪽을 글자 접기한 뒤 코드 포인트를 비교합니다. 접기는 Unicode 15.1 `CaseFolding.txt`의 C·S 항목(단순 접기)입니다(Q8). 잘못된 UTF-8 바이트는 접지 않고 바이트 그대로 비교합니다. 이 비교는 로캘에 따라 달라지지 않습니다.
- BR-15: oid, uuid, opnum, SID는 정확히 비교합니다(oid는 바이트 그대로).

### 3.4 LDAP 조건

이 절은 LDAP 규칙의 조건을 요청과 어떻게 비교하는지 정합니다. 판정 함수는 요청을 `PurplexRulesLdapRequest`(4.1절)로 받습니다. 여기에는 작업 종류, 범위, 주소 글자, 사용자 글자, DN(LDAP 항목의 전체 이름), 검색 조건식 글자, OID(확장 작업 식별자), 속성 목록, SID 제공 콜백 함수가 들어 있습니다. 비어 있는 글자는 "요청에 그 값이 없음"입니다.

- BR-16 `operations`: 요청의 작업 종류가 목록에 있으면 맞습니다.
- BR-17 `ips`: 판정은 요청 주소를 4.2절대로 숫자로 바꿉니다. 그 값이 목록의 단일 주소와 같거나 CIDR 범위 안이면 맞습니다(FR-RULE-33).
  - IPv4 규칙 값과 IPv6 요청(대응 주소 제외)은 서로 맞지 않습니다.
  - **IP를 모르는 요청**은 block 규칙의 `ips`에는 맞고 allow 규칙의 `ips`에는 맞지 않습니다(5.3.4·5.3.7 "IP를 모르는 호출의 처리", Q4).
- BR-18 `users`: 요청의 사용자 글자와 목록 값 하나가 대소문자 무시로 **완전히 같으면** 맞습니다. 요청에 사용자가 없으면 맞지 않습니다.
- BR-19 `groups`: 요청자 SID 목록의 **켜진 그룹** SID 중 하나가 목록의 SID와 이진값으로 같으면 맞습니다. 사용자 SID는 보지 않습니다(A.4.1, Q14). SID 제공 콜백 함수가 없거나 실패하면 그룹이 없는 것으로 봅니다(5.11 "요청자 토큰을 못 엶", Q15).
- BR-20 `dn`: 요청 DN이 규칙 값으로 **끝나면** 맞습니다. 대소문자는 무시하고, 글자 그대로의 접미사로 비교합니다. 요청에 DN이 없으면 맞지 않습니다(Q6·Q17).
- BR-21 `attributes`: 경우는 셋입니다.
  - search이고 요청 속성 목록이 비었거나 값 `*`가 하나라도 있으면, 규칙의 목록 내용과 상관없이 맞습니다(FR-RULE-35·D-26). `+`·`1.1`은 보통 이름입니다.
  - 그 밖에는 요청 속성 중 하나가 목록 값 하나와 대소문자 무시로 같으면 맞습니다. search가 아닌 요청의 `*`는 보통 이름입니다.
  - delete·extended·modifydn은 이 조건을 언제나 통과합니다(5.3.3, Q5: 원본도 modifydn 요청에 속성 목록을 넣지 않아 통과).
- BR-22 `oid`: 요청 OID와 바이트가 같으면 맞습니다. 요청에 OID가 없으면 맞지 않습니다.
- BR-23 `filter`: 비교 방법은 3.6절에 있습니다. 요청에 검색 조건식이 없으면 맞지 않습니다.
- BR-24 `scope`: 요청에 범위가 없으면(0) 통과합니다. 범위가 있으면 규칙 값과 같을 때 맞습니다(5.3.3).
- BR-25 `except`: `users`·`ips`·`groups`는 위 BR-17~19와 같은 방법으로 비교합니다. 다만 아래 둘은 맞지 않습니다.
  - **IP를 모르는 요청은 `except.ips`에 맞지 않습니다**(면제는 block을 풀어 허용하는 쪽이므로, Q4).
  - SID 제공 콜백 함수가 없거나 실패하면 `except.groups`에 맞지 않습니다.

### 3.5 RPC 조건

이 절은 RPC 규칙의 조건을 호출과 어떻게 비교하는지 정합니다. 판정 함수는 호출을 `PurplexRulesRpcCall`(4.1절)로 받습니다. 여기에는 인터페이스 UUID 16바이트, opnum(RPC 인터페이스 안의 함수 번호), 주소 글자, 프로토콜 글자, SID 제공 콜백 함수가 들어 있습니다.

- BR-26 `uuid`: 16바이트가 같으면 맞습니다. 대소문자 차이는 정규화가 없앱니다.
- BR-27 `opnum`: 값이 같으면 맞습니다. 요청 opnum이 65535보다 크면 어떤 `opnum` 조건에도 맞지 않습니다.
- BR-28 `ip`: BR-17과 같습니다. IP를 모르는 호출은 block에 맞고 allow에 맞지 않습니다(5.3.4).
- BR-29 `protocol`: 요청 프로토콜 글자에 규칙 값이 대소문자 무시로 **들어 있으면** 맞습니다. 예를 들어 규칙 값 `ip_tcp`는 요청 `ncacn_ip_tcp`에 맞습니다. 요청에 프로토콜이 없으면 맞지 않습니다(Q19).
- BR-30 `sid`: 요청자의 사용자 SID 또는 **켜진 그룹** SID 중 하나가 규칙 SID와 같으면 맞습니다(5.3.4). SID 제공 콜백 함수가 없거나 실패하면 맞지 않습니다.

### 3.6 검색 조건식 비교 (LDAP `filter`)

LDAP `filter` 조건은 규칙의 조건식이 요청의 조건식 안에 **뜻으로 들어 있는지** 봅니다. 그래서 글자가 달라도 아래 규칙으로 같은 조건이 되면 맞습니다. 논리적으로 같은 식을 모두 알아보는 것은 아닙니다. 비교는 아래 정규화와 구조 비교가 다루는 범위까지입니다.

- BR-31: 판정은 규칙과 요청의 조건식을 RULE-001 BR-35 문법(깊이 32, 항목 512)으로 해석한 뒤 아래처럼 정규화합니다.
  - 속성 이름과 값을 글자 접기합니다.
  - 값의 `\xx`는 바이트로 풉니다. 와일드카드 `*`와 글자 `\2a`는 구분합니다.
  - 같은 연산자(`&`·`|`)의 중첩은 한 단계로 폅니다(평탄화).
  - 자식을 정렬합니다.
  - 같은 자식의 중복을 없앱니다.
  - 자식이 하나인 `&`·`|`는 벗깁니다.
- BR-32: 정규화된 규칙 조건식 R이 요청 조건식 T에 "들어 있음"은 아래 (1)~(3) 중 하나가 참이라는 뜻입니다.
  - (1) R과 T가 같습니다.
  - (2) R과 T가 모두 `&`이고, R의 자식이 모두 T의 자식에 있습니다.
  - (3) T의 자식(어느 깊이든, `!` 아래 포함) 중 하나에 R이 들어 있습니다.
  - R이 `|`이면 (1)·(3)만 씁니다(`|`의 부분집합은 포함으로 보지 않음, Q7).
  - 예: 규칙 `(&(a=1)(b=2))`는 요청 `(&(a=1)(&(b=2)(c=3)))`에 들어 있습니다. 규칙 `(cn=krbtgt)`는 요청 `(!(cn=krbtgt))`에 들어 있습니다. 규칙 `(|(a=1)(b=2))`는 요청 `(|(a=1)(b=2)(c=3))`에 들어 있지 않습니다(S-21).
- BR-33: 규칙 조건식을 해석하지 못했거나(RULE-001 경고) 요청 조건식이 문법에 맞지 않거나 깊이·항목 상한을 넘으면, 판정은 뜻 비교를 하지 않습니다. 규칙 조건식 글자(정규화 문서에 쓴 그대로)가 요청 조건식 글자에 대소문자 무시로 들어 있는지로 대신 판단합니다(5.3.3, 5.11 "로그").
- BR-34: 판정은 요청 조건식을 요청당 최대 한 번 해석합니다(FR-RULE-26).

### 3.7 요청자 SID 제공

요청자 SID를 읽으려면 토큰(Windows가 요청자의 사용자와 그룹 정보를 담아 둔 데이터)을 읽어야 해서 비용이 큽니다. 그래서 판정은 필요할 때만 SID 제공 콜백 함수를 부릅니다.

- BR-35: 판정은 SID 제공 콜백 함수를 요청당 **최대 한 번** 부릅니다. 처음 부르는 때는 `groups`·`except.groups`·`sid`를 확인해야 하는 규칙이 그 밖의 조건을 모두 맞았을 때입니다. 그런 규칙이 없으면 부르지 않습니다(FR-RULE-24·26, FR-LDAP-13, 5.3.4).
- BR-36: SID 제공 콜백 함수가 0이 아닌 값을 돌려주면 판정은 그 판정 동안 요청자 SID가 없는 것으로 봅니다. SID 제공 콜백 함수를 다시 부르지 않습니다.
- BR-37: 제공된 SID 중 형식이 틀린 것은 없는 것으로 봅니다. 제공된 메모리는 판정 함수가 돌아올 때까지만 씁니다. 형식이 틀린 SID는 아래 중 하나에 해당하는 SID입니다.
  - 첫 바이트가 1이 아님
  - 하위 권한 수 > 15
  - 길이 ≠ 8 + 4×하위 권한 수
  - 포인터가 NULL

### 3.8 판정 함수의 호출 규칙

판정 함수는 LSASS와 RPC 프로세스 안에서 요청마다 불립니다. 이 절은 판정 함수가 하면 안 되는 일과, 잘못된 호출을 받았을 때의 결과를 정합니다.

- BR-38: 판정 함수는 정책을 바꾸지 않습니다. 잠금, 파일, 네트워크, OS 조회, 힙 할당도 하지 않습니다(FR-LDAP-14, Q2). 같은 정책을 여러 스레드가 동시에 써도 각 판정은 혼자 부른 것과 같은 결과입니다.
- BR-39: 인수 오류는 상태 -1입니다. 인수 오류는 아래 중 하나입니다.
  - 정책·요청·결과 포인터가 NULL
  - 정책 kind와 함수 종류가 다름(LDAP 판정에 RPC 정책 등)
  - LDAP 작업 종류가 1~7 밖
  - 범위가 0~3 밖
  - `length`>0인데 `data`가 NULL인 글자
  - `attribute_count`>0인데 `attributes`가 NULL
  - 예약 칸이 0이 아님
- BR-40: 상태가 0이 아니면(-1, -2, -3) 판정 함수는 결과 포인터가 NULL이 아닐 때 결과를 **allow, 기록 1, Overrode 0, 대표 -1, 면제 대표 -1**로 채웁니다(Q12).
  - 이 결과는 판정 전 실패를 fail-open으로 다루는 FR-LDAP-15 (1)과 같은 방향이며, 기록으로 실패가 드러나게 합니다.
  - 내보낸 함수는 AGT-001 울타리 규칙을 따릅니다(C++ 예외만 잡음, SEH 없음, RULE-001 Q8). 울타리는 함수 밖으로 C++ 예외가 나가지 못하게 감싸는 코드이고, SEH는 접근 위반 같은 Windows 구조적 예외입니다.
  - -2·-3은 BR-42의 SID 제공 콜백 함수 예외로만 생깁니다(판정 본문은 할당하지 않음, BR-38).
- BR-41: 요청 글자 값에는 길이 상한을 두지 않습니다(호출자가 FR-LDAP-16의 1MiB 상한을 지킴). 판정 시간은 요청 글자 길이에 비례할 수 있습니다. 다만 규칙 수에 대해서는 FR-RULE-25 목표를 지킵니다.
- BR-42: SID 제공 콜백 함수는 C++ 예외나 `longjmp`로 판정 함수 밖으로 빠져나가지 않아야 합니다. 이것은 **호출자 계약**이며 `docs/dev/rules-abi.md` SID 제공 콜백 함수 절에 적습니다.
  - Phase 2·3 hook 쪽 SID 제공 콜백 함수는 본문을 예외가 나가지 않는 경계로 감쌉니다.
  - 그래도 SID 제공 콜백 함수에서 C++ 예외가 나오면 판정 함수는 그 예외를 밖으로 내보내지 않고, 결과를 BR-40대로 채웁니다.
  - 이때 상태는 `std::bad_alloc`이면 -2이고, 그 밖의 C++ 예외(표준 예외가 아닌 값 포함)는 -3입니다(AGT-001 울타리의 상태 구분 그대로).
  - 그 판정에서 SID 제공 콜백 함수를 다시 부르지 않습니다.
  - SEH(접근 위반 등)는 잡지 않습니다(AGT-001 Q10, RULE-001 Q8).

## 4. 경계 계약

이 표는 이 스펙이 건드리는 경계 계약을 정리합니다. 경계는 코드가 서로 다른 언어나 프로세스로 나뉘는 지점이고, 계약은 양쪽이 함께 지키는 형식 약속입니다.

| 계약 | 쓰는 쪽 | 읽는 쪽 | 변경 |
| --- | --- | --- | --- |
| `purplex-rules.dll` C ABI 판정분 (4.1절) | `purplex-rules/core/purplex_rules.h` + 같은 폴더의 내보내기 구현 | `purplex-rules-tests`. Phase 2·3부터 `purplex-ldap/host`·`purplex-rpc/host`. 에이전트(C#)는 바인딩하지 않음(D-1) | 확장(함수 11개, 구조체 7개, 상수 추가) |
| SID 제공 콜백 함수 예외 계약 (BR-42) | Phase 2·3 `purplex-ldap/host`·`purplex-rpc/host`의 SID 제공 콜백 함수(지금은 `purplex-rules-tests`의 테스트 SID 제공 콜백 함수) | `purplex-rules/core` 판정 함수(`policy_evaluate.cpp`의 울타리) | 신설(호출자 계약 문장, 형식 변화 없음) |
| 정규화 문서 바이트 (RULE-001 4.3절) | 에이전트(RULE-001 정규화) | 정책 컴파일(이 스펙) | 변경 없음(읽기만) |
| 정책 해시 (BR-3) | `purplex-rules/core` | 후킹 DLL이 `config_updated`·이벤트 `RulesetHash`에 실음(Phase 2·3), 에이전트가 비교(FR-RULE-32) | 신설(값은 RULE-001 해시와 같음) |
| 맞은 규칙 이름 (BR-6). 맞은 규칙 JSON은 COLL-001로 없앰 | `purplex-rules/core` | 후킹 DLL 이벤트 `matched_rule_name`(Phase 2·3) → 에이전트가 그대로 전송(FR-COLLECT-08) | 신설(이벤트 파이프 NDJSON 형식 자체는 이번에 바꾸지 않음) |

공유 메모리, 이벤트 파이프 NDJSON, `config_updated`/`config_rejected`, `injection` 출력, 설정 키는 바꾸지 않습니다. 에이전트 C# 코드는 바뀌지 않습니다.

### 4.1 C ABI 추가분 — 승인 지점

이 절은 `purplex-rules.dll`이 새로 내보내는 상수, 구조체, 함수를 정합니다. 구조체 필드 주석의 맨 앞 숫자는 구조체 안의 바이트 위치입니다.

```c
/* 판정 값 (int32_t) */
#define PURPLEX_RULES_ACTION_ALLOW 1
#define PURPLEX_RULES_ACTION_BLOCK 2
/* LDAP 작업 종류 (int32_t) */
#define PURPLEX_RULES_LDAP_ADD      1
#define PURPLEX_RULES_LDAP_DELETE   2
#define PURPLEX_RULES_LDAP_MODIFY   3
#define PURPLEX_RULES_LDAP_MODIFYDN 4
#define PURPLEX_RULES_LDAP_SEARCH   5
#define PURPLEX_RULES_LDAP_COMPARE  6
#define PURPLEX_RULES_LDAP_EXTENDED 7
/* LDAP 검색 범위 (int32_t) */
#define PURPLEX_RULES_SCOPE_NONE    0
#define PURPLEX_RULES_SCOPE_BASE    1
#define PURPLEX_RULES_SCOPE_ONE     2
#define PURPLEX_RULES_SCOPE_SUBTREE 3

typedef struct PurplexRulesPolicy PurplexRulesPolicy;   /* 불투명, 불변 */

typedef struct PurplexRulesText {
    const char* data;        /* UTF-8, NUL 종료 필요 없음. 값 없음 = length 0 */
    size_t length;
} PurplexRulesText;                                     /* x64: 16바이트 */

typedef struct PurplexRulesSid {
    const uint8_t* bytes;    /* SID 이진값 */
    size_t length;
    uint32_t attributes;     /* 토큰 그룹 속성 비트(SE_GROUP_*). 사용자 SID는 무시 */
    uint32_t reserved;       /* 0 */
} PurplexRulesSid;                                      /* 24바이트 */

typedef struct PurplexRulesSidSet {
    PurplexRulesSid user;              /* 0. 없으면 bytes NULL, length 0 */
    const PurplexRulesSid* groups;     /* 24 */
    size_t group_count;                /* 32 */
} PurplexRulesSidSet;                                   /* 40바이트 */

/* 0이면 성공. *out이 가리키는 메모리는 판정 함수가 돌아올 때까지 유효해야 함.
   C++ 예외·longjmp로 빠져나가면 안 됨(BR-42) */
typedef int32_t (PURPLEX_RULES_CALL* PurplexRulesSidSupplier)(void* context, PurplexRulesSidSet* out);

typedef struct PurplexRulesIdentity {
    PurplexRulesSidSupplier supply;    /* NULL이면 요청자 SID 없음 */
    void* context;
} PurplexRulesIdentity;                                 /* 16바이트 */

typedef struct PurplexRulesLdapRequest {
    int32_t operation;                  /* 0  PURPLEX_RULES_LDAP_* */
    int32_t scope;                      /* 4  PURPLEX_RULES_SCOPE_* */
    PurplexRulesText client_address;    /* 8  포트·괄호를 뗀 IP 글자(FR-LDAP-13) */
    PurplexRulesText user;              /* 24 */
    PurplexRulesText dn;                /* 40 modifydn은 바꾸기 전 DN */
    PurplexRulesText filter;            /* 56 RFC 4515 글자 */
    PurplexRulesText oid;               /* 72 */
    const PurplexRulesText* attributes; /* 88 */
    size_t attribute_count;             /* 96 */
    PurplexRulesIdentity identity;      /* 104 */
} PurplexRulesLdapRequest;                              /* 120바이트 */

typedef struct PurplexRulesRpcCall {
    uint8_t interface_uuid[16];         /* 0  GUID 메모리 배치(Data1·2·3 little-endian) */
    uint32_t opnum;                     /* 16 */
    uint32_t reserved;                  /* 20 0 */
    PurplexRulesText client_address;    /* 24 */
    PurplexRulesText protocol;          /* 40 예: ncacn_ip_tcp */
    PurplexRulesIdentity identity;      /* 56 */
} PurplexRulesRpcCall;                                  /* 72바이트 */

typedef struct PurplexRulesDecision {
    int32_t action;          /* 0  PURPLEX_RULES_ACTION_* */
    int32_t audit;           /* 4  0 또는 1 */
    int32_t overrode;        /* 8  0 또는 1 */
    int32_t matched_rule;    /* 12 대표 규칙 번호, 없으면 -1 */
    int32_t exempted_rule;   /* 16 면제 대표 번호(BR-12), 없으면 -1 */
    int32_t reserved;        /* 20 언제나 0 */
} PurplexRulesDecision;                                 /* 24바이트 */

int32_t     purplex_rules_policy_compile(const PurplexRulesInput* input, PurplexRulesResult** result, PurplexRulesPolicy** policy);
void        purplex_rules_policy_free(PurplexRulesPolicy* policy);
uint64_t    purplex_rules_policy_hash(const PurplexRulesPolicy* policy);
size_t      purplex_rules_policy_rule_count(const PurplexRulesPolicy* policy);
int32_t     purplex_rules_policy_kind(const PurplexRulesPolicy* policy);
int32_t     purplex_rules_policy_debug(const PurplexRulesPolicy* policy);                    /* LDAP settings.debug, 그 밖 0 */
const char* purplex_rules_policy_rule_name(const PurplexRulesPolicy* policy, size_t index);  /* 이름 없으면 "", 범위 밖 NULL */
/* purplex_rules_policy_rule_json: COLL-001로 없앰(2026-11-30) */
int32_t     purplex_rules_policy_rule_verbose(const PurplexRulesPolicy* policy, size_t index); /* RPC verbose, 그 밖·범위 밖 0 */
int32_t     purplex_rules_evaluate_ldap(const PurplexRulesPolicy* policy, const PurplexRulesLdapRequest* request, PurplexRulesDecision* decision);
int32_t     purplex_rules_evaluate_rpc(const PurplexRulesPolicy* policy, const PurplexRulesRpcCall* call, PurplexRulesDecision* decision);
```

- 모든 함수에 `PURPLEX_RULES_API`·`PURPLEX_RULES_CALL`을 붙입니다(AGT-001 4.1절). 구조체의 배치와 크기도 ABI의 일부입니다. 테스트가 `offsetof`·`sizeof`로 확인합니다.
- `purplex_rules_policy_compile`은 아래 중 하나이면 상태 -1이고 `*result`·`*policy`는 NULL입니다.
  - `input->expected_kind`가 1·2가 아님
  - `input`·`result`·`policy`가 NULL
  - `input`이 AGT-001 BR-2 오류
- 상태가 0이면 `*result`는 언제나 있고, `*policy`는 결과가 통과일 때만 NULL이 아닙니다. 둘은 따로 해제합니다(`purplex_rules_result_free`, `purplex_rules_policy_free`).
- 조회 함수는 NULL 정책에 0·NULL을 돌려줍니다. `purplex_rules_policy_free(NULL)`은 아무 일도 하지 않습니다.
- 내보내는 함수 수는 AGT-001 6개 + RULE-001 12개 + 이 스펙 11개 = 29개입니다.

### 4.2 요청 주소를 숫자로 바꾸는 규칙 (BR-17·28)

요청 주소는 글자로 들어옵니다. 판정은 아래 표대로 이 글자를 숫자 주소로 바꾸고, 바꾸지 못하면 IP를 모르는 요청으로 다룹니다. 왼쪽 칸이 요청 주소의 모양이고 오른쪽 칸이 판정에 쓰는 주소입니다. 존은 IPv6 주소 뒤에 `%`로 붙는 표시이고, IPv4 대응 IPv6은 IPv4 주소를 담은 IPv6 표기입니다.

| 요청 주소 글자 | 판정에 쓰는 주소 |
| --- | --- |
| IPv4 점 표기(각 칸 0~255, 앞자리 0 없음) | 그 IPv4 |
| RFC 4291 IPv6 표기(대소문자 무관) | 그 IPv6 |
| IPv6 뒤에 `%<존>`(`%` 뒤에 1바이트 이상. 존 글자의 내용은 보지 않음) | 존을 뗀 IPv6 (Q9) |
| IPv6 뒤에 `%`만 있고 존이 빈 글자(`fe80::1%`) | IP를 모르는 요청 |
| IPv4 대응 IPv6(`::ffff:a.b.c.d`, `::ffff:XXXX:XXXX`) | IPv4 `a.b.c.d` (FR-RULE-33) |
| 빈 글자, 앞자리 0 있는 IPv4, 포트·괄호가 남은 글자, 호스트 이름, 그 밖 | IP를 모르는 요청 |

- 존이 빈 주소는 존을 떼어 비교하지 않고 "IP를 모르는 요청"으로 다룹니다. Windows가 존 없이 `%`만 붙여 주는 경우는 정상 경로가 아닙니다. 그래서 "그 밖 → 모름"과 같은 안전 쪽(차단 쪽)으로 둡니다.
  - 예: `fe80::1%12`는 존을 뗀 `fe80::1`로 비교하고, `fe80::1%`는 IP를 모르는 요청입니다(S-41).
- IP를 모르는 요청은 LDAP·RPC가 같은 규칙을 따릅니다. LDAP `ips`와 RPC `ip`는 block 규칙에만 맞고 allow 규칙에는 맞지 않습니다(BR-17·28). LDAP `except.ips`로는 면제되지 않습니다(BR-25, Q4).

## 5. 비기능·안전

이 장은 동작 규칙 말고도 지켜야 할 성능과 안전 조건을 정합니다.

- **판정 경로**(Q2): 판정 경로에는 힙 할당, 잠금, I/O, OS 조회가 없습니다. 스택 사용은 판정 한 번에 64KiB 이하입니다(리뷰 항목, Q18). 비트 묶음 같은 작업 공간은 규칙 수 상한(8,192, RULE-001 BR-16)에 맞춘 고정 크기입니다.
- **성능**(FR-RULE-25, Q10): 규칙 8,192개 정책(4.1절 축이 고루 섞인 합성 규칙)에서 Release 빌드의 평균 LDAP 판정은 10µs 이하, RPC 판정은 1µs 이하입니다. 측정은 `perf` 라벨 테스트(S-35)로 합니다. 게이트에는 넣지 않습니다(시간 변동, 하네스 결정 지점).
- **색인**(FR-RULE-23·24): 색인은 판정을 빠르게 하려고 규칙을 미리 나누어 두는 자료입니다. 내부 구조는 구현이 정하고, 결과는 BR-7대로 전수 비교(모든 규칙을 차례로 비교하는 것)와 같아야 합니다(S-33). 방향은 다음과 같습니다.
  - allow와 block을 나눕니다.
  - 값 하나로 찾는 축별 표와 "그 조건을 안 쓴 규칙 집합"을 둡니다. 축은 값 하나로 찾을 수 있는 조건 종류입니다.
  - 값 하나로 찾을 수 없는 조건(dn·filter·CIDR)도 따로 만든 자료로 맞는 규칙을 골라 같은 비트 묶음에 반영합니다. 처음 방향이던 "후보가 8개 이하가 되면 꼼꼼히 비교"하는 단계는 두지 않았습니다(PRD D-45).
  - 그룹·sid는 맨 마지막에 봅니다.
- **같은 입력, 같은 결과**: 같은 정책과 같은 요청이면 판정은 언제나 같습니다. 스레드, 로캘, 빌드 구성과는 상관없습니다.
- **fail 방향**(8장 승인 지점): 이 스펙은 PRD 5.11·5.3.4가 정한 방향을 그대로 옮깁니다. 새로 정하는 것은 아래이며, 모두 Q 또는 변경 이력에 근거를 적었습니다.
  - BR-40(판정 실패 결과값)
  - BR-42(SID 제공 콜백 함수 예외 = 판정 실패)
  - BR-17·25(LDAP의 IP를 모르는 요청, `except.ips`)
  - 4.2절(존이 빈 요청 주소 = IP를 모름)
  - BR-37(형식이 틀린 요청자 SID)
- **보안**: 요청 글자는 신뢰하지 않는 입력입니다(LSASS가 받은 클라이언트 값). 판정은 해석 상한(깊이 32·항목 512)을 넘으면 글자 비교로 대신하고, 재귀 깊이는 32로 묶입니다.

## 6. 수락 기준

수락 기준은 일이 끝났다고 말할 수 있는 조건입니다. 줄 끝의 번호는 그 기준을 확인하는 시나리오입니다.

컴파일 (네이티브)

- AC-1: 정규화 문서가 컴파일되고, 정책 해시·규칙 수·kind가 RULE-001 정규화 결과와 `contracts/rules/appendix-b` fixture 값과 같습니다 → S-01, S-02
- AC-2: 입력이 정규화 문서가 아니거나 kind가 다르면 RULE-001 재읽기 이유로 거부되고 정책이 없습니다. 인수 오류는 상태 -1입니다 → S-03, S-04
- AC-3: 이름, verbose, debug 조회가 BR-6과 4.1절대로 동작하고, NULL과 범위 밖 번호에 안전합니다 → S-05 (맞은 규칙 JSON 조회와 S-06은 COLL-001로 없앰)

판정 원칙 (네이티브)

- AC-4: allow 우선, 같은 쪽 대표는 앞 번호, 안 맞으면 allow와 기록 1, 빈 정책, 조건 없는 block이 BR-7~10대로 동작합니다(5.3.1 예시) → S-07, S-09, S-10
- AC-5: 기록이 `audit || Overrode || 면제됨`입니다. 셋 중 하나라도 참이면 기록합니다 → S-08, S-23
- AC-6: 조건끼리는 AND이고 목록 안은 OR입니다 → S-11

LDAP 조건 (네이티브)

- AC-7: operations·users·dn·oid·scope가 BR-16·18·20·22·24대로 동작합니다 → S-12, S-14, S-17, S-19
- AC-8: IP는 숫자로 비교합니다. 요청 주소 형식은 4.2절을 따르며, 존이 빈 주소를 IP를 모르는 요청으로 보는 것도 포함합니다. IP를 모르는 요청은 block 쪽입니다(LDAP·RPC) → S-13, S-27, S-41
- AC-9: groups·sid는 켜진 그룹(차단 전용 제외)만 봅니다. LDAP groups는 사용자 SID를 보지 않습니다. SID 제공 콜백 함수는 필요할 때만 최대 한 번 부르고, 실패하면 SID 없음입니다 → S-15, S-16, S-29
- AC-10: attributes가 FR-RULE-35·D-26과 BR-21대로 동작합니다(모든 속성 search는 맞음, `+`·`1.1`은 보통 이름, delete·extended·modifydn 통과) → S-07, S-18
- AC-11: 검색 조건식을 뜻으로 비교하고(부록 B.1.3 표), 해석 실패와 상한 초과는 글자 포함 비교로 대신합니다 → S-20, S-21, S-22
- AC-12: except는 규칙이 맞을 때만 보고 항목끼리 AND입니다. 면제 대표는 면제된 규칙 중 앞 번호입니다 → S-23, S-24

RPC 조건 (네이티브)

- AC-13: uuid(GUID 배치)·opnum·protocol(부분 일치)·sid가 BR-26~30대로 동작하고, 부록 B.2.1·B.2.2가 기대대로 판정됩니다 → S-25, S-26, S-27, S-28, S-29

판정 범위 (네이티브)

- AC-14: 판정 범위 유지 표는 원본과 같은 판정이고, 의도적 변경 표는 PRD가 정한 새 판정입니다. 그 밖의 부록 B 예시는 설명대로 판정됩니다 → S-30, S-31, S-32

품질·안전 (네이티브)

- AC-15: 무작위 정책과 요청에서 판정 결과가 전수 비교 기준 구현과 언제나 같습니다 → S-33
- AC-16: 판정 함수가 힙 할당을 하지 않습니다 → S-34
- AC-17: 규칙 8,192개에서 LDAP 평균은 10µs 이하, RPC 평균은 1µs 이하입니다(Release, `perf`) → S-35
- AC-18: 판정 인수 오류는 상태 -1과 BR-40 결과입니다 → S-36
- AC-19: 여러 스레드가 한 정책을 동시에 써도 결과가 같고, 정책은 입력이나 다른 정책과 독립입니다 → S-37, S-39
- AC-20: 크거나 깨진 요청 값과 형식이 틀린 SID에도 판정이 정해진 결과를 돌려주고 프로세스가 죽지 않습니다 → S-38
- AC-21: SID 제공 콜백 함수가 C++ 예외를 던지면 판정 함수는 예외를 밖으로 내보내지 않습니다. 판정 함수는 상태 -3(`std::bad_alloc`은 -2)과 BR-40 결과를 돌려주고, SID 제공 콜백 함수는 한 번만 불립니다(LDAP·RPC) → S-40

## 7. 영향 경계와 담당

이 표는 바뀌는 코드 영역, 담당 역할, 확인하는 테스트 프로젝트를 정리합니다.

| 경계 | 담당 | 테스트 프로젝트 |
| --- | --- | --- |
| `purplex-rules/core`: 정책 컴파일, 판정, 색인, 검색 조건식 정규화·포함 비교, 글자 접기, 요청 주소 해석 | native-engineer | `purplex-rules-tests` (+ Tests 표대로 `purplex-ldap-tests`·`purplex-rpc-tests`, `Purplex.Agent.Core.Tests`·`Service.Tests`) |
| `purplex-rules/core` 내보내기(4.1절), `purplex-rules/tests/CMakeLists.txt`의 `perf` 라벨 | native-engineer(내보내기), test-engineer(테스트 CMake) | `purplex-rules-tests` |
| 판정 테스트, 전수 비교 기준 구현(테스트 안), 할당 세기, 동시성·성능 테스트, 예외를 던지는 테스트 SID 제공 콜백 함수(S-40) | test-engineer | `purplex-rules-tests` |
| C# | 변경 없음(D-1) | — |
| 기준 문서: `docs/dev/rule-semantics.md`(요청 주소 표의 빈 존 포함), `docs/dev/rules-abi.md`(SID 제공 콜백 함수 절의 BR-42 예외 계약 포함), PRD 7장 "규칙 해석 DLL" 행 | 구현 PR(implemented 때) | `tools/check-spec-trace.ps1` |

이 스펙이 다른 곳에 남기는 변경은 아래와 같습니다(메인 세션 몫).

1. **하네스**: 게이트의 ctest 실행에서 `perf` 라벨을 빼는 설정이 필요합니다(`tools/run-gates.ps1` 또는 CTest preset). 하네스 변경 이력과 `tools/tests` 확인이 필요합니다(Q10).
2. **AGT-001 S-36 기대값**: 내보내기 수를 29개로 합니다(RULE-001 7절 1과 함께).
3. **PRD 예시**: FR-COLLECT-08의 `matched_rule_json` 예시에 `audit`이 없습니다. 정규화 규칙 객체 그대로를 쓰면 `{"name":"LAPS 차단","action":"block","audit":true,"match":{"operations":["search"]}}` 모양이 됩니다(Q11). PRD를 고칠지는 사람 확인을 권장합니다.
4. `docs/specs/README.md` 표에 이 스펙 줄을 더합니다.
5. **리뷰를 반영한 기준 문서 문장**(2026-11-04 리뷰 반영): `docs/dev/rules-abi.md` SID 제공 콜백 함수 절에 "SID 제공 콜백 함수는 C++ 예외·`longjmp`로 빠져나가면 안 됨(hook 쪽은 예외가 나가지 않는 경계로 감쌈). 그래도 나오면 판정 함수가 삼키고 -3(`std::bad_alloc`은 -2)과 BR-40 결과, SEH는 잡지 않음"(BR-42)을 적습니다. `docs/dev/rule-semantics.md` 요청 주소 표에 "`%` 뒤가 비면 IP를 모름"(4.2절)을 적습니다. 이번 위임은 `docs/specs/`만 고쳤습니다.

## 8. 승인 지점

이 장은 사람의 승인이나 확인이 필요한 지점을 적습니다(`docs/harness-guide.md` 13.4절).

1. **스펙 승인**(이 문서와 `scenarios.md`): RULE-001 승인 뒤에 합니다. 승인 전에는 테스트와 구현에 착수하지 않습니다.
2. **경계 계약 변경**: 4.1절 C ABI(함수 11개, 구조체 7개, 상수), 맞은 규칙 JSON의 모양(BR-6, Phase 2 이벤트에 그대로 실림), SID 제공 콜백 함수 예외 계약(BR-42, Phase 2·3 hook이 지킬 호출자 계약)입니다.
3. **안전 방향(fail-open/closed) 확인**: 아래 항목은 사람 확인 권장으로 최종 보고에 따로 표시합니다.
   - 판정 실패 결과값은 allow+기록입니다(BR-40, Q12).
   - SID 제공 콜백 함수의 C++ 예외는 판정 실패입니다. 결과는 allow+기록, 상태는 -3(`std::bad_alloc`은 -2)이고, SEH는 잡지 않습니다(BR-42).
   - LDAP의 IP를 모르는 요청은 block 쪽이고, `except.ips`로는 면제하지 않습니다(BR-17·25, Q4).
   - 존이 빈 요청 주소(`fe80::1%`)는 IP를 모르는 요청입니다(4.2절, LDAP·RPC 같음).
   - SID 제공 콜백 함수가 실패하거나 없으면 요청자 SID가 없는 것으로 봅니다(BR-19·25·30·36, Q15. PRD 5.11 그대로).
   - 조건식 해석에 실패하면 글자 포함 비교를 합니다(BR-33, PRD 5.11 그대로).
   - SID로 못 바꾼 그룹은 아무에게도 맞지 않습니다(BR-5, FR-RULE-34 그대로).
   - 차단 전용 그룹과 꺼진 그룹은 뺍니다(BR-19·30). 형식이 틀린 SID는 무시합니다(BR-37).
   - modifydn은 attributes 조건을 통과합니다(BR-21, Q5. 원본과 같음, 권장안을 뒤집음).
4. **판정 범위의 의도적 변경**: D-24·D-25·D-26과 FR-RULE-14(대소문자 무관 action), RPC audit 기본 true입니다. S-31 표에 "변경"으로 표시했습니다.
5. **하네스 변경**: `perf` 라벨을 게이트에서 뺍니다(7절 1).
6. **테스트 기대값 변경**: AGT-001 S-36의 내보내기 수를 바꿉니다.
7. git commit / push / PR은 사용자가 요청할 때만 합니다.

## 9. 확인 필요 질문

이 장은 스펙을 쓸 때 정해야 했던 질문과 권장안, 근거, 대안을 적습니다. 어떻게 결정했는지는 변경 이력에 있습니다.

- **Q1. 판정 호출 경계와 DoD "같은 판정 결과"** — 권장: 판정을 **`purplex-rules.dll`의 C ABI로 내보내고**(4.1절) 후킹 DLL이 그 함수를 부릅니다. DoD(완료 기준)는 D-1과 함께 "에이전트와 네이티브가 **같은 정규화 문서·같은 해시**를 갖고, 판정은 그 문서를 컴파일한 네이티브 엔진 하나가 한다"로 해석합니다. 이 해석은 S-02(정책 해시 = 에이전트 정규화 해시 = fixture)와 네이티브 판정 시나리오로 확인합니다. 근거: FR-RULE-27·D-11("한 DLL을 공유")에 맞습니다. 판정 코드가 한 바이너리에만 있어 버전이 어긋나지 않고, 요청당 DLL 경계 호출 비용은 간접 호출 하나입니다. 대안은 둘입니다. 판정 코어를 정적 라이브러리로 두 후킹 DLL에 링크하는 방법이 있습니다(DLL 경계 없음, 같은 코드가 세 바이너리에 들어감). 에이전트에 판정 P/Invoke를 더하는 방법도 있습니다(D-1 위반이라 권장하지 않음).
- **Q2. 판정 경로의 힙 할당** — 권장: **없음**(고정 크기 작업 공간, S-34로 확인). 근거: LSASS 요청 스레드에서 힙 잠금 경합과 할당 실패 경로를 없앱니다(FR-LDAP-14 "잠금 없음"). 대안: 스레드별 작업 공간 재사용(첫 할당 허용).
- **Q3. 면제 대표 순서** — 2026-11-05에 바뀜: 면제가 block 규칙에만 있게 되어 면제된 규칙 중 앞 번호입니다(BR-12). 처음 권장안은 면제된 block 중 앞 번호, 없으면 면제된 allow 중 앞 번호였습니다. 근거: 면제 기록의 목적은 "차단을 피한 요청"을 드러내는 것이라 block 쪽이 먼저입니다. 대안: block과 allow를 구분하지 않고 앞 번호.
- **Q4. LDAP의 IP를 모르는 요청** — 권장: RPC와 같게 `ips`가 있는 block에는 맞고 allow에는 맞지 않으며, `except.ips`로는 면제하지 않습니다. 근거: 5.3.7 "IP를 모르는 호출의 처리"는 공통 판정 범위이고, FR-LDAP-13·FR-RULE-33이 LDAP에도 "IP를 모르는 요청"을 적용합니다. 면제는 차단을 푸는 쪽이라 allow와 같은 방향으로 둡니다. 대안: LDAP은 IP를 모르면 `ips` 조건이 아무 쪽에도 맞지 않습니다(내장 필터 방식, 차단이 약해짐).
- **Q5. modifydn과 attributes** — 결정: **통과**(delete·extended와 같음). 원본은 modifydn 요청에 속성 목록을 넣지 않아 attributes 조건을 통과시킵니다. 그래서 원본과 판정 범위가 같고, 차단 쪽(속성 block 규칙이 이름 변경에도 걸림)입니다. 초안 권장안(통과하지 않음, A.4.1 표 글자 그대로)은 원본보다 차단이 좁아져 채택하지 않았습니다. PRD A.4.1 표를 함께 고칩니다.
- **Q6. 요청에 값이 없을 때** — 권장: `users`·`dn`·`oid`·`filter`·RPC `protocol`은 요청에 값이 없으면 맞지 않습니다. `scope`만 통과합니다(PRD 문구). 근거: 없는 값이 조건에 맞으면 조건이 조용히 넓어집니다.
- **Q7. 검색 조건식 포함 비교의 세부** — 권장(BR-31·32): `&` 부분집합은 포함입니다. `|` 부분집합은 포함이 아닙니다. `!` 아래 노드도 "트리 안 노드"로 포함합니다(B.1.3 "요청 트리 안에 같은 조건 노드"). 자식 하나인 `&`·`|`는 벗깁니다. 값의 `\xx`는 바이트로 풀되 와일드카드와 구분합니다. 근거: B.1.3 표를 모두 만족하는 가장 단순한 규칙이고, `!`·이중 부정·단일 자식 감싸기로 block을 피하는 길이 없습니다. 대가: `(!(servicePrincipalName=*))`도 SPN block에 맞습니다(막지 않아도 될 요청까지 막는 과차단 쪽).
- **Q8. 대소문자 무시의 범위** — 권장: Unicode 단순 대소문자 접기(Unicode 15.1 고정, 표는 코어에 포함). 근거: Windows 계정 이름과 DN은 ASCII 밖 글자도 대소문자를 무시합니다. 그래서 ASCII만 접으면 `CORP\Åsa` block을 `corp\åSA`로 피할 수 있습니다. 대안: ASCII만 접기(표 없음, 원본 동작을 확인하지 못함).
- **Q9. 요청 주소의 존·앞자리 0** — 권장: IPv6 `%존`은 떼고 비교하고, 앞자리 0 있는 IPv4는 IP를 모름(block 쪽)으로 봅니다. 근거: Windows가 링크 로컬 주소에 존을 붙여 줄 수 있고 규칙 값에는 존이 없습니다(RULE-001 BR-37). 앞자리 0은 8진수로 읽는 구현이 있어 모호합니다. (2026-11-04 리뷰 반영: `%` 뒤가 빈 주소는 존을 떼지 않고 IP를 모름으로 다룹니다. 4.2절.)
- **Q10. 성능 측정과 게이트** — 권장: `purplex-rules-tests`에 `perf` 라벨 테스트(S-35)를 두고 게이트 ctest에서 뺍니다. Release에서 사람이 또는 VS Code 작업으로 실행합니다. 평균은 서로 다른 요청 1,000개를 100번 돌린 값입니다. 근거: 공유 개발 PC와 CI의 시간 변동으로 게이트가 흔들리지 않게 합니다. 대안: 게이트에 넣되 목표의 10배를 상한으로 둡니다(회귀만 잡음).
- **Q11. 맞은 규칙 JSON 모양** (COLL-001로 없앰, 2026-11-30) — 권장: 정규화 문서의 규칙 객체 그대로입니다(BR-6: `audit` 포함, 그룹은 SID). 근거: 에이전트와 DLL이 같은 바이트를 갖고 다시 계산하지 않습니다(FR-COLLECT-08). 정규화 형식이 이미 한 줄이고 순서도 고정입니다. PRD FR-COLLECT-08 예시만 고치면 됩니다.
- **Q12. 판정 실패 결과값** — 권장: allow, 기록 1(BR-40). 근거: 후킹 울타리의 판정 전 실패와 같은 fail-open이고, 기록 1로 실패가 이벤트에 드러납니다. 대안: allow, 기록 0(조용히 통과).
- **Q13. SID 이진값과 속성 거르기의 위치** — 권장: SID 제공 콜백 함수는 토큰 그룹을 속성과 함께 그대로 줍니다. 켜진 그룹 거르기와 SID 형식 확인은 코어가 합니다(BR-19·30·37). 근거: 순수 코어에서 테스트할 수 있고, LDAP·RPC 껍데기가 같은 규칙을 두 번 구현하지 않습니다.
- **Q14. LDAP groups와 사용자 SID** — 권장: 보지 않습니다(A.4.1 "그룹 SID 중 하나"). RPC `sid`만 사용자 SID를 봅니다(A.5.1).
- **Q15. 토큰을 못 읽음** — 권장: 요청자 SID 없음으로 봅니다(PRD 5.11 그대로). 결과: 그룹 조건이 있는 allow, 그룹 조건이 있는 면제, sid allow가 걸리지 않고, 그룹 조건 block도 걸리지 않습니다.
- **Q16. 컴파일하는 kind** — 권장: LdapRuleSet·RpcRuleSet만 컴파일합니다(기대 kind 1·2). RpcPlatformFilterSet은 Windows가 판정하므로 컴파일하지 않습니다(Phase 4).
- **Q17. dn 접미사의 경계** — 권장: 글자 그대로의 접미사입니다(PRD "이 값으로 끝나는지", 원본과 같은 판정 범위). 대가: `CN=a\,OU=Servers,DC=corp,DC=local`처럼 이스케이프된 쉼표가 든 RDN(DN을 쉼표로 나눈 한 칸)도 `OU=Servers,…` 규칙에 맞습니다(과차단 쪽). 대안: RDN 경계(`,` 바로 뒤 또는 전체)에서만 접미사로 인정합니다.
- **Q18. 판정 한 번의 스택 상한** — 권장: 64KiB입니다(요청 조건식 항목 512개의 정규화 작업 공간 포함). LSASS RPC 작업 스레드의 스택 크기를 Phase 2에서 확인해 줄일 수 있습니다.
- **Q19. RPC protocol 대소문자** — 권장: 대소문자 무시 부분 일치입니다(규칙 값은 이미 소문자이고 요청 값도 보통 소문자라 원본과 판정 범위가 같음).

## 변경 이력

| 날짜 | 변경 | 사유 |
| --- | --- | --- |
| 2026-11-04 | 초안 작성(draft) | Phase 1 규칙 코어 요청(메인 세션 위임), PRD 16.2·16.4, 원본 대조 결과(a42b4a1) |
| 2026-11-04 | 승인(approved), 사용자 위임. Q5를 권장안과 반대로 결정: modifydn은 `attributes` 조건을 통과(BR-21, AC-10, 8장, S-18 마지막 행 `block`·"유지") | 사용자 위임(2026-11-04, harness-guide 13.4)으로 메인 세션이 검토. Q5: 원본은 modifydn 요청에 속성 목록을 넣지 않아 속성 조건을 통과시키므로, 초안 권장안(통과 안 함)은 원본보다 차단이 좁아짐 → 원본과 같은 "통과"로 정하고 PRD A.4.1 표를 고침. 나머지 Q1~Q4·Q6~Q19는 권장안. Q4(LDAP의 IP를 모르는 요청 = 차단 쪽, `except.ips` 면제 안 함)는 원본(LDAP `ips`가 어느 쪽에도 안 맞음)과 다른 의도적 변경이라 PRD FR-RULE-33과 5.3.7 차이표에 적음. Q11에 따라 PRD FR-COLLECT-08 예시에 `audit` 추가. 안전 방향 항목(8장 3)은 최종 보고에서 사람 확인 권장으로 표시. 하네스 `perf` 라벨 제외(Q10)는 구현 단계에서 하네스 변경 이력과 함께 |
| 2026-11-04 | 리뷰 반영(사용자 위임으로 승인). BR-42 신설(공급 함수 예외 계약), BR-40 상태 목록에 -2 추가, 4.1절 공급 함수 형 주석, 4장 계약 표 행, 4.2절 빈 존 행과 "IP를 모르는 요청" 문단, Q9 보충, AC-8에 S-41, AC-21 신설, 5장 fail 방향·7장(담당·정본·남기는 변경 5)·8장 2·3 보강. 시나리오 S-40(공급 함수 예외)·S-41(빈 존) 추가. 기존 시나리오 기대값은 바꾸지 않음 | 코드 리뷰 `artifacts/final/review-report.md` Minor 1·2. 메인 세션 결정(사용자 위임 2026-11-04): (1) 공급 함수는 C++ 예외를 내보내지 않아야 하며 이것은 호출자 계약으로 `rules-abi.md`에 적는다. 그래도 나오면 판정 함수가 밖으로 내보내지 않고 상태 -3과 BR-40 판정(allow, 기록 1, 대표·면제 -1)을 돌려준다. SEH는 여전히 잡지 않는다(AGT-001 Q10). 근거: BR-40의 -3 경로를 보이는 테스트가 저장소에 없고 ABI 문서에 공급 함수 예외 계약이 없었으며, `/EHsc`에서 `extern "C"` 함수 포인터 호출 둘레의 울타리가 생략될 가능성(리뷰 가능성 2)을 S-40이 바로 드러낸다. `std::bad_alloc`은 AGT-001 BR-8·`export_fence.h`의 상태 구분대로 -2로 적었다(메인 세션 결정 "-3"을 울타리 규칙에 맞춰 세분, 결과값은 같음. 메인 세션 확인 권장). (2) 존이 빈 IPv6 요청 주소(`fe80::1%`)는 IP를 모르는 요청. 구현(`ip_address.cpp` `request_address`)이 이미 그렇게 다루던 해석을 스펙에 기록한 것이며, 4.2절 "그 밖 → 모름"과 같은 안전 쪽이다. LDAP은 Q4대로 block 쪽이고 `except.ips`로 면제되지 않으며, RPC는 BR-28 그대로 같은 규칙을 따른다. 정본 문서 문장은 메인 세션 몫(7절 5) |
| 2026-11-04 | 구현 완료, 상태 `implemented`. 재리뷰 통과(Blocker·Major 0). 남긴 위험: 검색 조건식 대체 비교(항목 512개 초과 요청)는 서로 다른 `filter` 값마다 요청 전체를 훑어 비용이 규칙 수 × 요청 길이로 늘 수 있음(`ldap_decide.cpp` 대체 경로). **Phase 2에서 hook이 판정 함수를 부르기 전에** 서로 다른 filter 값이 많은 정책 + 1MiB 요청으로 perf를 측정해 S-38(100ms)·BR-41 안인지 확인하고, 넘으면 다중 패턴 검색으로 바꾼다 | 코드 리뷰 재확인 1회차(`artifacts/final/review-report.md`) 가능성 1. Phase 1에서는 hook이 판정 함수를 부르지 않아 영향 없음(사용자 위임으로 기록하고 진행) |
| 2026-11-05 | 문장만 쉽게 고침(동작·값·시나리오 변경 없음). "쉽게 말하면" 문단 추가, "정본"을 "기준 문서"로 통일 | 사용자 지시: 초보 개발자도 이해할 수 있게 풀어서 설명 |
| 2026-11-05 | 동작 변경(사용자 결정): `except`는 block 규칙에서만 씁니다(RULE-001 BR-47). 면제됨 정의, BR-12, BR-25 근거, AC-12, Q3, S-24 표를 고침. S-24는 allow 규칙의 `except`를 빼고, 면제된 allow를 보던 행을 block과 면제가 함께 있는 행으로 바꿈. 승인(사용자 위임) | 사용자 지시. `except.ips`가 있는 allow가 IP를 모르는 요청에서 허용되는 문제가 없어짐 |
| 2026-11-05 | 용어만 바꿈(동작 변경 없음): `공급 함수`를 `SID 제공 콜백 함수`로 통일. 코드 이름 `PurplexRulesSidSupplier`가 하는 일이 이름에서 드러나게 함. S-40의 `Scenario:` 문장과 테스트 주석도 같이 고침. 3.7절 제목과 BR-37의 `공급`은 `제공`으로 바꿈 | 사용자 지시 |
| 2026-11-05 | 문장만 고침(동작 변경 없음): BR-25에 빠진 `없거나`를 넣어 BR-19·BR-30, `docs/dev/rule-semantics.md`, 코드(`requester_sids.cpp`)와 맞춤 | 사용자 지시 |
| 2026-11-05 | 태그 이름만 바꿈: `@functional`을 `@feature`로 바꿨습니다(7줄). 시나리오 문장, 테스트, 동작은 그대로입니다 | HAR-002 BR-56: `@functional`이 새 등급 이름이 되어 지금 태그의 이름을 바꿈 |
| 2026-11-13 | 5장 색인 방향의 "후보가 8개 이하가 되면 꼼꼼히 비교" 줄을 구현대로 고침(dn·filter·CIDR도 비트 묶음에 반영, 8개 단계 없음). 동작 규칙·시나리오·테스트 기대값은 그대로임 | Phase 0~4 점검(`artifacts/prd-gap/phase0-4.md` 3.2절): 구현은 처음부터 이 방향을 따르지 않았고 결과가 전수 비교와 같음은 BR-7·S-33이 보증함. PRD FR-RULE-23·24, D-45와 맞춤 |
| 2026-11-30 | COLL-001로 없앰(범위 이동): 맞은 규칙 JSON과 `purplex_rules_policy_rule_json`. 1장 목표의 한 줄, BR-6의 JSON 부분, 4장 계약 표 행, 4.1절 선언, AC-3, Q11에 "COLL-001로 없앰"을 표시함. 시나리오: S-05의 `rule_json` 행 3개(`rule_json(1)`, `rule_json(2)`, NULL 정책의 `rule_json(0)`)를 지움. S-06은 시나리오 파일에서 빼고 번호를 비워 둠(다시 쓰지 않음). S-39는 시나리오 글자가 그대로이고, 시험 코드의 `rule_json` 확인 한 줄만 빠짐. 수준별 표를 `@unit @native` 34개, 합계 40개로 고침. 상태는 implemented 그대로 | COLL-001 승인(2026-11-30, 사용자 지시 "match_rule_json은 더 이상 만들지 않는다", PRD D-47). 시나리오를 남겨 두면 게이트 spec-trace가 "테스트 없음"으로 실패하므로 RPC-005(2026-11-12)처럼 번호를 비우는 방식을 씀 |
| 2026-12-14 | RPC-006으로 대체된 부분이 있습니다: 내장 필터 파일과 `RpcPlatformFilterSet` 종류가 없어지고 `rpc-rules.json` 규칙의 `target`을 씁니다(RPC-006 10.1절) | 사용자 요청 |
| 2026-12-28 | RPC-007로 대체된 부분이 있습니다: RPC `sid` 조건은 규칙의 SID 여러 개 중 하나와 같으면 맞음(BR-30) (RPC-007 10.1절) | 사용자 요청 |
| 2026-12-28 | RPC-008로 대체된 부분이 있습니다: `opnum`이 여러 개면 하나와 같으면 맞음 (RPC-008 10.1절) | 사용자 요청 |
