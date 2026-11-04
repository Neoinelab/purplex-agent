# RULE-002 규칙 판정 엔진 (purplex-rules, Phase 1 후반)

상태: implemented

- 배경: PRD 16.2 Phase 1(규칙 코어)의 두 번째 절반입니다. RULE-001이 만든 **정규화 문서**를 받아 **변하지 않는 컴파일된 정책(스냅샷)**으로 바꾸고, LDAP 요청·RPC 호출 하나에 대해 허용/차단·기록·대표 규칙을 정합니다. 후킹 DLL(Phase 2·3)이 LSASS·RPC 프로세스 안에서 요청마다 부르는 코드이므로, 판정 경로에 잠금·I/O·외부 조회가 없어야 합니다(FR-LDAP-14). 에이전트(C#)는 판정하지 않습니다(D-1).
- 크기: **대**. `purplex-rules.dll` C ABI에 판정 함수·요청 구조체를 더하고(4.1절), 판정 규칙(3장)이 후킹 DLL의 집행 결과를 정합니다. 안전 방향(fail-open/closed)에 닿는 규칙이 여럿입니다(8장).
- 의존: **RULE-001**(엄격 읽기·정규화·재읽기·IP/UUID/SID/검색 조건식 문법 해석). 이 스펙은 RULE-001이 `approved`가 된 뒤에 구현을 시작합니다. RULE-001의 정규화 형식(4.3절)과 재읽기(3.9절)를 그대로 씁니다.
- 관련 정본: PRD 5.3.1(FR-RULE-01~10), 5.3.3·5.3.4(비교 방법), 5.3.6(FR-RULE-23~26), 5.3.7(같은 것·달라지는 것), 5.3.8(FR-RULE-33·35), FR-LDAP-13·14·16, FR-COLLECT-08, 5.11 "실패했을 때 기본 동작", 9.1 "판정 범위 유지 테스트", 12장 D-1·D-11·D-24·D-25·D-26, 부록 A.4·A.5, 부록 B.1·B.2.
- **implemented 때 채울 정본**: `docs/dev/rule-semantics.md`(판정 원칙, 조건별 비교, 면제, IP를 모르는 요청, 검색 조건식 포함 비교, 실패 방향), `docs/dev/rules-abi.md`(4.1절 판정 ABI).
- clean-room: 원본 대조로 확인한 것은 동작(판정 범위)뿐입니다. 이 스펙의 이름은 PRD 14장의 새 이름이거나 여기서 새로 정한 것이며, 색인·비교의 내부 구조는 정하지 않습니다(구현이 새로 설계).

## 1. 목표 / 범위 밖

### 목표

1. **정책 컴파일**: 정규화 문서 바이트 → RULE-001 재읽기 → 불변 정책. 정책에는 규칙별 비교용 값(IP 숫자, UUID 바이트, SID 이진값, 검색 조건식 트리), 규칙별 "맞은 규칙 JSON 한 줄"(FR-LDAP-14, FR-COLLECT-08), 이름, `verbose`, 문서 `settings.debug`, 해시가 들어 있습니다.
2. **판정 원칙**(FR-RULE-01~06): allow가 이김, 대표 규칙은 목록 앞쪽, 안 맞으면 허용+기록, `기록 = audit || Overrode || 면제됨`.
3. **LDAP 조건 9가지와 `except`**: operations, ips, users, groups, dn, attributes(FR-RULE-35·D-26), oid, filter(뜻 비교, 깊이 32·항목 512), scope.
4. **RPC 조건 5가지**: uuid, opnum, ip(IP를 모르는 호출은 차단 쪽), protocol(부분 일치), sid(사용자 SID + 켜진 그룹 SID, 차단 전용 제외).
5. **IP 숫자 비교**(FR-RULE-33·D-24): 요청 주소의 IPv4 대응 IPv6는 IPv4로, 숫자로 못 바꾸면 "IP를 모르는 요청".
6. **비싼 값은 한 번만, 맨 나중에**(FR-RULE-24·26, FR-LDAP-13): 요청자 SID 목록은 주입된 공급 함수로 요청당 최대 한 번, 다른 조건이 모두 맞은 뒤에만 읽습니다.
7. **성능·색인**(FR-RULE-23~25): 규칙 8,192개에서 LDAP 10µs·RPC 1µs 목표, 판정 경로 힙 할당 없음.
8. **판정 범위 유지 테스트**(9.1): 원본과 같은 판정은 "유지", PRD가 일부러 바꾼 판정(D-24·D-25·D-26, FR-RULE-14 등)은 "변경"으로 표시한 표.

### 범위 밖

| 항목 | 들어갈 곳 |
| --- | --- |
| 문서 해석·검증·정규화·재읽기, IP/UUID/SID/조건식 **문법** 해석 | RULE-001 |
| 공유 메모리 수신, 정책 원자적 교체(스냅샷 포인터 교체), `config_updated`/`config_rejected` | Phase 2·3 (`purplex-ldap/host`·`purplex-rpc/host`, `purplex-hostkit`) |
| 요청 정보 모으기(연결 주소에서 포트 떼기, bind 이름, 토큰 열기, LSASS 검색 조건 구조를 글자로 바꾸기) | Phase 2·3 hook 껍데기. 이 스펙은 그 결과를 **입력**으로 받음 |
| 집행(검색 조건 바꾸기, 오류 코드 50, ERROR_ACCESS_DENIED)과 이벤트 JSON | Phase 2·3 |
| `verbose`·`settings.debug`에 따른 진단 출력 | Phase 2·3 (이 스펙은 값만 노출) |
| `RpcPlatformFilterSet` 판정(Windows가 판정) | Phase 4 WFP 필터 생성 |
| C# 판정 호출 | 하지 않음(D-1) |

## 2. 용어

- **정책**: 컴파일 결과. 만든 뒤 바뀌지 않는 불투명 개체입니다. 여러 스레드가 동시에 판정에 써도 됩니다.
- **규칙 번호**: 정규화 문서 `rules` 배열의 0 기준 위치. 판정 결과·이름·JSON 조회가 모두 이 번호를 씁니다.
- **맞음**: 규칙의 `match`에 남은 조건이 모두 요청에 맞음(조건이 없으면 언제나 맞음).
- **면제됨**: 규칙이 맞았고 그 규칙의 `except`(남은 항목이 있을 때)도 모두 맞아 그 규칙을 건너뜀. LDAP만.
- **유효 규칙**: 맞았고 면제되지 않은 규칙.
- **Overrode**: 유효 allow가 있고 유효 block도 있음.
- **요청자 SID 목록**: 공급 함수가 돌려준 사용자 SID와 그룹 SID(각각 속성 비트 포함). LDAP `groups`·`except.groups`와 RPC `sid`에만 씁니다.
- **켜진 그룹**: 속성에 `SE_GROUP_ENABLED`(0x4)가 있고 `SE_GROUP_USE_FOR_DENY_ONLY`(0x10)가 없는 그룹.
- **IP를 모르는 요청**: 요청 주소가 비었거나 4.2절 규칙으로 숫자로 바꿀 수 없는 요청.
- **글자 접기**: 대소문자 무시 비교에 쓰는 변환(Q8 권장: Unicode 단순 대소문자 접기).

## 3. 동작 규칙

### 3.1 정책 컴파일

- BR-1: 컴파일 입력은 정규화 문서 바이트와 기대 kind(1 = LdapRuleSet, 2 = RpcRuleSet)다. 먼저 RULE-001 재읽기(RULE-001 BR-60~63)를 하고, 적용 불가면 정책을 만들지 않으며 결과의 오류는 재읽기 이유다(문서 전체 거부, FR-RULE-28 (4)).
- BR-2: 적용 가능하면 정책을 만든다. 결과는 통과이고, 경고는 재읽기 정규화의 경고(SID로 못 바꾼 그룹, 조건식 해석 실패)이며, 요약(kind·version·규칙 수)과 해시는 RULE-001과 같다. 결과의 정규화 바이트는 NULL·0이다.
- BR-3: 정책 해시는 입력 바이트 전체의 FNV-1a 64(RULE-001 BR-59)다. 그래서 에이전트가 정규화 결과에서 받은 해시와 같다(FR-RULE-30·31).
- BR-4: 정책은 입력 바이트·결과 개체를 가리키지 않는다. 컴파일이 끝나면 호출자가 입력 버퍼와 결과를 해제해도 정책은 그대로 쓸 수 있다. 정책끼리도 서로 독립이다.
- BR-5: 컴파일 때 값을 판정용으로 바꾼다: IP·CIDR → 숫자와 접두 길이, UUID → GUID 메모리 배치 16바이트(4.1절), SID 문자열 → SID 이진값, 검색 조건식 → 정규화 트리(3.6절)(해석 실패한 조건식은 글자 비교용 접힌 글자). LDAP `groups`·`except.groups`의 SID 문자열이 아닌 값(RULE-001에서 SID로 못 바꾼 그룹 이름)은 **어떤 요청에도 맞지 않는 값**으로 둔다(FR-RULE-34).
- BR-6: 규칙마다 "맞은 규칙 JSON"을 만든다. 이것은 정규화 문서의 그 규칙 객체 바이트 그대로(한 줄, RULE-001 4.3절 형식, `name`이 있으면 맨 앞)이며 NUL로 끝난다. 규칙 이름은 `name` 값, 없으면 빈 문자열이다.

### 3.2 판정 원칙 (LDAP·RPC 공통)

- BR-7: 규칙을 모두 본 것과 같은 결과를 낸다(색인은 속도를 위한 보조이며 결과를 바꾸지 않는다, FR-RULE-24).
- BR-8: 유효 allow가 하나라도 있으면 **allow**이고 대표는 번호가 가장 작은 유효 allow다. Overrode는 유효 block이 있을 때 참이다(FR-RULE-01·04).
- BR-9: 유효 allow가 없고 유효 block이 있으면 **block**이고 대표는 번호가 가장 작은 유효 block이다(FR-RULE-02·04).
- BR-10: 유효 규칙이 없으면 **allow**, 대표 없음(-1), **기록 1**이다(FR-RULE-03). 빈 정책(`rules: []`)도 같다.
- BR-11: 기록은 `대표 규칙의 audit || Overrode || 면제된 규칙이 하나라도 있음`이다(FR-RULE-06). BR-10의 경우는 언제나 1이다.
- BR-12: 면제 대표(`exempted_rule`)는 면제된 block 중 번호가 가장 작은 것, 없으면 면제된 allow 중 번호가 가장 작은 것, 없으면 -1이다(Q3). 면제된 규칙은 유효 규칙이 아니므로 Overrode를 만들지 않는다.
- BR-13: 한 규칙 안의 조건 종류끼리는 모두 맞아야 하고(AND), 목록 조건 안의 값은 하나만 맞으면 된다(OR)(FR-RULE-05). `except`의 항목끼리도 AND, 각 목록 안은 OR다(A.4.2). `except`는 규칙의 `match`가 모두 맞았을 때만 본다.

### 3.3 대소문자 무시 비교

- BR-14: "대소문자 무시"(users, dn, attributes, 검색 조건식, RPC protocol)는 양쪽을 글자 접기한 뒤 코드 포인트를 비교한다. 접기는 Unicode 15.1 `CaseFolding.txt`의 C·S 항목(단순 접기)이다(Q8). 잘못된 UTF-8 바이트는 접지 않고 바이트 그대로 비교한다. 로캘에 따라 달라지지 않는다.
- BR-15: oid, uuid, opnum, SID는 정확히 비교한다(oid는 바이트 그대로).

### 3.4 LDAP 조건

요청 입력(4.1절 `PurplexRulesLdapRequest`): 작업 종류, 범위, 주소 글자, 사용자 글자, DN, 검색 조건식 글자, OID, 속성 목록, 요청자 SID 공급 함수. 비어 있는 글자는 "요청에 그 값이 없음"이다.

- BR-16 `operations`: 요청 작업 종류가 목록에 있으면 맞다.
- BR-17 `ips`: 요청 주소를 4.2절대로 숫자로 바꿔, 목록의 단일 주소와 같거나 CIDR 범위 안이면 맞다(FR-RULE-33). IPv4 규칙 값과 IPv6 요청(대응 주소 제외)은 서로 맞지 않는다. **IP를 모르는 요청**은 block 규칙의 `ips`에는 맞고 allow 규칙의 `ips`에는 맞지 않는다(5.3.4·5.3.7 "IP를 모르는 호출의 처리", Q4).
- BR-18 `users`: 요청 사용자 글자와 목록 값 하나가 대소문자 무시로 **완전히 같으면** 맞다. 요청에 사용자가 없으면 맞지 않는다.
- BR-19 `groups`: 요청자 SID 목록의 **켜진 그룹** SID 중 하나가 목록의 SID와 이진값으로 같으면 맞다. 사용자 SID는 보지 않는다(A.4.1, Q14). 공급 함수가 없거나 실패하면 그룹이 없는 것으로 본다(5.11 "요청자 토큰을 못 엶", Q15).
- BR-20 `dn`: 요청 DN이 규칙 값으로 **끝나면**(대소문자 무시, 글자 그대로의 접미사) 맞다. 요청에 DN이 없으면 맞지 않는다(Q6·Q17).
- BR-21 `attributes`:
  - search이고 요청 속성 목록이 비었거나 값 `*`가 하나라도 있으면 목록 내용과 상관없이 맞다(FR-RULE-35·D-26). `+`·`1.1`은 보통 이름이다.
  - 그 밖에는 요청 속성 중 하나가 목록 값 하나와 대소문자 무시로 같으면 맞다. search가 아닌 요청의 `*`는 보통 이름이다.
  - delete·extended·modifydn은 이 조건을 언제나 통과한다(5.3.3, Q5: 원본도 modifydn 요청에 속성 목록을 넣지 않아 통과).
- BR-22 `oid`: 요청 OID와 바이트가 같으면 맞다. 요청에 OID가 없으면 맞지 않는다.
- BR-23 `filter`: 3.6절. 요청에 검색 조건식이 없으면 맞지 않는다.
- BR-24 `scope`: 요청 범위가 없으면(0) 통과하고, 있으면 같을 때 맞다(5.3.3).
- BR-25 `except`: `users`·`ips`·`groups`는 위 BR-17~19와 같은 비교다. 단 **IP를 모르는 요청은 `except.ips`에 맞지 않는다**(면제는 허용 쪽이므로, Q4). 공급 함수가 실패하면 `except.groups`에 맞지 않는다.

### 3.5 RPC 조건

요청 입력(4.1절 `PurplexRulesRpcCall`): 인터페이스 UUID 16바이트, opnum, 주소 글자, 프로토콜 글자, 요청자 SID 공급 함수.

- BR-26 `uuid`: 16바이트가 같으면 맞다(대소문자 차이는 정규화가 없앰).
- BR-27 `opnum`: 같으면 맞다. 요청 opnum이 65535보다 크면 어떤 `opnum` 조건에도 맞지 않는다.
- BR-28 `ip`: BR-17과 같다(IP를 모르는 호출은 block에 맞고 allow에 안 맞음, 5.3.4).
- BR-29 `protocol`: 요청 프로토콜 글자에 규칙 값이 대소문자 무시로 **들어 있으면** 맞다(`ip_tcp` → `ncacn_ip_tcp`). 요청에 프로토콜이 없으면 맞지 않는다(Q19).
- BR-30 `sid`: 요청자 사용자 SID 또는 **켜진 그룹** SID 중 하나가 규칙 SID와 같으면 맞다(5.3.4). 공급 함수가 없거나 실패하면 맞지 않는다.

### 3.6 검색 조건식 비교 (LDAP `filter`)

- BR-31: 규칙과 요청의 조건식을 RULE-001 BR-35 문법(깊이 32, 항목 512)으로 해석하고 아래로 정규화한다: 속성 이름·값을 글자 접기, 값의 `\xx`는 바이트로 풀기(와일드카드 `*`와 글자 `\2a`는 구분), 같은 연산자(`&`·`|`) 중첩 평탄화, 자식 정렬, 같은 자식 중복 제거, 자식 하나인 `&`·`|` 벗기기.
- BR-32: 정규화된 규칙 조건식 R이 요청 조건식 T에 "들어 있음"은 다음 중 하나다: (1) R과 T가 같음, (2) R과 T가 모두 `&`이고 R의 자식이 모두 T의 자식에 있음, (3) T의 자식(어느 깊이든, `!` 아래 포함) 중 하나에 R이 들어 있음. R이 `|`이면 (1)·(3)만 쓴다(`|`의 부분집합은 포함으로 보지 않음, Q7).
- BR-33: 규칙 조건식을 해석하지 못했거나(RULE-001 경고) 요청 조건식이 문법·깊이·항목 상한을 넘으면, 규칙 조건식 글자(정규화 문서에 쓴 그대로)가 요청 조건식 글자에 대소문자 무시로 들어 있는지로 대신 판단한다(5.3.3, 5.11 "로그").
- BR-34: 요청 조건식 해석은 요청당 최대 한 번이다(FR-RULE-26).

### 3.7 요청자 SID 공급

- BR-35: 판정은 공급 함수를 요청당 **최대 한 번**, `groups`·`except.groups`·`sid`를 확인해야 하는 규칙이 그 밖의 조건을 모두 맞았을 때 처음 부른다. 그런 규칙이 없으면 부르지 않는다(FR-RULE-24·26, FR-LDAP-13, 5.3.4).
- BR-36: 공급 함수가 0이 아닌 값을 돌려주면 그 판정 동안 요청자 SID가 없는 것으로 본다(다시 부르지 않음).
- BR-37: 공급된 SID 중 형식이 틀린 것(첫 바이트 1이 아님, 하위 권한 수 > 15, 길이 ≠ 8 + 4×하위 권한 수, 포인터 NULL)은 없는 것으로 본다. 공급된 메모리는 판정 함수가 돌아올 때까지만 쓴다.

### 3.8 판정 함수의 호출 규칙

- BR-38: 판정 함수는 정책을 바꾸지 않고, 잠금·파일·네트워크·OS 조회·힙 할당을 하지 않는다(FR-LDAP-14, Q2). 같은 정책을 여러 스레드가 동시에 써도 각 판정은 혼자 부른 것과 같은 결과다.
- BR-39: 인수 오류는 상태 -1이다: 정책·요청·결과 포인터 NULL, 정책 kind와 함수 종류가 다름(LDAP 판정에 RPC 정책 등), LDAP 작업 종류가 1~7 밖, 범위가 0~3 밖, `length`>0인데 `data`가 NULL인 글자, `attribute_count`>0인데 `attributes`가 NULL, 예약 칸이 0이 아님.
- BR-40: 상태가 0이 아니면(-1, -2, -3) 결과 포인터가 NULL이 아닐 때 결과를 **allow, 기록 1, Overrode 0, 대표 -1, 면제 대표 -1**로 채운다(Q12. 판정 전 실패는 fail-open인 FR-LDAP-15 (1)과 같은 방향이며, 기록으로 드러나게 함). 내보낸 함수는 AGT-001 울타리 규칙(C++ 예외만 잡음, SEH 없음, RULE-001 Q8)을 따른다. -2·-3은 BR-42의 공급 함수 예외로만 생긴다(판정 본문은 할당하지 않음, BR-38).
- BR-41: 요청 글자 값에는 길이 상한을 두지 않는다(호출자가 FR-LDAP-16의 1MiB 상한을 지킴). 판정 시간은 요청 글자 길이에 비례할 수 있으나 규칙 수에 대해서는 FR-RULE-25 목표를 지킨다.
- BR-42: 요청자 SID 공급 함수는 C++ 예외나 `longjmp`로 판정 함수 밖으로 빠져나가지 않아야 한다. 이것은 **호출자 계약**이며 `docs/dev/rules-abi.md` 공급 함수 절에 적는다(Phase 2·3 hook 쪽 공급 함수는 본문을 예외가 나가지 않는 경계로 감쌈). 그래도 공급 함수에서 C++ 예외가 나오면 판정 함수는 그 예외를 밖으로 내보내지 않고, 결과를 BR-40대로 채우며, 상태는 `std::bad_alloc`이면 -2, 그 밖의 C++ 예외(표준 예외가 아닌 값 포함)는 -3이다(AGT-001 울타리의 상태 구분 그대로). 그 판정에서 공급 함수를 다시 부르지 않는다. SEH(접근 위반 등)는 잡지 않는다(AGT-001 Q10, RULE-001 Q8).

## 4. 경계 계약

| 계약 | 쓰는 쪽 | 읽는 쪽 | 변경 |
| --- | --- | --- | --- |
| `purplex-rules.dll` C ABI 판정분 (4.1절) | `purplex-rules/core/purplex_rules.h` + 같은 폴더의 내보내기 구현 | `purplex-rules-tests`. Phase 2·3부터 `purplex-ldap/host`·`purplex-rpc/host`. 에이전트(C#)는 바인딩하지 않음(D-1) | 확장(함수 11개, 구조체 7개, 상수 추가) |
| 요청자 SID 공급 함수 예외 계약 (BR-42) | Phase 2·3 `purplex-ldap/host`·`purplex-rpc/host`의 공급 함수(지금은 `purplex-rules-tests`의 테스트 공급 함수) | `purplex-rules/core` 판정 함수(`policy_evaluate.cpp`의 울타리) | 신설(호출자 계약 문장, 형식 변화 없음) |
| 정규화 문서 바이트 (RULE-001 4.3절) | 에이전트(RULE-001 정규화) | 정책 컴파일(이 스펙) | 변경 없음(읽기만) |
| 정책 해시 (BR-3) | `purplex-rules/core` | 후킹 DLL이 `config_updated`·이벤트 `RulesetHash`에 실음(Phase 2·3), 에이전트가 비교(FR-RULE-32) | 신설(값은 RULE-001 해시와 같음) |
| 맞은 규칙 JSON·이름 (BR-6) | `purplex-rules/core` | 후킹 DLL 이벤트 `matched_rule_json`·`matched_rule_name`(Phase 2·3) → 에이전트가 그대로 전송(FR-COLLECT-08) | 신설(이벤트 파이프 NDJSON 형식 자체는 이번에 바꾸지 않음) |

공유 메모리, 이벤트 파이프 NDJSON, `config_updated`/`config_rejected`, `injection` 출력, 설정 키는 바꾸지 않습니다. 에이전트 C# 코드는 바뀌지 않습니다.

### 4.1 C ABI 추가분 — 승인 지점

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
const char* purplex_rules_policy_rule_json(const PurplexRulesPolicy* policy, size_t index);  /* 범위 밖 NULL */
int32_t     purplex_rules_policy_rule_verbose(const PurplexRulesPolicy* policy, size_t index); /* RPC verbose, 그 밖·범위 밖 0 */
int32_t     purplex_rules_evaluate_ldap(const PurplexRulesPolicy* policy, const PurplexRulesLdapRequest* request, PurplexRulesDecision* decision);
int32_t     purplex_rules_evaluate_rpc(const PurplexRulesPolicy* policy, const PurplexRulesRpcCall* call, PurplexRulesDecision* decision);
```

- 모든 함수에 `PURPLEX_RULES_API`·`PURPLEX_RULES_CALL`(AGT-001 4.1절). 구조체 배치·크기가 ABI의 일부입니다(테스트가 `offsetof`·`sizeof`로 확인).
- `purplex_rules_policy_compile`: `input->expected_kind`가 1·2가 아니면, 또는 `input`·`result`·`policy`가 NULL이거나 `input`이 AGT-001 BR-2 오류면 상태 -1이고 `*result`·`*policy`는 NULL입니다. 상태 0이면 `*result`는 언제나 있고, `*policy`는 판정이 통과일 때만 NULL이 아닙니다. 둘은 따로 해제합니다(`purplex_rules_result_free`, `purplex_rules_policy_free`).
- 조회 함수는 NULL 정책에 0·NULL을 돌려줍니다. `purplex_rules_policy_free(NULL)`은 아무 일도 하지 않습니다.
- 내보내기 수: AGT-001 6개 + RULE-001 12개 + 이 스펙 11개 = 29개.

### 4.2 요청 주소를 숫자로 바꾸는 규칙 (BR-17·28)

| 요청 주소 글자 | 판정에 쓰는 주소 |
| --- | --- |
| IPv4 점 표기(각 칸 0~255, 앞자리 0 없음) | 그 IPv4 |
| RFC 4291 IPv6 표기(대소문자 무관) | 그 IPv6 |
| IPv6 뒤에 `%<존>`(`%` 뒤에 1바이트 이상. 존 글자의 내용은 보지 않음) | 존을 뗀 IPv6 (Q9) |
| IPv6 뒤에 `%`만 있고 존이 빈 글자(`fe80::1%`) | IP를 모르는 요청 |
| IPv4 대응 IPv6(`::ffff:a.b.c.d`, `::ffff:XXXX:XXXX`) | IPv4 `a.b.c.d` (FR-RULE-33) |
| 빈 글자, 앞자리 0 있는 IPv4, 포트·괄호가 남은 글자, 호스트 이름, 그 밖 | IP를 모르는 요청 |

- 존이 빈 주소는 존을 떼어 비교하지 않고 "IP를 모르는 요청"으로 다룹니다. Windows가 존 없이 `%`만 붙여 주는 경우는 정상 경로가 아니므로, "그 밖 → 모름"과 같은 안전 쪽(차단 쪽)으로 둡니다.
- IP를 모르는 요청은 LDAP·RPC가 같은 규칙을 따릅니다: LDAP `ips`와 RPC `ip`는 block 규칙에만 맞고 allow 규칙에는 맞지 않으며(BR-17·28), LDAP `except.ips`로는 면제되지 않습니다(BR-25, Q4).

## 5. 비기능·안전

- **판정 경로**(Q2): 힙 할당·잠금·I/O·OS 조회 없음. 스택 사용은 판정 한 번에 64KiB 이하(리뷰 항목, Q18). 비트 묶음 등 작업 공간은 규칙 수 상한(8,192, RULE-001 BR-16)에 맞춘 고정 크기입니다.
- **성능**(FR-RULE-25, Q10): 규칙 8,192개 정책(4.1절 축이 고루 섞인 합성 규칙)에서 Release 빌드 평균 LDAP 판정 10µs 이하, RPC 판정 1µs 이하. 측정은 `perf` 라벨 테스트(S-35)이며 게이트에는 넣지 않습니다(시간 변동, 하네스 결정 지점).
- **색인**(FR-RULE-23·24): allow·block 나누기, 값 하나로 찾는 축별 표와 "그 조건을 안 쓴 규칙 집합", 후보 8개 이하에서 꼼꼼 비교, 그룹·sid는 맨 마지막. 내부 구조는 구현이 정하고, 결과는 BR-7대로 전수 비교와 같아야 합니다(S-33).
- **결정성**: 같은 정책·같은 요청이면 언제나 같은 판정(스레드, 로캘, 빌드 구성과 무관).
- **fail 방향**(8장 승인 지점): 이 스펙은 PRD 5.11·5.3.4가 정한 방향을 그대로 옮깁니다. 새로 정하는 것은 BR-40(판정 실패 결과값), BR-42(공급 함수 예외 = 판정 실패), BR-17·25(LDAP의 IP를 모르는 요청, `except.ips`), 4.2절(존이 빈 요청 주소 = IP를 모름), BR-37(형식이 틀린 요청자 SID)이며 모두 Q 또는 변경 이력에 근거를 적었습니다.
- **보안**: 요청 글자는 신뢰하지 않는 입력입니다(LSASS가 받은 클라이언트 값). 해석 상한(깊이 32·항목 512)을 넘으면 글자 비교로 대신하고, 재귀 깊이는 32로 묶입니다.

## 6. 수락 기준

컴파일 (네이티브)

- AC-1: 정규화 문서가 컴파일되고 정책 해시·규칙 수·kind가 RULE-001 정규화 결과와 `contracts/rules/appendix-b` fixture 값과 같다 → S-01, S-02
- AC-2: 정규화 문서가 아니거나 kind가 다르면 RULE-001 재읽기 이유로 거부되고 정책이 없으며, 인수 오류는 상태 -1이다 → S-03, S-04
- AC-3: 이름·맞은 규칙 JSON·verbose·debug 조회가 BR-6과 4.1절대로이고 NULL·범위 밖에 안전하다 → S-05, S-06

판정 원칙 (네이티브)

- AC-4: allow 우선, 같은 쪽 대표는 앞 번호, 안 맞으면 allow+기록 1, 빈 정책·조건 없는 block이 BR-7~10대로다(5.3.1 예시) → S-07, S-09, S-10
- AC-5: 기록이 `audit || Overrode || 면제됨`이다 → S-08, S-23
- AC-6: 조건끼리 AND, 목록 안 OR다 → S-11

LDAP 조건 (네이티브)

- AC-7: operations·users·dn·oid·scope가 BR-16·18·20·22·24대로다 → S-12, S-14, S-17, S-19
- AC-8: IP는 숫자로 비교하고, 요청 주소 형식은 4.2절(존이 빈 주소는 IP를 모름 포함), IP를 모르는 요청은 block 쪽이다(LDAP·RPC) → S-13, S-27, S-41
- AC-9: groups·sid는 켜진 그룹(차단 전용 제외)만, LDAP groups는 사용자 SID를 보지 않으며, 공급 함수는 필요할 때만 최대 한 번 부르고 실패하면 SID 없음이다 → S-15, S-16, S-29
- AC-10: attributes가 FR-RULE-35·D-26과 BR-21대로다(모든 속성 search는 맞음, `+`·`1.1`은 보통 이름, delete·extended·modifydn 통과) → S-07, S-18
- AC-11: 검색 조건식이 뜻으로 비교되고(부록 B.1.3 표), 해석 실패·상한 초과는 글자 포함 비교로 대신한다 → S-20, S-21, S-22
- AC-12: except는 규칙이 맞을 때만 보고 항목끼리 AND이며, 면제 대표는 block 쪽 먼저·앞 번호다 → S-23, S-24

RPC 조건 (네이티브)

- AC-13: uuid(GUID 배치)·opnum·protocol(부분 일치)·sid가 BR-26~30대로이고, 부록 B.2.1·B.2.2가 기대대로다 → S-25, S-26, S-27, S-28, S-29

판정 범위 (네이티브)

- AC-14: 판정 범위 유지 표는 원본과 같은 판정, 의도적 변경 표는 PRD가 정한 새 판정이고, 그 밖의 부록 B 예시가 설명대로 판정된다 → S-30, S-31, S-32

품질·안전 (네이티브)

- AC-15: 무작위 정책·요청에서 판정 결과가 전수 비교 기준 구현과 언제나 같다 → S-33
- AC-16: 판정 함수가 힙 할당을 하지 않는다 → S-34
- AC-17: 규칙 8,192개에서 LDAP 평균 10µs·RPC 평균 1µs 이하다(Release, `perf`) → S-35
- AC-18: 판정 인수 오류는 상태 -1과 BR-40 결과다 → S-36
- AC-19: 여러 스레드가 한 정책을 동시에 써도 결과가 같고, 정책은 입력·다른 정책과 독립이다 → S-37, S-39
- AC-20: 큰·깨진 요청 값과 형식이 틀린 SID에도 판정이 정해진 결과를 돌려주고 프로세스가 죽지 않는다 → S-38
- AC-21: 공급 함수가 C++ 예외를 던지면 판정 함수는 예외를 밖으로 내보내지 않고 상태 -3(`std::bad_alloc`은 -2)과 BR-40 결과를 돌려주며, 공급 함수는 한 번만 불린다(LDAP·RPC) → S-40

## 7. 영향 경계와 담당

| 경계 | 담당 | 테스트 프로젝트 |
| --- | --- | --- |
| `purplex-rules/core`: 정책 컴파일, 판정, 색인, 검색 조건식 정규화·포함 비교, 글자 접기, 요청 주소 해석 | native-engineer | `purplex-rules-tests` (+ Tests 표대로 `purplex-ldap-tests`·`purplex-rpc-tests`, `Purplex.Agent.Core.Tests`·`Service.Tests`) |
| `purplex-rules/core` 내보내기(4.1절), `purplex-rules/tests/CMakeLists.txt`의 `perf` 라벨 | native-engineer(내보내기), test-engineer(테스트 CMake) | `purplex-rules-tests` |
| 판정 테스트, 전수 비교 기준 구현(테스트 안), 할당 세기, 동시성·성능 테스트, 예외를 던지는 테스트 공급 함수(S-40) | test-engineer | `purplex-rules-tests` |
| C# | 변경 없음(D-1) | — |
| 정본 문서: `docs/dev/rule-semantics.md`(요청 주소 표의 빈 존 포함), `docs/dev/rules-abi.md`(공급 함수 절의 BR-42 예외 계약 포함), PRD 7장 "규칙 해석 DLL" 행 | 구현 PR(implemented 때) | `tools/check-spec-trace.ps1` |

이 스펙이 다른 곳에 남기는 변경(메인 세션 몫):

1. **하네스**: 게이트의 ctest 실행에서 `perf` 라벨을 빼는 설정(`tools/run-gates.ps1` 또는 CTest preset). 하네스 변경 이력과 `tools/tests` 확인이 필요합니다(Q10).
2. **AGT-001 S-36 기대값**: 내보내기 29개(RULE-001 7절 1과 함께).
3. **PRD 예시**: FR-COLLECT-08의 `matched_rule_json` 예시에 `audit`이 없습니다. 정규화 규칙 객체 그대로를 쓰면 `{"name":"LAPS 차단","action":"block","audit":true,"match":{"operations":["search"]}}` 모양이 됩니다(Q11). PRD를 고칠지 사람 확인 권장.
4. `docs/specs/README.md` 표에 이 스펙 줄 추가.
5. **리뷰 반영 정본 문장**(2026-11-04 리뷰 반영): `docs/dev/rules-abi.md` 공급 함수 절에 "공급 함수는 C++ 예외·`longjmp`로 빠져나가면 안 됨(hook 쪽은 예외가 나가지 않는 경계로 감쌈). 그래도 나오면 판정 함수가 삼키고 -3(`std::bad_alloc`은 -2)과 BR-40 결과, SEH는 잡지 않음"(BR-42), `docs/dev/rule-semantics.md` 요청 주소 표에 "`%` 뒤가 비면 IP를 모름"(4.2절). 이번 위임은 `docs/specs/`만 고쳤습니다.

## 8. 승인 지점

`docs/harness-guide.md` 13.4절:

1. **스펙 승인**(이 문서와 `scenarios.md`). RULE-001 승인 뒤. 승인 전 테스트·구현 착수 금지.
2. **경계 계약 변경**: 4.1절 C ABI(함수 11개, 구조체 7개, 상수), 맞은 규칙 JSON의 모양(BR-6, Phase 2 이벤트에 그대로 실림), 공급 함수 예외 계약(BR-42, Phase 2·3 hook이 지킬 호출자 계약).
3. **안전 방향(fail-open/closed) 확인** — 사람 확인 권장으로 최종 보고에 따로 표시:
   - 판정 실패 결과값 allow+기록(BR-40, Q12)
   - 공급 함수 C++ 예외 = 판정 실패 allow+기록, 상태 -3(`std::bad_alloc`은 -2), SEH는 잡지 않음(BR-42)
   - LDAP의 IP를 모르는 요청은 block 쪽, `except.ips`는 면제 안 함(BR-17·25, Q4)
   - 존이 빈 요청 주소(`fe80::1%`) = IP를 모르는 요청(4.2절, LDAP·RPC 같음)
   - 공급 함수 실패·없음 = 요청자 SID 없음(BR-19·25·30·36, Q15. PRD 5.11 그대로)
   - 조건식 해석 실패 = 글자 포함 비교(BR-33, PRD 5.11 그대로)
   - SID로 못 바꾼 그룹 = 아무에게도 안 맞음(BR-5, FR-RULE-34 그대로)
   - 차단 전용·꺼진 그룹 제외(BR-19·30), 형식이 틀린 SID 무시(BR-37)
   - modifydn은 attributes 조건을 통과함(BR-21, Q5. 원본과 같음, 권장안을 뒤집음)
4. **판정 범위의 의도적 변경**: D-24·D-25·D-26과 FR-RULE-14(대소문자 무관 action), RPC audit 기본 true. S-31 표에 "변경"으로 표시했습니다.
5. **하네스 변경**: `perf` 라벨을 게이트에서 빼기(7절 1).
6. **테스트 기대값 변경**: AGT-001 S-36 내보내기 수.
7. git commit / push / PR: 사용자 요청 때만.

## 9. 확인 필요 질문

- **Q1. 판정 호출 경계와 DoD "같은 판정 결과"** — 권장: 판정을 **`purplex-rules.dll`의 C ABI로 내보내고**(4.1절) 후킹 DLL이 그 함수를 부름. DoD는 D-1과 함께 "에이전트와 네이티브가 **같은 정규화 문서·같은 해시**를 갖고, 판정은 그 문서를 컴파일한 네이티브 엔진 하나가 한다"로 해석해 S-02(정책 해시 = 에이전트 정규화 해시 = fixture)와 네이티브 판정 시나리오로 확인합니다. 근거: FR-RULE-27·D-11("한 DLL을 공유"), 판정 코드가 한 바이너리에만 있어 버전 어긋남이 없고, 요청당 DLL 경계 호출 비용은 간접 호출 하나입니다. 대안: 판정 코어를 정적 라이브러리로 두 후킹 DLL에 링크(DLL 경계 없음, 같은 코드가 세 바이너리에 들어감) / 에이전트에 판정 P/Invoke 추가(D-1 위반이라 권장하지 않음).
- **Q2. 판정 경로의 힙 할당** — 권장: **없음**(고정 크기 작업 공간, S-34로 확인). 근거: LSASS 요청 스레드에서 힙 잠금 경합·할당 실패 경로를 없앰(FR-LDAP-14 "잠금 없음"). 대안: 스레드별 작업 공간 재사용(첫 할당 허용).
- **Q3. 면제 대표 순서** — 권장: 면제된 block 중 앞 번호, 없으면 면제된 allow 중 앞 번호(BR-12). 근거: 면제 기록의 목적은 "차단을 피한 요청"을 드러내는 것이라 block 쪽이 먼저입니다. 대안: 쪽 구분 없이 앞 번호.
- **Q4. LDAP의 IP를 모르는 요청** — 권장: RPC와 같게 `ips`가 있는 block에는 맞고 allow에는 안 맞음, `except.ips`로는 면제 안 함. 근거: 5.3.7 "IP를 모르는 호출의 처리"는 공통 판정 범위, FR-LDAP-13·FR-RULE-33이 LDAP에도 "IP를 모르는 요청"을 적용. 면제는 차단을 푸는 쪽이라 allow와 같은 방향으로 둡니다. 대안: LDAP은 IP를 모르면 `ips` 조건이 아무 쪽에도 안 맞음(내장 필터 방식, 차단이 약해짐).
- **Q5. modifydn과 attributes** — 결정: **통과**(delete·extended와 같음). 원본은 modifydn 요청에 속성 목록을 넣지 않아 attributes 조건을 통과시키므로 원본과 판정 범위가 같고, 차단 쪽(속성 block 규칙이 이름 변경에도 걸림)입니다. 초안 권장안(통과하지 않음, A.4.1 표 글자 그대로)은 원본보다 차단이 좁아져 채택하지 않았습니다. PRD A.4.1 표를 함께 고칩니다.
- **Q6. 요청에 값이 없을 때** — 권장: `users`·`dn`·`oid`·`filter`·RPC `protocol`은 요청에 값이 없으면 맞지 않음, `scope`만 통과(PRD 문구). 근거: 없는 값이 조건에 맞으면 조건이 조용히 넓어집니다.
- **Q7. 검색 조건식 포함 비교의 세부** — 권장(BR-31·32): `&` 부분집합은 포함, `|` 부분집합은 포함 아님, `!` 아래 노드도 "트리 안 노드"로 포함(B.1.3 "요청 트리 안에 같은 조건 노드"), 자식 하나인 `&`·`|`는 벗김, 값의 `\xx`는 바이트로 풀되 와일드카드와 구분. 근거: B.1.3 표를 모두 만족하는 가장 단순한 규칙이고, `!`·이중 부정·단일 자식 감싸기로 block을 피하는 길이 없습니다. 대가: `(!(servicePrincipalName=*))`도 SPN block에 맞습니다(과차단 쪽).
- **Q8. 대소문자 무시의 범위** — 권장: Unicode 단순 대소문자 접기(Unicode 15.1 고정, 표는 코어에 포함). 근거: Windows 계정 이름·DN은 ASCII 밖 글자도 대소문자를 무시하므로, ASCII만 접으면 `CORP\Åsa` block을 `corp\åSA`로 피할 수 있습니다. 대안: ASCII만 접기(표 없음, 원본 동작을 확인하지 못함).
- **Q9. 요청 주소의 존·앞자리 0** — 권장: IPv6 `%존`은 떼고 비교, 앞자리 0 있는 IPv4는 IP를 모름(block 쪽). 근거: Windows가 링크 로컬 주소에 존을 붙여 줄 수 있고 규칙 값에는 존이 없습니다(RULE-001 BR-37). 앞자리 0은 8진수로 읽는 구현이 있어 모호합니다. (2026-11-04 리뷰 반영: `%` 뒤가 빈 주소는 존을 떼지 않고 IP를 모름으로 다룸, 4.2절.)
- **Q10. 성능 측정과 게이트** — 권장: `purplex-rules-tests`에 `perf` 라벨 테스트(S-35)를 두고 게이트 ctest에서 제외, Release에서 사람이 또는 VS Code 작업으로 실행. 평균은 서로 다른 요청 1,000개를 100번 돌린 값. 근거: 공유 개발 PC·CI의 시간 변동으로 게이트가 흔들리지 않게. 대안: 게이트에 넣되 목표의 10배를 상한으로(회귀만 잡음).
- **Q11. 맞은 규칙 JSON 모양** — 권장: 정규화 문서의 규칙 객체 그대로(BR-6: `audit` 포함, 그룹은 SID). 근거: 에이전트·DLL이 같은 바이트를 갖고 다시 계산하지 않음(FR-COLLECT-08), 정규화 형식이 이미 한 줄·고정 순서. PRD FR-COLLECT-08 예시만 고치면 됩니다.
- **Q12. 판정 실패 결과값** — 권장: allow, 기록 1(BR-40). 근거: 후킹 울타리의 판정 전 실패와 같은 fail-open이고, 기록 1로 실패가 이벤트에 드러납니다. 대안: allow, 기록 0(조용히 통과).
- **Q13. SID 이진값과 속성 거르기의 위치** — 권장: 공급 함수는 토큰 그룹을 속성과 함께 그대로 주고, 켜진 그룹 거르기와 SID 형식 확인은 코어가 함(BR-19·30·37). 근거: 순수 코어에서 테스트할 수 있고 LDAP·RPC 껍데기가 같은 규칙을 두 번 구현하지 않습니다.
- **Q14. LDAP groups와 사용자 SID** — 권장: 보지 않음(A.4.1 "그룹 SID 중 하나"). RPC `sid`만 사용자 SID를 봅니다(A.5.1).
- **Q15. 토큰을 못 읽음** — 권장: 요청자 SID 없음(PRD 5.11 그대로). 결과: 그룹 조건 allow·면제·sid allow가 안 걸리고, 그룹 조건 block도 안 걸립니다.
- **Q16. 컴파일하는 kind** — 권장: LdapRuleSet·RpcRuleSet만(기대 kind 1·2). RpcPlatformFilterSet은 Windows가 판정하므로 컴파일하지 않습니다(Phase 4).
- **Q17. dn 접미사의 경계** — 권장: 글자 그대로의 접미사(PRD "이 값으로 끝나는지", 원본과 같은 판정 범위). 대가: `CN=a\,OU=Servers,DC=corp,DC=local`처럼 이스케이프된 쉼표가 든 RDN도 `OU=Servers,…` 규칙에 맞습니다(과차단 쪽). 대안: RDN 경계(`,` 바로 뒤 또는 전체)에서만 접미사로 인정.
- **Q18. 판정 한 번의 스택 상한** — 권장: 64KiB(요청 조건식 항목 512개의 정규화 작업 공간 포함). LSASS RPC 작업 스레드의 스택 크기를 Phase 2에서 확인해 줄일 수 있습니다.
- **Q19. RPC protocol 대소문자** — 권장: 대소문자 무시 부분 일치(규칙 값은 이미 소문자, 요청 값도 보통 소문자라 원본과 판정 범위가 같음).

## 변경 이력

| 날짜 | 변경 | 사유 |
| --- | --- | --- |
| 2026-11-04 | 초안 작성(draft) | Phase 1 규칙 코어 요청(메인 세션 위임), PRD 16.2·16.4, 원본 대조 결과(a42b4a1) |
| 2026-11-04 | 승인(approved), 사용자 위임. Q5를 권장안과 반대로 결정: modifydn은 `attributes` 조건을 통과(BR-21, AC-10, 8장, S-18 마지막 행 `block`·"유지") | 사용자 위임(2026-11-04, harness-guide 13.4)으로 메인 세션이 검토. Q5: 원본은 modifydn 요청에 속성 목록을 넣지 않아 속성 조건을 통과시키므로, 초안 권장안(통과 안 함)은 원본보다 차단이 좁아짐 → 원본과 같은 "통과"로 정하고 PRD A.4.1 표를 고침. 나머지 Q1~Q4·Q6~Q19는 권장안. Q4(LDAP의 IP를 모르는 요청 = 차단 쪽, `except.ips` 면제 안 함)는 원본(LDAP `ips`가 어느 쪽에도 안 맞음)과 다른 의도적 변경이라 PRD FR-RULE-33과 5.3.7 차이표에 적음. Q11에 따라 PRD FR-COLLECT-08 예시에 `audit` 추가. 안전 방향 항목(8장 3)은 최종 보고에서 사람 확인 권장으로 표시. 하네스 `perf` 라벨 제외(Q10)는 구현 단계에서 하네스 변경 이력과 함께 |
| 2026-11-04 | 리뷰 반영(사용자 위임으로 승인). BR-42 신설(공급 함수 예외 계약), BR-40 상태 목록에 -2 추가, 4.1절 공급 함수 형 주석, 4장 계약 표 행, 4.2절 빈 존 행과 "IP를 모르는 요청" 문단, Q9 보충, AC-8에 S-41, AC-21 신설, 5장 fail 방향·7장(담당·정본·남기는 변경 5)·8장 2·3 보강. 시나리오 S-40(공급 함수 예외)·S-41(빈 존) 추가. 기존 시나리오 기대값은 바꾸지 않음 | 코드 리뷰 `artifacts/final/review-report.md` Minor 1·2. 메인 세션 결정(사용자 위임 2026-11-04): (1) 공급 함수는 C++ 예외를 내보내지 않아야 하며 이것은 호출자 계약으로 `rules-abi.md`에 적는다. 그래도 나오면 판정 함수가 밖으로 내보내지 않고 상태 -3과 BR-40 판정(allow, 기록 1, 대표·면제 -1)을 돌려준다. SEH는 여전히 잡지 않는다(AGT-001 Q10). 근거: BR-40의 -3 경로를 보이는 테스트가 저장소에 없고 ABI 문서에 공급 함수 예외 계약이 없었으며, `/EHsc`에서 `extern "C"` 함수 포인터 호출 둘레의 울타리가 생략될 가능성(리뷰 가능성 2)을 S-40이 바로 드러낸다. `std::bad_alloc`은 AGT-001 BR-8·`export_fence.h`의 상태 구분대로 -2로 적었다(메인 세션 결정 "-3"을 울타리 규칙에 맞춰 세분, 결과값은 같음. 메인 세션 확인 권장). (2) 존이 빈 IPv6 요청 주소(`fe80::1%`)는 IP를 모르는 요청. 구현(`ip_address.cpp` `request_address`)이 이미 그렇게 다루던 해석을 스펙에 기록한 것이며, 4.2절 "그 밖 → 모름"과 같은 안전 쪽이다. LDAP은 Q4대로 block 쪽이고 `except.ips`로 면제되지 않으며, RPC는 BR-28 그대로 같은 규칙을 따른다. 정본 문서 문장은 메인 세션 몫(7절 5) |
| 2026-11-04 | 구현 완료, 상태 `implemented`. 재리뷰 통과(Blocker·Major 0). 남긴 위험: 검색 조건식 대체 비교(항목 512개 초과 요청)는 서로 다른 `filter` 값마다 요청 전체를 훑어 비용이 규칙 수 × 요청 길이로 늘 수 있음(`ldap_decide.cpp` 대체 경로). **Phase 2에서 hook이 판정 함수를 부르기 전에** 서로 다른 filter 값이 많은 정책 + 1MiB 요청으로 perf를 측정해 S-38(100ms)·BR-41 안인지 확인하고, 넘으면 다중 패턴 검색으로 바꾼다 | 코드 리뷰 재확인 1회차(`artifacts/final/review-report.md`) 가능성 1. Phase 1에서는 hook이 판정 함수를 부르지 않아 영향 없음(사용자 위임으로 기록하고 진행) |
