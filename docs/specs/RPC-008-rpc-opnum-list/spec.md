# RPC-008 RPC 규칙의 `opnum`을 여러 개 받기

상태: implemented

**쉽게 말하면**: 지금 RPC 규칙의 `match.opnum`에는 함수 번호를 하나만 적을 수 있습니다. 그래서 같은 인터페이스의 함수 셋을 막으려면 거의 같은 규칙을 세 개 써야 합니다. 이 스펙은 `"opnum": [3, 4, 12]`처럼 목록도 적을 수 있게 하고, 그중 하나만 맞아도 조건이 맞은 것으로 봅니다. 지금 쓰는 규칙 문서는 정규화 결과와 해시까지 그대로입니다.

- 배경: 사용자 요청(2026-12-28, "콤마로 구분된 여러개의 opnum이 들어가는 정책")과 확정된 결정 D1~D8(`artifacts/00-input.md`).
- 본보기: RPC-007(`sid` 목록). 같은 배경은 되풀이하지 않습니다. 크게 다른 점은 둘입니다. Windows 필터를 opnum마다 하나씩 만들고(D5), 개수 상한이 256개입니다(D6).
- 고치는 스펙: RULE-001, RULE-002, RPC-005(10.1절).

## 1. 목표 / 범위 밖

목표는 `opnum` 목록의 검증과 정규화, DLL 판정, Windows 필터로 옮기기를 정하는 것입니다.

| 범위 밖 | 이유 |
| --- | --- |
| 쉼표로 이은 글자(`"3,4"`) | 지금처럼 타입 오류입니다. 여러 값은 JSON 배열로 적습니다(D1) |
| 범위 표기(`"3-12"`), 새 키 `opnums` | 요청에 없습니다. 키 이름은 `opnum` 그대로입니다 |
| `uuid`, `ip`, `protocol`의 목록 | 지금처럼 값 하나만 받습니다 |
| C 함수, 공유 메모리 머리말, 이벤트의 `OpNum`, `purplex-rpc`, `filters` 출력 형식 | 바뀌지 않습니다 |
| 포털 코드 | 저장소 밖입니다. 포털이 할 일은 5절에 적습니다 |

## 2. 용어

- **opnum**: RPC 인터페이스 안의 함수 번호입니다. 예를 들어 서비스 제어 인터페이스의 12는 서비스를 만드는 함수입니다.
- **Windows 대상 규칙**: `target`이 `platform`이나 `both`인 규칙입니다. 에이전트가 Windows 내장 RPC 필터로 옮깁니다.
- **판정 필터 / 기록 필터**: 앞의 것은 호출을 막고, 뒤의 것은 `audit`이 켜진 규칙의 호출을 보안 로그에 남깁니다(RPC-005 2절).
- **가중치**: Windows가 필터를 보는 순서입니다. 큰 것부터 봅니다.

## 3. 동작 규칙

### 3.1 검증 (purplex-rules)

- BR-1: `purplex-rules`는 `match.opnum`에서 정수와 배열을 둘 다 받습니다. 정수일 때의 검사는 지금 그대로입니다. 키의 값이 `null`이면 지금처럼 "조건 없음"입니다.
- BR-2: 값이 정수(JSON 숫자)도 배열도 `null`도 아니면 타입 오류입니다. 지금 문구의 기대 타입 `정수`가 `정수 또는 배열`로 바뀝니다.
- BR-3: 빈 배열이면 문서 전체를 거부합니다. 빈 배열을 "조건 없음"으로 보면, 목록을 비운 block 규칙이 그 인터페이스의 모든 함수를 막기 때문입니다.
- BR-4: 배열의 각 항목은 정수 하나일 때와 같은 검사를 받습니다. 오류 위치는 `rules[<i>].match.opnum[<j>]`이고 `<j>`는 0부터 센 자리입니다.
  - 항목이 숫자가 아니면(`null`, 배열 포함) 타입 오류입니다.
  - 항목 하나가 틀려도 나머지를 계속 검사하고, 오류를 자리 순서대로 모두 냅니다.
- BR-5: Windows 대상 규칙의 배열에는 항목을 **256개까지** 적을 수 있습니다. 넘으면 문서 전체를 거부하고, 그 배열의 항목은 더 검사하지 않습니다.
  - 적힌 항목 수로 셉니다. 중복도 셉니다.
  - 까닭: opnum마다 필터가 생기므로 규칙 하나의 필터를 512개(판정 256, 기록 256)로 묶습니다.
  - `target` 값이 틀린 규칙은 `dll` 규칙처럼 보므로 이 오류를 내지 않습니다(RPC-006 BR-4와 같음).
- BR-6: `dll` 규칙의 배열에는 항목 수 상한이 없습니다. 문서 크기 상한 1MB만 적용됩니다.

### 3.2 정규화 (purplex-rules)

- BR-7: `purplex-rules`는 같은 값을 처음 나온 것만 남기고 없앱니다. 순서는 적힌 순서 그대로이고 정렬하지 않습니다. `-0`은 0입니다.
  - 예: `[19, 12, 24, 12]`는 `[19,12,24]`가 됩니다.
- BR-8: 결과가 하나면 배열이 아니라 **정수**로, 둘 이상이면 배열로 적습니다. 그래서 `"opnum": [3]`과 `"opnum": 3`은 바이트와 해시가 같습니다.
- BR-9: 정규화 문서를 다시 정규화하면 바이트가 그대로입니다. 그래서 DLL의 재읽기(받은 바이트가 정말 정규화된 문서인지 확인하는 일)는 값이 하나인 배열과 중복이 있는 배열을 거부합니다. 문구는 지금 있는 `문서: 정규화 문서가 아닙니다 (offset <n>에서 다름)`입니다.

### 3.3 DLL 판정

- BR-10: 호출의 opnum이 목록의 값 하나와 같으면 `opnum` 조건이 맞습니다. `uuid`, `ip` 같은 다른 조건과는 지금처럼 모두 맞아야 합니다. 결과는 opnum마다 규칙을 하나씩 쓴 것과 같고, 규칙 번호와 이름만 하나입니다.
- BR-11: 호출의 opnum이 65535보다 크면 지금처럼 어떤 `opnum` 조건에도 맞지 않습니다. 요청을 판정하는 코드는 바뀌지 않고, 규칙을 받을 때 값마다 색인을 더하는 일만 늘어납니다.

### 3.4 Windows 필터 (에이전트)

- BR-12: 에이전트는 정규화 문서의 `opnum`을 정수, 또는 정수가 둘 이상인 배열로만 읽습니다. 그 밖의 모양이면 계획을 만들지 않고 이전 필터를 둡니다. 오류는 지금 형식 그대로 `정규화 문서를 읽지 못했습니다 (<위치>)`입니다.
  - 정수도 배열도 아니거나 배열 항목이 0개·1개이면 위치는 `rules[<i>].match.opnum`입니다.
  - 배열의 항목이 틀렸으면 위치는 `rules[<i>].match.opnum[<j>]`입니다.
  - `null`은 지금처럼 "조건 없음"으로 읽습니다. 중복과 65535 초과는 `purplex-rules`가 이미 막았으므로 여기서 다시 보지 않습니다.
- BR-13: 에이전트는 목록 규칙을 opnum마다 판정 필터 **하나씩**으로 옮깁니다(D5). 필터마다 `opnum` 조건은 하나이고, 나머지 조건은 모두 같습니다.
  - 까닭: Microsoft의 [`FWPM_FILTER0` 문서](https://learn.microsoft.com/en-us/windows/win32/api/fwpmtypes/ns-fwpmtypes-fwpm_filter0)는 조건을 모두 맞아야 하는 것으로 설명합니다. 같은 종류의 조건 중 하나만 맞아도 된다는 설명은 Windows 7과 Server 2008 R2에만 있습니다. 한 필터에 opnum을 여러 개 넣으면 아무 호출도 막지 못할 수 있습니다.
- BR-14: 한 규칙에서 나온 필터는 가중치가 모두 같습니다. 가중치는 `n - i`입니다. n은 만든 **규칙** 수이고, i는 0부터 센 규칙의 배치 순서입니다. 그래서 목록을 써도 다른 규칙의 가중치는 바뀌지 않습니다. opnum이 서로 다른 필터 둘이 한 호출에 함께 맞을 수 없으므로 둘 사이의 순서는 필요 없습니다.
- BR-15: `audit`이 켜진 규칙이면 기록 필터도 opnum마다 하나씩 만들고, 가중치는 판정 필터와 같습니다. 같은 규칙의 필터는 표시 이름과 설명(`rules[<i>]`)도 모두 같습니다.
- BR-16: 계획의 필터 순서는 규칙의 배치 순서이고, 한 규칙 안에서는 정규화 문서의 opnum 순서입니다. 판정 필터를 모두 적은 뒤 기록 필터를 적는 것은 지금과 같습니다.
- BR-17: Windows가 opnum 조건을 받지 않으면 에이전트는 목록 규칙을 통째로 뺍니다. 만들지 않은 규칙 목록과 경고 L2에는 규칙마다 **한 번만** 적습니다. 상태 사유 R5도 규칙 수로 셉니다.
- BR-18: 로그 L1과 `filters` 머리줄의 판정·기록 수는 필터 수입니다. 그래서 목록 규칙이 있으면 규칙 수보다 큽니다. L1의 `규칙 <r>개`는 지금처럼 Windows 대상 규칙 수입니다.
- BR-19: `filters` 출력 형식은 그대로입니다. 필터마다 한 줄이고 한 줄에 `opnum=<값>`은 하나입니다. 가중치가 같은 줄끼리의 순서는 Windows가 돌려준 순서라서 정해져 있지 않습니다. 스크립트는 이 순서에 기대면 안 됩니다.

## 4. 경계 계약

### 4.1 계약 목록

| 계약 | 쓰는 쪽 | 읽는 쪽 | 변경 |
| --- | --- | --- | --- |
| 규칙 JSON `RpcRuleSet`의 `match.opnum` | 운영자·포털 | `purplex-rules/core/rpc_conditions.cpp` | 배열도 받음(BR-1~BR-6) |
| 정규화 `RpcRuleSet` 바이트 | `purplex-rules/core/canonical_writer.cpp` | `purplex-rpc.dll`(공유 메모리 `Global\PurplexRpcRules`, `document_reread.cpp`·`rpc_policy_compile.cpp`), 에이전트 Core `PlatformFilters/CanonicalRuleReader.cs` | opnum이 둘 이상일 때만 배열. 기존 문서 바이트 그대로 |
| Windows 내장 RPC 필터 | 에이전트(`ConditionMapper.cs`, `PlatformFilterPlanner.cs`) | Windows 필터 엔진, `filters` 명령 | 규칙 하나가 필터 여러 개가 될 수 있고, 가중치가 같은 필터가 생김 |

### 4.2 오류 문구 (글자 그대로)

| 상황 | 위치 | 문구 | 구분 |
| --- | --- | --- | --- |
| 정수·배열·`null`이 아님 | `rules[<i>].match.opnum` | `타입이 맞지 않습니다 (기대 정수 또는 배열, 실제 <타입>)` | 기대 타입만 바뀜 |
| 빈 배열 | `rules[<i>].match.opnum` | `빈 배열은 사용할 수 없습니다 (조건이 없으면 키를 빼세요)` | `sid`와 같은 문구 |
| Windows 대상 규칙에 257개 이상 | `rules[<i>].match.opnum` | `Windows 필터로 옮기는 규칙에는 opnum을 256개까지 쓸 수 있습니다 (<n>개)` | 새 문구 |
| 항목이 숫자가 아님 | `rules[<i>].match.opnum[<j>]` | `타입이 맞지 않습니다 (기대 정수, 실제 <타입>)` | 있는 문구 |
| 항목에 소수점이나 지수 | `rules[<i>].match.opnum[<j>]` | `정수가 아닙니다 (<토큰>)` | 있는 문구 |
| 항목이 0~65535 밖 | `rules[<i>].match.opnum[<j>]` | `0~65535 범위를 벗어났습니다 (<토큰>)` | 있는 문구 |

정수 하나로 적은 값의 `정수가 아닙니다`와 `0~65535 범위를 벗어났습니다`는 위치와 문구가 모두 그대로입니다.

### 4.3 예시 파일

새 파일은 `contracts/rules/extra/`에 두고 설치하지 않습니다. `purplex-rules-tests`와 `Purplex.Agent.Core.Tests`가 같은 파일을 읽습니다. 별칭이 없어 조회 목록이 비므로 `.lookups.txt`는 만들지 않습니다.

**`rpc-opnum-list.json`**

```json
{
  "apiVersion": "purplex/v1",
  "kind": "RpcRuleSet",
  "rules": [
    { "name": "복제 함수 차단", "action": "block",
      "match": { "uuid": "e3514235-4b06-11d1-ab04-00c04fc2dcd2", "opnum": [3, 4, 3] } },
    { "name": "서비스 제어 차단", "action": "block", "target": "both",
      "match": { "uuid": "367abb81-9844-35f1-ad32-98f038001003", "opnum": [19, 12, 24, 12], "protocol": "ncacn_np" } },
    { "name": "원격 레지스트리 차단", "action": "block", "target": "platform",
      "match": { "uuid": "338cd001-2244-31f1-aaaa-900038001003", "protocol": "ncacn_ip_tcp" } },
    { "name": "예약 작업 등록 차단", "action": "block", "audit": false, "target": "platform",
      "match": { "uuid": "86d35949-83c9-4044-b424-db363231fd0c", "opnum": [1, 1] } },
    { "name": "프린터 드라이버 추가 차단", "action": "block",
      "match": { "uuid": "12345678-1234-abcd-ef00-0123456789ab", "opnum": [89] } }
  ]
}
```

**`rpc-opnum-list.canonical.json`** (한 줄, `normalize-context.tsv`의 기본 시각)

```json
{"apiVersion":"purplex/v1","kind":"RpcRuleSet","metadata":{"version":null,"updatedAt":"2026-11-04T00:00:00Z"},"rules":[{"name":"복제 함수 차단","action":"block","audit":true,"match":{"uuid":"e3514235-4b06-11d1-ab04-00c04fc2dcd2","opnum":[3,4]}},{"name":"서비스 제어 차단","action":"block","audit":true,"target":"both","match":{"uuid":"367abb81-9844-35f1-ad32-98f038001003","opnum":[19,12,24],"protocol":"ncacn_np"}},{"name":"원격 레지스트리 차단","action":"block","audit":true,"target":"platform","match":{"uuid":"338cd001-2244-31f1-aaaa-900038001003","protocol":"ncacn_ip_tcp"}},{"name":"예약 작업 등록 차단","action":"block","audit":false,"target":"platform","match":{"uuid":"86d35949-83c9-4044-b424-db363231fd0c","opnum":1}},{"name":"프린터 드라이버 추가 차단","action":"block","audit":true,"match":{"uuid":"12345678-1234-abcd-ef00-0123456789ab","opnum":89}}]}
```

**`rpc-opnum-list.hash`**: 위 바이트(끝 줄바꿈 제외)의 FNV-1a 64 해시입니다. 16자리 소문자 16진수로 적고, 제품 코드가 아닌 방법으로 따로 계산합니다.

**필터 계획**: opnum을 받는 Windows에서 이 문서로 만든 계획입니다. Windows 대상 규칙이 셋이라 가중치는 3부터 1까지입니다. 판정 필터 5개 다음에 기록 필터 4개가 옵니다.

```text
block 3 uuid=367abb81-9844-35f1-ad32-98f038001003 opnum=19 protocol=ncacn_np | 서비스 제어 차단
block 3 uuid=367abb81-9844-35f1-ad32-98f038001003 opnum=12 protocol=ncacn_np | 서비스 제어 차단
block 3 uuid=367abb81-9844-35f1-ad32-98f038001003 opnum=24 protocol=ncacn_np | 서비스 제어 차단
block 2 uuid=338cd001-2244-31f1-aaaa-900038001003 protocol=ncacn_ip_tcp | 원격 레지스트리 차단
block 1 uuid=86d35949-83c9-4044-b424-db363231fd0c opnum=1 | 예약 작업 등록 차단
audit 3 uuid=367abb81-9844-35f1-ad32-98f038001003 opnum=19 protocol=ncacn_np | 서비스 제어 차단
audit 3 uuid=367abb81-9844-35f1-ad32-98f038001003 opnum=12 protocol=ncacn_np | 서비스 제어 차단
audit 3 uuid=367abb81-9844-35f1-ad32-98f038001003 opnum=24 protocol=ncacn_np | 서비스 제어 차단
audit 2 uuid=338cd001-2244-31f1-aaaa-900038001003 protocol=ncacn_ip_tcp | 원격 레지스트리 차단
```

적용하면 L1은 `Windows 내장 RPC 필터를 적용했습니다 (규칙 3개, 판정 필터 5개, 기록 필터 4개, 해시 <h>)`입니다. `filters` 머리줄은 `filters: provider=yes sublayer=yes decision=5 audit=4`입니다.

**`rpc-opnum-list-rejected.json`**

```json
{
  "apiVersion": "purplex/v1",
  "kind": "RpcRuleSet",
  "rules": [
    { "action": "block", "match": { "uuid": "367abb81-9844-35f1-ad32-98f038001003", "opnum": [] } },
    { "action": "block", "match": { "uuid": "367abb81-9844-35f1-ad32-98f038001003", "opnum": "3,4" } },
    { "action": "block", "match": { "uuid": "367abb81-9844-35f1-ad32-98f038001003", "opnum": [3, null, "4", 3.5, 70000, -1, [5]] } }
  ]
}
```

**`rpc-opnum-list-rejected.errors.txt`** (여덟 줄)

```text
rules[0].match.opnum: 빈 배열은 사용할 수 없습니다 (조건이 없으면 키를 빼세요)
rules[1].match.opnum: 타입이 맞지 않습니다 (기대 정수 또는 배열, 실제 문자열)
rules[2].match.opnum[1]: 타입이 맞지 않습니다 (기대 정수, 실제 null)
rules[2].match.opnum[2]: 타입이 맞지 않습니다 (기대 정수, 실제 문자열)
rules[2].match.opnum[3]: 정수가 아닙니다 (3.5)
rules[2].match.opnum[4]: 0~65535 범위를 벗어났습니다 (70000)
rules[2].match.opnum[5]: 0~65535 범위를 벗어났습니다 (-1)
rules[2].match.opnum[6]: 타입이 맞지 않습니다 (기대 정수, 실제 배열)
```

## 5. 비기능·안전

- **틀린 목록은 문서 전체를 거부함**: 두 층 모두 이전 규칙과 이전 필터를 유지합니다.
- **재부팅 전의 옛 DLL**: 업그레이드한 서버는 재부팅 전까지 RPC 프로세스에 옛 `purplex-rpc.dll`이 남습니다.
  - 옛 DLL은 `opnum` 배열이 있는 정규화 문서를 `rules[<i>].match.opnum: 타입이 맞지 않습니다 (기대 정수, 실제 배열)`로 거부하고 이전 규칙을 유지합니다. 에이전트 상태는 `warn`입니다.
  - 배열이 `platform` 규칙에만 있어도 같습니다. DLL은 문서 전체를 읽기 때문입니다.
  - Windows 필터는 새 에이전트가 바로 적용하므로, 그동안 두 층의 규칙이 다를 수 있습니다.
  - 그래서 "업그레이드 → 재부팅 → 목록 배포" 순서를 운영 문서에 적습니다.
- **이전 버전으로 되돌리기**: 옛 에이전트는 배열이 든 규칙 파일을 거부합니다. 되돌리기 전에 opnum마다 규칙을 나눈 문서로 바꿉니다.
- **포털이 할 일**(저장소 밖): `opnum`을 정수와 정수 배열 둘 다로 편집하고 보여 줍니다. 빈 배열과 쉼표로 이은 글자는 보내지 않습니다. Windows 대상 규칙은 256개를 넘지 않게 막습니다. 포털은 에이전트 버전을 알 수 없으므로, 운영자가 모든 서버를 업그레이드하고 재부팅한 뒤에 목록을 배포합니다.
- **필터 수**: 규칙 하나의 필터는 512개로 묶이지만 문서 전체의 필터 수에는 상한이 없습니다. RPC-005 5절의 "많아야 16,384개"는 더는 맞지 않습니다. 256개를 꽉 채운 규칙으로 1MB를 채우면 계산상 50만 개를 넘습니다(Q1).
- **적용 실패**: 필터가 많아도 한 트랜잭션(모두 반영하거나 하나도 반영하지 않는 묶음)입니다. 하나라도 실패하면 이전 필터가 그대로 남고 L7과 R3을 남깁니다(RPC-005 BR-15).

## 6. 수락 기준

- AC-1: `opnum`은 정수와 배열을 받고, 중복을 없앤 뒤 하나면 정수, 둘 이상이면 적힌 순서의 배열로 정규화됩니다 → S-01, S-08
- AC-2: 틀린 모양과 틀린 항목은 4.2절의 문구와 위치로 모두 보고됩니다 → S-02, S-09
- AC-3: Windows 대상 규칙은 256개까지 받고 257개는 거부하며, `dll` 규칙에는 이 상한이 없습니다 → S-03, S-16
- AC-4: 정규화 문서는 다시 정규화해도 그대로이고, 정규화되지 않은 배열은 재읽기가 거부합니다 → S-04, S-05
- AC-5: 기존 예시의 정규화 바이트와 해시가 그대로입니다 → S-06
- AC-6: DLL 판정은 목록 안은 하나만, 다른 조건과는 모두 맞아야 합니다 → S-07
- AC-7: 에이전트는 opnum마다 필터를 하나씩 만들고, 같은 규칙의 필터는 가중치·이름·설명이 같으며, 다른 규칙의 가중치는 목록 길이와 관계없습니다 → S-08, S-10
- AC-8: opnum을 받지 않는 Windows에서는 목록 규칙을 통째로 빼고 한 번만 알립니다 → S-11, S-12
- AC-9: 로그 L1은 규칙 수와 필터 수를 따로 적습니다 → S-12
- AC-10: 에이전트는 기대와 다른 `opnum` 모양을 위치와 함께 거부합니다 → S-13
- AC-11: 테스트 DC에서 두 층이 목록의 함수만 막고, 옛 DLL은 이전 규칙을 유지합니다 → S-14, S-15, S-16

## 7. 영향 경계와 담당

| 담당 | 고칠 파일(예상) | 테스트 |
| --- | --- | --- |
| native-engineer | `purplex-rules/core/`의 `rule_model.h`, `document_limits.h`(256), `rpc_conditions.cpp`, `canonical_writer.cpp`, `rpc_policy_compile.cpp` | `purplex-rules-tests`(S-01~S-09) |
| core-engineer | `Purplex.Agent.Core/PlatformFilters/`의 `CanonicalRuleReader.cs`(`CanonicalMatch` 포함), `ConditionMapper.cs`, `PlatformFilterPlanner.cs` | `Purplex.Agent.Core.Tests`(S-08~S-13) |
| adapter-engineer | 없음. `ConditionEncoder.cs`, `ConditionDecoder.cs`, `WindowsPlatformFilterEngine.cs`는 그대로 | — |
| test-engineer | 4.3절 예시 파일 다섯 개, `contracts/rules/README.md` 표 두 줄, 새 시험, 아래의 기존 시험 | 위와 같음 |
| 사람 | 테스트 DC 확인 | `docs/e2e-test-scenario.md`(S-14~S-16) |

바뀌지 않는 파일: `rpc_decide.cpp`, `document_reread.cpp`, `value_formats.cpp`, `purplex-rpc/`, `PlatformFilterListing.cs`, `PlatformFilterReporter.cs`. `canonical_writer.cpp`는 258줄, `rpc_conditions.cpp`는 218줄이라 300줄 제한에 주의합니다.

**기대값이 바뀌는 기존 시험**은 한 줄입니다. `purplex-rules/tests/structure_tests.cpp`의 RULE-001/S-07에서 `{"opnum":"3"}`의 기대 오류를 `(기대 정수, 실제 문자열)`에서 `(기대 정수 또는 배열, 실제 문자열)`로 고칩니다. RULE-001 `scenarios.md`의 S-07 표에서도 같은 행을 고칩니다.

기준 엔진과 견주는 무작위 시험(`random_rules.h`, `rule_json.h`, `reference_engine.h`)은 opnum을 하나만 만듭니다. 목록도 만들도록 넓힙니다.

## 8. 승인 지점

1. 스펙 승인(위임, 메인 세션). Q1을 결정하고 변경 이력에 남깁니다.
2. 경계 계약 변경: 규칙 JSON, 정규화 바이트, Windows 필터의 수와 가중치(4절). C#과 C++를 한 변경에서 고칩니다.
3. 기존 시험 기대값 변경 한 줄(7절).
4. 멈추는 관문: S-14~S-16은 사람이 테스트 DC에서 합니다. 커밋·push는 요청할 때만 합니다.

## 9. 확인 필요 질문

- **Q1. 문서 전체의 Windows 필터 수에도 상한을 둘까?** 결정 D6은 규칙마다의 수만 묶습니다. 권장: 이번에는 두지 않고 운영 문서에 필터 수가 늘어난다고 적습니다. 실제 규칙은 opnum이 몇 개뿐이고, 너무 많아 등록에 실패해도 이전 필터가 남습니다. 대안: 문서 전체의 필터 수 상한을 검증에 더합니다. 두 층이 어긋나는 일을 배포 때 막지만, 값을 정할 근거(실제 Windows에서 잰 시간)가 아직 없습니다.

## 10. 바뀌는 기존 스펙과 기준 문서

### 10.1 대체되는 기존 규칙

메인 세션이 승인 뒤 각 스펙의 변경 이력에 "RPC-008로 대체된 부분"을 남깁니다.

| 스펙 | 대체되는 규칙 | 새 내용 |
| --- | --- | --- |
| RULE-001 | `opnum`의 타입(정수), BR-42, 4.3절의 `opnum` 표기, S-07의 한 행 | BR-1~BR-9 |
| RULE-002 | BR-27(값이 같으면 맞음) | BR-10 |
| RPC-005 | BR-5(규칙 하나는 판정 필터 하나) | BR-13 |
| RPC-005 | BR-6(n은 판정 필터 수, 가중치가 빈틈없이 이어짐) | BR-14. n은 만든 규칙 수이고, 같은 가중치가 여러 번 나올 수 있음 |
| RPC-005 | BR-8·BR-10의 필터 수, 5절의 "많아야 16,384개" | BR-15, BR-17, 5절 |
| RPC-007 | 1절의 "`opnum`은 값 하나만" | BR-1 |

### 10.2 함께 고칠 기준 문서

- PRD:
  - 문서 앞의 변경 표, 결정 표의 새 번호 D-62
  - 5.3.4절: "`sid`는 값 하나 또는 목록" 문장, 표의 `opnum` 행, 빈 배열과 재부팅 안내
  - 5.3.5절: opnum마다 필터 하나, 256개 상한
  - 5.3.7절: "RPC 조건은 `sid`를 빼면 규칙당 값 하나"
  - FR-PORTAL-10: 포털이 할 일
  - A.5와 A.5.1: `opnum` 행, "`sid`를 뺀 조건은 모두 값 하나", 샘플 설명
  - A.6: `opnum`의 `[]`도 "조건 없음"이 아님
  - A.8: 3단계 검사 목록. "opnum을 문자열로" 행에 여러 값은 배열로 적는다는 안내
- `docs/dev/rule-format.md`: 타입 표, "조건 없음" 표기 표, 4.3절 `opnum` 행과 배열 설명, 중복을 없애는 목록, 오류 문구 표.
- `docs/dev/rule-semantics.md`: `opnum` 행.
- `docs/operations.md`: "판정 필터" 정의(규칙 하나마다 하나), `opnum` 목록과 256개, opnum을 받지 않는 Windows, `filters` 출력의 같은 가중치, 업그레이드 뒤 재부팅 순서.
- `docs/glossary.md`: "판정 필터" 행(규칙 하나마다 하나씩).
- `docs/collector-portal-updates.html`: 포털 규칙 형식 절(`opnum` 목록, 빈 배열 금지, 256개).
- `contracts/rules/README.md`(예시 두 묶음), `docs/e2e-test-scenario.md`(S-14~S-16), `docs/specs/README.md`(표 한 줄).
- RPC-005 `spec.md`의 변경 이력: "RPC-008로 대체된 부분이 있습니다: 목록 규칙은 opnum마다 필터 하나, 같은 규칙의 필터는 가중치가 같음, n은 만든 규칙 수".

## 변경 이력

| 날짜 | 변경 | 사유 |
| --- | --- | --- |
| 2026-12-28 | 초안 작성(draft). 결정 D1~D8을 옮기고 Q1을 권장안과 함께 적음 | 사용자 요청, `artifacts/00-input.md` |
| 2026-12-28 | 승인(approved, 사용자 위임). Q1은 권장안으로 결정: 문서 전체의 필터 수 상한은 두지 않고 운영 문서에 적음 | 실제 규칙은 opnum이 몇 개뿐이고, 등록에 실패해도 이전 필터가 남음. 값을 정할 측정 근거가 아직 없음 |
| 2026-12-28 | S-12의 경고 로그 기대값을 고침: 상태 사유가 켜질 때 남는 `상태 사유: <사유>` 줄을 더해 두 줄 | 원래 있던 동작(LDAP-002 BR-99)을 시나리오가 빠뜨렸음. 제품 동작은 바뀌지 않음 |
| 2026-12-28 | 구현 완료(implemented). 한 규칙의 필터들이 `sid` 글자를 함께 쓰게 해 메모리를 줄임. S-14~S-16은 테스트 DC에서 확인해야 함 | 게이트 통과, code-reviewer Blocker 0·Major 0·Minor 4(모두 고침) |
