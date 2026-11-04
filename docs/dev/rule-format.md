# 규칙 JSON 형식

이 문서는 해당 기능의 **정본**입니다. 관련 동작을 바꾸면 스펙·테스트와 함께 이 문서를 같은 변경에서 갱신합니다(PRD 참조).

규칙 문서를 어떻게 적고(값 형식), `purplex-rules.dll`이 어떻게 읽고 검증하며, 공유 메모리에 올릴 정규화 바이트를 어떻게 만드는지 정합니다. 출처는 스펙 `docs/specs/RULE-001-rule-document`이며, 괄호 안 BR 번호는 그 스펙의 규칙입니다. 조건의 뜻과 판정은 `docs/dev/rule-semantics.md`, 함수 호출 방법은 `docs/dev/rules-abi.md`, 예시 파일은 `contracts/rules/`에 있습니다.

## 1. 상한

| 항목 | 상한 | 넘으면 |
| --- | --- | --- |
| 입력 문서 크기 | 1,048,576바이트(1MB) | 문법 단계 오류 (BR-8) |
| 객체·배열 중첩 깊이(최상위 값 = 1) | 32 | 33번째로 여는 `{`·`[` 위치의 오류 (BR-11) |
| 규칙 수 | 8,192개 | `rules` 오류 (BR-16) |
| 검색 조건식 괄호 깊이 / 항목 수 | 32 / 512 | 거부가 아니라 "해석 실패" 경고 (BR-35) |
| 정규화 결과 크기 | 1,048,576바이트 | 정규화 단계 오류 (BR-56) |
| 오류·경고 수(단계마다) | 각 100개 | 나머지를 생략하고 요약 한 줄 (BR-3) |
| 오류 문구 안의 값·키 이름 | 64글자(코드 포인트) | 앞 64글자 + `…` (BR-4) |

## 2. 읽기 규칙 (엄격한 JSON)

- 인코딩은 UTF-8입니다. 첫 3바이트 `EF BB BF`(BOM)는 건너뛰지만 오류 위치(offset)는 BOM을 포함해 셉니다. UTF-16 BOM(`FF FE`, `FE FF`)은 거부합니다 (BR-6).
- UTF-8 유효성은 문법보다 먼저 입력 전체에서 봅니다. 이어 바이트 누락, 넘치는 길이 표기, 서로게이트 인코딩(`ED A0..BF`), U+10FFFF 초과, 끝에서 끊긴 바이트열은 거부입니다 (BR-7).
- RFC 8259만 받습니다. 주석(`//`, `/*`, `#`), 후행 쉼표, 작은따옴표, 잘못된 이스케이프, 짝 없는 서로게이트 이스케이프, 문자열 안의 날 제어 문자, 숫자 앞자리 0, `NaN`·`Infinity`, 그 밖의 리터럴, 문서 둘, 중간에 끝난 문서(공백만 있는 문서 포함)는 모두 문법 오류입니다 (BR-9). 이스케이프로 쓴 `\u0000`도 거부합니다 (BR-10).
- 문법 오류의 위치는 문제를 일으킨 바이트입니다: 후행 쉼표는 그 쉼표, 주석은 첫 `/`·`#`, 이스케이프는 `\`, 리터럴·숫자는 토큰 첫 바이트, 중간에 끝난 문서는 입력 길이 (BR-12).
- 문법 단계는 처음 만난 오류 하나에서 멈춥니다.

## 3. 문서 구조

```json
{
  "apiVersion": "purplex/v1",
  "kind": "LdapRuleSet",
  "metadata": { "version": "2026.11.02-1", "updatedAt": "2026-11-02T09:00:00Z", "description": "..." },
  "settings": { "debug": false },
  "rules": [ { "name": "...", "action": "block", "audit": true, "match": { }, "except": { } } ]
}
```

- 최상위는 객체여야 합니다 (BR-13).
- `apiVersion`은 필수 문자열이며 `purplex/v1`만 받습니다. `kind`는 필수 문자열이며 `LdapRuleSet`·`RpcRuleSet`·`RpcPlatformFilterSet`만 받습니다. 둘 다 대소문자를 구분합니다. `rules`는 필수 배열입니다 (BR-14).
- 호출자가 기대 kind를 주면(LDAP 배포 1, RPC 배포 2, 내장 필터 파일 3) 문서의 kind와 같아야 합니다. 기대 kind 0은 세 종류를 모두 받습니다(`validate` 명령) (BR-15).

### 3.1 쓸 수 있는 키

| 위치 | `LdapRuleSet` | `RpcRuleSet` | `RpcPlatformFilterSet` |
| --- | --- | --- | --- |
| 최상위 | `apiVersion`, `kind`, `metadata`, `settings`, `rules` | 같음 | 같음 |
| `metadata` | `version`, `updatedAt`, `description` | 같음 | 같음 |
| `settings` | `debug` | (키 없음) | (키 없음) |
| 규칙 | `name`, `description`, `action`, `audit`, `match`, `except` | `name`, `description`, `action`, `audit`, `match`, `verbose` | `name`, `description`, `action`, `audit`, `match` |
| `match` | `operations`, `ips`, `users`, `groups`, `dn`, `attributes`, `oid`, `filter`, `scope` | `uuid`, `opnum`, `ip`, `protocol`, `sid` | `RpcRuleSet`과 같음 |
| `except` | `users`, `groups`, `ips` | — | — |

- 표에 없는 키는 "알 수 없는 키", 같은 자리에서 다른 종류에만 있는 키(예: `RpcRuleSet`의 `except`, `LdapRuleSet`의 `verbose`)는 "`<kind>`에서는 사용할 수 없는 키"입니다. 두 경우 모두 그 키의 값은 더 검사하지 않습니다 (BR-17).
- 한 객체 안에 같은 키가 두 번 이상 나오면 두 번째부터 오류이고 그 값은 더 검사하지 않습니다. 키 비교는 대소문자를 구분합니다 (BR-18).

### 3.2 타입과 `null`

| 키 | 타입 |
| --- | --- |
| `metadata`, `settings`, 규칙, `match`, `except` | 객체 |
| LDAP 목록 조건 `operations`·`ips`·`users`·`groups`·`attributes`, `except`의 세 키 | 문자열 배열 |
| LDAP 문자열 조건 `dn`·`oid`·`filter`·`scope`, RPC `uuid`·`ip`·`protocol`·`sid`, `name`, `description`, `action`, `metadata.*` | 문자열 |
| `opnum` | 정수 |
| `debug`, `verbose` | 불리언 |
| `audit` | 3.3절 값 규칙 |

- 선택 객체(`metadata`, `settings`, `match`, `except`)와 모든 조건 키의 `null`은 "키를 안 쓴 것"입니다. `metadata.version`의 `null`도 "키를 안 쓴 것"입니다(정규화 문서가 version 없음을 `null`로 적기 때문). 그 밖의 키(`apiVersion`, `kind`, `rules`, `name`, `description`, `action`, `audit`, `verbose`, `debug`, `metadata.updatedAt`, `metadata.description`)의 `null`은 타입 오류입니다 (BR-19·20).
- LDAP 목록 조건 자리에 문자열 하나(`"users": "CORP\\alice"`)를 쓰면 타입 오류입니다. 값이 하나여도 목록으로 씁니다 (BR-29).

### 3.3 공통 값

| 키 | 받는 값 | 생략하면 | 정규화 문서 |
| --- | --- | --- | --- |
| `action` | `allow`, `block`, `deny`(대소문자 무관) | `allow` | 소문자. `deny`는 `block`으로 적고 경고 (BR-21) |
| `audit` | `true`, `false`, `"on"`, `"off"`(소문자만) | `true`(LDAP·RPC·내장 필터 모두) | 불리언 (BR-22) |
| `name` | 한 줄 문자열(U+000A·U+000D 없음), 빈 문자열 거부 | 없음 | 쓴 그대로. 이름이 겹치면 경고만 (BR-23) |
| `description`, `metadata.description` | 문자열(빈 문자열 허용) | 없음 | 쓴 그대로 |
| `metadata.version` | 문자열(숫자 `1.10`은 타입 오류), 빈 문자열 거부 | — | 없으면 `null` (BR-25) |
| `metadata.updatedAt` | RFC 3339 date-time, 빈 문자열 거부 | — | 4.2절 시각 형식, 없으면 기본 시각 (BR-26·55) |
| `settings.debug` (LDAP) | 불리언 | `false` | 항상 적음 |
| `verbose` (RPC) | 불리언 | `false` | 항상 적음 |

- `metadata.updatedAt`: `YYYY-MM-DDTHH:MM:SS`, 선택 소수 초 1~9자리, 끝은 `Z` 또는 `±HH:MM`. `T`·`Z`는 대문자만, 윤초 `60`·없는 날짜(`2026-02-30`)·UTC로 바꿔 0001-01-01~9999-12-31 밖인 값은 거부합니다 (BR-26).
- 빈 문자열 `""`은 조건 값(목록 원소, 문자열 조건, `except` 원소), `name`, `metadata.version`, `metadata.updatedAt`에서 거부합니다 (BR-24).

### 3.4 "조건 없음" 표기

| 조건 | "조건 없음"으로 보는 표기 | 거부하는 표기 |
| --- | --- | --- |
| LDAP 목록 조건, `except`의 목록 | 키 생략, `null`, `[]`, `["*"]` | `"*"`와 다른 값 섞기(`["*","*"]` 포함), 빈 문자열 원소, 문자열 하나 |
| LDAP 문자열 조건(`dn`·`oid`·`filter`·`scope`) | 키 생략, `null`, `"*"` | `""` |
| RPC·내장 필터 조건 | 키 생략, `null` | `"*"`, `""` |

"조건 없음"은 키를 안 쓴 것과 같고 정규화 문서에서 키째 빠집니다. 그래서 비게 된 `match`·`except`도 빠집니다 (BR-27·28·30). 뜻은 `docs/dev/rule-semantics.md` 1절입니다.

## 4. 값 형식

### 4.1 LDAP

| 키 | 형식 | 정규화 문서 |
| --- | --- | --- |
| `operations` | `add`, `delete`, `modify`, `modifydn`, `search`, `compare`, `extended`(대소문자 무관) | 소문자 (BR-31) |
| `scope` | `base`, `one`, `subtree`(대소문자 무관). `one level` 같은 값은 거부 | 소문자 (BR-32) |
| `users`, `attributes`, `dn`, `oid` | 빈 문자열이 아니면 형식을 따지지 않음 | 쓴 그대로 (BR-33) |
| `groups`, `except.groups` | SID 문자열(4.3절) 또는 계정 이름. SDDL 별칭은 별칭으로 보지 않음 | SID는 표준형, 이름은 SID 표로 바꾼 SID(못 바꾸면 이름 그대로 + 경고) (BR-34·53) |
| `filter` | RFC 4515 검색 조건식. 해석하지 못해도 거부하지 않고 경고 | 쓴 그대로 (BR-35) |
| `ips`, `except.ips` | 4.2절 IP·CIDR | 4.2절 표준 표기 |

검색 조건식 해석 규칙(BR-35): 문서 하나는 괄호로 감싼 필터 하나이며 앞뒤 공백·뒤의 다른 내용·바깥 괄호 없음은 해석 실패입니다. `&`·`|`는 하위 필터 1개 이상(`(&)`·`(|)`는 해석 실패), `!`는 정확히 1개입니다. 속성 설명은 RFC 4512 `attributedescription`(키 문자열 또는 숫자 OID, `;` 옵션), 연산은 `=`·`>=`·`<=`·`~=`·확장 일치(`:dn`, `:<규칙>:=`)이며, 값의 `\`는 16진수 두 자리만 받습니다. 깊이는 괄호 중첩 수(바깥 괄호 = 1), 항목은 괄호로 감싼 필터 수(`&`·`|`·`!` 포함)입니다.

### 4.2 IP·CIDR (LDAP `ips`·`except.ips`, RPC `ip`)

- IPv4는 점으로 구분한 0~255 십진수 넷이며 앞자리 0은 거부합니다 (BR-36).
- IPv6는 RFC 4291 텍스트 표기(그룹당 16진수 1~4자리, `::` 한 번, 끝 32비트 IPv4 점 표기 허용)입니다. `%` 존 표기와 IPv4 대응 IPv6(`::ffff:a.b.c.d`)는 거부합니다. IPv4 대응 주소는 IPv4로 씁니다 (BR-37).
- CIDR은 `<주소>/<접두 길이>`이며 접두 길이는 앞자리 0 없는 십진수 IPv4 0~32, IPv6 0~128입니다. 호스트 비트가 켜진 값(`10.0.0.5/24`)은 받고 네트워크 주소(`10.0.0.0/24`)로 적습니다 (BR-38).
- 호스트 이름, 공백 포함 값 등 그 밖은 거부합니다 (BR-39).
- 정규화 표기: IPv4는 점 표기, IPv6는 RFC 5952(소문자, 그룹 앞자리 0 제거, 둘 이상 이어진 가장 긴 0 그룹을 `::`로, 길이가 같으면 앞쪽) (BR-40).

### 4.3 RPC·내장 필터

| 키 | 형식 | 정규화 문서 |
| --- | --- | --- |
| `uuid` | `8-4-4-4-12` 16진수, 중괄호 허용, 대소문자 무관 | 중괄호 없는 소문자 (BR-41) |
| `opnum` | JSON 정수 토큰(소수점·지수 없음), 0~65535 | 앞자리 0 없는 십진수 (BR-42) |
| `ip` | 4.2절 | 4.2절 |
| `protocol` (`RpcRuleSet`) | 형식 검사 없음 | 소문자 (BR-44) |
| `protocol` (`RpcPlatformFilterSet`) | `ncacn_ip_tcp`, `ncacn_np`, `ncacn_http`, `ncalrpc`, `remote`(대소문자 무관) | 소문자 (BR-44) |
| `sid` | SID 문자열 또는 SDDL 별칭(대문자 두 글자, 대소문자 구분) | SID 표준형. 별칭은 SID 표로 바꾸고, 못 바꾸면 문서 거부 (BR-46·54) |

- RPC 문자열 조건(`uuid`, `ip`, `protocol`, `sid`)에 공백 문자(U+0020, U+0009, U+000A, U+000D)가 있으면 형식 검사 전에 거부합니다 (BR-43).
- **SID 문자열**: `S-1-<식별자 권한>(-<하위 권한>){1,15}`. 첫 글자 `S`/`s`, 식별자 권한 0~2^48−1, 하위 권한 0~4294967295, 모두 앞자리 0 없는 십진수. 정규화 문서에는 `S` 대문자로 적습니다 (BR-45).
- **SDDL 별칭 65개**(4.6절): `AA AC AN AO AP AS AU BA BG BO BU CA CD CG CN CO CY DA DC DD DG DU EA ED EK ER ES HA HI IS IU KA LA LG LS LU LW ME MP MU NO NS NU OW PA PO PS PU RA RC RD RE RM RO RS RU SA SI SO SS SU SY UD WD WR`. Windows SDK `sddl.h`에 있는 `MS`·`HO`·`SH`는 넣지 않았습니다(받는 입력을 넓히는 변경이라 사람 확인 대상).

## 5. 검증 단계와 오류 모으기

| 단계 | 검사 | 오류 모으기 |
| --- | --- | --- |
| 1. 문법 | UTF-8 유효성, 크기, RFC 8259, 깊이 32, 문서 하나 | 처음 만난 오류 하나 |
| 2. 문서 머리 | 최상위 객체, `apiVersion`·`kind`·`rules`의 존재·타입·값·중복, 기대 kind, 규칙 수 | 고정 순서(`문서`→`apiVersion`→`kind`→`rules`)로 모두 |
| 3. 구조·값 | 모르는 키, 다른 종류의 키, 중복 키, 타입, 값 형식, 빈 문자열, `"*"` 섞기, 이름 줄바꿈 | 문서 순서로 모두 |
| 4. 의미(정책) | 조건 없는 allow, 대상 없는 LDAP allow (`docs/dev/rule-semantics.md` 2절) | 규칙 순서로 모두 |
| 5. 경고 | `deny` 사용, 이름 중복, 검색 조건식 해석 실패 | 문서 순서로 모두 |
| 6. 정규화(정규화 호출만) | SID 표 반영, 정규화 결과 크기 | 오류는 문서 거부. 경고는 5단계와 합쳐 문서 순서 |

- 한 단계에서 오류가 하나라도 나면 다음 단계로 가지 않습니다. 경고는 문서가 통과할 때만 만듭니다 (BR-1·2).
- 규칙 하나라도 오류면 문서 전체가 거부입니다. 거부 결과에는 정규화 바이트·해시·요약·조회 목록이 없습니다 (BR-49).
- 통과한 결과의 **요약**은 kind, `metadata.version`(없으면 없음), 규칙 수입니다. 거부 결과의 요약은 kind 0, version 없음, 규칙 수 0입니다 (BR-50).
- 통과한 결과의 **조회 목록**(에이전트가 OS로 SID를 알아낼 값)은 문서 순서(규칙 순서, 규칙 안에서는 `match` 다음 `except`)이며 글자가 같은 값은 처음 한 번만 담습니다. 원소는 (값, 종류 1 = 계정 이름 | 2 = SDDL 별칭)이고, 대소문자만 다른 이름은 다른 원소, SID 문자열은 담지 않습니다 (BR-51).

## 6. 정규화 형식

정규화 문서는 공유 메모리에 올라가고 해시를 계산하는 바이트입니다. 규칙 파일에는 받은 문서를 그대로 둡니다(FR-RULE-18).

### 6.1 입력

- **SID 표**: 에이전트가 조회 목록을 OS로 풀어 만든 (이름, SID 문자열) 쌍. 조회 목록 값과 바이트가 같은 이름에만 쓰이고, 목록에 없는 이름은 무시합니다 (BR-52).
- **기본 시각**: `metadata.updatedAt`이 없을 때 쓸 Unix 초(UTC). 에이전트가 규칙 파일 수정 시각을 넣습니다.

### 6.2 바이트 형식

- 한 줄, 토큰 사이 공백·줄바꿈 없음, 끝 줄바꿈 없음, BOM 없음, UTF-8.
- 문자열 이스케이프는 RFC 8785(JCS) 3.2.2.2: `"`→`\"`, `\`→`\\`, U+0008·0009·000A·000C·000D → `\b` `\t` `\n` `\f` `\r`, 나머지 U+0000~U+001F → `\u00xx`(소문자 16진수). 그 밖의 모든 글자(`/`, U+007F, 한글, U+2028, 보조 평면)는 UTF-8 그대로.
- 숫자는 `opnum`뿐이며 앞자리 0 없는 십진수입니다.
- 목록 원소는 쓴 순서 그대로, 중복도 그대로 둡니다(정렬·중복 제거 없음).
- 시각(`metadata.updatedAt`)은 UTC로 바꾸고 소수 초를 버린 `YYYY-MM-DDTHH:MM:SSZ`입니다. 없으면 기본 시각을 같은 형식으로 적습니다 (BR-55).

### 6.3 키 순서와 기본값 (사전순이 아니라 스키마 고정 순서)

| 객체 | 키 순서 | 언제 적나 |
| --- | --- | --- |
| 최상위 | `apiVersion`, `kind`, `metadata`, `settings`, `rules` | `settings`는 `LdapRuleSet`만 |
| `metadata` | `version`, `updatedAt`, `description` | `version`(문자열 또는 `null`)·`updatedAt`은 항상, `description`은 있을 때만 |
| `settings` | `debug` | `LdapRuleSet`은 항상(기본 `false`) |
| 규칙 | `name`, `description`, `action`, `audit`, `verbose`, `match`, `except` | `name`·`description`은 있을 때만, `action`·`audit`은 항상, `verbose`는 `RpcRuleSet`만 항상(기본 `false`), `match`·`except`는 남은 조건이 있을 때만 |
| LDAP `match` | `operations`, `ips`, `users`, `groups`, `dn`, `attributes`, `oid`, `filter`, `scope` | 남은 조건만 |
| RPC `match` | `uuid`, `opnum`, `ip`, `protocol`, `sid` | 남은 조건만 |
| `except` | `users`, `groups`, `ips` | 남은 항목만 |

### 6.4 성질

- 같은 입력·같은 SID 표·같은 기본 시각이면 언제나 같은 바이트입니다. 표기만 다른 입력(공백, 키 순서, 이스케이프, "조건 없음" 표기, `action` 대소문자, `"on"`/`"off"`, BOM, CRLF, IP·UUID 표기, updatedAt 오프셋)은 같은 바이트가 됩니다 (BR-57).
- 정규화는 고정점입니다: 정규화 바이트를 같은 SID 표로 다시 정규화하면(기본 시각은 무엇이든) 같은 바이트·같은 해시이고, 경고는 처음 경고에서 `deny` 경고를 뺀 것과 같습니다 (BR-58). 후킹 DLL의 재읽기는 이 성질로 "에이전트가 정규화한 바로 그 바이트"인지 확인합니다(빈 SID 표·기본 시각 0으로 다시 정규화해 한 바이트라도 다르면 거부, BR-61).
- 정규화 결과가 1MB를 넘으면 거부합니다(그룹 이름이 긴 SID로 바뀌어 커질 수 있음) (BR-56).

### 6.5 예시

기본 시각 `1793750400`(= `2026-11-04T00:00:00Z`), `contracts/rules/ldap-empty.json` → (149바이트)

```json
{"apiVersion":"purplex/v1","kind":"LdapRuleSet","metadata":{"version":null,"updatedAt":"2026-11-04T00:00:00Z"},"settings":{"debug":false},"rules":[]}
```

`contracts/rules/rpc-empty.json` →

```json
{"apiVersion":"purplex/v1","kind":"RpcRuleSet","metadata":{"version":null,"updatedAt":"2026-11-04T00:00:00Z"},"rules":[]}
```

부록 B 예시의 정규화 결과는 `contracts/rules/appendix-b/<id>.canonical.json`에 있습니다.

### 6.6 문서 해시

정규화 바이트 전체의 FNV-1a 64비트입니다(오프셋 기준 `0xcbf29ce484222325`, 소수 `0x100000001b3`). ABI에서는 `uint64_t`, fixture·로그 등 사람이 보는 곳에서는 16자리 소문자 16진수(앞 0 채움)로 적습니다 (BR-59). 기준 벡터: `""`→`cbf29ce484222325`, `"a"`→`af63dc4c8601ec8c`, `"foobar"`→`85944171f73967e8`. 에이전트는 C#에서 다시 계산하지 않고 DLL이 준 값을 씁니다.

## 7. 오류·경고 문구 (계약, 글자 그대로)

모든 오류·경고는 `<위치>: <이유>` 형식의 UTF-8 한 줄입니다 (BR-4). 포털 `validation_errors`, 에이전트 로그, `validate` 명령에 그대로 보이므로 문구를 바꾸면 계약 변경입니다(NFR-10).

- **위치**: 문법 오류는 `offset <n>`(입력 첫 바이트부터 0 기준, BOM 포함), 그 밖은 JSON 경로(`rules[2].match.opnum`, `metadata.updatedAt`, `kind`). 문서 전체는 `문서`, 정규화 결과 전체는 `정규화 문서`.
- **`<값>`**: 입력에 쓴 값(문자열은 JSON 해석 뒤 글자, 숫자는 입력 토큰 그대로). 64글자를 넘으면 앞 64글자 + `…`. 값과 키 이름 안의 U+0000~U+001F·U+007F는 `\u00xx`(소문자 16진수)로 바꿔 적습니다.
- **타입 이름**: `객체`, `배열`, `문자열`, `숫자`, `불리언`, `null`(기대 타입에는 `정수`도 있음).

### 7.1 문법 (`offset <n>: <이유>`)

| 상황 | 이유 |
| --- | --- |
| 길이 0 | `문서가 비어 있습니다` |
| 1MB 초과(n = 1048576) | `문서 크기가 상한 1048576바이트를 넘었습니다 (<length>바이트)` |
| UTF-16 BOM | `UTF-8 문서가 아닙니다 (UTF-16 BOM)` |
| 잘못된 UTF-8 | `잘못된 UTF-8 바이트입니다` |
| 주석 | `주석은 사용할 수 없습니다` |
| 후행 쉼표 | `후행 쉼표는 사용할 수 없습니다` |
| 작은따옴표 | `문자열은 큰따옴표로 감싸야 합니다` |
| 잘못된 이스케이프 | `잘못된 이스케이프입니다 (\<글자>)` |
| 짝 없는 서로게이트 | `짝이 없는 서로게이트 이스케이프입니다` |
| `\u0000` | `문자열 안에 U+0000을 쓸 수 없습니다` |
| 날 제어 문자 | `문자열 안에 제어 문자를 그대로 쓸 수 없습니다` |
| 숫자 앞자리 0 | `숫자 앞자리에 0을 쓸 수 없습니다` |
| `NaN`·`Infinity`·`-Infinity` | `NaN·Infinity는 사용할 수 없습니다` |
| 그 밖의 잘못된 숫자(`1.`, `-`, `1e`) | `잘못된 숫자 표기입니다` |
| 글자로 시작하는 그 밖의 값(`tru`, `True`) | `잘못된 리터럴입니다 (true, false, null만 쓸 수 있습니다)` |
| 문서 뒤 다른 내용 | `문서 뒤에 다른 내용이 있습니다` |
| 중간에 끝남(n = 입력 길이) | `문서가 중간에 끝났습니다` |
| 깊이 33 | `중첩 깊이가 상한 32를 넘었습니다` |
| 그 밖의 예상하지 못한 바이트 | `예상하지 못한 문자입니다 (<글자>)` (출력 가능한 ASCII는 그 글자, 그 밖은 `U+XXXX`) |

### 7.2 문서 머리·구조·값·의미·정규화 (`<위치>: <이유>`)

| 단계 | 위치 | 이유 |
| --- | --- | --- |
| 2 | `문서` | `최상위는 JSON 객체여야 합니다 (<타입>)` |
| 2 | `apiVersion`, `kind`, `rules` | `필수 키가 없습니다` |
| 2 | `apiVersion` | `알 수 없는 형식 버전입니다 (<값>)` |
| 2 | `kind` | `알 수 없는 문서 종류입니다 (<값>)` |
| 2 | `kind`(기대 kind 1) | `LDAP 규칙 배포에는 LdapRuleSet 문서가 필요합니다 (<kind>)` |
| 2 | `kind`(기대 kind 2) | `RPC 규칙 배포에는 RpcRuleSet 문서가 필요합니다 (<kind>)` |
| 2 | `kind`(기대 kind 3) | `Windows 내장 RPC 필터 파일에는 RpcPlatformFilterSet 문서가 필요합니다 (<kind>)` |
| 2 | `rules` | `규칙 수가 상한 8192개를 넘었습니다 (<n>개)` |
| 2·3 | 키 경로 | `같은 객체 안에 키가 두 번 있습니다` |
| 2·3 | 키 경로 | `타입이 맞지 않습니다 (기대 <타입>, 실제 <타입>)` |
| 3 | 키 경로 | `알 수 없는 키입니다` / `<kind>에서는 사용할 수 없는 키입니다` |
| 3 | `rules[<i>].action` | `allow 또는 block이어야 합니다 (<값>)` |
| 3 | `rules[<i>].audit` | `true, false, "on", "off" 중 하나여야 합니다 (<값>)` |
| 3 | `rules[<i>].name` | `이름에 줄바꿈을 쓸 수 없습니다` |
| 3 | 목록 원소 `<경로>[<j>]`, `name`, `metadata.version`, `metadata.updatedAt` | `빈 문자열은 사용할 수 없습니다` |
| 3 | 문자열 조건(LDAP `dn`·`oid`·`filter`·`scope`, RPC 조건) | `빈 문자열은 사용할 수 없습니다 (조건이 없으면 키를 빼세요)` |
| 3 | LDAP 목록(목록 자체) | `"*"는 다른 값과 함께 쓸 수 없습니다 ("*"만 쓰거나 키를 빼세요)` |
| 3 | RPC 조건 | `RPC 조건에는 "*"를 쓸 수 없습니다 (조건이 없으면 키를 빼세요)` |
| 3 | `<경로>[<j>]`(operations) | `알 수 없는 작업입니다 (<값>)` |
| 3 | `rules[<i>].match.scope` | `base, one, subtree 중 하나여야 합니다 (<값>)` |
| 3 | IP 값 | `IPv4 주소에 앞자리 0을 쓸 수 없습니다 (<값>)` / `IPv6 존(%) 표기는 쓸 수 없습니다 (<값>)` / `IPv4 대응 IPv6 주소는 IPv4로 쓰세요 (<값>)` / `CIDR 접두 길이가 범위를 벗어났습니다 (<값>)` / `IP 주소나 CIDR 형식이 아닙니다 (<값>)` |
| 3 | `rules[<i>].match.uuid` | `UUID 형식이 아닙니다` (값 표시 없음) |
| 3 | `rules[<i>].match.opnum` | `정수가 아닙니다 (<토큰>)` / `0~65535 범위를 벗어났습니다 (<토큰>)` |
| 3 | RPC 문자열 조건 | `값 안에 공백을 쓸 수 없습니다 (<값>)` |
| 3 | `rules[<i>].match.protocol`(내장 필터) | `ncacn_ip_tcp, ncacn_np, ncacn_http, ncalrpc, remote 중 하나여야 합니다 (<값>)` |
| 3 | `rules[<i>].match.sid` | `SID 문자열이나 알려진 SDDL 별칭이 아닙니다 (<값>)` |
| 3 | `metadata.updatedAt` | `ISO 8601 시각 형식이 아닙니다 (<값>)` |
| 4 | `rules[<i>]` | `조건 없는 allow 규칙은 모든 block을 무력화하므로 허용하지 않습니다` |
| 4 | `rules[<i>]` | `LDAP allow 규칙에는 users·groups·ips 중 하나 이상이 필요합니다` |
| 6 | `rules[<i>].match.sid` | `SID로 바꾸지 못했습니다 (<별칭>)` |
| 6 | `정규화 문서` | `크기가 상한 1048576바이트를 넘었습니다 (<n>바이트)` |
| 재읽기 | `문서` | `정규화 문서가 아닙니다 (offset <n>에서 다름)` (`<n>`은 처음 다른 바이트, 길이만 다르면 짧은 쪽 길이) |
| 상한 | `문서` | `오류가 100개를 넘어 나머지를 생략했습니다 (모두 <n>개)` |

### 7.3 경고 (통과한 결과에만)

| 위치 | 문구 |
| --- | --- |
| `rules[<i>].action` | `deny를 block으로 바꿔 적용합니다` |
| `rules[<j>].name` | `'<이름>' 이름이 rules[<i>]과 겹칩니다` (`<i>`는 처음 나온 규칙) |
| `rules[<i>].match.filter` | `검색 조건식을 해석하지 못해 글자 포함 비교로 대신합니다` |
| `<경로>[<j>]`(LDAP `groups`·`except.groups`, 정규화 때만) | `그룹 이름을 SID로 바꾸지 못해 아무에게도 맞지 않습니다 (<이름>)` |
| `문서` | `경고가 100개를 넘어 나머지를 생략했습니다 (모두 <n>개)` |

`purplex-agent validate <파일>`은 정규화·OS 조회 없이 검증만 하므로 SID 경고는 나오지 않습니다. 경고마다 `  경고: <경고>`(공백 2칸) 줄을 오류 줄 뒤에 더하고, 종료 코드는 경고와 관계없습니다 (BR-71).
