# 규칙 JSON 형식

규칙 문서는 어떤 요청을 허용하고 차단할지 적은 JSON 파일입니다. 이 문서는 규칙 문서의 형식을 정합니다. 에이전트(C#)와 `purplex-rules.dll`(C++)이 함께 지키는 약속이므로 한쪽만 다르게 이해하면 실행할 때 깨집니다.

규칙 문서를 직접 쓸 때, 검증 오류 문구의 뜻을 찾을 때, 규칙 형식을 다루는 코드를 고칠 때 이 문서를 읽습니다. 처음이라면 3장(문서 구조)과 5장(검증 단계)부터 보고, 나머지 장은 필요할 때 찾아보면 됩니다.

이 문서는 해당 기능의 **기준 문서**입니다. 다른 문서와 내용이 다르면 이 문서가 맞습니다. 관련 동작을 바꾸면 스펙·테스트와 함께 이 문서를 같은 변경에서 고칩니다(PRD 참조).

이 문서가 정하는 것은 세 가지입니다.

- 규칙 문서를 어떻게 적는지(값 형식)
- `purplex-rules.dll`이 문서를 어떻게 읽고 검증하는지. 검증은 문서에 잘못된 값이나 위험한 규칙이 없는지 확인하는 일입니다.
- 공유 메모리에 올릴 정규화 바이트를 어떻게 만드는지. 정규화는 표기만 다른 문서가 언제나 같은 바이트가 되도록 표기를 하나로 맞추는 일입니다. 공유 메모리는 여러 프로세스가 같이 읽는 메모리 영역입니다.

내용의 출처는 스펙 `docs/specs/RULE-001-rule-document`이며, 괄호 안 BR 번호는 그 스펙의 규칙 번호입니다. `settings.inputLimits`는 스펙 `docs/specs/LDAP-008-ldap-input-limit-settings`에서 왔고, 그 규칙 번호는 `LDAP-008 BR-<n>`으로 적습니다. 조건의 뜻과 판정은 `docs/dev/rule-semantics.md`, 함수 호출 방법은 `docs/dev/rules-abi.md`, 예시 파일은 `contracts/rules/`에 있습니다.

## 1. 상한

규칙 문서와 처리 결과의 크기에는 상한이 있습니다. 표의 "넘으면" 열은 상한을 넘었을 때 어떻게 되는지를 보여 줍니다. 검색 조건식은 LDAP 규칙의 `filter` 값입니다. 코드 포인트는 유니코드 글자 하나를 뜻하므로, 바이트 수가 아니라 글자 수로 셉니다.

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

규칙 문서는 표준을 엄격하게 지킨 JSON이어야 합니다. 다른 JSON 도구가 너그럽게 받아 주는 표기도 여기서는 오류입니다.

- 인코딩은 UTF-8입니다. 문서가 BOM(파일 맨 앞에서 인코딩을 알려 주는 바이트) `EF BB BF`로 시작하면 이 첫 3바이트는 건너뜁니다. 다만 오류 위치(offset, 입력의 몇 번째 바이트인지)는 BOM을 포함해 셉니다. UTF-16 BOM(`FF FE`, `FE FF`)은 거부합니다 (BR-6).
- UTF-8이 올바른지는 문법을 보기 전에 입력 전체에서 먼저 확인합니다. 다음 바이트열은 거부합니다 (BR-7).
  - 이어 바이트 누락: 여러 바이트로 된 글자의 뒷부분이 빠진 경우
  - 넘치는 길이 표기(overlong: 같은 글자를 필요보다 긴 바이트열로 적은 경우)
  - 서로게이트 인코딩(`ED A0..BF`)
  - U+10FFFF 초과
  - 끝에서 끊긴 바이트열
- JSON 표준인 RFC 8259만 받습니다. 다음은 모두 문법 오류입니다 (BR-9).
  - 주석(`//`, `/*`, `#`)
  - 후행 쉼표(마지막 원소 뒤에 붙은 쉼표)
  - 작은따옴표
  - 잘못된 이스케이프, 짝 없는 서로게이트 이스케이프
  - 문자열 안의 날 제어 문자(이스케이프하지 않고 그대로 쓴 제어 문자)
  - 숫자 앞자리 0
  - `NaN`·`Infinity`, 그 밖의 리터럴
  - 문서 둘, 중간에 끝난 문서(공백만 있는 문서 포함)
- 이스케이프로 쓴 `\u0000`도 거부합니다 (BR-10).
- 문법 오류의 위치는 문제를 일으킨 바이트입니다 (BR-12).
  - 후행 쉼표는 그 쉼표의 위치입니다.
  - 주석은 첫 `/`·`#`의 위치입니다.
  - 이스케이프는 `\`의 위치입니다.
  - 리터럴·숫자는 토큰(문법에서 한 덩어리로 보는 단위)의 첫 바이트 위치입니다.
  - 중간에 끝난 문서는 입력 길이입니다.
- 문법 단계는 처음 만난 오류 하나에서 멈춥니다.

## 3. 문서 구조

규칙 문서의 바깥 모양은 아래와 같습니다.

```json
{
  "apiVersion": "purplex/v1",
  "kind": "LdapRuleSet",
  "metadata": { "version": "2026.11.02-1", "updatedAt": "2026-11-02T09:00:00Z", "description": "..." },
  "rules": [ { "name": "...", "action": "block", "audit": true, "match": { }, "except": { } } ]
}
```

- 최상위 값은 객체여야 합니다 (BR-13).
- 필수 키는 `apiVersion`, `kind`, `rules`입니다 (BR-14).
  - `apiVersion`은 문자열이며 `purplex/v1`만 받습니다.
  - `kind`는 문서 종류를 나타내는 문자열이며 `LdapRuleSet`·`RpcRuleSet`만 받습니다.
  - `apiVersion`과 `kind`는 둘 다 대소문자를 구분합니다.
  - `rules`는 배열입니다.
- 호출자는 어떤 종류의 문서를 기대하는지 번호로 줄 수 있습니다. 이 번호가 기대 kind입니다. 호출자가 기대 kind를 주면(LDAP 배포 1, RPC 배포와 내장 필터 처리 2) 문서의 kind와 같아야 합니다. 기대 kind 0은 두 종류를 모두 받습니다(`validate` 명령) (BR-15).

### 3.1 쓸 수 있는 키

쓸 수 있는 키는 문서 종류마다 다릅니다. 표의 "위치" 열은 키가 놓이는 자리이고, 나머지 열은 그 자리에 쓸 수 있는 키입니다. 표의 "같음"은 왼쪽 칸과 같다는 뜻입니다.

| 위치 | `LdapRuleSet` | `RpcRuleSet` |
| --- | --- | --- |
| 최상위 | `apiVersion`, `kind`, `metadata`, `settings`, `rules` | 같음 |
| `metadata` | `version`, `updatedAt`, `description` | 같음 |
| `settings` | `debug`, `inputLimits` | (키 없음) |
| `settings.inputLimits` | `maxFieldBytes`, `maxFilterDepth`, `maxFilterItems`, `maxFilterBytes`, `maxAttributeCount`, `maxAttributeBytes` | — |
| 규칙 | `name`, `description`, `action`, `audit`, `match`, `except` | `name`, `description`, `action`, `audit`, `match`, `target` |
| `match` | `operations`, `ips`, `users`, `groups`, `dn`, `attributes`, `oid`, `filter`, `scope` | `uuid`, `opnum`, `ip`, `protocol`, `sid` |
| `except` | `users`, `groups`, `ips` | — |

- 표에 없는 키는 "알 수 없는 키"입니다. 같은 자리에서 다른 종류에만 있는 키(예: `RpcRuleSet`의 `except`, `LdapRuleSet`의 `target`, `RpcRuleSet`의 `settings.inputLimits`)는 "`<kind>`에서는 사용할 수 없는 키"입니다. 두 경우 모두 그 키의 값은 더 검사하지 않습니다 (BR-17).
- 한 객체 안에 같은 키가 두 번 이상 나오면 두 번째부터 오류이고, 그 값은 더 검사하지 않습니다. 키를 비교할 때는 대소문자를 구분합니다 (BR-18).

### 3.2 타입과 `null`

키마다 값의 타입이 정해져 있습니다. 표의 목록 조건은 값을 배열로 적는 조건이고, 문자열 조건은 값 하나를 문자열로 적는 조건입니다.

| 키 | 타입 |
| --- | --- |
| `metadata`, `settings`, `settings.inputLimits`, 규칙, `match`, `except` | 객체 |
| LDAP 목록 조건 `operations`·`ips`·`users`·`groups`·`attributes`, `except`의 세 키 | 문자열 배열 |
| LDAP 문자열 조건 `dn`·`oid`·`filter`·`scope`, RPC `uuid`·`ip`·`protocol`, `name`, `description`, `action`, `metadata.*` | 문자열 |
| RPC `sid` | 문자열 또는 문자열 배열(RPC-007) |
| `opnum` | 정수 또는 정수 배열(RPC-008) |
| `settings.inputLimits`의 여섯 키 | 정수 |
| `debug`, `verbose` | 불리언(받되 쓰지 않음, DIAG-001) |
| `audit` | 3.3절 값 규칙 |

- `null`을 쓰면 키에 따라 결과가 갈립니다 (BR-19·20).
  - 선택 객체(`metadata`, `settings`, `settings.inputLimits`, `match`, `except`)와 모든 조건 키의 `null`은 "키를 안 쓴 것"입니다.
  - `metadata.version`의 `null`도 "키를 안 쓴 것"입니다. 정규화 문서가 version 없음을 `null`로 적기 때문입니다.
  - 그 밖의 키(`apiVersion`, `kind`, `rules`, `name`, `description`, `action`, `verbose`, `debug`, `settings.inputLimits`의 여섯 키, `metadata.updatedAt`, `metadata.description`)의 `null`은 타입 오류입니다. `audit`의 `null`은 타입 오류가 아니라 3.3절의 값 오류입니다(`rules[<i>].audit: true, false, "on", "off" 중 하나여야 합니다 (null)`, BR-22).
- LDAP 목록 조건 자리에 문자열 하나(`"users": "CORP\\alice"`)를 쓰면 타입 오류입니다. 값이 하나여도 목록으로 씁니다 (BR-29).

### 3.3 공통 값

규칙과 `metadata`·`settings`에서 공통으로 쓰는 키의 값 규칙입니다. "받는 값"은 입력에 쓸 수 있는 값이고, "생략하면"은 키를 안 썼을 때의 값이며, "정규화 문서"는 정규화 뒤에 적히는 모습입니다.

| 키 | 받는 값 | 생략하면 | 정규화 문서 |
| --- | --- | --- | --- |
| `action` | `allow`, `block`, `deny`(대소문자 무관) | `allow` | 소문자. `deny`는 `block`으로 적고 경고 (BR-21) |
| `audit` | `true`, `false`, `"on"`, `"off"`(소문자만) | `true`(LDAP·RPC·내장 필터 모두) | 불리언 (BR-22) |
| `name` | 한 줄 문자열(U+000A·U+000D 없음), 빈 문자열 거부 | 없음 | 쓴 그대로. 이름이 겹치면 경고만 (BR-23) |
| `description`, `metadata.description` | 문자열(빈 문자열 허용) | 없음 | 쓴 그대로 |
| `metadata.version` | 문자열(숫자 `1.10`은 타입 오류), 빈 문자열 거부 | — | 없으면 `null` (BR-25) |
| `metadata.updatedAt` | RFC 3339 date-time, 빈 문자열 거부 | — | 6.2절 시각 형식, 없으면 기본 시각 (BR-26·55) |
| `settings.debug` (LDAP) | 불리언 | 없음 | 적지 않음. 받되 쓰지 않음(DIAG-001) |
| `settings.inputLimits` (LDAP) | 객체, 아래 표의 키만 | 여섯 항목 모두 기본값 | 기본값과 다른 항목만 적음. 없으면 키째 뺌 (LDAP-008 BR-11) |
| `verbose` (RPC) | 불리언 | 없음 | 적지 않음. 받되 쓰지 않음(DIAG-001) |

- `metadata.updatedAt`의 형식은 `YYYY-MM-DDTHH:MM:SS`입니다. 그 뒤에 선택 소수 초 1~9자리를 붙일 수 있고, 끝은 `Z` 또는 `±HH:MM`입니다 (BR-26).
  - `T`·`Z`는 대문자만 받습니다.
  - 윤초 `60`, 없는 날짜(`2026-02-30`), UTC로 바꿔 0001-01-01~9999-12-31 밖인 값은 거부합니다.
- 빈 문자열 `""`은 조건 값(목록 원소, 문자열 조건, `except` 원소), `name`, `metadata.version`, `metadata.updatedAt`에서 거부합니다 (BR-24).

`settings.inputLimits`는 LDAP DLL이 요청 하나에서 읽는 양의 상한입니다. 요청이 상한을 넘으면 DLL은 판정하지 않고 막습니다(LDAP-004 BR-2). 이 동작은 끌 수 없고, 문서로는 상한 값만 바꿉니다. 각 값은 JSON 정수이고 키마다 허용 범위가 있습니다 (LDAP-008 BR-1).

| 키 | 뜻 | 기본값 | 허용 범위(최소~최대) |
| --- | --- | --- | --- |
| `maxFieldBytes` | 문자열 하나의 길이(바이트) | 1048576 | 65536~4194304 |
| `maxFilterDepth` | 검색 조건의 중첩 깊이(단) | 32 | 8~32 |
| `maxFilterItems` | 검색 조건의 항목 수(개) | 65536 | 512~262144 |
| `maxFilterBytes` | 검색 조건을 글자로 만든 길이(바이트) | 1048576 | 65536~4194304 |
| `maxAttributeCount` | 속성 목록의 개수(개) | 65536 | 1024~262144 |
| `maxAttributeBytes` | 속성 이름 길이의 합(바이트) | 4194304 | 65536~16777216 |

- 일부 키만 적어도 됩니다. 적지 않은 키는 기본값입니다. 예: `"inputLimits":{"maxFilterDepth":16}`이면 깊이 상한만 16이고 나머지 다섯은 기본값입니다 (LDAP-008 BR-3).
- `inputLimits`를 안 쓴 문서, `"inputLimits":null`, `"inputLimits":{}`은 모두 같습니다 (LDAP-008 BR-4).
- 키 사이의 크기 관계는 따지지 않습니다. 예를 들어 `maxFieldBytes`가 `maxFilterBytes`보다 커도 받습니다 (LDAP-008 BR-2).
- 소수점이나 지수가 있는 숫자(`1048576.0`, `3.2e1`)는 "정수가 아님" 오류입니다. 음수, `-0`, 64비트에 안 들어가는 큰 수는 "범위 밖" 오류입니다 (LDAP-008 BR-6·BR-7). 문구는 7.2절에 있습니다.
- `RpcRuleSet`의 `settings`에 `inputLimits`를 쓰면 "`<kind>`에서는 사용할 수 없는 키" 오류 한 줄이고 안의 값은 보지 않습니다 (LDAP-008 BR-10).
- 이 기능이 없는 옛 `purplex-rules.dll`은 `settings.inputLimits`를 "알 수 없는 키"로 거부합니다. 그래서 업그레이드한 서버에서 기본값과 다른 상한을 쓰려면 먼저 재부팅해야 합니다. 기본값만 적은 문서는 정규화 문서에 `inputLimits`가 남지 않으므로 옛 DLL도 받습니다 (LDAP-008 BR-25).

### 3.4 "조건 없음" 표기

"조건 없음"은 그 조건으로는 요청을 거르지 않는다는 뜻입니다. 이렇게 보는 표기는 조건 종류마다 다릅니다. 예를 들어 `"*"`는 LDAP 문자열 조건에서는 "조건 없음"이지만 RPC 조건에서는 거부합니다.

| 조건 | "조건 없음"으로 보는 표기 | 거부하는 표기 |
| --- | --- | --- |
| LDAP 목록 조건, `except`의 목록 | 키 생략, `null`, `[]`, `["*"]` | `"*"`와 다른 값 섞기(`["*","*"]` 포함), 빈 문자열 원소, 문자열 하나 |
| LDAP 문자열 조건(`dn`·`oid`·`filter`·`scope`) | 키 생략, `null`, `"*"` | `""` |
| RPC·내장 필터 조건 | 키 생략, `null` | `"*"`, `""`, `sid`의 `[]`와 `["*"]`(RPC-007), `opnum`의 `[]`(RPC-008) |

"조건 없음"은 키를 안 쓴 것과 같고, 정규화 문서에서 키째 빠집니다. 그래서 비게 된 `match`·`except`도 빠집니다 (BR-27·28·30). 예를 들어 LDAP 규칙의 `match`에 `"users": ["*"]`만 있으면 `users`가 빠지고, 비게 된 `match`도 함께 빠집니다. 뜻은 `docs/dev/rule-semantics.md` 1절에 있습니다.

## 4. 값 형식

조건 키에 쓸 수 있는 값의 형식입니다. 표의 "정규화 문서" 열은 값이 정규화 뒤에 어떤 모습으로 적히는지를 보여 줍니다.

### 4.1 LDAP

LDAP 규칙의 조건입니다. 표의 SID는 Windows가 사용자와 그룹을 구분하는 고유 번호입니다. SDDL 별칭은 잘 알려진 SID를 대문자 두 글자로 줄인 이름입니다. SID 표는 에이전트가 이름을 SID로 바꾸어 넘겨주는 표입니다(6.1절).

| 키 | 형식 | 정규화 문서 |
| --- | --- | --- |
| `operations` | `add`, `delete`, `modify`, `modifydn`, `search`, `compare`, `extended`(대소문자 무관) | 소문자 (BR-31) |
| `scope` | `base`, `one`, `subtree`(대소문자 무관). `one level` 같은 값은 거부 | 소문자 (BR-32) |
| `users` | 계정 이름 또는 SID | 이름은 SID로 바꾸고 중복을 없앰. 하나라도 변환 실패하면 문서 전체 갱신 거부(LDAP-009) |
| `attributes`, `dn`, `oid` | 빈 문자열이 아니면 형식을 따지지 않음 | 쓴 그대로 (BR-33) |
| `groups`, `except.groups` | SID 문자열(4.3절) 또는 계정 이름. SDDL 별칭은 별칭으로 보지 않음 | SID는 표준형, 이름은 SID 표로 바꾼 SID(못 바꾸면 이름 그대로 + 경고) (BR-34·53) |
| `filter` | RFC 4515 검색 조건식. 해석하지 못해도 거부하지 않고 경고 | 쓴 그대로 (BR-35) |
| `ips`, `except.ips` | 4.2절 IP·CIDR | 4.2절 표준 표기 |

검색 조건식 해석 규칙(BR-35)은 아래와 같습니다. 이 규칙을 벗어나면 해석 실패입니다.

- 검색 조건식 전체는 괄호로 감싼 필터 하나입니다. 앞뒤 공백, 뒤의 다른 내용, 바깥 괄호 없음은 해석 실패입니다.
- `&`·`|`에는 하위 필터가 1개 이상 있어야 합니다. `(&)`·`(|)`는 해석 실패입니다.
- `!`에는 하위 필터가 정확히 1개 있어야 합니다.
- 속성 설명은 RFC 4512 `attributedescription`입니다. 키 문자열 또는 숫자 OID이고, `;` 옵션을 붙일 수 있습니다.
- 연산은 `=`·`>=`·`<=`·`~=`·확장 일치(`:dn`, `:<규칙>:=`)입니다.
- 값의 `\` 뒤에는 16진수 두 자리만 받습니다.
- 깊이는 괄호 중첩 수입니다(바깥 괄호 = 1). 항목은 괄호로 감싼 필터 수입니다(`&`·`|`·`!` 포함).

### 4.2 IP·CIDR (LDAP `ips`·`except.ips`, RPC `ip`)

IP 조건에는 주소 하나나 CIDR을 씁니다. CIDR은 주소와 접두 길이로 주소 범위를 나타내는 표기입니다.

- IPv4는 점으로 구분한 0~255 십진수 넷이며, 앞자리 0은 거부합니다 (BR-36).
- IPv6는 RFC 4291 텍스트 표기입니다. 그룹당 16진수 1~4자리를 쓰고, `::`는 한 번 쓸 수 있으며, 끝 32비트는 IPv4 점 표기로 써도 됩니다. `%` 존 표기와 IPv4 대응 IPv6(`::ffff:a.b.c.d`)는 거부합니다. IPv4 대응 주소는 IPv4로 씁니다 (BR-37).
- CIDR은 `<주소>/<접두 길이>`입니다. 접두 길이는 앞자리 0 없는 십진수이고, IPv4는 0~32, IPv6는 0~128입니다. 호스트 비트가 켜진 값은 받아서 네트워크 주소로 적습니다. 예를 들어 `10.0.0.5/24`는 `10.0.0.0/24`로 적습니다 (BR-38).
- 호스트 이름, 공백 포함 값 등 그 밖의 값은 거부합니다 (BR-39).
- 정규화 표기는 다음과 같습니다 (BR-40).
  - IPv4는 점 표기입니다.
  - IPv6는 RFC 5952 표기입니다. 소문자로 쓰고 그룹 앞자리 0을 없앱니다. 둘 이상 이어진 가장 긴 0 그룹을 `::`로 줄이고, 길이가 같으면 앞쪽을 줄입니다.

### 4.3 RPC·내장 필터

`RpcRuleSet`의 조건입니다. `uuid`는 RPC 인터페이스를 가리키는 값이고, `opnum`은 그 인터페이스 안의 함수 번호입니다.

| 키 | 형식 | 정규화 문서 |
| --- | --- | --- |
| `uuid` | `8-4-4-4-12` 16진수, 중괄호 허용, 대소문자 무관 | 중괄호 없는 소문자 (BR-41) |
| `opnum` | JSON 정수 토큰(소수점·지수 없음), 0~65535 | 앞자리 0 없는 십진수 (BR-42). 배열이면 중복을 없애고, 하나만 남으면 정수, 둘 이상이면 배열(RPC-008 BR-7·BR-8) |
| `ip` | 4.2절 | 4.2절 |
| `protocol` (`target` `dll`) | 형식 검사 없음 | 소문자 (BR-44) |
| `protocol` (`target` `platform`·`both`) | `ncacn_ip_tcp`, `ncacn_np`, `ncacn_http`, `ncalrpc`, `remote`(대소문자 무관) | 소문자 (BR-44) |
| `sid` | SID 문자열 또는 SDDL 별칭(대문자 두 글자, 대소문자 구분) | SID 표준형. 별칭은 SID 표로 바꾸고, 못 바꾸면 문서 거부 (BR-46·54). 배열이면 중복을 없애고, 하나만 남으면 문자열, 둘 이상이면 배열(RPC-007 BR-7·BR-8) |

- 규칙 키 `target`(`dll`·`platform`·`both`, 대소문자 무관, 생략하면 `dll`)은 누가 판정할지 정합니다. 정규화 문서는 `dll`이 아닐 때만 `audit` 뒤에 적습니다. `both`의 `protocol` `remote`와 틀린 `target` 값은 거부합니다(RPC-006 BR-1~BR-8).
- `target`이 `platform`·`both`인 규칙의 조건을 에이전트가 어떤 Windows 필터 조건으로 옮기고 Windows가 어떻게 판정하는지는 스펙 RPC-005 3.2절(BR-7)과 4.3절에 있습니다.
- `sid` 배열은 빈 배열을 거부하고, 항목마다 문자열 `sid`와 같은 검사를 받습니다. 항목의 `null`과 `"*"`도 거부합니다. `target`이 `platform`·`both`인 규칙은 적힌 항목 수(중복 포함)가 800개를 넘으면 거부합니다. `dll` 규칙에는 문서 크기 상한만 있습니다(RPC-007 BR-3~BR-6).
- `opnum` 배열도 빈 배열을 거부하고, 항목마다 정수 `opnum`과 같은 검사를 받습니다. 항목의 `null`은 거부합니다. `target`이 `platform`·`both`인 규칙은 적힌 항목 수(중복 포함)가 256개를 넘으면 거부합니다(RPC-008 BR-3~BR-6).
- RPC 문자열 조건(`uuid`, `ip`, `protocol`, `sid`)에 공백 문자(U+0020, U+0009, U+000A, U+000D)가 있으면 형식 검사 전에 거부합니다 (BR-43).
- **SID 문자열**의 형식은 `S-1-<식별자 권한>(-<하위 권한>){1,15}`입니다. 첫 글자는 `S`/`s`이고, 식별자 권한은 0~2^48−1, 하위 권한은 0~4294967295입니다. 숫자는 모두 앞자리 0 없는 십진수입니다. 정규화 문서에는 `S`를 대문자로 적습니다 (BR-45).
- **SDDL 별칭 65개**(RULE-001 스펙 4.6절): `AA AC AN AO AP AS AU BA BG BO BU CA CD CG CN CO CY DA DC DD DG DU EA ED EK ER ES HA HI IS IU KA LA LG LS LU LW ME MP MU NO NS NU OW PA PO PS PU RA RC RD RE RM RO RS RU SA SI SO SS SU SY UD WD WR`. Windows SDK `sddl.h`에 있는 `MS`·`HO`·`SH`는 넣지 않았습니다. 넣으면 받는 입력이 넓어지므로 사람이 확인해야 하는 변경이기 때문입니다.

## 5. 검증 단계와 오류 모으기

`purplex-rules.dll`은 문서를 아래 단계 순서로 검사합니다. "오류 모으기" 열은 그 단계에서 오류를 얼마나, 어떤 순서로 모으는지 보여 줍니다.

| 단계 | 검사 | 오류 모으기 |
| --- | --- | --- |
| 1. 문법 | UTF-8 유효성, 크기, RFC 8259, 깊이 32, 문서 하나 | 처음 만난 오류 하나 |
| 2. 문서 머리 | 최상위 객체, `apiVersion`·`kind`·`rules`의 존재·타입·값·중복, 기대 kind, 규칙 수 | 고정 순서(`문서`→`apiVersion`→`kind`→`rules`)로 모두 |
| 3. 구조·값 | 모르는 키, 다른 종류의 키, 중복 키, 타입, 값 형식, 빈 문자열, `"*"` 섞기, 이름 줄바꿈 | 문서 순서로 모두 |
| 4. 의미(정책) | 조건 없는 allow, 대상 없는 LDAP allow, allow의 `except` (`docs/dev/rule-semantics.md` 2절) | 규칙 순서로 모두 |
| 5. 경고 | `deny` 사용, 이름 중복, 검색 조건식 해석 실패 | 문서 순서로 모두 |
| 6. 정규화(정규화 호출만) | SID 표 반영, 정규화 결과 크기 | 오류는 문서 거부. 경고는 5단계와 합쳐 문서 순서 |

- 한 단계에서 오류가 하나라도 나면 다음 단계로 가지 않습니다. 경고는 문서가 통과할 때만 만듭니다 (BR-1·2).
- 규칙 하나라도 오류면 문서 전체가 거부입니다. 거부 결과에는 정규화 바이트·해시·조회 목록이 없고, 요약은 아래의 빈 값입니다 (BR-49·50).
- 통과한 결과의 **요약**은 kind, `metadata.version`(없으면 없음), 규칙 수입니다. 거부 결과의 요약은 kind 0, version 없음, 규칙 수 0입니다 (BR-50).
- 통과한 결과의 **조회 목록**은 에이전트가 OS로 SID를 알아낼 값을 모은 목록입니다 (BR-51).
  - 순서는 문서 순서입니다. 규칙 순서대로 담고, 규칙 안에서는 `match` 다음 `except`입니다.
  - 글자가 같은 값은 처음 한 번만 담습니다. 대소문자만 다른 이름은 다른 원소입니다.
  - 원소는 (값, 종류)입니다. 종류는 1 = 계정 이름, 2 = SDDL 별칭입니다.
  - SID 문자열은 담지 않습니다.

## 6. 정규화 형식

정규화 문서는 공유 메모리에 올라가는 바이트이고, 해시도 이 바이트로 계산합니다. 규칙 파일에는 받은 문서를 그대로 둡니다(FR-RULE-18).

### 6.1 입력

정규화에는 문서 말고도 입력이 두 가지 더 필요합니다.

- **SID 표**: 에이전트가 조회 목록을 OS로 풀어 만든 (이름, SID 문자열) 쌍입니다. 조회 목록 값과 바이트가 같은 이름에만 쓰이고, 목록에 없는 이름은 무시합니다 (BR-52).
- **기본 시각**: `metadata.updatedAt`이 없을 때 쓸 Unix 초(UTC)입니다. 에이전트가 규칙 파일 수정 시각을 넣습니다.

### 6.2 바이트 형식

정규화 바이트는 아래 형식을 정확히 따릅니다. 한 바이트만 달라져도 해시가 달라지기 때문입니다.

- 문서 전체가 한 줄입니다. 토큰 사이 공백·줄바꿈, 끝 줄바꿈, BOM이 없고 인코딩은 UTF-8입니다.
- 문자열 이스케이프는 RFC 8785(JCS) 3.2.2.2를 따릅니다.
  - `"`는 `\"`로, `\`는 `\\`로 적습니다.
  - U+0008·0009·000A·000C·000D는 차례로 `\b` `\t` `\n` `\f` `\r`로 적습니다.
  - 나머지 U+0000~U+001F는 `\u00xx`(소문자 16진수)로 적습니다.
  - 그 밖의 모든 글자(`/`, U+007F, 한글, U+2028, 보조 평면)는 UTF-8 그대로 적습니다.
- 숫자는 `opnum`과 `settings.inputLimits`의 값뿐이며 앞자리 0 없는 십진수입니다.
- 목록 원소는 쓴 순서 그대로 두고 정렬하지 않습니다. 중복도 그대로 둡니다. 다만 `users`·`except.users`(LDAP-009)와 RPC `sid`(RPC-007)는 SID로 바꾼 뒤 중복을 없애고 처음 나온 것만 남깁니다. RPC `opnum`(RPC-008)도 중복을 없애고 처음 나온 것만 남깁니다.
- 시각(`metadata.updatedAt`)은 UTC로 바꾸고 소수 초를 버려 `YYYY-MM-DDTHH:MM:SSZ`로 적습니다. 없으면 기본 시각을 같은 형식으로 적습니다 (BR-55).

### 6.3 키 순서와 기본값 (사전순이 아니라 스키마 고정 순서)

정규화 문서의 키는 사전순이 아니라 아래 표의 순서로 적습니다. "언제 적나" 열은 그 키를 언제 적는지 보여 줍니다.

| 객체 | 키 순서 | 언제 적나 |
| --- | --- | --- |
| 최상위 | `apiVersion`, `kind`, `metadata`, `settings`, `rules` | `settings`는 `LdapRuleSet`만 |
| `metadata` | `version`, `updatedAt`, `description` | `version`(문자열 또는 `null`)·`updatedAt`은 항상, `description`은 있을 때만 |
| `settings` | `debug`, `inputLimits` | `LdapRuleSet`은 `debug`를 항상(기본 `false`), `inputLimits`는 기본값과 다른 항목이 있을 때만 |
| `settings.inputLimits` | `maxFieldBytes`, `maxFilterDepth`, `maxFilterItems`, `maxFilterBytes`, `maxAttributeCount`, `maxAttributeBytes` | 기본값과 다른 항목만. 입력의 키 순서와 상관없음 (LDAP-008 BR-12) |
| 규칙 | `name`, `description`, `action`, `audit`, `match`, `except` | `name`·`description`은 있을 때만, `action`·`audit`은 항상, `match`·`except`는 남은 조건이 있을 때만 |
| LDAP `match` | `operations`, `ips`, `users`, `groups`, `dn`, `attributes`, `oid`, `filter`, `scope` | 남은 조건만 |
| RPC `match` | `uuid`, `opnum`, `ip`, `protocol`, `sid` | 남은 조건만 |
| `except` | `users`, `groups`, `ips` | 남은 항목만 |

### 6.4 성질

- 같은 입력, 같은 SID 표, 같은 기본 시각이면 언제나 같은 바이트가 나옵니다. 표기만 다른 입력(공백, 키 순서, 이스케이프, "조건 없음" 표기, `action` 대소문자, `"on"`/`"off"`, BOM, CRLF, IP·UUID 표기, updatedAt 오프셋)도 같은 바이트가 됩니다 (BR-57).
- 정규화 바이트는 다시 정규화해도 그대로입니다. 정규화 바이트를 같은 SID 표로 다시 정규화하면(기본 시각은 무엇이든) 같은 바이트, 같은 해시가 나옵니다. 경고는 처음 경고에서 `deny` 경고를 뺀 것과 같습니다 (BR-58).
- 후킹 DLL(다른 프로세스 안에서 요청을 가로채는 DLL)의 재읽기는 이 성질을 씁니다. 재읽기는 DLL이 받은 문서를 다시 해석해 확인하는 일입니다. 받은 바이트가 "에이전트가 정규화한 바로 그 바이트"인지 확인하려고, 빈 SID 표와 기본 시각 0으로 다시 정규화합니다. 한 바이트라도 다르면 거부합니다(BR-61).
- 정규화 결과가 1MB를 넘으면 거부합니다. 그룹 이름이 긴 SID로 바뀌면서 결과가 커질 수 있습니다 (BR-56).

### 6.5 예시

기본 시각 `1793750400`(= `2026-11-04T00:00:00Z`)으로 `contracts/rules/ldap-empty.json`을 정규화하면 아래 바이트가 나옵니다(149바이트).

```json
{"apiVersion":"purplex/v1","kind":"LdapRuleSet","metadata":{"version":null,"updatedAt":"2026-11-04T00:00:00Z"},"rules":[]}
```

`contracts/rules/ldap-install-default.json`(설치 때 만드는 `ldap-rules.json`, 기본값 여섯 개를 모두 적음)도 같은 149바이트가 됩니다. 기본값과 같은 항목은 정규화 문서에 적지 않기 때문입니다 (LDAP-008 BR-11).

같은 기본 시각으로 `contracts/rules/extra/ldap-input-limits.json`(`maxAttributeBytes` 8388608, `maxFilterDepth` 16, `maxFilterItems` 65536을 이 순서로 적음)을 정규화하면 아래 바이트가 나옵니다. `maxFilterItems`는 기본값이라 빠지고, 남은 두 키는 정해진 순서로 적힙니다.

```json
{"apiVersion":"purplex/v1","kind":"LdapRuleSet","metadata":{"version":null,"updatedAt":"2026-11-04T00:00:00Z"},"settings":{"inputLimits":{"maxFilterDepth":16,"maxAttributeBytes":8388608}},"rules":[]}
```

같은 기본 시각으로 `contracts/rules/rpc-empty.json`을 정규화하면 아래 바이트가 나옵니다.

```json
{"apiVersion":"purplex/v1","kind":"RpcRuleSet","metadata":{"version":null,"updatedAt":"2026-11-04T00:00:00Z"},"rules":[]}
```

부록 B 예시의 정규화 결과는 `contracts/rules/appendix-b/<id>.canonical.json`에 있습니다.

### 6.6 문서 해시

문서 해시는 정규화 바이트 전체로 계산한 FNV-1a 64비트 값입니다. 해시는 바이트 내용에서 계산한 짧은 값입니다. 계산에 쓰는 값은 오프셋 기준 `0xcbf29ce484222325`, 소수 `0x100000001b3`입니다.

ABI(컴파일이 끝난 프로그램끼리 함수를 부를 때 지키는 약속)에서는 `uint64_t`로 주고받습니다. fixture(테스트가 읽는 예시 파일)·로그 등 사람이 보는 곳에서는 16자리 소문자 16진수(앞 0 채움)로 적습니다 (BR-59).

구현이 맞는지 확인하는 기준 벡터는 다음과 같습니다.

| 입력 | 해시 |
| --- | --- |
| `""` | `cbf29ce484222325` |
| `"a"` | `af63dc4c8601ec8c` |
| `"foobar"` | `85944171f73967e8` |

에이전트는 C#에서 다시 계산하지 않고 DLL이 준 값을 씁니다.

## 7. 오류·경고 문구 (계약, 글자 그대로)

모든 오류·경고는 `<위치>: <이유>` 형식의 UTF-8 한 줄입니다 (BR-4). 이 문구는 포털 `validation_errors`, 에이전트 로그, `validate` 명령에 그대로 보입니다. 그래서 문구를 바꾸면 계약(양쪽이 함께 지키는 형식 약속) 변경입니다(NFR-10).

- **위치**: 문법 오류는 `offset <n>`입니다. `<n>`은 입력 첫 바이트부터 0 기준으로 세고 BOM을 포함합니다. 그 밖의 오류는 JSON 경로(`rules[2].match.opnum`, `metadata.updatedAt`, `kind`)입니다. 문서 전체는 `문서`, 정규화 결과 전체는 `정규화 문서`로 적습니다.
- **`<값>`**: 입력에 쓴 값입니다. 문자열은 JSON 해석 뒤의 글자이고, 숫자는 입력 토큰 그대로입니다. 64글자를 넘으면 앞 64글자 뒤에 `…`를 붙입니다. 값과 키 이름 안의 U+0000~U+001F·U+007F는 `\u00xx`(소문자 16진수)로 바꿔 적습니다.
- **타입 이름**: `객체`, `배열`, `문자열`, `숫자`, `불리언`, `null`입니다. 기대 타입에는 `정수`도 있습니다.

### 7.1 문법 (`offset <n>: <이유>`)

1단계(문법) 오류의 문구입니다. "상황" 열은 언제 나오는 오류인지, "이유" 열은 `offset <n>:` 뒤에 붙는 문구입니다.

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

2단계 이후의 오류 문구입니다. "단계" 열의 번호는 5장의 검증 단계입니다. `재읽기` 행은 6.4절의 재읽기에서, `상한` 행은 오류가 100개를 넘을 때 나옵니다.

| 단계 | 위치 | 이유 |
| --- | --- | --- |
| 2 | `문서` | `최상위는 JSON 객체여야 합니다 (<타입>)` |
| 2 | `apiVersion`, `kind`, `rules` | `필수 키가 없습니다` |
| 2 | `apiVersion` | `알 수 없는 형식 버전입니다 (<값>)` |
| 2 | `kind` | `알 수 없는 문서 종류입니다 (<값>)` |
| 2 | `kind`(기대 kind 1) | `LDAP 규칙 배포에는 LdapRuleSet 문서가 필요합니다 (<kind>)` |
| 2 | `kind`(기대 kind 2) | `RPC 규칙 배포에는 RpcRuleSet 문서가 필요합니다 (<kind>)` |
| 2 | `rules[<i>].target` | `dll, platform, both 중 하나여야 합니다 (<값>)` |
| 2 | `rules[<i>].match.protocol` | `target이 both인 규칙에는 remote를 쓸 수 없습니다 (platform으로 쓰세요)` |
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
| 3 | `rules[<i>].match.opnum`, 배열 항목은 `rules[<i>].match.opnum[<j>]` | `정수가 아닙니다 (<토큰>)` / `0~65535 범위를 벗어났습니다 (<토큰>)` |
| 3 | `rules[<i>].match.opnum` | `타입이 맞지 않습니다 (기대 정수 또는 배열, 실제 <타입>)` / `빈 배열은 사용할 수 없습니다 (조건이 없으면 키를 빼세요)` / `Windows 필터로 옮기는 규칙에는 opnum을 256개까지 쓸 수 있습니다 (<n>개)` (RPC-008) |
| 3 | `rules[<i>].match.opnum[<j>]` | `타입이 맞지 않습니다 (기대 정수, 실제 <타입>)` (RPC-008) |
| 3 | `settings.inputLimits.<키>` | `정수가 아닙니다 (<토큰>)` / `<최소>~<최대> 범위를 벗어났습니다 (<토큰>)`. 최소·최대는 3.3절 표의 값을 쉼표 없이 적습니다. 예: `settings.inputLimits.maxFilterDepth: 8~32 범위를 벗어났습니다 (33)` (LDAP-008 BR-6·BR-7) |
| 3 | RPC 문자열 조건 | `값 안에 공백을 쓸 수 없습니다 (<값>)` |
| 3 | `rules[<i>].match.protocol`(내장 필터) | `ncacn_ip_tcp, ncacn_np, ncacn_http, ncalrpc, remote 중 하나여야 합니다 (<값>)` |
| 3 | `rules[<i>].match.sid` | `타입이 맞지 않습니다 (기대 문자열 또는 배열, 실제 <타입>)` / `빈 배열은 사용할 수 없습니다 (조건이 없으면 키를 빼세요)` / `Windows 필터로 옮기는 규칙에는 SID를 800개까지 쓸 수 있습니다 (<n>개)` (RPC-007) |
| 3 | `rules[<i>].match.sid`, 배열 항목은 `rules[<i>].match.sid[<j>]` | `SID 문자열이나 알려진 SDDL 별칭이 아닙니다 (<값>)` |
| 3 | `metadata.updatedAt` | `ISO 8601 시각 형식이 아닙니다 (<값>)` |
| 4 | `rules[<i>]` | `조건 없는 allow 규칙은 모든 block을 무력화하므로 허용하지 않습니다` |
| 4 | `rules[<i>]` | `LDAP allow 규칙에는 users·groups·ips 중 하나 이상이 필요합니다` |
| 4 | `rules[<i>].except` | `except는 block 규칙에서만 사용할 수 있습니다` |
| 6 | `rules[<i>].match.sid`, 배열 항목은 `rules[<i>].match.sid[<j>]` | `SID로 바꾸지 못했습니다 (<별칭>)` |
| 6 | `정규화 문서` | `크기가 상한 1048576바이트를 넘었습니다 (<n>바이트)` |
| 재읽기 | `문서` | `정규화 문서가 아닙니다 (offset <n>에서 다름)` (`<n>`은 처음 다른 바이트, 길이만 다르면 짧은 쪽 길이) |
| 상한 | `문서` | `오류가 100개를 넘어 나머지를 생략했습니다 (모두 <n>개)` |

### 7.3 경고 (통과한 결과에만)

경고는 문서가 통과했을 때만 나옵니다. 문서를 거부하지는 않습니다.

| 위치 | 문구 |
| --- | --- |
| `rules[<i>].action` | `deny를 block으로 바꿔 적용합니다` |
| `rules[<j>].name` | `'<이름>' 이름이 rules[<i>]과 겹칩니다` (`<i>`는 처음 나온 규칙) |
| `rules[<i>].match.filter` | `검색 조건식을 해석하지 못해 글자 포함 비교로 대신합니다` |
| `<경로>[<j>]`(LDAP `groups`·`except.groups`, 정규화 때만) | `그룹 이름을 SID로 바꾸지 못해 아무에게도 맞지 않습니다 (<이름>)` |
| `문서` | `경고가 100개를 넘어 나머지를 생략했습니다 (모두 <n>개)` |

`purplex-agent validate <파일>`은 정규화·OS 조회 없이 검증만 합니다. 그래서 SID 경고는 나오지 않습니다. 이 명령은 경고마다 `  경고: <경고>`(공백 2칸) 줄을 오류 줄 뒤에 더합니다. 종료 코드는 경고와 관계없습니다 (BR-71).

### 사용자 SID 변환 실패

LDAP `match.users`와 `except.users`는 정규화 뒤 SID만 포함합니다. DLL은 표시 이름을 비교하지 않습니다. 그룹의 이전 SID 재사용과 달리, 사용자 조회는 이번에 실패하면 이전 SID로 대신하지 않습니다. config pull은 실패 위치·계정·이유를 `payload.message`에 담고 `ruleUpdated`를 false로 둡니다.
