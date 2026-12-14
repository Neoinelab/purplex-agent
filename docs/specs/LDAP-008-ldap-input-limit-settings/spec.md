# LDAP-008 LDAP 입력 상한을 규칙 문서 설정으로 지정하기

상태: approved

**쉽게 말하면**: LDAP DLL은 요청 하나에서 읽는 양에 상한을 두고, 상한을 넘은 요청은 판정 없이 막습니다(LDAP-004). 지금 이 상한 여섯 개는 DLL 코드에 박혀 있어 서버마다 바꿀 수 없습니다. 이 스펙은 LDAP 규칙 문서(`LdapRuleSet`)에 `settings.inputLimits`를 더해, 포털이 규칙을 배포할 때 상한도 함께 정해 보낼 수 있게 합니다. 값을 적지 않은 기존 문서는 지금 기본값 그대로 동작하고, 정규화 바이트와 해시도 바뀌지 않습니다.

- 배경: 사용자 요청 "FR-LDAP-16 설정은 포털에서 지정하여 agent로 전달하고, rule config에 추가되어야 한다", "LDAP 전용으로 진행하고 설정파일에 해당 값을 넣어줘"(입력 요약 `artifacts/00-input.md`, 2026-12-14). LDAP 전용이고 RPC에는 같은 설정을 만들지 않습니다(D-43, RPC-003 BR-68).
- 관련 기준 문서: PRD FR-LDAP-16, D-42, FR-RULE-11, 5.3절 "LDAP 전용 키" 표, 부록 A.2(`settings` 행)·A.4·A.10(후킹 설정 문서), 부록 B.1.1. 스펙 LDAP-004 BR-1~BR-7(입력 상한과 상한 초과), LDAP-003 BR-10·BR-16·BR-25(정책 교체와 보관), RULE-001 3.4절·3.8절·4.3절·4.4절(문서 키, 정규화, 오류 문구), INS-002 BR-31·BR-46(설치 때 만드는 규칙 파일과 예시 규칙). `docs/dev/rule-format.md`, `docs/dev/rules-abi.md`.

## 1. 목표 / 범위 밖

### 목표

1. `LdapRuleSet` 문서에 선택 객체 `settings.inputLimits`를 더합니다. 키 여섯 개가 LDAP-004 BR-1 표의 상한 여섯 개에 하나씩 대응합니다.
2. 규칙 해석 DLL(`purplex-rules.dll`)이 값을 검증합니다. 항목마다 코드에 고정한 최소·최대가 있고, 벗어나면 문서 전체를 거부합니다.
3. 값을 적지 않은 문서와 기본값만 적은 문서는 지금과 정규화 바이트·해시가 같습니다.
4. LDAP DLL이 규칙과 함께 받은 상한으로 요청을 읽습니다. 새 상한은 새 규칙과 한 번에 통째로 바뀝니다.
5. 설치 때 만드는 `ldap-rules.json`과 설치 예시 LDAP 규칙 `b1-1.json`에 기본값을 적어, 운영자가 파일만 보고 상한이 무엇인지 알 수 있게 합니다.

### 범위 밖

| 항목 | 이유 |
| --- | --- |
| RPC DLL의 입력 상한 설정 | 사용자 결정(LDAP 전용). RPC는 상한을 넘으면 막지 않고 모름으로 판정하는 다른 방향입니다(RPC-003 BR-68) |
| 상한 초과의 안전 방향 | 지금처럼 fail-closed(판정 없이 막음)이고 끌 수 없습니다(LDAP-004 BR-2). 이 스펙은 상한 값만 바꾸게 합니다 |
| 확장 작업·비교 값 크기를 이벤트에 실을 때 자르는 1,048,576 | 상한 초과가 아니라 이벤트 표기 규칙입니다(LDAP-004 BR-4). 설정하지 않습니다 |
| 판정 이벤트의 속성 1,024개 상한 | 이벤트 줄 규칙입니다(LDAP-003 BR-17). 설정하지 않습니다 |
| 포털 화면 | 저장소 밖입니다. 포털은 기존 규칙 배포 경로로 문서를 보내고 새 메시지는 없습니다 |
| `appsettings*.json`의 설정 키 | 두 번째 원본을 만들지 않습니다(입력 요약). 상한의 원본은 LDAP 규칙 문서 하나입니다 |
| 이벤트 줄에 "설정된 상한 값"을 싣기 | 이벤트 파이프 계약을 바꾸지 않습니다(Q7). `InputLimit` 값은 지금 그대로입니다 |
| 상태 파일·`status` 명령·포털 조회에 상한 값을 보이기 | 규칙 파일 자체가 원본이라 따로 보여 주지 않습니다 |

## 2. 용어

LDAP-004 2절의 **입력 상한**, **상한 초과**와 RULE-001의 **정규화 문서**(표기를 하나로 맞춘 규칙 문서 바이트), **해시**(정규화 바이트의 FNV-1a 64비트 값)를 같은 뜻으로 씁니다. 이 스펙에서 새로 쓰는 말은 아래와 같습니다.

- **상한 설정**: 규칙 문서의 `settings.inputLimits` 객체입니다. 키 여섯 개를 모두 적을 필요는 없습니다.
- **기본값**: 키를 적지 않았을 때 쓰는 값입니다. LDAP-004 BR-1 표의 지금 값과 같습니다.
- **허용 범위**: 키마다 코드에 고정한 최소·최대입니다. 이 범위 밖의 값은 문서를 거부합니다.
- **유효 상한**: DLL이 요청을 읽을 때 실제로 쓰는 값입니다. 문서에 적은 값이 있으면 그 값, 없으면 기본값입니다.
- **옛 DLL**: 이 스펙 이전에 빌드되어 LSASS에 이미 로드된 `purplex-ldap.dll`·`purplex-rules.dll`입니다. LSASS 안의 DLL은 재부팅해야 바뀌므로, 업그레이드한 서버는 재부팅 전까지 옛 DLL로 돕니다(INS-003 BR-30).

## 3. 동작 규칙

### 3.1 키와 값

- BR-1: `LdapRuleSet`의 `settings`는 `debug`에 더해 선택 키 `inputLimits`를 받습니다. `inputLimits`는 객체이고, 아래 여섯 키를 받습니다. 각 값은 JSON 정수입니다.

  | 키 | 기본값 | 허용 범위(최소~최대) | 대응하는 상한(LDAP-004 BR-1) | 넘었을 때 `InputLimit` |
  | --- | --- | --- | --- | --- |
  | `maxFieldBytes` | 1048576 | 65536~4194304 | 문자열 하나의 길이(바이트) | `string_bytes` |
  | `maxFilterDepth` | 32 | 8~32 | 검색 조건의 중첩 깊이(단) | `filter_depth` |
  | `maxFilterItems` | 65536 | 512~262144 | 검색 조건의 항목 수(개) | `filter_items` |
  | `maxFilterBytes` | 1048576 | 65536~4194304 | 검색 조건을 글자로 만든 길이(바이트) | `filter_bytes` |
  | `maxAttributeCount` | 65536 | 1024~262144 | 속성 목록의 개수(개) | `attribute_count` |
  | `maxAttributeBytes` | 4194304 | 65536~16777216 | 속성 이름 길이의 합(바이트) | `attribute_bytes` |

  - 기본값은 모두 허용 범위 안에 있습니다. 0과 "상한 없음"은 어느 키에서도 받지 않습니다(최소가 모두 0보다 큽니다).
  - 허용 범위를 정한 근거는 5.1절입니다.
- BR-2: 키 사이의 크기 관계는 따지지 않습니다. 예를 들어 `maxFieldBytes`가 `maxFilterBytes`보다 커도 받습니다. 이때 검색 조건 안의 긴 값은 `filter_bytes`로 먼저 걸립니다. 지금도 두 상한은 따로 검사합니다(LDAP-004 BR-1).
- BR-3: 키를 적지 않으면 그 항목은 기본값입니다. 일부 키만 적어도 됩니다.
  - 예: `"inputLimits":{"maxFilterDepth":16}`이면 깊이 상한은 16이고 나머지 다섯은 기본값입니다.
- BR-4: `inputLimits` 자체를 적지 않은 문서, `"inputLimits":null`, `"inputLimits":{}`은 모두 여섯 항목이 기본값인 문서와 같습니다. `null`을 "키를 안 쓴 것"으로 보는 것은 다른 선택 객체(`metadata`, `settings`, `match`, `except`)와 같습니다(RULE-001 BR-20).
- BR-5: `inputLimits` 안 여섯 키의 `null`은 받지 않고 BR-8의 타입 오류입니다. `settings.debug`의 `null`이 타입 오류인 것과 같습니다(RULE-001 BR-20, Q3).

### 3.2 검증과 오류 문구

오류는 RULE-001 4.4.2절의 3단계 형식 `<경로>: <이유>`이고, 경로는 `settings.inputLimits.<키>`입니다. 오류가 하나라도 있으면 문서 전체를 거부하고 정규화 바이트·해시가 없습니다(RULE-001 BR-49). 오류는 지금처럼 모두 모아 문서 순서대로 돌려줍니다.

- BR-6: 값이 정수 토큰이 아니면(소수점이나 지수가 있으면) `settings.inputLimits.<키>: 정수가 아닙니다 (<토큰>)` 오류입니다. 토큰은 문서에 쓴 글자 그대로입니다. `opnum`과 같은 규칙입니다(RULE-001 BR-42).
  - 예: `"maxFilterBytes":1048576.0` → `settings.inputLimits.maxFilterBytes: 정수가 아닙니다 (1048576.0)`
  - 예: `"maxFilterDepth":3.2e1` → `settings.inputLimits.maxFilterDepth: 정수가 아닙니다 (3.2e1)`
- BR-7: 정수가 허용 범위 밖이면 `settings.inputLimits.<키>: <최소>~<최대> 범위를 벗어났습니다 (<토큰>)` 오류입니다. 최소·최대는 쉼표 없는 십진수입니다. 음수, `-0`, 64비트에 안 들어가는 큰 수(예: `99999999999999999999`)도 이 오류입니다.
  - 예: `"maxFilterDepth":33` → `settings.inputLimits.maxFilterDepth: 8~32 범위를 벗어났습니다 (33)`
  - 예: `"maxFieldBytes":65535` → `settings.inputLimits.maxFieldBytes: 65536~4194304 범위를 벗어났습니다 (65535)`
  - 예: `"maxAttributeCount":-1` → `settings.inputLimits.maxAttributeCount: 1024~262144 범위를 벗어났습니다 (-1)`
  - 예: `"maxFilterItems":0` → `settings.inputLimits.maxFilterItems: 512~262144 범위를 벗어났습니다 (0)`
- BR-8: 값이 숫자가 아니면 기존 타입 오류 `settings.inputLimits.<키>: 타입이 맞지 않습니다 (기대 정수, 실제 <타입>)`입니다. `inputLimits`가 객체도 `null`도 아니면 `settings.inputLimits: 타입이 맞지 않습니다 (기대 객체, 실제 <타입>)`입니다(RULE-001 BR-19).
  - 예: `"maxFilterItems":"512"` → `settings.inputLimits.maxFilterItems: 타입이 맞지 않습니다 (기대 정수, 실제 문자열)`
  - 예: `"inputLimits":[]` → `settings.inputLimits: 타입이 맞지 않습니다 (기대 객체, 실제 배열)`
- BR-9: `inputLimits` 안에 여섯 키 밖의 키가 있으면 `settings.inputLimits.<키>: 알 수 없는 키입니다` 오류입니다. 키는 대소문자를 구분합니다(`MaxFilterDepth`는 모르는 키). 같은 키가 두 번 있으면 `같은 객체 안에 키가 두 번 있습니다` 오류입니다(RULE-001 BR-17·BR-18).
- BR-10: `RpcRuleSet`과 `RpcPlatformFilterSet`의 `settings`에 `inputLimits`를 쓰면 `settings.inputLimits: <kind>에서는 사용할 수 없는 키입니다` 오류입니다. 그 값은 더 검사하지 않습니다. `settings.debug`와 같은 규칙입니다(RULE-001 BR-17).
  - 예: `RpcRuleSet`에 `"settings":{"inputLimits":{"maxFilterDepth":99}}` → 오류는 `settings.inputLimits: RpcRuleSet에서는 사용할 수 없는 키입니다` 한 줄뿐입니다.

### 3.3 정규화 문서와 해시

- BR-11: 정규화 문서의 `settings`에는 `debug` 다음에 `inputLimits`를 적습니다. `inputLimits`에는 **기본값과 다른 항목만** 적습니다. 기본값과 다른 항목이 하나도 없으면 `inputLimits` 키 자체를 적지 않습니다(Q1).
  - 그래서 `inputLimits`를 적지 않은 기존 문서와 기본값만 적은 문서는 정규화 바이트와 해시가 지금과 같습니다. 기존 fixture(`contracts/rules/`, `contracts/hook-config/`)의 정규화 바이트·해시는 하나도 바뀌지 않습니다.
  - 뜻이 같은 문서는 바이트도 같다는 RULE-001 BR-57이 그대로 지켜집니다. 예를 들어 키를 안 쓴 문서와 기본값 여섯 개를 모두 쓴 문서는 같은 바이트입니다.
- BR-12: `inputLimits` 안의 키 순서는 BR-1 표의 순서(`maxFieldBytes`, `maxFilterDepth`, `maxFilterItems`, `maxFilterBytes`, `maxAttributeCount`, `maxAttributeBytes`)입니다. 입력의 키 순서와 상관없습니다. 값은 앞자리 0이 없는 십진수로 적습니다.
  - 예: 입력 `"settings":{"inputLimits":{"maxAttributeBytes":8388608,"maxFilterDepth":16,"maxFilterItems":65536}}` → 정규화 `"settings":{"debug":false,"inputLimits":{"maxFilterDepth":16,"maxAttributeBytes":8388608}}`. `maxFilterItems`는 기본값이라 빠집니다.
- BR-13: 정규화 문서를 다시 정규화해도 바이트가 그대로입니다(RULE-001 BR-58). 그래서 DLL의 재읽기(RULE-001 BR-61)가 `inputLimits`가 있는 정규화 문서를 받습니다.
- BR-14: 해시는 지금처럼 정규화 바이트 전체의 FNV-1a 64비트입니다. 상한만 바꾼 배포도 정규화 바이트가 달라지므로 해시가 달라지고, DLL의 `config_updated` 해시로 적용을 확인할 수 있습니다.

### 3.4 규칙 해석 DLL이 정책에서 상한을 알려 주기

- BR-15: `purplex-rules.dll`은 컴파일한 LDAP 정책에서 유효 상한 여섯 개를 읽는 C 함수 하나를 더 내보냅니다(4.1절). 기존 함수의 시그니처와 뜻은 바뀌지 않고, ABI 버전은 1 그대로입니다(`docs/dev/rules-abi.md`의 "함수만 추가" 규칙).
- BR-16: 이 함수는 LDAP 정책이면 상태 0을 돌려주고 여섯 값을 채웁니다. 문서에 적지 않은 항목은 기본값으로 채웁니다. 정책이나 출력 자리가 NULL이거나 LDAP이 아닌 정책이면 상태 -1(`PURPLEX_RULES_INVALID_ARGUMENT`)을 돌려주고 출력 자리를 건드리지 않습니다. C++ 예외가 함수 밖으로 나가지 않습니다(RULE-001 BR-67).
- BR-17: 허용 범위 검증은 `purplex-rules/core` 한 곳에서만 합니다. LDAP DLL은 이 함수가 준 값을 다시 검사하지 않고 씁니다. 재읽기를 통과한 문서의 값은 이미 허용 범위 안이기 때문입니다.
- BR-18: 에이전트(C#)는 이 함수를 부르지 않습니다. 에이전트는 상한 값을 해석하지 않고, 지금처럼 검증·정규화 결과를 공유 메모리에 전달만 합니다. P/Invoke 선언을 더하지 않습니다.

### 3.5 LDAP DLL이 상한을 적용하기

- BR-19: LDAP DLL은 후킹 설정 문서(`LdapHookConfig`)의 `ruleSet`을 정책으로 컴파일할 때 BR-15의 함수로 유효 상한을 읽어, 그 정책과 한 묶음으로 둡니다. `settings.debug`를 정책과 함께 두는 지금 방식과 같습니다.
- BR-20: 상한은 정책과 함께 한 번에 통째로 바뀝니다(LDAP-003 BR-10). 새 문서를 적용하기 전에 들어온 요청은 이전 정책의 상한을, 적용한 뒤에 들어온 요청은 새 정책의 상한을 씁니다. 상한만 먼저 바뀌거나 규칙만 먼저 바뀌는 순간은 없습니다.
- BR-21: 요청 하나는 처음부터 끝까지 정책 하나만 씁니다. DLL은 요청을 읽기 시작할 때 그 순간의 정책을 잡고, 그 정책의 상한으로 요청을 읽고, 그 정책으로 판정하고, 상한 초과 이벤트와 판정 이벤트의 `RulesetHash`에 그 정책의 해시를 적습니다. 처리 중에 정책이 바뀌어도 이 요청은 잡은 정책으로 끝납니다. 이전 정책은 LDAP-003 BR-25대로 요청이 끝날 때까지 보관됩니다.
  - 예: 깊이 상한 8인 정책 P1(해시 h1)으로 읽기 시작한 깊이 9 검색은, 읽는 사이 깊이 상한 32인 P2가 적용돼도 `filter_depth`로 막히고 이벤트의 `RulesetHash`는 h1입니다.
- BR-22: DLL이 문서를 거부하면(`config_rejected`) 이전 정책과 이전 상한을 그대로 씁니다. 거부된 문서의 상한은 어떤 요청에도 쓰이지 않습니다.
- BR-23: 상한을 비교하는 방법, 상한을 넘었을 때 막는 방법, 상한 초과 이벤트의 모양은 LDAP-004 BR-1~BR-7 그대로입니다. 표의 고정값 자리에 유효 상한이 들어갈 뿐입니다. "넘으면"은 값이 유효 상한보다 큰 경우이고, 같으면 넘지 않은 것입니다.
  - 예: `maxFilterDepth` 8이면 깊이 8인 검색은 판정하고, 깊이 9는 `filter_depth`로 막습니다.
  - 예: `maxFieldBytes` 4194304이면 DN이 1,048,577바이트인 요청도 판정합니다(지금 기본값으로는 `string_bytes`).
- BR-24: LDAP DLL은 첫 규칙 문서를 적용한 뒤에만 후킹하므로(LDAP-003 2026-12-10 변경), 정책 없이 고정값으로 요청을 읽는 때는 없습니다. 정책이 없으면 지금처럼 원래 함수를 그대로 부릅니다.

### 3.6 옛 DLL·옛 에이전트와 함께 쓸 때

- BR-25: 옛 `purplex-rules.dll`은 `settings.inputLimits`를 모르는 키로 거부합니다(지금 코드의 `settings` 키 목록은 `debug` 하나). 그래서 새 에이전트가 기본값과 다른 상한이 든 문서를 옛 LDAP DLL에 보내면, 옛 DLL은 `config_rejected`(사유 `settings.inputLimits: 알 수 없는 키입니다`)를 보내고 이전 규칙으로 계속 보호합니다.
  - 에이전트는 지금의 거부 처리(PORTAL-002, PORTAL-004, D-56: 규칙 갱신 실패는 상태 `warn`)를 그대로 따릅니다. 이 스펙은 에이전트에 옛 DLL용 예외 처리를 더하지 않습니다(Q4).
  - 기본값만 적은 문서는 BR-11에 따라 정규화 문서에 `inputLimits`가 없으므로 옛 DLL도 받습니다. 그래서 업그레이드 뒤 재부팅 전에도, 상한을 바꾸지 않는 배포는 지금처럼 적용됩니다.
  - 재부팅하면 새 DLL이 로드되어 같은 문서를 받습니다. 운영 문서에 "업그레이드 뒤 상한을 기본값과 다르게 바꾸려면 먼저 재부팅" 안내를 둡니다(10절).
- BR-26: 옛 에이전트(이 스펙 이전 버전)는 포털이 보낸 `inputLimits` 문서를 검증 단계에서 같은 오류로 거부하고, 포털에 검증 실패로 답합니다. 규칙 파일과 DLL은 바뀌지 않습니다. 이것은 지금의 검증 실패 처리와 같습니다.

### 3.7 설치 때 만드는 규칙 파일과 예시 규칙

- BR-27: `purplex-agent setup`이 `ldap-rules.json`이 없을 때 만드는 내용(INS-002 BR-31)은 `settings.debug`와 기본값 여섯 개를 모두 적은 빈 LDAP 규칙 문서입니다. 바이트는 새 fixture `contracts/rules/ldap-install-default.json`과 같습니다(4.3절). `rpc-rules.json`의 내용은 지금 그대로 `contracts/rules/rpc-empty.json`입니다.
  - 이 문서의 정규화 바이트와 해시는 `contracts/rules/ldap-empty.canonical.json`·`ldap-empty.hash`와 같습니다(BR-11). 그래서 새로 설치한 서버의 첫 `config_updated` 해시는 지금과 같습니다.
  - `setup`은 지금처럼 파일이 **없을 때만** 만듭니다(INS-002 BR-31). 업그레이드해도 운영자의 기존 `ldap-rules.json`에 상한을 덧붙이지 않습니다. 기존 파일은 기본값으로 동작합니다.
- BR-28: 설치 예시 LDAP 규칙 중 `settings`를 이미 적은 `b1-1.json`(PRD 부록 B.1.1)에 기본값 여섯 개를 적은 `inputLimits`를 더합니다(Q6). 나머지 LDAP 예시 `b1-2.json`~`b1-9.json`은 그대로입니다.
  - `b1-1.canonical.json`, `b1-1.hash`, `b1-1.summary.txt`, `b1-1.lookups.txt`, `b1-1.warnings.txt`와 `contracts/hook-config/b1-1.hook-config.*`는 바뀌지 않습니다(BR-11).
  - PRD 부록 B.1.1의 예시 글도 같은 내용으로 고칩니다. RULE-001 4.5절이 이 fixture를 PRD 예시로 만들기 때문입니다.
- BR-29: `contracts/rules/ldap-empty.json`은 바꾸지 않습니다. 여러 테스트와 결함 주입 사례(`tools/fault-injection.ps1`의 `contract`)가 이 파일을 입력 예시로 쓰기 때문입니다(Q5).

## 4. 경계 계약

| 계약 | 쓰는 쪽 | 읽는 쪽 | 변경 |
| --- | --- | --- | --- |
| 규칙 JSON 문서 `LdapRuleSet`의 `settings.inputLimits` | 포털·운영자(저장소 밖), `purplex-agent setup`의 설치 파일(`purplex-agent/src/Purplex.Agent.Core/InstallSetup/EmptyRuleDocuments.cs`), 예시 `contracts/rules/appendix-b/b1-1.json` | `purplex-rules/core`의 문서 읽기(`rule_reader.cpp`, `read_scope.*`, 키 목록) → 에이전트(P/Invoke 검증·정규화)와 두 후킹 DLL(재읽기) | 선택 키 추가(3.1·3.2절) |
| 정규화 JSON 바이트 | `purplex-rules/core`의 정규화(`canonical_writer.cpp`) | 에이전트(공유 메모리에 그대로 씀), LDAP DLL(재읽기·컴파일) | `settings.inputLimits`를 기본값과 다른 항목만 적음(3.3절). 기존 바이트는 그대로 |
| 오류 문구 | `purplex-rules/core` | 에이전트 로그, `validate` 명령, 포털 `validation_errors` | 새 문구 `<최소>~<최대> 범위를 벗어났습니다 (<토큰>)`의 범위 값 6가지(3.2절). 나머지는 기존 문구 |
| `purplex-rules.dll` C ABI | `purplex-rules/core/purplex_rules.h`와 내보내기 구현 | `purplex-ldap/core/policy_document.*`(LDAP DLL). 에이전트 C#은 부르지 않음 | 구조체 하나·함수 하나 추가(4.1절). ABI 버전 1 유지 |
| LDAP 규칙 공유 메모리, 후킹 설정 문서(`LdapHookConfig`) 형식 | 에이전트 | LDAP DLL | 형식 바뀌지 않음. `ruleSet` 안의 정규화 문서에 `inputLimits`가 들어갈 수 있음 |
| LDAP 이벤트 파이프 NDJSON, `config_updated`·`config_rejected` | LDAP DLL | 에이전트 | 바뀌지 않음(`InputLimit` 값 6가지 그대로) |
| 설정 키(`appsettings*.json`) | — | — | 바뀌지 않음 |
| `contracts/rules/`, `contracts/hook-config/` | test-engineer(4.3절) | `purplex-rules-tests`, `purplex-ldap-tests`, `Purplex.Agent.Core.Tests` | 새 fixture 추가, `b1-1.json` 입력만 변경 |

### 4.1 C ABI 추가분 — 승인 지점

```c
/* x64 에서 24바이트입니다. 키 순서는 settings.inputLimits 의 정규화 순서와 같습니다(LDAP-008 BR-12). */
typedef struct PurplexRulesLdapInputLimits {
    uint32_t max_field_bytes;     /* 0   maxFieldBytes. */
    uint32_t max_filter_depth;    /* 4   maxFilterDepth. */
    uint32_t max_filter_items;    /* 8   maxFilterItems. */
    uint32_t max_filter_bytes;    /* 12  maxFilterBytes. */
    uint32_t max_attribute_count; /* 16  maxAttributeCount. */
    uint32_t max_attribute_bytes; /* 20  maxAttributeBytes. */
} PurplexRulesLdapInputLimits;

/* LDAP 정책이면 0 과 유효 상한(적지 않은 항목은 기본값)을 줍니다.
   policy·out 이 NULL 이거나 LDAP 정책이 아니면 -1 이고 *out 을 바꾸지 않습니다. */
PURPLEX_RULES_API int32_t PURPLEX_RULES_CALL purplex_rules_policy_ldap_input_limits(
        const PurplexRulesPolicy* policy, PurplexRulesLdapInputLimits* out
);
```

- 모든 최대값(16,777,216 이하)이 `uint32_t`에 들어갑니다.
- 함수 이름과 구조체 이름은 경계 계약입니다. 내부 구현의 이름은 구현자가 정합니다.

### 4.2 정규화 문서 예시

기본 시각은 `1793750400`(= `2026-11-04T00:00:00Z`)이고 SID 표는 `contracts/rules/normalize-context.tsv`입니다.

`contracts/rules/extra/ldap-input-limits.json`의 정규화 결과:

```json
{"apiVersion":"purplex/v1","kind":"LdapRuleSet","metadata":{"version":null,"updatedAt":"2026-11-04T00:00:00Z"},"settings":{"debug":false,"inputLimits":{"maxFilterDepth":16,"maxAttributeBytes":8388608}},"rules":[]}
```

`contracts/rules/ldap-install-default.json`의 정규화 결과는 `ldap-empty.canonical.json`과 같은 149바이트입니다:

```json
{"apiVersion":"purplex/v1","kind":"LdapRuleSet","metadata":{"version":null,"updatedAt":"2026-11-04T00:00:00Z"},"settings":{"debug":false},"rules":[]}
```

### 4.3 fixture

파일 규칙은 `contracts/README.md`와 같습니다(UTF-8 BOM 없음, LF, 마지막 줄바꿈 하나). 해시 파일은 정규화 바이트로 독립 계산(예: PowerShell)한 16자리 소문자 16진수입니다. 제품 코드로 기대값을 만들지 않습니다.

| 파일 | 내용 | 쓰는 쪽 테스트 | 읽는 쪽 테스트 |
| --- | --- | --- | --- |
| `rules/ldap-install-default.json`(새 파일) | 설치 때 만드는 `ldap-rules.json` 바이트(아래). 기대 정규화·해시는 `ldap-empty.canonical.json`·`ldap-empty.hash`를 그대로 씀 | `Purplex.Agent.Core.Tests`(`setup`이 만드는 바이트) | `purplex-rules-tests`(ABI), `Purplex.Agent.Core.Tests`(래퍼) |
| `rules/extra/ldap-input-limits.json`, `.canonical.json`, `.hash`(새 파일) | 일부 키만, 순서를 섞고 기본값 하나를 섞은 문서(아래)와 그 정규화 바이트(4.2절)·해시 | — | `purplex-rules-tests`, `Purplex.Agent.Core.Tests` |
| `rules/extra/ldap-input-limits-rejected.json`, `.errors.txt`(새 파일) | 범위 밖·타입·정수 아님·모르는 키가 섞인 문서와 기대 오류 6줄(아래) | — | 같음 |
| `rules/extra/rpc-input-limits.json`, `.errors.txt`(새 파일) | `{"apiVersion":"purplex/v1","kind":"RpcRuleSet","settings":{"inputLimits":{"maxFilterDepth":99}},"rules":[]}` → `settings.inputLimits: RpcRuleSet에서는 사용할 수 없는 키입니다` | — | 같음 |
| `rules/extra/platform-input-limits.json`, `.errors.txt`(새 파일) | 위와 같고 `kind`가 `RpcPlatformFilterSet` → `settings.inputLimits: RpcPlatformFilterSet에서는 사용할 수 없는 키입니다` | — | 같음 |
| `rules/appendix-b/b1-1.json`(입력만 변경) | `"settings"`에 기본값 여섯 개를 적은 `inputLimits`를 더함. 같은 폴더의 기대값 파일은 그대로 | — | `purplex-rules-tests`, `Purplex.Agent.Core.Tests`(RULE-001/S-44) |
| `hook-config/ldap-input-limits.hook-config.json`, `.hash`(새 파일) | `offsets.tsv`·`log-path.txt`와 `rules/extra/ldap-input-limits.canonical.json`으로 만든 후킹 설정 문서와 그 해시 | `purplex-rules-tests`(ABI로 만들기), `Purplex.Agent.Core.Tests`(P/Invoke로 만들기) | `purplex-rules-tests`(해석), `purplex-ldap-tests`(정책 문서로 읽어 상한 확인) |

`rules/ldap-install-default.json`(그리고 `setup`이 만드는 `ldap-rules.json`)의 바이트는 아래 줄들에 마지막 줄바꿈 하나입니다. 들여쓰기는 공백 2칸입니다.

```json
{
  "apiVersion": "purplex/v1",
  "kind": "LdapRuleSet",
  "settings": {
    "debug": false,
    "inputLimits": {
      "maxFieldBytes": 1048576,
      "maxFilterDepth": 32,
      "maxFilterItems": 65536,
      "maxFilterBytes": 1048576,
      "maxAttributeCount": 65536,
      "maxAttributeBytes": 4194304
    }
  },
  "rules": []
}
```

`rules/extra/ldap-input-limits.json`:

```json
{
  "apiVersion": "purplex/v1",
  "kind": "LdapRuleSet",
  "settings": {
    "inputLimits": {
      "maxAttributeBytes": 8388608,
      "maxFilterDepth": 16,
      "maxFilterItems": 65536
    }
  },
  "rules": []
}
```

`rules/extra/ldap-input-limits-rejected.json`과 기대 오류(`.errors.txt`, 이 순서):

```json
{"apiVersion":"purplex/v1","kind":"LdapRuleSet","settings":{"inputLimits":{"maxFieldBytes":65535,"maxFilterDepth":33,"maxFilterItems":"512","maxFilterBytes":1048576.0,"maxAttributeCount":-1,"maxSpeed":1}},"rules":[]}
```

```text
settings.inputLimits.maxFieldBytes: 65536~4194304 범위를 벗어났습니다 (65535)
settings.inputLimits.maxFilterDepth: 8~32 범위를 벗어났습니다 (33)
settings.inputLimits.maxFilterItems: 타입이 맞지 않습니다 (기대 정수, 실제 문자열)
settings.inputLimits.maxFilterBytes: 정수가 아닙니다 (1048576.0)
settings.inputLimits.maxAttributeCount: 1024~262144 범위를 벗어났습니다 (-1)
settings.inputLimits.maxSpeed: 알 수 없는 키입니다
```

`b1-1.json`의 `settings` 줄은 아래처럼 바뀝니다(나머지 줄은 그대로).

```json
  "settings": {
    "debug": false,
    "inputLimits": {
      "maxFieldBytes": 1048576,
      "maxFilterDepth": 32,
      "maxFilterItems": 65536,
      "maxFilterBytes": 1048576,
      "maxAttributeCount": 65536,
      "maxAttributeBytes": 4194304
    }
  },
```

해시 fixture 영향 요약:

| 묶음 | 영향 |
| --- | --- |
| `rules/ldap-empty.*`, `rules/rpc-empty.*` | 없음 |
| `rules/appendix-b/*.canonical.json`·`*.hash`(b1-1 포함) | 없음. `b1-1.json` 입력만 바뀜 |
| `rules/extra/` 기존 파일 | 없음 |
| `hook-config/` 기존 파일(`b1-1.hook-config.*`, `ldap-empty.hook-config.*`, `reject-*`) | 없음 |
| `shared-rule-memory/`, `ldap-event/` | 없음 |
| 새 해시 파일 | `rules/extra/ldap-input-limits.hash`, `hook-config/ldap-input-limits.hook-config.hash` |

## 5. 비기능·안전

### 5.1 허용 범위의 근거

LSASS 안에서 크래시와 메모리 과다 사용을 막는 것이 먼저입니다. 그다음으로 운영자가 실수로 너무 작은 값을 넣어 정상 LDAP 요청까지 막는 일(fail-closed라서 곧 DC 장애)을 막습니다. 최소값은 정상 요청을 막지 않을 만큼, 최대값은 코드가 감당할 수 있는 만큼으로 정했습니다.

| 키 | 최소 근거 | 최대 근거 |
| --- | --- | --- |
| `maxFieldBytes` | 65,536: AD의 DN과 검색 값은 보통 수 KB 안입니다. 64KiB보다 작게 하면 큰 이진 값(인증서 등)을 찾는 검색이 막힐 수 있습니다 | 4,194,304: DLL의 이벤트 줄 상한이 4MiB입니다(`purplex-hostkit` 줄 만들기, `event_line_tests`). 이보다 긴 필드는 읽어도 이벤트로 보낼 수 없습니다. DLL은 필드마다 그 길이만큼 힙을 잡으므로(`request_memory.h`) 요청 하나의 메모리를 제한합니다 |
| `maxFilterDepth` | 8: 정상 검색 조건은 깊이 5~6을 넘는 일이 드뭅니다 | 32: DLL이 검색 조건을 읽을 때 깊이마다 재귀 호출이 두 단계 쌓입니다(`filter_decode.cpp`의 `single`→`linked`). LSASS 스레드 스택을 지키려고 지금 값보다 올리지 않습니다. 규칙 엔진도 깊이 32까지만 뜻으로 비교합니다(RULE-001 BR-35, `filter_syntax.h`) |
| `maxFilterItems` | 512: 규칙 엔진이 뜻으로 비교하는 항목 상한(RULE-001 BR-35, `filter_tree.h`의 고정 작업 영역)과 같습니다. 이보다 작으면 엔진이 비교할 수 있는 조건까지 막습니다 | 262,144(기본값의 4배): 항목은 세기만 하고 따로 저장하지 않지만, 항목마다 글자를 덧붙이는 시간이 요청 스레드에 쌓입니다 |
| `maxFilterBytes` | 65,536: `maxFieldBytes`와 같은 이유 | 4,194,304: 이벤트 줄 상한과 같습니다. 규칙 엔진의 글자 위치는 32비트라(`filter_tree.h`) 이 범위에서 넘치지 않습니다 |
| `maxAttributeCount` | 1,024: 판정 이벤트의 속성 상한(LDAP-003 BR-17)과 같습니다 | 262,144(기본값의 4배): DLL은 속성마다 이름 글자와 판정용 참조(16바이트)를 잡습니다. 최대일 때 목록 관리에 약 12MiB를 넘지 않습니다 |
| `maxAttributeBytes` | 65,536: 속성 1,024개 × 평균 64바이트 | 16,777,216(기본값의 4배): 속성 이름 전체를 힙에 복사하므로 요청 하나의 메모리를 제한합니다. AD도 요청 하나의 크기를 기본 10,485,760바이트(`MaxReceiveBuffer`)로 제한합니다 |

- 최대값을 모두 써도 지금보다 요청 하나가 쓰는 메모리는 대략 4배까지만 늘어납니다. 깊이는 지금보다 늘지 않습니다.
- AD `MaxReceiveBuffer` 기본값은 운영 참고 값입니다. 테스트 DC에서 확인하는 일은 Q2에 적었습니다.

### 5.2 안전 방향

| 경우 | 지금 | 바뀐 뒤 | 방향 |
| --- | --- | --- | --- |
| 요청이 상한을 넘음 | 판정 없이 막음, 상한 초과 이벤트 | 같음. 상한 값만 문서에서 옴 | fail-closed 그대로, 끌 수 없음 |
| 범위 밖 값이 든 문서 | 해당 없음 | 에이전트가 검증에서 거부, 이전 규칙·상한 유지 | 이전 보호 유지 |
| 옛 DLL이 상한 문서를 받음 | 해당 없음 | `config_rejected`, 이전 규칙·상한 유지, 상태 `warn` | 이전 보호 유지 |
| 운영자가 상한을 최소값 근처로 낮춤 | 해당 없음 | 큰 정상 요청이 막힐 수 있음(이벤트로 드러남) | fail-closed가 더 자주 일어남 |

- hook 경로: 요청 스레드는 이미 잡은 정책에서 숫자 여섯 개를 읽을 뿐입니다. 잠금, 파일·파이프 입출력, 계정 조회를 더하지 않습니다(LDAP-003 BR-24). 상한 값을 정책으로 옮겨도 요청당 할당은 늘지 않습니다.
- 정책 보관: 상한은 정책 안에 있으므로 LDAP-003 BR-25의 보관 규칙(이전 정책 64개)을 그대로 따릅니다.
- 알려진 결과: `maxFieldBytes`·`maxFilterBytes`를 크게 올리면 판정 이벤트 줄이 4MiB를 넘어 만들어지지 않는 요청이 늘 수 있습니다. 이 요청도 판정과 차단은 그대로이고, 이벤트만 버려지며 `OtherLost`가 늘어납니다(LDAP-004 BR-26). 지금도 1MiB 필드 여러 개가 겹치면 생기는 일입니다.
- 알려진 결과: 업그레이드 뒤 재부팅 전에는 기본값과 다른 상한이 든 배포가 옛 DLL에 거부됩니다(BR-25).
- 로그에 남기면 안 되는 값: 없음. 상한 값은 비밀이 아닙니다. 포털 토큰은 이 스펙의 어느 경로에도 들어가지 않습니다.

## 6. 수락 기준

- AC-1: `inputLimits`를 생략·`null`·`{}`·기본값만으로 쓴 문서는 지금과 같은 정규화 바이트와 해시를 갖는다 → S-01, S-09
- AC-2: 기본값과 다른 항목은 정해진 키 순서로 그 항목만 정규화 문서에 적히고, 다시 정규화해도 바이트가 같으며 재읽기가 받는다 → S-01, S-07, S-09
- AC-3: 여섯 키 모두 허용 범위의 최소·최대 값을 받는다 → S-02
- AC-4: 범위 밖 값은 `settings.inputLimits.<키>: <최소>~<최대> 범위를 벗어났습니다 (<토큰>)`, 정수가 아닌 값은 `정수가 아닙니다 (<토큰>)`, 다른 타입은 기존 타입 오류, 모르는 키는 `알 수 없는 키입니다`로 문서 전체를 거부한다 → S-03, S-04, S-05, S-10
- AC-5: `RpcRuleSet`·`RpcPlatformFilterSet`에 `inputLimits`를 쓰면 `settings.inputLimits: <kind>에서는 사용할 수 없는 키입니다` 한 줄로 거부한다 → S-06, S-10
- AC-6: 새 C 함수는 LDAP 정책의 유효 상한(적지 않은 항목은 기본값)을 주고, NULL·LDAP이 아닌 정책에는 -1을 돌려준다 → S-08
- AC-7: 네이티브(ABI)와 C#(래퍼)이 같은 fixture에서 같은 정규화 바이트·해시·오류를 얻고, 두 쪽이 만든 후킹 설정 문서가 fixture와 같다 → S-09, S-10, S-11
- AC-8: LDAP DLL은 후킹 설정 문서의 규칙과 함께 유효 상한을 읽고, 상한이 없는 문서에서는 기본값을 얻는다 → S-12
- AC-9: DLL은 유효 상한까지 읽고 넘으면 그 상한의 `InputLimit`으로 막으며, 올린 상한에서는 지금 기본값을 넘는 요청도 판정한다 → S-13, S-14, S-15
- AC-10: 요청 하나는 읽기 시작할 때 잡은 정책 하나의 상한과 해시만 쓴다 → S-16
- AC-11: `setup`이 만드는 `ldap-rules.json`은 `ldap-install-default.json`과 바이트가 같고, `rpc-rules.json`은 지금과 같다 → S-17, S-09
- AC-12: 실제 DC에서 배포한 상한이 적용되어 상한 초과 요청이 막히고, 범위 밖 문서와 옛 DLL 거부에서 이전 보호가 유지되며, 새 설치가 기본값 파일로 보호를 시작한다 → S-18, S-19, S-20, S-21

## 7. 영향 경계와 담당

| 경계 | 담당 | 테스트 프로젝트 |
| --- | --- | --- |
| 문서 읽기·검증·정규화, 정책에 상한 보관, 새 C 함수(`purplex-rules/core`) | native-engineer | `purplex-rules-tests` + 이를 링크하는 `purplex-ldap-tests`·`purplex-rpc-tests` + P/Invoke로 부르는 `Purplex.Agent.Core.Tests`·`Service.Tests` + 게이트 `build`가 hook DLL `purplex-ldap`·`purplex-rpc` 빌드 |
| 정책 문서에 상한 담기, 상한을 받아 요청 읽기, 요청 흐름이 정책 하나를 쓰기(`purplex-ldap/core`) | native-engineer | `purplex-ldap-tests` + 게이트 `build`가 hook DLL `purplex-ldap` 빌드 |
| 요청 후킹이 잡은 정책의 상한을 읽기에 넘기기(`purplex-ldap/host`) | native-engineer | 자동 테스트 없음. 게이트 `build` + 리뷰 + `@manual`(S-18~S-21) |
| 설치 때 만드는 LDAP 규칙 파일 내용(`purplex-agent/src/Purplex.Agent.Core/InstallSetup/`) | core-engineer | `Purplex.Agent.Core.Tests` |
| fixture(4.3절), `contracts/README.md`·`contracts/rules/README.md` 설명 | test-engineer | 4.3절 표의 테스트 |
| 기존 시나리오 기대값 INS-002/S-10(LDAP 행의 fixture 이름) | test-engineer | `Purplex.Agent.Core.Tests` |
| 어댑터(C# I/O·조립) | 해당 없음(adapter-engineer 작업 없음) | — |
| 문서(10절) | 메인 세션 | `tools/check-doc-wording.ps1`, `tools/check-spec-trace.ps1` |

- 에이전트 C#의 변경은 설치 때 만드는 LDAP 규칙 파일 바이트 하나뿐입니다. P/Invoke 선언, 설정 키, 공유 메모리 쓰기, 이벤트 읽기는 바뀌지 않습니다.
- `install/`의 빌드 스크립트와 패키지는 바뀌지 않습니다. `b1-1.json`은 지금처럼 복사됩니다(INS-002 BR-48).

## 8. 승인 지점

`docs/harness-guide.md` 13.4절에서 해당하는 항목입니다.

| 결정 지점 | 이 스펙에서 |
| --- | --- |
| 스펙 승인(대: C#↔C++ 계약, hook 경로) | 이 스펙. 9절의 Q1~Q7을 정합니다 |
| 경계 계약 변경 | 규칙 JSON 스키마(`settings.inputLimits`), 정규화 바이트 형식(3.3절), 오류 문구(3.2절), C ABI 추가(4.1절), 새 fixture(4.3절). 쓰는 쪽과 읽는 쪽을 한 변경에서 고칩니다 |
| 테스트 기대값 변경 | INS-002/S-10의 LDAP 행 fixture가 `ldap-empty.json`에서 `ldap-install-default.json`으로 바뀜. RULE-001/S-44의 `b1-1.json` 입력이 바뀜(기대값 파일은 그대로). 두 스펙의 변경 이력에 남깁니다(10절) |
| fail-open/closed·hook 경로 동작 변경 | 방향은 그대로(fail-closed, 끌 수 없음)이지만 LSASS 안 요청 읽기가 고정값 대신 정책의 값을 씁니다. 운영자가 상한을 낮추면 막히는 요청이 늘 수 있습니다. 최종 보고에 따로 표시합니다 |
| 실제 DC 시험 | S-18~S-21. 사람이 합니다 |

## 9. 확인 필요 질문

- **Q1. 정규화 문서에 `inputLimits`를 어떻게 적을까요? (BR-11)**
  - A(권장): 기본값과 다른 항목만 적고, 없으면 키째 뺍니다. 이유: 기존 문서와 기본값만 적은 문서의 바이트·해시가 그대로라 fixture가 하나도 바뀌지 않습니다. 뜻이 같으면 바이트도 같다는 RULE-001 BR-57이 지켜집니다. 옛 DLL도 상한을 바꾸지 않는 문서를 계속 받습니다.
  - B: 하나라도 기본값과 다르면 여섯 키를 모두 적습니다. 정규화 문서만 보고 모든 값을 알 수 있지만, 규칙이 하나 더 복잡해지고 얻는 것이 적습니다.
  - (버린 안) `debug`처럼 늘 적기: 모든 LDAP 정규화 바이트·해시와 fixture가 바뀌고, 업그레이드 뒤 재부팅 전에는 옛 DLL이 모든 배포를 거부합니다.
- **Q2. 허용 범위를 BR-1 표대로 둘까요? (5.1절)**
  - A(권장): 표대로 둡니다. 깊이는 지금 값(32)보다 올리지 않고, 나머지 최대는 이벤트 줄 상한(4MiB) 또는 기본값의 4배, 최소는 정상 요청과 규칙 엔진 한도를 막지 않는 값입니다.
  - B: 최대를 모두 지금 기본값으로 두어 "낮추기만" 허용합니다. 가장 보수적이지만, 정상 클라이언트가 기본 상한에 막히는 서버에서 풀 방법이 없습니다.
  - 테스트 DC에서 `MaxReceiveBuffer` 기본값과, 깊이 32·속성 1,024개 근처의 실제 요청이 막히지 않는지 S-18에서 함께 확인하기를 권합니다.
- **Q3. 여섯 키의 `null`은? (BR-5)**
  - A(권장): 타입 오류입니다. `settings.debug`와 같은 규칙이라 예외가 없습니다.
  - B: "키를 안 쓴 것"(기본값)으로 받습니다. 포털이 빈 칸을 `null`로 보낼 때 편하지만, 조건 키가 아닌 값에서 `null`을 받는 새 예외가 생깁니다. 포털 팀이 `null`을 보낸다면 B로 바꿉니다.
- **Q4. 업그레이드 뒤 재부팅 전 옛 DLL의 거부를 어떻게 다룰까요? (BR-25)**
  - A(권장): 지금 거부 처리 그대로 둡니다(이전 규칙 유지, 상태 `warn`, 사유에 `settings.inputLimits: 알 수 없는 키입니다`). 운영 문서에 "상한을 바꾸려면 업그레이드 뒤 재부팅" 안내를 둡니다. 이유: 안전한 쪽(이전 보호 유지)이고, 상한을 바꾸지 않는 배포는 Q1-A 덕분에 그대로 적용됩니다.
  - B: 에이전트가 옛 DLL을 알아보고 `inputLimits`를 뺀 문서를 보냅니다. DLL 버전 확인과 해시 비교 예외가 새로 필요하고, 운영자가 정한 상한이 조용히 무시됩니다.
- **Q5. 설치 때 만드는 `ldap-rules.json`의 fixture를 어떻게 둘까요? (BR-27, BR-29)**
  - A(권장): 새 파일 `contracts/rules/ldap-install-default.json`을 두고 `ldap-empty.json`은 그대로 둡니다. 이유: `ldap-empty.json`은 여러 네이티브·C# 테스트와 결함 주입 사례의 입력입니다. 새 파일의 정규화 결과가 `ldap-empty`와 같다는 것이 곧 BR-11의 확인입니다.
  - B: `ldap-empty.json` 자체에 상한을 적습니다. fixture는 하나로 줄지만 "빈 문서" 예시의 뜻이 바뀌고 많은 테스트의 입력이 함께 바뀝니다.
- **Q6. 설치 예시 규칙 중 어디에 값을 적을까요? (BR-28)**
  - A(권장): 이미 `settings`가 있는 `b1-1.json`(PRD 부록 B.1.1)에만 적습니다. 문서 전체 모양을 보여 주는 예시가 이것 하나이고, 나머지는 규칙 조각을 감싼 예시라 `settings`가 없습니다.
  - B: LDAP 예시 9개 모두에 적습니다. 어느 예시를 복사해도 상한이 보이지만, PRD 부록 B의 예시 9개를 모두 고쳐야 하고 규칙 설명이 흐려집니다.
- **Q7. 상한 초과 이벤트에 설정된 상한 값을 실을까요?**
  - A(권장): 싣지 않습니다. 이벤트 파이프와 Collector 계약이 그대로입니다. 어떤 값이었는지는 이벤트의 `RulesetHash`로 그때의 규칙 문서를 찾아 알 수 있습니다.
  - B: 새 키(예: `InputLimitValue`)를 더합니다. NDJSON·C# 읽기·`contracts/ldap-event/`·Collector 규격을 함께 바꿔야 합니다.

## 10. 다른 문서 갱신

아래 문서는 이 스펙이 승인되면 메인 세션이 고칩니다(테스트 기대값을 바꾸는 스펙 문서는 test-engineer 작업 전에). 이 스펙은 고칠 곳과 내용만 적습니다.

| 문서 | 위치 | 고칠 내용 |
| --- | --- | --- |
| `docs/purplex-agent-prd.md` | 맨 앞 변경 기록 표 | 새 행: LDAP 입력 상한을 규칙 문서 `settings.inputLimits`로 지정(LDAP-008, D-57) |
| 같은 파일 | FR-LDAP-16 | "상한을 둡니다" 뒤에 "값은 LDAP 규칙 문서의 `settings.inputLimits`로 바꿀 수 있고(키마다 허용 범위, 부록 A.4.4), 적지 않으면 아래 기본값입니다"를 더함 |
| 같은 파일 | FR-RULE-11 | 종류별 추가 키에 `settings.inputLimits`를 더함 |
| 같은 파일 | 5.3절 "LDAP 전용 키" 표(601행 근처) | 행 추가: 문서 / `settings.inputLimits` / 키 여섯 개의 뜻·기본값·허용 범위(BR-1 표), 범위 밖이면 문서 거부 |
| 같은 파일 | 부록 A.2 `settings` 행(1638행 근처) | "`LdapRuleSet`만 `debug`(불리언)를 가짐"을 "`LdapRuleSet`만 `debug`(불리언)와 `inputLimits`(객체)를 가짐"으로 |
| 같은 파일 | 부록 A.4 | 새 절 A.4.4 `settings.inputLimits`: BR-1 표, BR-3·BR-4(생략은 기본값), BR-7 오류 예, 정규화(BR-11), 업그레이드 뒤 재부팅 안내(BR-25) |
| 같은 파일 | 부록 A.10 1942행 근처 | "`ruleSet`과 `ruleSet.settings.debug`만 바꿉니다"를 "`ruleSet`과 그 `settings`(`debug`, `inputLimits`)만 바꿉니다"로 |
| 같은 파일 | 부록 B.1.1 예시 | `settings`를 4.3절 `b1-1.json`과 같게 |
| 같은 파일 | 12장 결정 표 | D-42 행 끝에 "상한 값은 D-57로 규칙 문서에서 바꿀 수 있음"을 덧붙임. 새 행 D-57: 결정(LDAP 입력 상한을 `LdapRuleSet`의 `settings.inputLimits`로 지정, 생략은 기본값, 범위 밖은 문서 거부, 정규화에는 기본값과 다른 항목만), 이유(포털이 서버별로 조절, 원본 하나), 대가(업그레이드 뒤 재부팅 전에는 기본값이 아닌 상한 배포가 옛 DLL에 거부됨, 낮추면 정상 요청이 막힐 수 있음) |
| 같은 파일 | 5.11절 실패 표의 "입력 상한을 넘음" 행 | "(FR-LDAP-16)" 뒤에 "상한 값은 규칙 문서의 값"을 덧붙임 |
| `docs/dev/rule-format.md` | 88~90행 키 표, 104행 타입 표, 129행 값 표, 259~261행 정규화 키 순서, 정규화 예시 근처 | `settings.inputLimits`와 여섯 키(정수), 기본값·허용 범위, 정규화 규칙(BR-11·BR-12)과 4.2절 예시, 오류 문구(BR-6~BR-10) |
| `docs/dev/rules-abi.md` | 함수 목록(209행 근처) | `PurplexRulesLdapInputLimits`와 `purplex_rules_policy_ldap_input_limits`(4.1절). ABI 버전 표 행에 "LDAP-008도 함수만 추가해 1 유지" |
| `docs/operations.md` | 152행 근처(입력 상한 문장) 또는 새 절 "LDAP 입력 상한 바꾸기" | 키 여섯 개·기본값·허용 범위, 바꾸는 방법(포털 배포나 `ldap-rules.json` 수정), 범위 밖이면 배포 거부, 너무 낮추면 정상 요청이 막힌다는 경고, 업그레이드 뒤 기본값이 아닌 상한은 재부팅 뒤에 적용됨(옛 DLL 거부 사유 `settings.inputLimits: 알 수 없는 키입니다`), 새 설치의 `ldap-rules.json`에는 기본값이 적혀 있음 |
| `docs/glossary.md` | 새 항목 | "입력 상한"(LDAP-004 2절의 뜻과 `settings.inputLimits`) |
| `docs/specs/RULE-001-rule-document/spec.md` | 3.4절 키 표의 `settings` 행, BR-19 타입 목록(`정수`에 `settings.inputLimits.*`), BR-20, 4.3절 키 순서와 "숫자는 `opnum`만", 4.4.2절 3단계 문구 표, 4.5절 fixture 표, 변경 이력 | 이 스펙 3.2·3.3·4.3절을 반영. 이력: "`settings.inputLimits` 추가, `b1-1.json` 입력 변경(S-44 기대값 파일은 그대로), 근거 LDAP-008" |
| `docs/specs/LDAP-004-ldap-safety-decisions/spec.md` | BR-1 | 표 아래에 "값은 기본값이며 규칙 문서 `settings.inputLimits`로 바꿀 수 있음(LDAP-008)"을 더함. 변경 이력 행 |
| `docs/specs/LDAP-003-ldap-hooks/spec.md` | BR-16 | "1MiB", "32"를 "유효 상한(기본 1MiB·32, LDAP-008)"으로. 변경 이력 행 |
| `docs/specs/INS-002-install-setup/spec.md` | BR-31 첫째 항목 | LDAP 파일 내용을 `contracts/rules/ldap-install-default.json`으로(정규화 결과는 `ldap-empty`와 같음). 변경 이력: "S-10 LDAP 행 기대값 바뀜, 근거 LDAP-008" |
| `docs/specs/INS-002-install-setup/scenarios.md` | S-10 | 제목과 LDAP 행: `ldap-rules.json` ↔ `ldap-install-default.json` |
| `contracts/README.md` | `hook-config/` 설명 | 새 `ldap-input-limits.hook-config.*`와 읽는 쪽 `purplex-ldap-tests` |
| `contracts/rules/README.md` | 표 | `ldap-install-default.json`, `extra/ldap-input-limits*`, `extra/rpc-input-limits.*`, `extra/platform-input-limits.*`. 21행 "두 파일은 설치 때 만드는 빈 규칙 파일과 같은 모양"을 "설치 때 만드는 LDAP 파일은 `ldap-install-default.json`, RPC 파일은 `rpc-empty.json`"으로 |
| `docs/e2e-test-scenario.md` | 새 행 | `LDAP-008/S-18`~`S-21` |
| `docs/specs/README.md` | LDAP-008 행 | 상태 갱신 |

## 변경 이력

| 날짜 | 변경 | 사유 |
| --- | --- | --- |
| 2026-12-14 | 초안(draft). 확인 질문 Q1~Q7 | 사용자 요청 "FR-LDAP-16 설정은 포털에서 지정해 agent로 전달하고 rule config에 추가", "LDAP 전용으로 진행하고 설정파일에 값을 넣어줘"(`artifacts/00-input.md`). "설정파일"은 설치 때 만드는 `ldap-rules.json`과 설치 예시 규칙으로 해석함(입력 요약의 해석, 최종 보고에 밝힘) |
| 2026-12-14 | 승인(approved). Q1~Q7 모두 권장안. BR-7의 큰 수 표현을 고침 | 사용자가 스펙 승인을 위임함(2026-11-04). 생략·기본값 문서의 해시가 그대로이고, 상한 초과는 지금처럼 막는 방향이며 끌 수 없음 |
| 2026-12-14 | RPC-006으로 대체된 부분이 있습니다: 내장 필터 파일과 `RpcPlatformFilterSet` 종류가 없어지고 `rpc-rules.json` 규칙의 `target`을 씁니다(RPC-006 10.1절) | 사용자 요청 |
