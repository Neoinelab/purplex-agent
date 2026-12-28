# RULE-001 규칙 문서 해석·검증·정규화 (purplex-rules, Phase 1 전반)

상태: implemented

**쉽게 말하면**: 포털이나 운영자가 쓴 규칙 JSON 문서를 `purplex-rules.dll`이 엄격하게 읽고, 잘못된 곳이 있으면 문서 전체를 거부하며, 표기만 다른 문서를 언제나 같은 바이트로 바꾸는 방법을 정합니다. 에이전트와 후킹 DLL이 같은 문서를 똑같이 이해해야 하고, 깨진 문서가 서버의 핵심 프로세스를 멈추거나 보호를 뚫으면 안 되기 때문에 필요합니다. 이 스펙이 적용되면 크기만 보던 임시 규칙이 없어지고, 오류 문구와 정규화 바이트 형식은 양쪽이 지켜야 하는 약속이 됩니다.

- 배경: Phase 1(규칙 코어)의 완료 기준(DoD)은 PRD 16.2·16.4에 "부록 B 예시가 모두 통과/거부되고, 에이전트(P/Invoke)와 네이티브가 같은 정규화·판정 결과를 낸다. 퍼징·판정 범위 유지 테스트 통과. LSASS 불필요"로 적혀 있습니다. P/Invoke는 C# 코드에서 네이티브 DLL 함수를 부르는 .NET 기능이고, LSASS는 도메인 컨트롤러에서 로그인과 계정 데이터베이스를 처리하는 프로세스입니다.
  - 범위가 커서 PRD 16.4 "단계 크기 조절"대로 스펙을 둘로 나눕니다.
  - 이 스펙은 **문서를 엄격한 JSON으로 읽고, 검증하고, 정규화하고 해시를 구하고, DLL이 안전하게 다시 읽는 것**까지 정합니다. 판정 엔진은 RULE-002가 이 스펙 위에 올립니다.
  - Phase 0의 임시 규칙(AGT-001 BR-6 "크기만 보고 통과")을 이 스펙이 대체합니다.
- 크기: **대**. 큰 변경으로 보는 이유는 세 가지입니다.
  - `purplex-rules.dll`의 C ABI(컴파일된 프로그램끼리 함수를 부르는 약속)를 넓힙니다(4.1절).
  - 공유 메모리에 올라갈 정규화 JSON 바이트 형식(4.3절)과, 포털·운영자에게 그대로 보이는 오류 문구(4.4절)를 계약(양쪽이 함께 지키는 형식 약속)으로 고정합니다.
  - `contracts/rules/` fixture(테스트가 읽는 예시 파일)를 C#·C++ 양쪽이 읽습니다(4.5절).
- 관련 기준 문서: PRD 5.3.2(FR-RULE-11~22·27~29), 5.3.3·5.3.4·5.3.5(값 형식), 5.3.8(FR-RULE-30~34, 검증 분담), 7장 "규칙 해석 DLL" 행, 9.1, 10장 6·7항, 12장 D-11·D-13·D-14·D-22~D-25, 부록 A.2~A.9, 부록 B 전체. 하네스·계약 기준 문서: `docs/dev/rules-abi.md`(ABI, 이 스펙이 이어 씀), `contracts/README.md`, `contracts/rules/README.md`, `docs/dev/native-rules.md`.
- **implemented 때 채울 기준 문서**: 구현이 끝나면 아래 세 문서를 채웁니다.
  - `docs/dev/rule-format.md`: 지금은 빈 문서입니다. 4.3절 정규화 형식, 4.4절 오류·경고 문구, 3.2~3.5절 값 형식을 옮깁니다.
  - `docs/dev/rule-semantics.md`: 지금은 빈 문서입니다. 이 스펙에서는 "조건 없음" 표기와 정책 검증(3.6절)만 옮기고, 판정은 RULE-002가 채웁니다.
  - `docs/dev/rules-abi.md`: "Phase 0 임시 규칙"·"Phase 1 예고"를 4.1절로 교체합니다.
- clean-room: 기존 제품의 이름과 구조를 옮기지 않습니다. 원본(참고한 기존 제품과 오픈소스)과 대조해 확인한 것은 동작뿐입니다. 이 스펙의 이름은 PRD 14장의 새 이름이거나 여기서 새로 정한 것입니다.

## 1. 목표 / 범위 밖

### 목표

1. **엄격한 JSON 읽기**(FR-RULE-12·13): 입력은 UTF-8이고 BOM(파일 맨 앞에서 인코딩을 알리는 바이트)은 허용합니다. 문법은 표준 JSON(RFC 8259)만 받습니다. 크기 상한은 1MB, 깊이 상한은 32입니다. 문법 오류는 바이트 위치와 함께 알립니다.
2. **검증**(FR-RULE-11·13~16·21, FR-RULE-07·09, D-14·D-22): 문서 머리(최상위의 필수 키), 모르는 키·중복 키·타입, 값 형식을 확인합니다. "조건 없음" 표기와 `"*"`·빈 문자열 규칙도 확인합니다. 조건 없는 allow는 거부하고, 경고 목록을 만듭니다. 단계와 오류 순서는 3.1절에 있습니다.
3. **정규화와 해시**(FR-RULE-17·18의 updatedAt 규칙·30·33의 IP 표준 표기·34): 정규화는 표기만 다른 문서가 언제나 같은 바이트가 되도록 표기를 하나로 맞추는 일입니다. "조건 없음"으로 적은 키는 키째 빼고, 표기를 통일하고, 고정된 바이트 형식(4.3절)으로 씁니다. 그 바이트의 해시는 FNV-1a 64비트(바이트열을 64비트 숫자 하나로 줄이는 함수)로 구합니다.
4. **SID 변환 입력**(FR-RULE-34, D-25): SID는 Windows가 사용자와 그룹을 구분하는 고유 번호입니다. 검증 결과가 "에이전트가 OS로 조회할 이름 목록"을 주면, 에이전트가 이름과 SID를 짝지은 표를 만들어 정규화 호출에 넘깁니다. `purplex-rules`는 OS 조회를 하지 않습니다.
5. **DLL용 안전한 재읽기**(5.3.8, FR-RULE-28): 후킹 DLL(다른 프로세스 안에서 요청을 가로채는 `purplex-ldap.dll`·`purplex-rpc.dll`)이 공유 메모리의 정규화 문서를 다시 읽을 때의 규칙입니다. 상한을 지키고, 예외를 내지 않으며, 실패하면 문서 전체를 거부합니다. RULE-002의 정책 컴파일이 이것을 첫 단계로 씁니다.
6. **퍼징**(FR-RULE-28, 9.1): 퍼징은 이상한 입력을 대량으로 넣어 프로그램이 멈추거나 죽는지 찾는 시험입니다. 깨진 입력, 거대한 입력, 깊은 입력, 잘못된 UTF-8 입력에서 멈추거나 죽지 않아야 합니다.
7. **C ABI 확장과 C# 래퍼**: 경고·요약·조회 목록·정규화 JSON·해시를 조회하는 함수(`docs/dev/rules-abi.md` "Phase 1 예고")와 정규화 호출을 더합니다. 에이전트는 래퍼로 같은 결과를 바이트 그대로 받습니다.
8. **`contracts/rules/` fixture**(FR-RULE-31, NFR-08): 부록 B 예시를 fixture로 둡니다. 양쪽 테스트가 같은 문서에서 같은 정규화·같은 해시·같은 오류가 나오는지 확인합니다.
9. **JSON 라이브러리 선택**(FR-RULE-29): Q1에서 정합니다.
10. **Phase 0 임시 규칙 대체**: AGT-001 BR-6을 3.1~3.6절로 대체합니다.

### 범위 밖

| 항목 | 들어갈 곳 |
| --- | --- |
| 판정 엔진(컴파일된 정책, 요청 판정, 색인, 성능, 검색 조건식의 뜻 비교, 이벤트용 맞은 규칙 JSON) | RULE-002 |
| `kind: LdapHookConfig`(A.10, `offsets`·`logPath`) 해석과 그 안에 정규화 `ruleSet`을 넣는 방법 | Phase 2 LDAP 스펙 |
| 규칙 파일 저장(받은 그대로, `.bak`, 한 번에 통째로 저장), 파일 감시, 파일 수정 시각 읽기(FR-RULE-18~20) | Phase 2(파일 경로)·5(포털 경로). 이 스펙은 수정 시각을 **입력으로** 받기만 함 |
| 그룹 이름·SDDL 별칭을 OS로 조회하는 에이전트 어댑터 | Phase 2(규칙을 실제로 적용하는 첫 Phase). 이 스펙은 표를 받는 ABI와 래퍼까지 |
| 공유 메모리 머리말·해시 칸, `config_updated`/`config_rejected` | Phase 2·3 (`purplex-hostkit`) |
| Windows 내장 RPC 필터 생성(WFP, Windows의 네트워크 필터 기능) | Phase 4. 이 스펙은 `RpcPlatformFilterSet` 검증·정규화까지(Q9) |
| 포털 메시지 `validation_errors` 봉투 | Phase 5. 오류 문구는 이 스펙이 정함 |
| 예시 규칙 파일 설치(FR-RULE-22) | Phase 8 |
| PRD 미결 Q-4(`0.0.0.0/0` allow), Q-5(작업 종류만 적은 관찰용 allow) | PRD 결정 뒤. 이 스펙은 막지 않음 |

## 2. 용어

- **입력 문서**: 포털이나 운영자가 쓴 규칙 JSON 바이트입니다. 파일에는 이것을 받은 그대로 둡니다(FR-RULE-18).
- **정규화 문서(canonical)**: 이 스펙 4.3절 규칙으로 다시 쓴 바이트입니다. 공유 메모리와 해시는 이것만 씁니다.
- **검증 결과 / 정규화 결과**: `purplex_rules_validate`·`purplex_rules_normalize`가 돌려주는 결과 개체입니다. AGT-001의 안을 들여다볼 수 없는 개체를 확장한 것입니다.
- **조회 목록**: 정규화 전에 에이전트가 OS로 SID를 알아내야 하는 값의 목록입니다. 종류는 둘입니다. "계정 이름"(LDAP `groups`·`except.groups`)과 "SDDL 별칭"(RPC·내장 필터 `sid`)입니다. SDDL 별칭은 잘 알려진 계정이나 그룹을 Windows 표기로 줄인 두 글자입니다.
- **SID 표**: 에이전트가 조회 목록을 OS로 풀어 만든 (이름, SID 문자열) 쌍의 목록입니다. 정규화 호출의 입력입니다.
- **기본 시각**: 입력 문서에 `metadata.updatedAt`이 없을 때 쓸 시각입니다. 에이전트가 규칙 파일 수정 시각(UTC)을 넣습니다.
- **재읽기**: 후킹 DLL이 정규화 문서를 받아 "적용해도 되는 문서인지" 확인하는 일입니다(5.3.8 "안전한 재읽기"). 순수 함수이며 RULE-002 정책 컴파일의 첫 단계입니다.
- **위치**: 오류·경고의 앞부분으로, 문제가 난 곳을 가리킵니다.
  - 문법 오류는 `offset <n>`으로 적습니다. 입력 첫 바이트를 0으로 세는 바이트 위치이며 BOM을 포함합니다.
  - 그 밖에는 JSON 경로(`rules[2].match.opnum`, `metadata.updatedAt`, `kind`)로 적습니다.
  - 문서 전체는 `문서`, 정규화 결과 전체는 `정규화 문서`로 적습니다.
- **문서 순서**: 입력 바이트에서 키와 값이 나타난 순서입니다.

## 3. 동작 규칙

### 3.1 단계와 오류 모으기

- BR-1: 검증은 아래 5단계를 이 순서로 합니다. 한 단계에서 오류가 하나라도 나면 다음 단계로 가지 않습니다. 경고(5단계)는 문서가 통과할 때만 만듭니다. A.8의 단계를 Q10 권장안대로 묶은 것으로, B.4(5)의 기대 출력에 맞추기 위해서입니다. 표의 "오류 모으기" 칸은 그 단계에서 오류를 어떻게 모으는지 말합니다.

  | 단계 | 검사 | 오류 모으기 |
  | --- | --- | --- |
  | 1. 문법 | UTF-8 유효성(입력 전체), 크기 1,048,576바이트, RFC 8259 문법, 깊이 32, 문서 하나 | 처음 만난 오류 하나에서 멈춤 |
  | 2. 문서 머리 | 최상위가 객체, `apiVersion`·`kind`·`rules`의 존재·타입·값, 기대 kind 일치, 이 세 키의 중복, 규칙 수 상한 | 고정 순서(`문서`→`apiVersion`→`kind`→`rules`)로 모두 |
  | 3. 구조·값 | 모르는 키, 다른 종류의 키, 중복 키, 타입, 값 형식, 빈 문자열, `"*"` 섞기, 이름 줄바꿈 | 문서 순서로 모두 |
  | 4. 의미(정책) | 조건 없는 allow, 대상 없는 LDAP allow | 규칙 순서로 모두 |
  | 5. 경고 | `deny` 사용, 이름 중복, 검색 조건식 해석 실패(+ 정규화 때 SID로 못 바꾼 LDAP 그룹) | 문서 순서로 모두 |

- BR-2: 정규화는 1~4단계를 같은 규칙으로 다시 합니다. 통과하면 6단계 "정규화"(SID 표 반영, 정규화 결과 크기)를 합니다. 6단계 오류가 나면 문서를 거부합니다. 정규화 결과의 경고는 5단계 경고와 6단계의 SID 경고(BR-53)를 합쳐 문서 순서로 둡니다.
- BR-3: 오류는 단계 안에서 **100개까지** 모읍니다. 더 있으면 마지막에 `문서: 오류가 100개를 넘어 나머지를 생략했습니다 (모두 <n>개)` 한 줄을 더합니다(Q14 권장안). 경고도 상한이 같고, 넘으면 `문서: 경고가 100개를 넘어 나머지를 생략했습니다 (모두 <n>개)`를 더합니다.
- BR-4: 오류와 경고는 `<위치>: <이유>` 형식의 UTF-8 한 줄입니다(FR-RULE-16). 이유 문구는 4.4절 표의 글자 그대로입니다.
  - 문구 안의 `<값>`은 입력에 쓴 값입니다. 문자열은 JSON 해석 뒤의 글자이고, 숫자는 입력 토큰 그대로입니다.
  - `<값>`이 64글자(코드 포인트)를 넘으면 앞 64글자 뒤에 `…`를 붙입니다(Q14). 경로에 들어가는 키 이름도 같은 규칙으로 자릅니다.
  - `<값>`과 키 이름 안의 U+0000~U+001F·U+007F는 `\u00xx` 형태의 글자 6개로 바꿔 적습니다(16진수는 소문자). 그래야 한 줄이 깨지지 않습니다.
- BR-5: 어떤 입력이든 검증·정규화 호출은 상태 0과 결과 개체를 돌려줍니다. 다만 메모리가 부족하면 상태 -2, 그 밖의 C++ 예외가 나면 상태 -3이며 이것은 AGT-001 BR-8 그대로입니다. 거부된 결과는 오류가 1개 이상이고, 통과한 결과는 오류가 0개입니다.

### 3.2 1단계: 문법 (엄격한 JSON 읽기)

- BR-6: 입력의 첫 3바이트가 `EF BB BF`이면 BOM으로 보고 건너뜁니다. 위치(offset)는 BOM을 포함한 입력을 기준으로 셉니다. 첫 2바이트가 `FF FE` 또는 `FE FF`이면 `offset 0: UTF-8 문서가 아닙니다 (UTF-16 BOM)` 오류입니다.
- BR-7: UTF-8 유효성은 문법보다 먼저 입력 전체에 대해 확인합니다. 잘못된 바이트열이 있으면 그 바이트열의 첫 바이트 위치로 `offset <n>: 잘못된 UTF-8 바이트입니다` 오류를 냅니다. 잘못된 바이트열은 다음과 같습니다.
  - 이어 바이트 누락
  - 넘치는 길이 표기
  - `ED A0..BF`로 시작하는 서로게이트 인코딩(서로게이트는 UTF-16에서 글자 하나를 둘로 나눌 때 쓰는 값으로, UTF-8에는 나오면 안 됩니다)
  - U+10FFFF 초과
  - 문서 끝에서 끊긴 바이트열
- BR-8: 크기 규칙은 AGT-001 BR-4·BR-5 그대로입니다(길이 0, 1,048,576바이트 초과). 1,048,576바이트 이하에는 크기 오류가 없습니다.
- BR-9: RFC 8259 밖의 표기는 모두 문법 오류이며 4.4.1절 문구를 씁니다. 해당하는 표기는 다음과 같습니다.
  - 주석(`//`, `/*`, `#`)
  - 후행 쉼표(마지막 원소 뒤에 붙은 쉼표)
  - 작은따옴표
  - 잘못된 이스케이프
  - 짝 없는 서로게이트 이스케이프
  - 문자열 안에 이스케이프 없이 그대로 쓴 제어 문자(U+0000~U+001F)
  - 숫자 앞자리 0
  - `NaN`·`Infinity`, 그 밖의 리터럴
  - 문서 뒤의 다른 내용(문서 둘)
  - 중간에 끝난 문서(공백만 있는 문서 포함)
- BR-10: 이스케이프로 쓴 U+0000(`\u0000`)도 문법 오류입니다. C 문자열 경계에서 값이 잘리지 않게 하기 위해서입니다(Q14).
- BR-11: 객체·배열의 중첩 깊이는 최상위 값을 1로 세며 32까지입니다. 33번째로 여는 `{`·`[`의 위치로 `offset <n>: 중첩 깊이가 상한 32를 넘었습니다` 오류를 냅니다. 이 깊이 검사 덕분에 입력 크기에 비례하는 재귀 깊이가 생기지 않습니다(1MB의 `[`도 32번째 뒤에서 멈춤).
- BR-12: 오류 위치는 문제를 일으킨 바이트입니다. 상황별 위치는 다음과 같습니다.
  - 후행 쉼표: 그 쉼표
  - 주석: 첫 `/`·`#`
  - 이스케이프: `\`
  - 리터럴·숫자: 토큰 첫 바이트
  - 끝난 문서: 입력 길이

### 3.3 2단계: 문서 머리

- BR-13: 최상위 값이 객체가 아니면 `문서: 최상위는 JSON 객체여야 합니다 (<타입>)` 오류입니다. 타입 이름은 `객체`, `배열`, `문자열`, `숫자`, `불리언`, `null`입니다.
- BR-14: 문서 머리의 세 키는 다음 값을 받습니다.
  - `apiVersion`은 필수 문자열이며 `purplex/v1`만 받습니다(대소문자 구분).
  - `kind`는 필수 문자열이며 `LdapRuleSet`·`RpcRuleSet`·`RpcPlatformFilterSet`만 받습니다(대소문자 구분).
  - `rules`는 필수 배열입니다.
- BR-15: 기대 kind는 호출하는 쪽이 "이 문서는 이 종류여야 한다"고 넘기는 번호입니다. 기대 kind가 1~3이고 문서의 kind와 다르면 4.4.2절의 kind 불일치 문구로 오류를 냅니다(B.4(7)). 기대 kind 0(ANY)은 세 종류를 모두 받습니다.
- BR-16: 규칙 수는 8,192개까지입니다. 넘으면 `rules: 규칙 수가 상한 8192개를 넘었습니다 (<n>개)` 오류입니다(FR-RULE-28 "규칙 수 상한", Q7).

### 3.4 3단계: 구조와 값

문서의 각 자리에 쓸 수 있는 키는 문서 종류(`kind`)마다 다릅니다. 아래 표가 그 키 집합입니다(A.2·A.3·A.4·A.5).

| 위치 | `LdapRuleSet` | `RpcRuleSet` | `RpcPlatformFilterSet` |
| --- | --- | --- | --- |
| 최상위 | `apiVersion`, `kind`, `metadata`, `settings`, `rules` | 같음 | 같음 |
| `metadata` | `version`, `updatedAt`, `description` | 같음 | 같음 |
| `settings` | `debug`, `inputLimits` | (키 없음) | (키 없음) |
| `settings.inputLimits` | `maxFieldBytes`, `maxFilterDepth`, `maxFilterItems`, `maxFilterBytes`, `maxAttributeCount`, `maxAttributeBytes` | — | — |
| 규칙 | `name`, `description`, `action`, `audit`, `match`, `except` | `name`, `description`, `action`, `audit`, `match`, `verbose` | `name`, `description`, `action`, `audit`, `match` |
| `match` | `operations`, `ips`, `users`, `groups`, `dn`, `attributes`, `oid`, `filter`, `scope` | `uuid`, `opnum`, `ip`, `protocol`, `sid` | `RpcRuleSet`과 같음 |
| `except` | `users`, `groups`, `ips` | — | — |

- BR-17: 위 표에 없는 키는 `<경로>: 알 수 없는 키입니다` 오류입니다.
  - 다만 같은 자리에서 **다른 종류에는 있는 키**는 `<경로>: <kind>에서는 사용할 수 없는 키입니다` 오류입니다(B.4(5)). 예를 들면 `RpcRuleSet`의 `except`, `LdapRuleSet`의 `verbose`, `RpcRuleSet`의 `settings.debug`·`settings.inputLimits`·`match.users`입니다.
  - 두 경우 모두 그 키의 값은 더 검사하지 않습니다(B.4(5)의 `except.users`에 오류가 더 나오지 않음).
- BR-18: 한 객체 안에 같은 키가 두 번 이상 있으면, 두 번째부터 나온 자리마다 `<경로>: 같은 객체 안에 키가 두 번 있습니다` 오류를 내고 그 키의 값은 더 검사하지 않습니다. 키는 JSON 해석 뒤의 글자 그대로(대소문자 구분) 비교합니다.
- BR-19: 타입이 다르면 `<경로>: 타입이 맞지 않습니다 (기대 <타입>, 실제 <타입>)` 오류입니다. 키별 기대 타입은 다음과 같습니다.
  - 객체: `metadata`·`settings`·`settings.inputLimits`·규칙·`match`·`except`
  - 배열(원소는 문자열): LDAP 목록 조건(`operations`·`ips`·`users`·`groups`·`attributes`, `except`의 세 키)
  - 문자열: LDAP 문자열 조건(`dn`·`oid`·`filter`·`scope`)과 RPC `uuid`·`ip`·`protocol`·`sid`, `name`·`description`·`action`·`metadata.*`
  - 정수: `opnum`, `settings.inputLimits`의 여섯 키
  - 불리언: `debug`·`verbose`
  - `audit`은 3.4.1절 값 규칙만 따릅니다.
- BR-20: 선택 객체(`metadata`, `settings`, `settings.inputLimits`, `match`, `except`)와 모든 조건 키는 값 `null`을 "키를 안 쓴 것"으로 받습니다(A.6, Q14).
  - 그 밖의 키(`apiVersion`, `kind`, `rules`, `name`, `description`, `action`, `audit`, `verbose`, `debug`, `settings.inputLimits`의 여섯 키, `metadata.*`)의 `null`은 BR-19의 타입 오류입니다(`audit`은 BR-22 오류).
  - 예외로 `metadata.version`의 `null`은 "키를 안 쓴 것"으로 받습니다. 정규화 문서가 version 없음을 `null`로 적기 때문입니다. 이 예외가 있어야 정규화 문서를 다시 정규화해도 바이트가 그대로이고(BR-25·BR-58) 재읽기도 통과합니다.

`settings.inputLimits`는 LDAP DLL의 입력 상한(요청 하나에서 읽는 양의 최대치)을 정합니다(2026-12-14 추가, LDAP-008). 키마다 정수 하나이고 허용 범위가 있습니다. 적지 않은 키는 기본값입니다. 기본값·허용 범위·오류 문구는 LDAP-008 3.1·3.2절에 있습니다.

#### 3.4.1 공통 값

- BR-21: `action`은 `allow`·`block`·`deny`를 대소문자 구분 없이 받습니다. 생략하면 `allow`입니다.
  - 정규화 문서에는 소문자로 적습니다. `deny`는 `block`으로 적고 경고 `rules[<i>].action: deny를 block으로 바꿔 적용합니다`를 남깁니다.
  - 그 밖의 문자열은 `rules[<i>].action: allow 또는 block이어야 합니다 (<값>)` 오류입니다.
- BR-22: `audit`은 불리언, 또는 문자열 `"on"`(=true)·`"off"`(=false)만 받습니다(소문자만, Q14). 생략하면 `true`입니다(LDAP·RPC·내장 필터 모두). 그 밖의 값(숫자, `null`, `"true"`, `"ON"`, `"log"` 등)은 `rules[<i>].audit: true, false, "on", "off" 중 하나여야 합니다 (<값>)` 오류입니다.
- BR-23: `name`은 한 줄 문자열입니다. U+000A·U+000D가 있으면 `rules[<i>].name: 이름에 줄바꿈을 쓸 수 없습니다` 오류입니다(FR-RULE-21). 같은 문서에서 이름이 글자 그대로 겹쳐도 거부하지 않습니다. 두 번째부터 `rules[<j>].name: '<이름>' 이름이 rules[<i>]과 겹칩니다` 경고를 남깁니다(`<i>`는 처음 나온 규칙).
- BR-24: 빈 문자열 `""`은 조건 값(목록 원소, LDAP 문자열 조건, `except` 원소, RPC 조건), `name`, `metadata.version`, `metadata.updatedAt`에서 거부합니다(D-22, Q14). 오류 문구는 자리마다 다릅니다.
  - 목록 원소: `<경로>[<j>]: 빈 문자열은 사용할 수 없습니다`
  - 문자열 조건(LDAP `dn`·`oid`·`filter`·`scope`, RPC `uuid`·`ip`·`protocol`·`sid`): `<경로>: 빈 문자열은 사용할 수 없습니다 (조건이 없으면 키를 빼세요)`
  - 나머지: `<경로>: 빈 문자열은 사용할 수 없습니다`
  - `description`·`metadata.description`의 빈 문자열은 받습니다.
- BR-25: `metadata.version`은 문자열입니다(A.7: 숫자 `1.10`은 타입 오류). 생략하면 정규화 문서에 `null`로 적습니다(FR-RULE-18).
- BR-26: `metadata.updatedAt`은 RFC 3339 date-time 형식이어야 합니다.
  - 모양은 `YYYY-MM-DDTHH:MM:SS`이고, 소수 초 1~9자리를 붙여도 됩니다. 끝은 `Z` 또는 `±HH:MM`입니다.
  - `T`·`Z`는 대문자만 받고, 윤초 `60`은 거부합니다.
  - 그 밖은 `metadata.updatedAt: ISO 8601 시각 형식이 아닙니다 (<값>)` 오류입니다.
  - 없는 날짜(`2026-02-30`)도 같은 오류입니다. UTC로 바꾼 결과가 0001-01-01~9999-12-31 밖이어도 같은 오류입니다.

#### 3.4.2 "조건 없음"과 `"*"`

- BR-27: 다음 표기는 모두 "조건 없음"이며 키를 안 쓴 것과 같습니다(A.6).
  - LDAP 목록 조건의 `null`·`[]`·`["*"]`
  - LDAP 문자열 조건의 `null`·`"*"`
  - RPC 조건의 `null`
  - 정규화 문서에서는 이런 키가 키째 빠지고, 그래서 비게 된 `match`·`except`도 빠집니다(FR-RULE-17).
  - `except`가 조건 없음이 되면 "면제 없음"입니다(A.4.2). 면제는 규칙이 맞아도 `except`가 맞으면 그 요청에 규칙을 적용하지 않는 것입니다. 따라서 `except`의 `["*"]`는 모두 면제가 아니라 아무도 면제하지 않는다는 뜻입니다.
- BR-28: LDAP 목록에 `"*"`가 있고 원소가 둘 이상이면(실제 값과 섞음, `["*","*"]` 포함) `<경로>: "*"는 다른 값과 함께 쓸 수 없습니다 ("*"만 쓰거나 키를 빼세요)` 오류입니다(D-22, B.4(4-1)). 위치는 목록 자체입니다.
- BR-29: LDAP 목록 조건 자리에 문자열(`"users": "*"`, `"users": "CORP\\alice"`)을 쓰면 타입 오류입니다(5.3.3 "값 하나만 쓸 때도 목록 형식").
- BR-30: RPC·내장 필터 조건에 `"*"`를 쓰면 `<경로>: RPC 조건에는 "*"를 쓸 수 없습니다 (조건이 없으면 키를 빼세요)` 오류입니다(A.6 RPC 표에 `"*"` 없음, Q14).

### 3.5 값 형식 (3단계)

#### 3.5.1 LDAP

- BR-31: `operations` 원소는 `add`, `delete`, `modify`, `modifydn`, `search`, `compare`, `extended`를 대소문자 구분 없이 받고 정규화 문서에 소문자로 적습니다(Q14). 그 밖은 `<경로>[<j>]: 알 수 없는 작업입니다 (<값>)` 오류입니다. 원본은 모르는 작업을 조용히 버렸지만, 이 제품은 거부로 바꿉니다.
- BR-32: `scope`는 `base`, `one`, `subtree`를 대소문자 구분 없이 받고 소문자로 적습니다. 그 밖(`one level`, `Base Level` 등)은 `rules[<i>].match.scope: base, one, subtree 중 하나여야 합니다 (<값>)` 오류입니다.
- BR-33: `users`, `attributes`, `dn`, `oid`의 값은 빈 문자열이 아니면 형식을 따지지 않고 정규화 문서에 쓴 그대로 적습니다(Q18·Q19).
- BR-34: `groups`·`except.groups` 원소가 SID 문자열(3.5.3절)이면 SID 표준형으로 적고 조회 목록에 넣지 않습니다. 그 밖의 값은 계정 이름으로 보고 조회 목록에 넣습니다. LDAP은 SDDL 별칭을 별칭으로 해석하지 않습니다(Q17).
- BR-35: `filter`는 LDAP 검색 조건식이며 RFC 4515 문법으로 해석해 봅니다. 해석하지 못해도 거부하지 않고 경고 `rules[<i>].match.filter: 검색 조건식을 해석하지 못해 글자 포함 비교로 대신합니다`를 남깁니다(A.8 5단계). 정규화 문서에는 쓴 그대로 적습니다. 조건식의 뜻 비교는 RULE-002가 합니다. 해석 규칙은 다음과 같습니다.
  - 조건식 전체는 괄호로 감싼 필터 하나입니다. 앞뒤 공백, 뒤의 다른 내용, 바깥 괄호가 없는 것은 해석 실패입니다.
  - `&`·`|`는 하위 필터가 1개 이상 있어야 합니다. `(&)`·`(|)`는 해석 실패이며, RFC 4526의 절대 참·거짓은 받지 않습니다. `!`는 하위 필터가 정확히 1개입니다.
  - 속성 설명은 RFC 4512 `attributedescription`입니다(키 문자열 또는 숫자 OID, `;` 옵션). 연산은 `=`·`>=`·`<=`·`~=`·확장 일치(`:dn`, `:<규칙>:=`)입니다. 값 안의 `\` 뒤에는 16진수 두 자리만 올 수 있습니다.
  - **깊이**는 괄호 중첩 수(가장 바깥 괄호가 1)이며 32까지입니다. **항목**은 괄호로 감싼 필터 수(`&`·`|`·`!` 포함)이며 512까지입니다. 넘으면 해석 실패입니다(5.3.3).

#### 3.5.2 IP·CIDR (LDAP `ips`·`except.ips`, RPC `ip`)

- BR-36: IPv4는 점으로 구분한 0~255 십진수 넷입니다. 앞자리 0이 있으면 `<경로>: IPv4 주소에 앞자리 0을 쓸 수 없습니다 (<값>)` 오류입니다(B.4(4)).
- BR-37: IPv6는 RFC 4291 텍스트 표기입니다(그룹당 16진수 1~4자리, `::` 한 번, 끝 32비트의 IPv4 점 표기 허용).
  - `%` 존 표기는 `<경로>: IPv6 존(%) 표기는 쓸 수 없습니다 (<값>)` 오류입니다.
  - IPv4 대응 IPv6(`::ffff:a.b.c.d`)는 `<경로>: IPv4 대응 IPv6 주소는 IPv4로 쓰세요 (<값>)` 오류입니다(Q14).
- BR-38: CIDR은 IP 범위를 `<주소>/<접두 길이>`로 적는 표기입니다. 접두 길이는 십진수이며 IPv4 0~32, IPv6 0~128입니다.
  - 범위를 넘으면 `<경로>: CIDR 접두 길이가 범위를 벗어났습니다 (<값>)` 오류입니다.
  - 접두 길이에 앞자리 0(`/08`)이나 숫자 아닌 글자가 있으면 BR-39 오류입니다.
  - 호스트 비트(접두 길이 뒤쪽의 비트)가 켜져 있어도(`10.0.0.5/24`) 받고, 정규화 문서에는 네트워크 주소(`10.0.0.0/24`)로 적습니다(Q14).
- BR-39: 위에 맞지 않는 값(호스트 이름, 공백 포함, 숫자 범위 밖)은 `<경로>: IP 주소나 CIDR 형식이 아닙니다 (<값>)` 오류입니다.
- BR-40: 정규화 문서의 IP는 다음 표기로 적습니다(FR-RULE-33).
  - IPv4는 점 표기로 적습니다.
  - IPv6는 RFC 5952 표기로 적습니다. 소문자로 쓰고 각 그룹의 앞자리 0을 없앱니다. 가장 긴 0 그룹 연속(둘 이상)을 `::`로 줄이고, 길이가 같으면 앞쪽을 줄입니다.

#### 3.5.3 RPC·내장 필터

- BR-41: `uuid`는 `8-4-4-4-12` 16진수입니다(중괄호로 감싼 형태 허용, 대소문자 무관). 정규화 문서에는 중괄호 없는 소문자로 적습니다. 그 밖은 `rules[<i>].match.uuid: UUID 형식이 아닙니다` 오류입니다(B.4(5), 값 표시 없음).
- BR-42: `opnum`은 JSON 정수 토큰(소수점·지수 없음)이며 0~65535입니다(B.4(5)).
  - 소수점이나 지수가 있으면 `rules[<i>].match.opnum: 정수가 아닙니다 (<토큰>)` 오류입니다.
  - 범위 밖이면 `rules[<i>].match.opnum: 0~65535 범위를 벗어났습니다 (<토큰>)` 오류입니다.
- BR-43: RPC 문자열 조건(`uuid`, `ip`, `protocol`, `sid`)에 공백 문자(U+0020, U+0009, U+000A, U+000D)가 있으면 형식을 검사하기 전에 `<경로>: 값 안에 공백을 쓸 수 없습니다 (<값>)` 오류를 냅니다(5.3.4).
- BR-44: `protocol`은 문서 종류에 따라 다릅니다(5.3.5).
  - `RpcRuleSet`의 `protocol`은 그 밖의 형식을 따지지 않고 정규화 문서에 소문자로 적습니다.
  - `RpcPlatformFilterSet`의 `protocol`은 `ncacn_ip_tcp`, `ncacn_np`, `ncacn_http`, `ncalrpc`, `remote`를 대소문자 구분 없이 받아 소문자로 적습니다. 그 밖은 `rules[<i>].match.protocol: ncacn_ip_tcp, ncacn_np, ncacn_http, ncalrpc, remote 중 하나여야 합니다 (<값>)` 오류입니다.
- BR-45: **SID 문자열**은 `S-1-<식별자 권한>(-<하위 권한>){1,15}` 모양입니다. 하위 권한은 1개 이상 15개 이하입니다.
  - 첫 글자는 `S`/`s`입니다. 정규화 문서에는 `S` 대문자로 적습니다(FR-RULE-34).
  - 식별자 권한은 0~2^48−1, 하위 권한은 0~4294967295입니다. 모두 앞자리 0이 없는 십진수입니다.
- BR-46: `sid`는 SID 문자열이거나 4.6절의 SDDL 별칭(대문자 두 글자, 대소문자 구분)이어야 합니다. 그 밖은 `rules[<i>].match.sid: SID 문자열이나 알려진 SDDL 별칭이 아닙니다 (<값>)` 오류입니다. 별칭은 조회 목록에 넣습니다.

### 3.6 4단계: 의미(정책)

- BR-47: 이 단계는 "조건 없음"을 BR-27대로 뺀 뒤의 모양으로 봅니다. 규칙마다 아래 오류 중 **하나만** 냅니다.
  - action이 allow(생략 포함)이고 `match`에 남은 조건이 하나도 없으면 `rules[<i>]: 조건 없는 allow 규칙은 모든 block을 무력화하므로 허용하지 않습니다` 오류입니다(FR-RULE-07, A.8 문구, Q11). `except`는 조건으로 치지 않습니다.
  - 위에 해당하지 않고 `LdapRuleSet`의 allow인데 `users`·`groups`·`ips`가 모두 없으면 `rules[<i>]: LDAP allow 규칙에는 users·groups·ips 중 하나 이상이 필요합니다` 오류입니다(B.4(2)).
  - 위 둘에 해당하지 않고 allow에 `except`의 남은 항목이 있으면 `rules[<i>].except: except는 block 규칙에서만 사용할 수 있습니다` 오류입니다. 면제는 block을 풀어 주는 일이라서 block 규칙에만 뜻이 있습니다. allow에 면제를 두어 차단을 만드는 쓰임은 아주 드물어 지원하지 않습니다(D-27).
  - 남은 항목이 없으면 이 오류가 나지 않습니다. 예: `"except":null`, `"except":{}`, `"except":{"users":["*"]}`.
- BR-48: 조건 없는 block은 받습니다(FR-RULE-08, B.1.10·B.2.9).
- BR-49: 규칙 하나라도 오류가 있으면 문서 전체를 거부합니다(FR-RULE-09). 거부 결과에는 정규화 바이트·해시·조회 목록이 없고, 요약은 BR-50의 빈 값입니다.

### 3.7 요약과 조회 목록

- BR-50: 통과한 검증·정규화 결과는 요약을 줍니다. 요약은 kind, `metadata.version` 문자열 또는 없음, 규칙 수입니다. 거부된 결과의 요약은 kind 0, version 없음, 규칙 수 0입니다.
- BR-51: 통과한 결과의 조회 목록은 문서 순서(규칙 순서, 규칙 안에서는 `match` 다음 `except`)로 담고, 글자가 같은 값은 처음 한 번만 담습니다. 원소는 (값, 종류 1=계정 이름 | 2=SDDL 별칭)입니다. 대소문자만 다른 이름은 다른 원소입니다. SID 문자열은 담지 않습니다.

### 3.8 6단계: 정규화

- BR-52: SID 표는 조회 목록의 값과 **바이트가 같은 이름**에만 쓰입니다. 표에 있지만 목록에 없는 이름은 무시합니다.
- BR-53: LDAP 계정 이름이 표에 있으면 정규화 문서에 그 SID(표준형)를 적습니다. 없으면 이름을 쓴 그대로 두고 경고 `<경로>[<j>]: 그룹 이름을 SID로 바꾸지 못해 아무에게도 맞지 않습니다 (<이름>)`를 남깁니다(FR-RULE-34, A.8 5단계).
- BR-54: SDDL 별칭이 표에 없으면 `rules[<i>].match.sid: SID로 바꾸지 못했습니다 (<별칭>)` 오류로 문서를 거부합니다(FR-RULE-34).
- BR-55: `metadata.updatedAt`이 있으면 그 값을 UTC로 바꾸고 소수 초를 버려 `YYYY-MM-DDTHH:MM:SSZ`로 적습니다. 없으면 기본 시각을 같은 형식으로 적습니다(FR-RULE-18, Q3).
- BR-56: 정규화 바이트가 1,048,576바이트를 넘으면 `정규화 문서: 크기가 상한 1048576바이트를 넘었습니다 (<n>바이트)` 오류로 거부합니다. 그룹 이름이 긴 SID로 바뀌어 입력보다 커질 수 있기 때문입니다.
- BR-57: 정규화 바이트는 4.3절 형식입니다. 입력·SID 표·기본 시각이 같으면 언제나 같은 바이트입니다. 표기만 다른 입력(공백·키 순서·이스케이프·"조건 없음" 표기·`action` 대소문자·`"on"`/`"off"`·BOM·CRLF·IP 표기·UUID 표기·updatedAt 오프셋)은 같은 바이트가 됩니다(FR-RULE-30).
- BR-58: 정규화 결과는 다시 정규화해도 바이트가 그대로입니다. 정규화 바이트를 같은 SID 표와 아무 기본 시각으로 다시 정규화하면 같은 바이트와 같은 해시가 나옵니다. 다시 정규화한 경고는 처음 경고에서 `deny` 경고를 뺀 것과 같습니다.
- BR-59: 문서 해시는 정규화 바이트 전체의 FNV-1a 64비트입니다(오프셋 기준 `0xcbf29ce484222325`, 소수 `0x100000001b3`). ABI에서는 `uint64_t`로 돌려주고, fixture와 사람이 보는 표기는 16자리 소문자 16진수(앞 0 채움)로 적습니다(Q4).

### 3.9 재읽기 (후킹 DLL용, 순수 함수)

- BR-60: 재읽기의 입력은 바이트와 기대 kind(1 또는 2)입니다. 결과는 "적용 가능" 여부와 이유 목록(BR-4 형식)입니다. 재읽기는 OS 조회·파일·잠금을 쓰지 않습니다.
- BR-61: 재읽기는 입력을 빈 SID 표와 기본 시각 0으로 정규화해 봅니다(1~4단계 + 6단계 전부). 거부되면 그 오류가 이유입니다. 통과해도 정규화 바이트가 입력과 한 바이트라도 다르면 `문서: 정규화 문서가 아닙니다 (offset <n>에서 다름)`이 이유입니다.
  - `<n>`은 처음 다른 바이트의 위치이고, 길이만 다르면 짧은 쪽 길이입니다.
  - Q12 권장안대로, 다시 정규화해도 바이트가 그대로인지 확인하는 규칙입니다.
- BR-62: 그래서 정규화 문서에 남은 LDAP 그룹 이름(SID로 못 바꾼 값)은 적용 가능하며, RULE-002가 "아무에게도 안 맞음"으로 다룹니다. RPC·내장 필터 `sid`가 SID 문자열이 아니면 BR-54대로 거부합니다(Q6).
- BR-63: 재읽기도 BR-8·BR-11·BR-16의 상한을 그대로 지킵니다. 실패했을 때 이전 정책을 유지하는 것은 호출자(Phase 2·3 후킹 DLL)의 책임입니다(FR-RULE-28 (4)).

### 3.10 C ABI와 에이전트 래퍼

- BR-64: 4.1절의 함수를 **추가**합니다. AGT-001의 6개 함수 시그니처는 바꾸지 않고 ABI 버전은 1 그대로입니다(Q13). `purplex_rules_validate`의 판정은 BR-6 임시 규칙 대신 이 스펙 3.1~3.7절을 따릅니다.
- BR-65: 조회 함수는 AGT-001 BR-7처럼 NULL 결과와 범위 밖 번호에 안전합니다. 이때 문자열은 NULL, 수는 0, kind는 0, 해시는 0, 정규화 바이트는 NULL·길이 0입니다. 검증 결과(정규화 아님)의 정규화 바이트와 해시도 NULL·0입니다.
- BR-66: `purplex_rules_normalize`의 호출 인수가 잘못되면 상태 -1이고 `*result`는 NULL입니다. 잘못된 경우는 다음과 같습니다.
  - `input`·`result`가 NULL
  - `document`가 AGT-001 BR-2의 오류
  - `sid_entry_count`>0인데 `sid_entries`가 NULL
  - 원소의 `name`·`sid`가 NULL
  - `sid`가 SID 문자열(BR-45)이 아님
  - 표 안에 바이트가 같은 `name`이 둘
  - `default_updated_at`이 −62135596800~253402300799(0001-01-01T00:00:00Z~9999-12-31T23:59:59Z) 밖
- BR-67: 내보낸 새 함수도 AGT-001 BR-8·BR-10의 울타리·전역 상태 규칙을 따릅니다. 곧 C++ 예외가 함수 밖으로 나가지 않고, 바꿀 수 있는 전역 상태를 두지 않습니다. 문자열·바이트 포인터는 결과 개체를 해제할 때까지 유효합니다.
- BR-68: 에이전트 래퍼는 검증 결과로 판정·오류·경고·요약·조회 목록을 돌려줍니다. 정규화 결과로는 그에 더해 정규화 바이트와 해시를 돌려줍니다. DLL이 만든 UTF-8 문자열과 바이트는 바꾸지 않고 옮깁니다(AGT-001 BR-13 확장).
- BR-69: 래퍼의 기본 시각 입력은 시각 값(오프셋 포함)이며, 래퍼는 이것을 UTC로 바꾼 Unix 초로 넘깁니다.
  - 1초 미만은 내림합니다. 예를 들어 1969-12-31T23:59:59.5Z는 −1입니다. 시각 글자에서 소수 초를 버린 BR-55와 같은 값입니다.
  - SID 표는 이름이 겹칠 수 없는 모양(키가 이름인 사전)으로 받아 UTF-8 NUL 종료 문자열로 넘깁니다.
- BR-70: 에이전트 래퍼는 판정(평가) 함수를 부르지 않습니다(D-1). 상태가 0이 아니면 AGT-001 BR-14 메시지로 오류를 냅니다.

### 3.11 `validate` 명령 (AGT-001 4.4절 확장)

- BR-71: `purplex-agent validate <파일>`은 기대 kind 0(ANY)으로 검증만 합니다(정규화·OS 조회 없음, 읽기 전용). 통과·거부 줄과 오류 줄(AGT-001 4.4절)은 그대로입니다. 여기에 **경고마다** `  경고: <경고>`(공백 2칸) 줄을 오류 줄 뒤에 더합니다. 종료 코드는 경고와 관계없이 AGT-001 그대로입니다(Q15).

## 4. 경계 계약

이 스펙이 넓히거나 새로 만드는 경계 계약은 아래 표와 같습니다. 표의 "쓰는 쪽"을 바꾸면 "읽는 쪽"도 같은 변경에서 고쳐야 합니다.

| 계약 | 쓰는 쪽 | 읽는 쪽 | 변경 |
| --- | --- | --- | --- |
| `purplex-rules.dll` C ABI (4.1절) | `purplex-rules/core/purplex_rules.h` + 같은 폴더의 내보내기 구현 | 에이전트 `purplex-agent/src/Purplex.Agent.Infrastructure/Rules/`의 `*NativeMethods.cs`와 래퍼. Phase 2·3부터 `purplex-ldap/host`·`purplex-rpc/host`(RULE-002 함수 경유) | 확장(함수 12개 추가, 기존 6개 의미 중 BR-6 대체) |
| 정규화 JSON 바이트 (4.3절) | `purplex-rules/core`(정규화) | 에이전트(공유 메모리에 그대로 씀, Phase 2·3), 후킹 DLL(재읽기·컴파일, RULE-002) | 신설 |
| 문서 해시 (BR-59) | `purplex-rules/core` | 에이전트(Phase 2 `config_updated` 비교), 후킹 DLL(이벤트 `RulesetHash`, Phase 2·3) | 신설 |
| 오류·경고 문구 (4.4절) | `purplex-rules/core` | 에이전트 로그, `validate` 명령, 포털 `validation_errors`(Phase 5) | 신설(NFR-10: 한 번 정하면 계약) |
| `validate` 명령 출력 (BR-71) | `Purplex.Agent.Service` | 운영자, 운영 스크립트 | 확장(경고 줄) |
| `contracts/rules/` fixture (4.5절) | test-engineer가 작성 | `purplex-rules-tests`, `Purplex.Agent.Core.Tests` | 확장 |
| 정규화 입력: 기본 시각·SID 표 (4.1절 구조체) | 에이전트(Phase 2 어댑터가 OS 조회) | `purplex-rules.dll` | 신설 |

공유 메모리 머리말, 이벤트 파이프 NDJSON, `config_updated`/`config_rejected`, `LdapHookConfig`, `injection` 출력, 설정 키는 바꾸지 않습니다.

### 4.1 C ABI 추가분 — 승인 지점

```c
/* 조회 목록 원소 종류 (int32_t) */
#define PURPLEX_RULES_LOOKUP_ACCOUNT_NAME 1   /* LDAP groups·except.groups의 이름 */
#define PURPLEX_RULES_LOOKUP_SDDL_ALIAS   2   /* RPC·내장 필터 sid의 SDDL 별칭 */

typedef struct PurplexRulesSidEntry {
    const char* name;   /* UTF-8, NUL 종료. 조회 목록 값과 바이트가 같아야 쓰임 */
    const char* sid;    /* UTF-8, NUL 종료. SID 문자열(BR-45) */
} PurplexRulesSidEntry;                       /* x64: 16바이트 */

typedef struct PurplexRulesNormalizeInput {
    PurplexRulesInput document;               /* 오프셋 0, 24바이트(AGT-001) */
    int64_t default_updated_at;               /* 오프셋 24. Unix 초(UTC). metadata.updatedAt이 없을 때 */
    const PurplexRulesSidEntry* sid_entries;  /* 오프셋 32 */
    size_t sid_entry_count;                   /* 오프셋 40 */
} PurplexRulesNormalizeInput;                 /* x64: 48바이트 */

int32_t        purplex_rules_normalize(const PurplexRulesNormalizeInput* input, PurplexRulesResult** result);
size_t         purplex_rules_result_warning_count(const PurplexRulesResult* result);
const char*    purplex_rules_result_warning(const PurplexRulesResult* result, size_t index);
int32_t        purplex_rules_result_kind(const PurplexRulesResult* result);         /* PURPLEX_RULES_KIND_*, 거부·NULL이면 0 */
const char*    purplex_rules_result_version(const PurplexRulesResult* result);      /* metadata.version, 없으면 NULL */
size_t         purplex_rules_result_rule_count(const PurplexRulesResult* result);
size_t         purplex_rules_result_lookup_count(const PurplexRulesResult* result);
const char*    purplex_rules_result_lookup_name(const PurplexRulesResult* result, size_t index);
int32_t        purplex_rules_result_lookup_kind(const PurplexRulesResult* result, size_t index); /* 범위 밖 0 */
const uint8_t* purplex_rules_result_canonical_bytes(const PurplexRulesResult* result);  /* NUL 종료 아님 */
size_t         purplex_rules_result_canonical_length(const PurplexRulesResult* result);
uint64_t       purplex_rules_result_hash(const PurplexRulesResult* result);
```

- 모든 함수에 `PURPLEX_RULES_API`·`PURPLEX_RULES_CALL`을 붙입니다(AGT-001 4.1절). 구조체 배치도 ABI의 일부입니다.
- 호출 흐름은 세 단계입니다(Q2). ②가 실패한 이름은 표에서 뺍니다.
  - ① 에이전트가 `validate`를 부르거나 `normalize`를 빈 표로 불러 조회 목록을 얻습니다.
  - ② 에이전트가 OS로 조회합니다(이 스펙 범위 밖).
  - ③ 에이전트가 `normalize`에 SID 표를 넣어 정규화 바이트와 해시를 받습니다.
- `purplex_rules_validate`는 정규화 바이트와 해시를 만들지 않습니다(BR-65).
- 재읽기(3.9절)는 내보내지 않습니다. 후킹 DLL은 RULE-002의 정책 컴파일 함수로 재읽기를 씁니다. 테스트는 순수 코어를 직접 부릅니다.

### 4.2 JSON 읽기 구현 (Q1 권장안)

`purplex-rules/core`에 RFC 8259 전용 엄격 읽기를 직접 둡니다(외부 라이브러리·`third_party/` 없음). 근거는 Q1에 있습니다. 다른 안을 고르면 `third_party/` 추가는 메인 세션이나 사람이 합니다(에이전트 편집 금지 경로). 그때는 13.4 "새 vendored 의존성" 결정 지점이 됩니다. vendored는 외부 코드를 저장소 안에 복사해 둔 것입니다.

### 4.3 정규화 JSON 바이트 형식 (Q3 권장안)

- 전체 모양: 한 줄이고 공백이 없습니다(토큰 사이에 공백·줄바꿈 없음). 끝 줄바꿈과 BOM이 없고 UTF-8입니다.
- 문자열: RFC 8785(JCS, JSON을 바이트까지 통일해 적는 표준) 3.2.2.2 규칙을 따릅니다.
  - `"`는 `\"`로, `\`는 `\\`로 적습니다.
  - U+0008·0009·000A·000C·000D는 차례대로 `\b` `\t` `\n` `\f` `\r`로 적습니다.
  - 나머지 U+0000~U+001F는 `\u00xx`(소문자 16진수)로 적습니다.
  - 그 밖의 모든 글자(`/`, U+007F, 한글, U+2028, 보조 평면)는 UTF-8 그대로 적습니다.
- 숫자: `opnum`과 `settings.inputLimits`의 값만 있으며 앞자리 0이 없는 십진수로 적습니다.
- 키 순서(스키마 고정 순서, 사전순 아님):
  - 최상위: `apiVersion`, `kind`, `metadata`, `settings`(LdapRuleSet만), `rules`
  - `metadata`: `version`(문자열 또는 `null`, 항상), `updatedAt`(항상), `description`(있을 때만)
  - `settings`: `debug`(LdapRuleSet은 항상, 기본 `false`), `inputLimits`(기본값과 다른 항목이 있을 때만, LDAP-008 BR-11)
  - `settings.inputLimits`: `maxFieldBytes`, `maxFilterDepth`, `maxFilterItems`, `maxFilterBytes`, `maxAttributeCount`, `maxAttributeBytes` 순서이며 기본값과 다른 항목만 적음
  - 규칙: `name`(있을 때만), `description`(있을 때만), `action`(항상), `audit`(항상), `verbose`(RpcRuleSet은 항상, 기본 `false`), `match`(남은 조건이 있을 때만), `except`(남은 조건이 있을 때만)
  - LDAP `match`: `operations`, `ips`, `users`, `groups`, `dn`, `attributes`, `oid`, `filter`, `scope`
  - RPC `match`: `uuid`, `opnum`, `ip`, `protocol`, `sid`
  - `except`: `users`, `groups`, `ips`
- 목록 원소는 쓴 순서 그대로, 중복도 그대로 둡니다(값 정렬·중복 제거 없음).
- 아래는 고정 예시입니다. 기본 시각은 `1793750400` = `2026-11-04T00:00:00Z`, SID 표는 4.5절 `normalize-context.tsv`입니다.

`contracts/rules/ldap-empty.json`의 정규화 결과(149바이트):

```json
{"apiVersion":"purplex/v1","kind":"LdapRuleSet","metadata":{"version":null,"updatedAt":"2026-11-04T00:00:00Z"},"settings":{"debug":false},"rules":[]}
```

`contracts/rules/rpc-empty.json`의 정규화 결과:

```json
{"apiVersion":"purplex/v1","kind":"RpcRuleSet","metadata":{"version":null,"updatedAt":"2026-11-04T00:00:00Z"},"rules":[]}
```

부록 B.1.1의 정규화 결과:

```json
{"apiVersion":"purplex/v1","kind":"LdapRuleSet","metadata":{"version":"2026.11.02-1","updatedAt":"2026-11-02T09:00:00Z","description":"본사 DC 기본 LDAP 보호 정책"},"settings":{"debug":false},"rules":[{"name":"LAPS 비밀번호 읽기 차단","description":"LAPS 관리자 그룹만 로컬 관리자 비밀번호를 읽을 수 있다","action":"block","audit":true,"match":{"operations":["search"],"attributes":["ms-Mcs-AdmPwd","msLAPS-Password","msLAPS-EncryptedPassword"]},"except":{"groups":["S-1-5-21-1111111111-2222222222-3333333333-1105"]}},{"name":"Shadow Credentials 차단","description":"msDS-KeyCredentialLink 변경은 Entra Connect 서비스 계정만 허용","action":"block","audit":true,"match":{"operations":["modify"],"attributes":["msDS-KeyCredentialLink"]},"except":{"users":["CORP\\svc-entraconnect"]}}]}
```

부록 B.2.1의 정규화 결과(`updatedAt`이 없어 기본 시각을 씁니다):

```json
{"apiVersion":"purplex/v1","kind":"RpcRuleSet","metadata":{"version":"2026.11.02-1","updatedAt":"2026-11-04T00:00:00Z","description":"복제 요청은 도메인 컨트롤러끼리만"},"rules":[{"name":"DRSUAPI 복제 허용 - 도메인 컨트롤러","action":"allow","audit":false,"verbose":false,"match":{"uuid":"e3514235-4b06-11d1-ab04-00c04fc2dcd2","opnum":3,"sid":"S-1-5-21-1111111111-2222222222-3333333333-516"}},{"name":"DCSync 차단","action":"block","audit":true,"verbose":false,"match":{"uuid":"e3514235-4b06-11d1-ab04-00c04fc2dcd2","opnum":3}}]}
```

### 4.4 오류·경고 문구 (계약, 글자 그대로)

이 절의 문구는 포털과 운영자에게 그대로 보이고, 테스트가 같은 글자를 비교합니다. 그래서 표의 문구는 계약입니다. `<값>`처럼 꺾쇠로 쓴 자리에 들어가는 값은 BR-4를 따릅니다.

#### 4.4.1 1단계 문법 (`offset <n>: <이유>`)

| 상황 | 이유 |
| --- | --- |
| 길이 0 | `문서가 비어 있습니다` (AGT-001) |
| 1MB 초과 | `문서 크기가 상한 1048576바이트를 넘었습니다 (<length>바이트)` (AGT-001, n=1048576) |
| UTF-16 BOM | `UTF-8 문서가 아닙니다 (UTF-16 BOM)` |
| 잘못된 UTF-8 | `잘못된 UTF-8 바이트입니다` |
| 주석 | `주석은 사용할 수 없습니다` |
| 후행 쉼표 | `후행 쉼표는 사용할 수 없습니다` |
| 작은따옴표 | `문자열은 큰따옴표로 감싸야 합니다` |
| 잘못된 이스케이프 | `잘못된 이스케이프입니다 (\<글자>)` |
| 짝 없는 서로게이트 | `짝이 없는 서로게이트 이스케이프입니다` |
| `\u0000` | `문자열 안에 U+0000을 쓸 수 없습니다` |
| 이스케이프 없이 그대로 쓴 제어 문자 | `문자열 안에 제어 문자를 그대로 쓸 수 없습니다` |
| 숫자 앞자리 0 | `숫자 앞자리에 0을 쓸 수 없습니다` |
| `NaN`·`Infinity`·`-Infinity` | `NaN·Infinity는 사용할 수 없습니다` |
| 그 밖의 잘못된 숫자(`1.`, `-`, `1e`) | `잘못된 숫자 표기입니다` |
| 글자로 시작하는 그 밖의 값(`tru`, `True`, `hello`) | `잘못된 리터럴입니다 (true, false, null만 쓸 수 있습니다)` |
| 문서 뒤 다른 내용 | `문서 뒤에 다른 내용이 있습니다` |
| 중간에 끝남(공백만 포함) | `문서가 중간에 끝났습니다` (n=입력 길이) |
| 깊이 33 | `중첩 깊이가 상한 32를 넘었습니다` |
| 그 밖의 예상하지 못한 바이트(`[1 2]`의 `2`, 객체 키 자리의 숫자) | `예상하지 못한 문자입니다 (<글자>)` (출력 가능한 ASCII는 그 글자, 그 밖은 `U+XXXX`) |

#### 4.4.2 2~6단계 (`<위치>: <이유>`)

| 단계 | 이유 |
| --- | --- |
| 2 | `최상위는 JSON 객체여야 합니다 (<타입>)` (위치 `문서`) |
| 2 | `필수 키가 없습니다` (`apiVersion`, `kind`, `rules`) |
| 2 | `알 수 없는 형식 버전입니다 (<값>)` (`apiVersion`) |
| 2 | `알 수 없는 문서 종류입니다 (<값>)` (`kind`) |
| 2 | `LDAP 규칙 배포에는 LdapRuleSet 문서가 필요합니다 (<kind>)` / `RPC 규칙 배포에는 RpcRuleSet 문서가 필요합니다 (<kind>)` / `Windows 내장 RPC 필터 파일에는 RpcPlatformFilterSet 문서가 필요합니다 (<kind>)` (`kind`, 기대 kind 1/2/3) |
| 2 | `규칙 수가 상한 8192개를 넘었습니다 (<n>개)` (`rules`) |
| 2·3 | `같은 객체 안에 키가 두 번 있습니다` |
| 2·3 | `타입이 맞지 않습니다 (기대 <타입>, 실제 <타입>)` (기대 타입에는 `정수`도 있음) |
| 3 | `알 수 없는 키입니다` / `<kind>에서는 사용할 수 없는 키입니다` |
| 3 | `allow 또는 block이어야 합니다 (<값>)` / `true, false, "on", "off" 중 하나여야 합니다 (<값>)` |
| 3 | `이름에 줄바꿈을 쓸 수 없습니다` |
| 3 | `빈 문자열은 사용할 수 없습니다` / `빈 문자열은 사용할 수 없습니다 (조건이 없으면 키를 빼세요)` |
| 3 | `"*"는 다른 값과 함께 쓸 수 없습니다 ("*"만 쓰거나 키를 빼세요)` / `RPC 조건에는 "*"를 쓸 수 없습니다 (조건이 없으면 키를 빼세요)` |
| 3 | `알 수 없는 작업입니다 (<값>)` / `base, one, subtree 중 하나여야 합니다 (<값>)` |
| 3 | `IPv4 주소에 앞자리 0을 쓸 수 없습니다 (<값>)` / `IPv6 존(%) 표기는 쓸 수 없습니다 (<값>)` / `IPv4 대응 IPv6 주소는 IPv4로 쓰세요 (<값>)` / `CIDR 접두 길이가 범위를 벗어났습니다 (<값>)` / `IP 주소나 CIDR 형식이 아닙니다 (<값>)` |
| 3 | `UUID 형식이 아닙니다` / `정수가 아닙니다 (<토큰>)` / `0~65535 범위를 벗어났습니다 (<토큰>)` / `값 안에 공백을 쓸 수 없습니다 (<값>)` / `ncacn_ip_tcp, ncacn_np, ncacn_http, ncalrpc, remote 중 하나여야 합니다 (<값>)` / `SID 문자열이나 알려진 SDDL 별칭이 아닙니다 (<값>)` |
| 3 | `정수가 아닙니다 (<토큰>)` / `<최소>~<최대> 범위를 벗어났습니다 (<토큰>)` (`settings.inputLimits.<키>`, 범위 값은 LDAP-008 BR-1 표) |
| 3 | `ISO 8601 시각 형식이 아닙니다 (<값>)` (`metadata.updatedAt`) |
| 4 | `조건 없는 allow 규칙은 모든 block을 무력화하므로 허용하지 않습니다` / `LDAP allow 규칙에는 users·groups·ips 중 하나 이상이 필요합니다` / `except는 block 규칙에서만 사용할 수 있습니다` |
| 6 | `SID로 바꾸지 못했습니다 (<별칭>)` / `크기가 상한 1048576바이트를 넘었습니다 (<n>바이트)` (위치 `정규화 문서`) |
| 재읽기 | `정규화 문서가 아닙니다 (offset <n>에서 다름)` (위치 `문서`) |
| 상한 | `오류가 100개를 넘어 나머지를 생략했습니다 (모두 <n>개)` (위치 `문서`) |

경고 문구는 다음과 같습니다: `deny를 block으로 바꿔 적용합니다`, `'<이름>' 이름이 rules[<i>]과 겹칩니다`, `검색 조건식을 해석하지 못해 글자 포함 비교로 대신합니다`, `그룹 이름을 SID로 바꾸지 못해 아무에게도 맞지 않습니다 (<이름>)`, `경고가 100개를 넘어 나머지를 생략했습니다 (모두 <n>개)`.

### 4.5 `contracts/rules/` fixture

fixture 파일은 기존 규칙을 그대로 따릅니다. UTF-8 BOM이 없고, 줄 끝은 LF이고, 마지막 줄바꿈이 하나 있습니다. 읽는 쪽은 CRLF를 LF로 바꾸고 끝 줄바꿈을 지웁니다. 기대값 파일(`.canonical.json`, `.hash`)의 내용은 끝 줄바꿈을 뺀 바이트입니다.

| 경로 | 내용 |
| --- | --- |
| `ldap-empty.json`, `rpc-empty.json` | 기존 입력(그대로) |
| `ldap-empty.canonical.json`, `ldap-empty.hash`, `rpc-empty.canonical.json`, `rpc-empty.hash` | 4.3절 고정 예시와 그 해시 |
| `normalize-context.tsv` | 정규화 입력. 첫 줄 `updatedAt<TAB>1793750400`, 그 뒤 `sid<TAB><이름><TAB><SID>` 줄들: `CORP\LAPS Readers`→`S-1-5-21-1111111111-2222222222-3333333333-1105`, `CORP\SPN Admins`→`…-1106`, `CORP\Domain Admins`→`…-512`, `DA`→`…-512`, `DD`→`…-516` |
| `appendix-b/manifest.tsv` | 한 줄에 `<id><TAB><기대 kind 0~3><TAB>accepted\|rejected` |
| `appendix-b/<id>.json` | 입력(아래 만드는 법) |
| `appendix-b/<id>.canonical.json`, `.hash`, `.summary.txt`, `.lookups.txt`, `.warnings.txt` | 통과 예시의 기대값. `.hash`는 16자리 소문자 16진수, `.summary.txt`는 `kind=<kind>`·`version=<값 또는 null>`·`rules=<n>` 세 줄, `.lookups.txt`는 `<종류 1\|2><TAB><값>` 줄들, 비면 빈 파일 |
| `appendix-b/<id>.errors.txt` | 거부 예시의 기대 오류(한 줄에 하나, 순서대로) |
| `extra/ldap-variant-a.json`, `extra/ldap-variant-b.json`, `extra/ldap-variant.canonical.json`, `extra/ldap-variant.hash` | 표기만 다른 두 문서(공백·키 순서·`"*"`·`action` 대소문자·`"on"`·이스케이프)와 둘이 같아야 할 정규화 바이트·해시 |
| `extra/ldap-unresolved-group.json`, `.canonical.json`, `.warnings.txt` | SID 표에 없는 그룹 `CORP\Ghost Group`(경고, 이름이 남은 정규화 문서) |
| `extra/ldap-warnings.json`, `.warnings.txt` | `deny`·이름 중복(경고) |
| `extra/rpc-alias-unresolved.json`, `.errors.txt` | 표에 없는 RPC 별칭 `CA`(정규화 거부) |
| `ldap-install-default.json` | 설치 때 만드는 `ldap-rules.json` 바이트. 정규화 결과와 해시는 `ldap-empty`와 같음(LDAP-008) |
| `extra/ldap-input-limits.*`, `extra/ldap-input-limits-rejected.*`, `extra/rpc-input-limits.*`, `extra/platform-input-limits.*` | 입력 상한의 정규화 결과와 거부 오류(LDAP-008 4.3절) |

`<id>`: `b1-1`~`b1-10`, `b2-1`~`b2-9`, `b3`, `b4-1`, `b4-2`, `b4-3`, `b4-4`, `b4-2a`(= B.4의 (2-1)), `b4-4a`(= B.4의 (4-1)), `b4-5`, `b4-6`, `b4-7`. 입력을 만드는 법:

- B.1.1·B.2.1·B.3, B.4 (7)은 PRD 문서 그대로입니다. B.1.1에는 `settings.inputLimits` 기본값 여섯 개가 적혀 있습니다(LDAP-008).
- 규칙 조각(B.1.2~B.1.10)·`rules`만 있는 조각(B.2.2~B.2.9)과 `apiVersion`·`kind`가 모두 없는 B.4 (1)(3)(4)는 아래 감싸기로 만듭니다(B.4 (1)(3)(4)와 B.1은 `LdapRuleSet`, B.2는 `RpcRuleSet`).
- B.4 (2)(2-1)(4-1)(5)는 PRD 문서에 `apiVersion`이 없어 그대로면 문서 머리 단계에서 멈추므로, 여는 `{` 바로 뒤에 `"apiVersion": "purplex/v1",`만 더합니다.
- B.4 (6)은 PRD에 적힌 한 줄 그대로(감싸지 않음, 문법 단계에서 거부)이며, 쉼표의 실제 위치는 offset 60입니다(승인 때 PRD도 offset 60으로 고침).
- B.4 (7)은 기대 kind 1로, 나머지는 기대 kind 0으로 검증합니다.

```json
{
  "apiVersion": "purplex/v1",
  "kind": "<kind>",
  "rules": [
    <조각의 규칙 객체를 쓴 그대로>
  ]
}
```

`.hash`는 test-engineer가 `.canonical.json` 바이트에서 독립 계산(예: PowerShell)해 적습니다.

### 4.6 SDDL 별칭 목록 (BR-46, Q16)

`AA AC AN AO AP AS AU BA BG BO BU CA CD CG CN CO CY DA DC DD DG DU EA ED EK ER ES HA HI IS IU KA LA LG LS LU LW ME MP MU NO NS NU OW PA PO PS PU RA RC RD RE RM RO RS RU SA SI SO SS SU SY UD WD WR` (Windows 문서 "SID Strings"의 2글자 별칭). Windows SDK 10.0.26100.0의 `sddl.h`와 대조했습니다. 목록의 65개는 모두 `sddl.h`에 있습니다. `sddl.h`에 있는 `MS`·`HO`·`SH`는 받는 입력이 넓어지므로 넣지 않았습니다.

## 5. 비기능·안전

- **LSASS 안**: 재읽기(3.9절)와 그것을 쓰는 RULE-002 컴파일은 LSASS·RPC 프로세스의 규칙 수신 스레드에서 돕니다. 그래서 다음을 지킵니다.
  - 입력이 무엇이든 예외가 내보낸 함수 밖으로 나가지 않습니다(AGT-001 BR-8).
  - 재귀 깊이는 32로 묶입니다(BR-11, 검색 조건식도 BR-35).
  - 규칙 수(8,192)와 크기(1MB)에 상한이 있습니다.
  - 전역 가변 상태가 없습니다.
- **SEH**: SEH(접근 위반 같은 Windows 구조적 예외)는 잡지 않습니다(AGT-001 Q10 유지, Q8). 퍼징(S-38)과 최악 입력(S-39)으로 접근 위반이 없음을 보입니다.
- **fail 방향**: 문제가 났을 때 허용 쪽으로 갈지 차단 쪽으로 갈지를 새로 정하거나 바꾸지 않습니다.
  - 검증과 재읽기가 실패하면 PRD 5.11대로 "문서 전체 거부, 이전 규칙 유지"입니다. 이전 규칙을 유지하는 일은 호출자의 몫입니다.
  - Q12 권장안(다시 정규화해도 바이트가 그대로인지 확인)은 PRD 최소안보다 더 많이 거부하지만 방향은 같습니다(이전 규칙 유지).
  - SID로 못 바꾼 LDAP 그룹은 아무에게도 안 맞습니다(PRD 5.11 "경고 로그"). 그래서 allow와 면제는 좁아지고, block은 그 그룹에 안 걸립니다.
- **보안**: 규칙 문서의 자유 텍스트(`name`, `description`)는 항상 문자열로만 다룹니다. 오류 문구에 문서 값을 넣을 때는 64글자로 자르고 제어 문자를 이스케이프합니다(BR-4). 포털 토큰은 이 스펙과 무관합니다.
- **성능**: 1MB 최악 입력(깊이, 긴 문자열, 규칙 8,192개)의 검증·정규화·재읽기가 Release에서 각각 1초 안에 끝나야 합니다(S-39). 퍼징 고정 횟수는 게이트에서 60초 안에 끝나야 합니다(S-38, Q21).
- **메모리**: 정규화 바이트는 결과 개체가 가지며 상한은 1MB입니다. 오류와 경고의 상한은 각 100개+요약 1줄입니다.
- **결정성**: 정규화 바이트와 해시는 실행 환경(로캘, 스레드, 빌드 구성)에 따라 달라지지 않습니다.

## 6. 수락 기준

수락 기준(AC)은 일이 끝났다고 말할 수 있는 조건입니다. 각 줄 끝의 화살표는 그 기준을 확인하는 시나리오를 가리킵니다.

문법 (네이티브)

- AC-1: 4.4.1절의 문법 오류가 각각 정해진 위치와 문구 하나로 거부됩니다. B.4(6) 한 줄 문서는 `offset 60: 후행 쉼표는 사용할 수 없습니다`입니다 → S-01, S-45
- AC-2: UTF-8 BOM 문서는 통과하고 위치는 BOM을 포함해 셉니다. UTF-16 BOM과 잘못된 UTF-8은 정해진 위치와 문구로 거부됩니다 → S-02
- AC-3: 깊이 32에는 깊이 오류가 없고, 33은 `offset <33번째 여는 괄호>: 중첩 깊이가 상한 32를 넘었습니다`입니다. 규칙 8,192개는 통과하고 8,193개는 `rules: 규칙 수가 상한 8192개를 넘었습니다 (8193개)`입니다 → S-03

머리·구조·값 (네이티브)

- AC-4: 문서 머리 오류가 BR-13~16 문구로 고정 순서에 나옵니다. kind 불일치(B.4(7))는 기대 kind별 문구로 나옵니다 → S-04, S-45
- AC-5: 모르는 키·다른 종류의 키·중복 키·타입 불일치가 BR-17~20 문구로 나옵니다(B.4(3), B.4(5)의 `except`) → S-05, S-06, S-07, S-45
- AC-6: `action`·`audit`의 받는 값·기본값·정규화 값·거부 문구·`deny` 경고가 BR-21·22대로입니다 → S-08
- AC-7: `operations`·`scope` 값을 BR-31·32대로 받거나 거부합니다(원본이 받던 `one level`과 모르는 작업은 거부) → S-09
- AC-8: "조건 없음" 표기는 모두 정규화 문서에서 키째 빠집니다. `"*"` 섞기·RPC `"*"`·빈 문자열은 BR-24·28·30 문구로 거부됩니다(B.4(4), B.4(4-1)) → S-10, S-11, S-12, S-45
- AC-9: IP·CIDR 값을 BR-36~40대로 받거나 거부하고, 정규화 문서에 표준 표기로 적습니다 → S-13
- AC-10: RPC·내장 필터 값(`uuid`·`opnum`·`protocol`·`sid`, 공백)이 BR-41~46대로입니다(B.4(5)) → S-14, S-45
- AC-11: `name` 줄바꿈은 거부되고 이름 중복은 경고가 됩니다. `metadata.updatedAt`·`version`은 BR-25·26·55대로입니다 → S-15, S-16
- AC-12: 조건 없는 allow와 대상 없는 LDAP allow는 BR-47 문구로 거부되고(B.4(1), B.4(2)), 조건 없는 block은 통과합니다 → S-17, S-45
- AC-13: 단계 순서(BR-1), 문서 순서, 오류·경고 100개 상한, 값 표시 길이와 제어 문자 이스케이프(BR-4)가 지켜집니다(B.4(5)의 세 오류 순서) → S-18, S-19, S-45
- AC-14: 경고 목록(deny, 이름 중복, 검색 조건식, SID로 못 바꾼 그룹)이 통과한 결과에만 정해진 문구로 있습니다 → S-20, S-33, S-46
요약·조회 목록·정규화·해시 (네이티브)

- AC-15: 요약(kind, version, 규칙 수)과 조회 목록이 BR-50·51대로입니다 → S-21, S-22
- AC-16: SID 표가 BR-52~54대로 반영되고, 표에 없는 RPC 별칭은 거부됩니다 → S-23, S-46
- AC-17: `ldap-empty`·`rpc-empty`·B.1.1·B.2.1의 정규화 바이트가 4.3절 예시와 바이트까지 같습니다 → S-24
- AC-18: 표기만 다른 입력이 같은 정규화 바이트와 해시가 됩니다. 문자열 이스케이프는 4.3절대로이고, 정규화 결과는 다시 정규화해도 바이트가 그대로입니다 → S-25, S-26, S-27
- AC-19: 정규화 결과가 1MB를 넘으면 `정규화 문서: 크기가 상한 1048576바이트를 넘었습니다 (<n>바이트)`로 거부됩니다 → S-28
- AC-20: 해시 함수가 FNV-1a 64 기준 벡터(`""`→`cbf29ce484222325`, `"a"`→`af63dc4c8601ec8c`, `"foobar"`→`85944171f73967e8`)와 같고, 결과 해시는 정규화 바이트의 해시입니다 → S-29, S-30
- AC-21: 검색 조건식이 BR-35대로 해석되고, 상한(깊이 32, 항목 512)을 넘거나 문법이 틀리면 경고만 남습니다 → S-33

ABI·재읽기·퍼징 (네이티브)

- AC-22: `purplex_rules_normalize` 인수 오류는 상태 -1이고, 새 조회 함수는 NULL과 범위 밖에 안전합니다 → S-31, S-32
- AC-23: 재읽기가 정규화 결과를 받습니다. 정규화 문서가 아닌 입력·상한 초과·다른 kind는 정해진 이유로 거부하고, LDAP 그룹 이름은 받고 RPC 별칭은 거부합니다 → S-34, S-35, S-36, S-37
- AC-24: 고정 시드 퍼징에서 모든 호출이 상태 0과 결과 개체를 돌려줍니다. 통과한 결과는 다시 정규화해도 바이트가 그대로이고 재읽기도 통과합니다. 최악 입력은 각각 1초 안에 끝납니다 → S-38, S-39
- AC-25: Phase 0 임시 규칙이 없어져 빈 객체와 JSON 아닌 문서가 거부되고, AGT-001 S-02·S-03·S-05의 기대는 그대로 성립합니다 → S-40

에이전트 (C#)와 계약

- AC-26: C# 래퍼가 판정·오류·경고·요약·조회 목록·정규화 바이트·해시를 DLL과 같은 값으로 받습니다. 기본 시각은 UTC Unix 초(1초 미만 내림)로 넘기고, 실패 상태는 BR-70 메시지로 바꿉니다 → S-41, S-42, S-43, S-48
- AC-27: 부록 B 통과 예시는 C#·C++ 양쪽에서 같은 정규화 바이트·해시·요약·조회 목록·경고(없음)입니다. B.4 거부 예시는 양쪽에서 `errors.txt`와 같은 오류 목록입니다 → S-44, S-45
- AC-28: `extra/` fixture(표기 변형 쌍, 경고, 정규화 거부)의 결과가 양쪽에서 같습니다 → S-46
- AC-29: `validate` 명령이 경고 줄을 BR-71대로 더하고, 종료 코드는 AGT-001 그대로입니다 → S-47
- AC-30: allow 규칙에 `except`의 남은 항목이 있으면 BR-47 문구로 거부되고, 재읽기도 같은 문서를 적용하지 않습니다. 남은 항목이 없으면 통과합니다. 부록 B.4 (2-1) 예시는 양쪽에서 같은 오류입니다 → S-45, S-49, S-50

## 7. 영향 경계와 담당

| 경계 | 담당 | 테스트 프로젝트 |
| --- | --- | --- |
| `purplex-rules/core`: 엄격 JSON 읽기, 검증 5단계, 값 해석(IP·UUID·SID·시각·검색 조건식 문법), 정규화·해시, 재읽기 | native-engineer | `purplex-rules-tests` (+ Tests 표대로 `Purplex.Agent.Core.Tests`·`Service.Tests`) |
| `purplex-rules/core` 내보내기(4.1절), `purplex-rules/CMakeLists.txt`(순수 코어를 테스트 exe가 직접 링크할 수 있게. RULE-002의 할당 관찰에도 필요) | native-engineer | `purplex-rules-tests` |
| `purplex-agent/src/Purplex.Agent.Core/Rules`: 검증 포트(정규화 포트는 아래 "정규화 포트의 위치"), 결과 모델(경고·요약·조회 목록·정규화 바이트·해시), 기본 시각 변환, `validate` 출력 줄 규칙 | core-engineer | `Purplex.Agent.Core.Tests` + Architecture |
| `purplex-agent/src/Purplex.Agent.Infrastructure/Rules`: 새 내보내기 바인딩, SID 표 마샬링, 정규화 호출(구체 타입) | adapter-engineer | `Purplex.Agent.Core.Tests` + Architecture |
| `purplex-agent/src/Purplex.Agent.Service`: `validate` 명령 경고 줄 | adapter-engineer | `Purplex.Agent.Service.Tests` |
| `contracts/rules/`(4.5절), 양쪽 fixture 테스트 | test-engineer | `purplex-rules-tests` + `Purplex.Agent.Core.Tests` |
| 기준 문서: `docs/dev/rule-format.md`, `docs/dev/rule-semantics.md`(3.4.2·3.6절), `docs/dev/rules-abi.md`, `contracts/rules/README.md`(BR-6 문단), PRD 7장 "규칙 해석 DLL" 행 함수 목록 | 구현 PR(implemented 때) | `tools/check-spec-trace.ps1` |

정규화 포트의 위치(2026-11-04 리뷰 반영): 포트는 Core가 필요한 기능을 선언한 C# 인터페이스입니다. Phase 1에서는 정규화 포트를 Core에 **두지 않습니다**. 이유와 범위는 다음과 같습니다.

- Phase 1 제품 코드에는 정규화를 부르는 곳이 없습니다(`validate` 명령은 BR-71대로 검증 포트만 씀). Core에도 정규화의 소비자가 없습니다.
- 정규화는 Infrastructure의 구체 타입에만 있고, C# 래퍼 테스트와 fixture 계약 테스트가 그 타입을 직접 부릅니다.
- Core 소비자(포털 동기화·공유 메모리 게시)가 생기는 Phase에서 그 Phase 스펙이 Core에 정규화 포트를 도입합니다. 그 전까지 Core·Service 제품 코드는 Infrastructure의 구체 정규화 타입에 기대지 않습니다.
- Core의 정규화 입력·결과 모델(기본 시각·SID 표, 판정·오류·정규화 바이트·해시)은 그대로 Core에 둡니다.

이 스펙이 다른 곳에 남기는 변경(메인 세션이 같은 PR에서 처리 권장):

1. **AGT-001 기대값 갱신(스펙 변경)**: S-36(@manual)의 "purplex-rules.dll은 `purplex_rules_`로 시작하는 함수 6개를 내보낸다"가 18개(RULE-002까지 합치면 RULE-002 4.1절 수)로 바뀝니다. AGT-001 변경 이력과 `docs/e2e-test-scenario.md` 해당 행을 고칩니다. BR-6은 이 스펙이 대체한다는 한 줄을 AGT-001 이력에 남깁니다.
2. **PRD 문구 불일치**: B.4(1) 오류 문구(Q11), B.4(5)와 A.8 단계 순서(Q10), B.4(6) `offset 48`(실제 60), B.4 (1)~(5)의 `apiVersion` 생략(fixture는 4.5절대로 보충)이 어긋났습니다. 승인 때 메인 세션이 PRD A.8·B.4를 고쳤습니다(변경 이력).
3. **`docs/specs/README.md` 표**: 이 스펙과 RULE-002 줄을 더합니다. 이번 위임에서 이 파일은 수정 금지로 받았으므로 메인 세션이 맡습니다.
4. 게이트 시간: 퍼징 고정 횟수(Q21)가 `purplex-rules-tests` 실행 시간을 늘립니다.

## 8. 승인 지점

`docs/harness-guide.md` 13.4절 "기록하고 진행하는 결정 지점"에 해당하는 항목은 다음과 같습니다.

1. **스펙 승인**(이 문서와 `scenarios.md`): 승인 전에는 테스트와 구현을 시작하지 않습니다.
2. **경계 계약 변경**: 아래 항목이 바뀝니다.
   - 4.1절 C ABI(함수 12개·구조체 2개·상수 2개 추가, `purplex_rules_validate` 판정 의미 대체, ABI 버전 1 유지 Q13)
   - 4.3절 정규화 바이트 형식
   - BR-59 해시
   - 4.4절 오류·경고 문구(포털에 그대로 보임, NFR-10)
   - BR-71 `validate` 출력
   - 4.5절 fixture
3. **새 vendored 의존성**: Q1에서 라이브러리안을 고를 때만 해당합니다(권장안은 없음).
4. **테스트 기대값 변경**: AGT-001 S-36 내보내기 수(7절 1). AGT-001 BR-6 대체.
5. **판정 범위의 의도적 변경 확인**(PRD D-22·D-14·FR-RULE-14가 이미 결정): 원본이 받던 표기(`one level`, 모르는 작업, `"*"` 섞기, 빈 문자열, `log` 같은 audit)를 거부합니다. 시나리오 표에 "변경"으로 표시했습니다.
6. **재읽기 엄격도**(Q12): 후킹 DLL이 거부하는 문서의 범위를 정합니다(방향은 이전 규칙 유지로 같음). 최종 보고에서 따로 표시합니다.
7. **SEH 미포함**(Q8): 안전 방향 결정이라 최종 보고에 표시합니다.
8. git commit / push / PR: 사용자가 요청할 때만 합니다.

## 9. 확인 필요 질문

각 질문에 권장안과 근거를 적었습니다. 메인 세션이 권장안으로 결정하면 BR은 이미 그 안으로 쓰여 있습니다.

- **Q1. JSON 라이브러리(FR-RULE-29)** — 권장: **직접 작성한 RFC 8259 전용 엄격 읽기**(`purplex-rules/core`, 외부 의존 없음).
  - 기준별 비교:

    | 기준 | 직접 작성 | RapidJSON(SAX) | nlohmann/json | simdjson |
    | --- | --- | --- | --- | --- |
    | 중복 키 | 직접(필요한 만큼) | SAX 핸들러로 직접 | SAX로 직접(DOM은 뒤가 이김) | 직접(지원 없음) |
    | 오류 위치·한국어 문구 | 4.4.1절 그대로 | 오프셋 있음, 문구는 다시 매핑 | 바이트 위치 있음, 문구 다시 매핑 | 위치 정보 약함 |
    | 예외 없음 | 그렇게 만듦 | 기본 `assert`(재정의 필요) | 예외 기본, 끄면 `abort` | 오류 코드 가능 |
    | 깊이 상한 | 그렇게 만듦 | 반복 파서 + 핸들러로 셈 | 핸들러로 셈 | `max_depth` 있음 |
    | 정적 링크·라이선스 | 해당 없음 | 헤더 전용, MIT(이 2016년, 수정은 master에만) | 헤더 전용, MIT | Apache-2.0 |
    | 퍼징 | 쉬움(작은 표면) | 가능 | 가능(표면 큼) | 가능(패딩 요구) |
    | vendored 위치 | 없음 | `purplex-rules/third_party/`(에이전트 편집 금지 → 사람이 넣음) | 같음 | 같음 |
  - 근거: 어느 라이브러리든 중복 키·한국어 오류 문구·BOM·`\u0000`·깊이를 감싸는 코드를 따로 써야 해서 줄어드는 코드가 적습니다. RFC 8259 문법은 작습니다(값 7종). LSASS 안 코드에는 `assert`·`abort` 경로가 없어야 합니다. vendored 의존성이 없으면 13.4 결정 지점과 `third_party/` 편집 금지 우회 문제가 없습니다. PRD 10장 6항이 직접 구현을 허용합니다.
  - 위험: 문법 결함이 있을 수 있습니다. S-01·S-02 표와 퍼징(S-38)으로 줄입니다.
  - 대안: RapidJSON master 고정 커밋을 사람이 `purplex-rules/third_party/rapidjson/`에 넣고 SAX 핸들러로 감쌉니다.
- **Q2. SID 변환 흐름(FR-RULE-34)** — 권장: 4.1절 흐름입니다.
  - 흐름: 검증 결과의 조회 목록(값, 종류)을 받아 에이전트가 OS로 조회하고, 정규화 호출에 SID 표를 넘깁니다. 계정 이름은 LookupAccountName 계열로, SDDL 별칭은 별칭을 SID로 바꾸는 변환으로 조회합니다. 둘 다 Phase 2 어댑터의 일입니다.
  - `purplex-rules`는 별칭 **목록**(형식 검사용, 4.6절)만 알고, 도메인 SID와 별칭 값은 모릅니다.
  - 근거: 순수 로직을 유지합니다(FR-RULE-10, `check-native-deps`). 콜백(C#→네이티브→C# 역호출)보다 경계가 단순하고, 테스트에서 표 하나로 재현됩니다.
  - 대안: 정규화 중에 DLL이 에이전트 콜백을 부릅니다. 마샬링과 예외 경계가 늘어 권장하지 않습니다.
- **Q3. 정규화 바이트 형식** — 권장: 4.3절입니다. 한 줄로 압축하고, 끝 줄바꿈이 없고, 스키마 고정 키 순서와 JCS 문자열 이스케이프를 씁니다.
  - 기본값을 모두 명시합니다(`action`·`audit`·LDAP `settings.debug`·RPC `verbose`). `description`은 유지하고, `metadata.version`은 없으면 `null`로 적습니다.
  - updatedAt 기본값은 **에이전트가 입력 구조체로 넘기는 Unix 초**이고, 정규화 문서의 시각은 초 단위(소수 버림) UTC `Z`입니다.
  - 근거: 기본값을 명시하면 DLL과 판정 엔진이 기본값 규칙을 다시 갖지 않고, 정규화 문서를 사람이 읽을 때 규칙마다 `name`부터 나옵니다(맞은 규칙 JSON 이벤트 필드는 COLL-001에서 없앰). 사전순보다 스키마 순서가 PRD 예시와 같은 모양입니다.
  - 대안: 사전순 키(RFC 8785 그대로)입니다. 일반적이지만 `action`이 `name`보다 앞에 옵니다.
- **Q4. 해시** — 권장: FNV-1a 64비트(PRD 0.5 머리말과 같은 함수)를 정규화 바이트 전체에 `purplex-rules/core` 한 곳에서 계산합니다. 에이전트는 결과의 값을 씁니다(C#에서 다시 계산하지 않음). 표기는 16자리 소문자 16진수입니다.
  - Phase 2 주의(이 스펙 범위 밖): LDAP 공유 메모리 내용은 `LdapHookConfig`라서 머리말 해시(칸 바이트)와 규칙 묶음 해시(`ruleSet` 정규화 바이트)가 다릅니다. `ruleSet`은 정규화 바이트를 **그대로** 끼워 넣어 같은 바이트 구간의 해시가 이 해시와 같게 하기를 권장합니다.
- **Q5. 판정 엔진 호출 경계** — RULE-002 Q1에서 다룹니다(DoD "같은 판정 결과" 해석 포함).
- **Q6. 그룹 SID 재읽기 경계** — 권장: 재읽기는 값의 자리에 따라 다르게 다룹니다.
  - 정규화 문서에 남은 **LDAP 그룹 값이 SID 형식이 아니어도 받습니다**(FR-RULE-34 "아무에게도 안 맞음", RULE-002가 그 값을 안 맞는 표식으로 컴파일).
  - **RPC·내장 필터 `sid`가 SID가 아니면 거부**합니다(BR-54, "값 오류로 문서 전체 거부").
  - 5.3.8 "변환 실패 시 문서 전체 버림"은 IP·UUID·조건식 같은 **형식 변환**이 실패한 경우입니다. LDAP 그룹 이름은 형식 변환 대상이 아니라 "변환 못 한 값으로 남는 것이 정상"인 값이라서 둘이 겹치지 않습니다.
- **Q7. 규칙 수 상한** — 권장: 문서당 **8,192개**입니다. FR-RULE-25의 성능 목표 규칙 수와 같고, RULE-002의 규칙 번호 비트 묶음 폭입니다. 1MB 안에 최소 규칙이 2만 개 넘게 들어가므로 별도 상한이 필요합니다. 성능 측정 방법은 RULE-002 Q10에 있습니다.
- **Q8. SEH 포함 여부(FR-RULE-28 "모두 잡아")** — 권장: **C++ 예외만 잡고 SEH는 잡지 않습니다(AGT-001 결정 유지)**. 근거: LSASS 안에서 접근 위반을 삼키면 손상된 힙으로 계속 돌 수 있습니다. FR-RULE-28 (3)은 "해석 오류를 오류 코드로"로 읽고, 접근 위반이 없다는 것은 퍼징과 최악 입력 시나리오로 보입니다. 안전 방향 결정이므로 최종 보고에 표시합니다.
- **Q9. `RpcPlatformFilterSet`** — 권장: 검증·정규화·요약은 **이 스펙에 포함**합니다(같은 문서 구조, `protocol` 정확한 이름, `verbose` 없음, 조건 없는 allow 금지 동일). 판정 엔진 컴파일·평가(RULE-002)와 WFP 필터 생성(Phase 4)은 제외합니다. Phase 4가 필터를 만들 때 C#에서 JSON을 직접 파싱할지 ABI 조회 함수를 더할지는 Phase 4 스펙에서 정합니다.
- **Q10. 단계 순서와 B.4(5)** — PRD A.8은 "kind에 없는 키(`except`를 RPC에)"를 4단계로 두고 "앞 단계가 실패하면 다음 단계로 가지 않는다"고 합니다. 그런데 B.4(5)는 3단계 오류 둘(uuid, opnum)과 이 오류를 **함께** 보여 줍니다.
  - 권장: A.8의 2단계(구조)와 3단계(값)를 한 단계로 묶고 "다른 종류의 키"를 그 단계에 둡니다(BR-1). 그러면 B.4(5)의 세 오류가 문서 순서 그대로 나옵니다.
  - 대안: A.8을 그대로 두고 B.4(5)의 기대를 `except` 오류 하나로 바꿉니다(PRD 예시 수정 필요).
- **Q11. B.4(1) 문구** — B.4(1)은 `조건 없는 allow 규칙은 허용하지 않습니다`, A.8은 `조건 없는 allow 규칙은 모든 block을 무력화하므로 허용하지 않습니다`입니다. 권장: 이유를 담은 A.8의 긴 문구입니다. fixture `b4-1.errors.txt`는 긴 문구입니다.
- **Q12. 재읽기 엄격도** — 권장: **다시 정규화해도 바이트가 그대로인지 확인**합니다(BR-61: 빈 표로 다시 정규화해 바이트가 같아야 적용).
  - 근거: 같은 DLL이 이미 검증 코드를 갖고 있어 코드가 늘지 않습니다. "에이전트가 정규화한 바로 그 바이트만 적용"을 한 규칙으로 보장합니다. 조건 없는 allow 같은 정책 오류도 함께 막습니다.
  - 대가: LSASS 규칙 수신 스레드에서 정책 검증까지 돕니다(PRD 5.3.8은 "하지 않아도 된다").
  - 대안: 엄격 구조 읽기와 값 변환만 합니다(PRD 최소안). 이 경우 "조건 없음" 표기가 남은 문서를 DLL이 어떻게 읽을지 규칙이 따로 필요합니다.
- **Q13. ABI 버전** — 권장: **1 유지**입니다.
  - 근거: 함수는 추가만 하고 기존 시그니처는 그대로입니다. `validate` 판정 의미 변화는 AGT-001이 "Phase 1이 대체한다"고 미리 정한 임시 규칙(BR-6)이고, Phase 0 빌드는 배포되지 않았습니다. 새 함수가 없는 옛 DLL은 C#이 내보내기를 찾을 때 `purplex-rules.dll을 불러올 수 없습니다`로 드러납니다.
  - 대안: 2로 올립니다(AGT-001 S-01·S-09·S-10 기대값과 C# 상수를 함께 바꿈).
- **Q14. 값 표기 세부(PRD에 없는 것)** — 권장안은 BR에 반영되어 있습니다.
  - `operations`·`scope`·`protocol`(내장 필터 이름 포함)은 대소문자 무관으로 받고 소문자로 적습니다.
  - `audit` 문자열은 소문자 `"on"`·`"off"`만 받습니다.
  - SDDL 별칭은 대문자만 받습니다.
  - RFC 3339의 `T`·`Z`는 대문자만 받습니다.
  - CIDR 호스트 비트는 받고 네트워크 주소로 적습니다.
  - 규칙 값의 IPv4 대응 IPv6는 거부합니다.
  - 선택 객체·조건의 `null`은 키 생략으로 봅니다.
  - `\u0000`, `["*","*"]`, RPC 조건의 `"*"`는 거부합니다.
  - `name`·`metadata.version`·`metadata.updatedAt`의 `""`는 거부하고, `description`의 `""`는 받습니다.
  - 오류·경고는 100개 상한에 요약 줄을 더합니다.
  - 문구 안 값과 키 이름은 64글자로 자르고 제어 문자는 `\u00xx`로 적습니다.
  - 근거: 모두 "모호한 표기를 받지 않거나, 받아도 규칙이 넓어지지 않는 쪽"이며 원본과 판정 범위가 달라지는 것은 없습니다(대소문자 무관 수락은 원본도 받던 값).
- **Q15. `validate` 명령의 경고 출력** — 권장: BR-71입니다(`  경고: <경고>` 줄, 종료 코드는 바꾸지 않음, 정규화·OS 조회 없음). 근거: 운영자가 직접 편집한 파일의 `deny`와 이름 중복을 미리 알 수 있습니다. 이 명령은 관리자 아닌 운영자도 쓰는 읽기 전용이어야 합니다(AGT-001 BR-20). 그래서 SID로 못 바꾸는 그룹 경고는 `validate`에 나오지 않습니다.
- **Q16. SDDL 별칭 목록** — 4.6절 목록을 Windows SDK `sddl.h`와 대조해 확정해 주세요. 목록 밖의 두 글자는 BR-46 오류입니다. → 승인 때 구현 시 대조하기로 정했고, 대조 결과는 4.6절에 있습니다.
- **Q17. LDAP `groups`의 값 종류** — 권장: SID 문자열은 그대로(표준형) 두고, 그 밖은 계정 이름(조회 목록 종류 1)으로 봅니다. SDDL 별칭은 LDAP에서 별칭으로 해석하지 않습니다. `DA` 같은 두 글자 그룹 이름과 섞이지 않게 하기 위해서이고, FR-RULE-34는 별칭을 RPC `sid`에만 적습니다.
- **Q18. `users` 형식** — 권장: 빈 문자열만 거부하고 `DOMAIN\User` 형식은 검사하지 않습니다. DLL이 판정에 쓰는 사용자 값이 bind 이름·`DOMAIN\user`·SID 문자열 중 하나이기 때문입니다(FR-LDAP-13). 원본과 판정 범위가 같습니다.
- **Q19. `dn`·`oid` 형식** — 권장: 빈 문자열만 거부합니다. 뒤쪽 글자 비교와 정확 일치로 쓰이므로, 형식 검사를 더하면 원본이 받던 값을 거부하게 됩니다.
- **Q20. 경고는 통과한 결과에만** — 권장: 예(BR-1). 거부된 문서의 경고는 고친 뒤 다시 검증하면 나옵니다.
- **Q21. 퍼징 방식** — 권장: `purplex-rules-tests` 안의 **고정 시드 변형 퍼저**입니다.
  - 시드는 20261104, 입력은 50,000개입니다. `contracts/rules/` fixture를 바이트 뒤집기·삭제·복제·삽입·잘라내기로 변형하고 무작위 바이트를 더합니다.
  - 게이트에서 60초 안에 끝나야 합니다.
  - libFuzzer(`/fsanitize=fuzzer`) 별도 대상은 두지 않습니다. 제품에 들어가지 않는 실행 파일을 늘리지 않기 위해서입니다(`docs/dev/native-rules.md`).
  - 더 긴 실행이 필요하면 같은 테스트의 횟수만 늘려 수동으로 실행합니다.
- **Q22. 검색 조건식 문법의 세부(BR-35)** — 권장: `(&)`·`(|)`(RFC 4526 절대 참·거짓)를 거부하고, 앞뒤 공백을 거부하고, 속성 설명은 RFC 4512 그대로 둡니다. 근거: 해석에 실패해도 거부가 아니라 글자 포함 비교로 대신하므로(경고) 엄격하게 잡는 쪽이 운영자에게 신호가 됩니다. 판정 영향은 RULE-002 Q7에 있습니다.
- **스펙 분할 경계 제안**: 요청대로 나눴고, 한 가지만 옮기기를 권장합니다. **RFC 4515 검색 조건식의 문법 해석(깊이 32·항목 512 포함)은 RULE-001**에 둡니다. 검증이 "해석 실패" 경고를 내려면 필요하기 때문입니다. 조건식의 **뜻 비교(평탄화·정렬·중복 제거·포함 판정)는 RULE-002**에 둡니다. 그래야 RULE-001이 RULE-002에 의존하지 않습니다. IP·UUID·SID의 해석도 RULE-001이 맡고, RULE-002는 그 결과(숫자·이진 값)를 씁니다.

## 변경 이력

| 날짜 | 변경 | 사유 |
| --- | --- | --- |
| 2026-11-04 | 초안 작성(draft) | Phase 1 규칙 코어 요청(메인 세션 위임), PRD 16.2·16.4, 원본 대조 결과(a42b4a1) |
| 2026-11-04 | 승인(approved), 사용자 위임 | 사용자 위임(2026-11-04, harness-guide 13.4 "기록하고 진행")으로 메인 세션이 검토해 Q1~Q22를 모두 권장안으로 결정. 주요 근거: Q1 직접 작성한 엄격 JSON 읽기(vendored 의존 없음, LSASS 안에 `assert`·`abort` 경로 없음) / Q2 SID 조회 목록 → 에이전트 OS 조회 → SID 표 입력(D-25, 콜백 없음) / Q3 스키마 순서 한 줄 정규화 / Q4 FNV-1a 64 / Q7 규칙 8,192개 상한 / Q8 SEH는 잡지 않음(AGT-001 유지, 안전 방향이라 사람 확인 권장) / Q10 A.8 2·3단계를 묶어 B.4(5)의 세 오류가 함께 나오게 함 / Q11 A.8의 긴 문구 / Q12 재읽기는 정규화 고정점 확인(PRD 최소안보다 엄격, 방향은 이전 규칙 유지로 같음, 사람 확인 권장) / Q13 ABI 버전 1 유지 / Q16 SDDL 별칭 목록은 구현 때 `sddl.h`와 대조해 확정. 같은 변경에서 PRD A.8 단계표(2 문서 머리·3 구조·값·4 의미), B.4(1) 문구, B.4(6) offset 60, B.4 주석(생략한 머리 키) 정리. AGT-001 BR-6(임시 규칙)은 이 스펙이 대체하고, AGT-001 S-36 내보내기 수(6→29, RULE-002 포함)는 TDD 단계에서 AGT-001 이력과 함께 고침 |
| 2026-11-04 | 구현 중 정정(사용자 위임) | native-engineer 질문 결정: (1) BR-20에 `metadata.version: null` 예외 추가 — 4.3절·BR-25가 version 없음을 `null`로 적으므로 이것이 없으면 모든 통과 fixture가 BR-58 고정점·재읽기에서 거부됨. `null`을 거부하는 시나리오·테스트는 없어 기대값 변화 없음. (2) Q16 SDDL 별칭: Windows SDK `sddl.h`에 4.6절 65개 밖의 `MS`·`HO`·`SH`가 더 있으나 4.6절 목록을 유지(추가는 받는 입력을 넓히는 변경이라 사람 확인 권장 항목으로 남김). (3) 재읽기 kind 1·2 밖 문구는 내보내지 않는 내부 문구라 계약에서 제외. fixture `contracts/rules/extra/ldap-variant-b.json`의 `CORP\svc-backup`을 `CORP\svc-backup`으로 정정(heredoc이 `\`를 줄인 작성 결함, S-46 입력이 BR-9를 어김; 기대 바이트·해시 불변) |
| 2026-11-04 | 리뷰 반영(사용자 위임으로 승인). 7절: Core 경계 행의 "검증·정규화 포트"를 "검증 포트"로 고치고 "정규화 포트의 위치" 문단 추가, Infrastructure 행에 "정규화 호출(구체 타입)" 명시. 동작·계약·시나리오·테스트 기대값 변화 없음 | 코드 리뷰 `artifacts/final/review-report.md` Minor 4(7절은 Core에 검증·정규화 포트를 두라고 했으나 정규화는 Infrastructure 구체 타입 `NativeRuleDocumentValidator.Normalize`에만 있고 이력에 근거가 없음). 메인 세션 결정(사용자 위임 2026-11-04): 정규화 포트는 Core 소비자(포털 동기화·공유 메모리 게시)가 생기는 Phase에서 도입. 확인(2026-11-04, `purplex-agent/src` Grep): Core의 포트는 `IRuleDocumentValidator.Validate` 하나이고 Core에는 정규화 입력·결과 record(`RuleNormalizationContext`·`RuleNormalizationResult`)만 있으며 정규화를 부르지 않음. Service는 `IRuleDocumentValidator`만 주입받고(`CommandRunner`·`AdapterWiring`) 정규화를 부르지 않음. `.Normalize(` 호출은 Infrastructure 내부와 `Purplex.Agent.Core.Tests`(래퍼·fixture 계약 테스트)뿐 |
| 2026-11-04 | 구현 완료, 상태 `implemented`. 게이트 `run-gates -All` 통과, 재리뷰 통과(Blocker·Major 0) | `artifacts/30-review/gate.md`, `artifacts/final/review-report.md` |
| 2026-11-05 | 문장만 쉽게 고침(동작·값·시나리오 변경 없음). "쉽게 말하면" 문단 추가, "정본"을 "기준 문서"로 통일 | 사용자 지시: 초보 개발자도 이해할 수 있게 풀어서 설명 |
| 2026-11-05 | 동작 변경(사용자 결정): `except`는 block 규칙에서만 씁니다. BR-47에 오류 추가, 4단계 문구 표, AC-30, S-49, S-50, fixture `b4-2a`(S-45). 위임으로 정한 것: 조용히 무시하지 않고 거부, 남은 항목이 없는 `except`는 통과, 오류 순서는 기존 두 오류 뒤(fixture `b4-2` 기대값 유지). 승인(사용자 위임) | 사용자 지시: allow에 면제를 두어 block시키는 규칙은 아주 예외적이므로 제외. RULE-002 BR-25 근거 모순 해소 |
| 2026-11-05 | 문장만 고침(동작·테스트 변경 없음): BR-24의 "RPC 다섯 키"를 문자열 네 키로(`opnum`은 타입 오류), BR-49를 BR-50과 맞춤(거부 결과의 요약은 빈 값), BR-63의 BR-5 참조 제거, scenarios의 낡은 "offset 48" 주석, 4.6절·Q16에 `sddl.h` 대조 결과 | 문서 대조에서 찾은 낡은 값 |
| 2026-11-05 | 태그 이름만 바꿈: `@functional`을 `@feature`로 바꿨습니다(9줄). 시나리오 문장, 테스트, 동작은 그대로입니다 | HAR-002 BR-56: `@functional`이 새 등급 이름이 되어 지금 태그의 이름을 바꿈 |
| 2026-11-30 | 629행 근거 문장에서 없어진 이벤트 필드 `matched_rule_json` 언급을 고침. 규칙 동작은 그대로 | COLL-001(맞은 규칙 JSON 없앰), 리뷰 Nit |
| 2026-12-14 | `settings.inputLimits`를 추가함(3.4절, BR-19·BR-20, 4.3절, 4.4.2절, 4.5절). `b1-1.json` 입력에 기본값 여섯 개를 적음. S-44의 기대값 파일(정규화 바이트·해시 등)은 그대로 | LDAP-008 승인(2026-12-14). 테스트 입력 변경은 스펙 변경이므로 여기에 남김 |
| 2026-12-14 | RPC-006으로 대체된 부분이 있습니다: 내장 필터 파일과 `RpcPlatformFilterSet` 종류가 없어지고 `rpc-rules.json` 규칙의 `target`을 씁니다(RPC-006 10.1절) | 사용자 요청 |
| 2026-12-28 | RPC-007로 대체된 부분이 있습니다: RPC `sid`는 배열도 받고, SID로 바꾼 뒤 중복을 없앰 (RPC-007 10.1절) | 사용자 요청 |
| 2026-12-28 | RPC-008로 대체된 부분이 있습니다: RPC `opnum`이 정수 또는 정수 배열을 받음. S-07의 타입 오류 문구 한 행을 고침 (RPC-008 10.1절) | 사용자 요청 |
