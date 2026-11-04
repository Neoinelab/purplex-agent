# purplex-rules.dll C ABI (정본)

`purplex-rules.dll`이 C로 내보내는 함수·구조체·상수의 이진 약속입니다. 스펙 `docs/specs/AGT-001-phase0-skeleton`(4.1절)에서 옮겼고, 이 문서가 ABI 정본입니다.
쓰는 쪽은 `purplex-rules/core/purplex_rules.h`와 같은 폴더의 내보내기 구현(`rules_exports.cpp`), 읽는 쪽은 에이전트 `purplex-agent/src/Purplex.Agent.Infrastructure/`의 `*NativeMethods.cs`와 래퍼입니다.
Phase 2·3부터는 `purplex-ldap/host`·`purplex-rpc/host`가 가져오기 라이브러리로 링크해 같은 함수를 부릅니다.

시그니처나 의미를 바꾸면 헤더, C# 선언, 이 문서, 두 후킹 DLL 호출부를 **한 변경에서** 고치고 ABI 버전을 올립니다(`cross-boundary-contracts` Skill). 여러 버전을 받아 주는 분기는 두지 않습니다.

## 설계 결정

| 결정 | 선택 | 이유 |
| --- | --- | --- |
| 결과 메모리 소유권 | DLL이 결과 개체를 할당하고 호출자는 `purplex_rules_result_free`로만 해제 | CRT가 정적이라 DLL과 호출자의 힙이 다릅니다. 해제 함수를 DLL에 두면 힙이 섞이지 않습니다. 길이가 변하는 결과를 한 번 호출로 받습니다 |
| 오류 표현 | 상태 코드(호출 실패) + 결과 개체 안의 판정·오류 문자열(문서 거부) | 문서 거부는 호출 실패가 아닙니다. 결과를 JSON 문자열 하나로 돌려주면 양쪽에 파서가 하나 더 생깁니다 |
| 입력 전달 | 입력 구조체 포인터 하나 | 파라미터 3개 제한. 구조체 배치가 ABI의 일부입니다 |
| ABI 버전 | `purplex_rules_abi_version()` = 1, 에이전트는 같음만 확인 | 설치 폴더에 다른 빌드의 DLL이 남은 경우를 바로 드러냅니다 |

## 상수

| 이름 | 값 | 뜻 |
| --- | --- | --- |
| `PURPLEX_RULES_OK` | 0 | 호출 성공(문서가 거부돼도 0) |
| `PURPLEX_RULES_INVALID_ARGUMENT` | -1 | 호출 인수가 잘못됨 |
| `PURPLEX_RULES_OUT_OF_MEMORY` | -2 | `std::bad_alloc` |
| `PURPLEX_RULES_INTERNAL_ERROR` | -3 | 그 밖의 C++ 예외 |
| `PURPLEX_RULES_KIND_ANY` | 0 | 문서가 적은 kind를 그대로 받음(`validate` 명령용) |
| `PURPLEX_RULES_KIND_LDAP_RULE_SET` | 1 | `LdapRuleSet` |
| `PURPLEX_RULES_KIND_RPC_RULE_SET` | 2 | `RpcRuleSet` |
| `PURPLEX_RULES_KIND_RPC_PLATFORM_FILTER_SET` | 3 | `RpcPlatformFilterSet` |
| `PURPLEX_RULES_VERDICT_REJECTED` | 0 | 거부 |
| `PURPLEX_RULES_VERDICT_ACCEPTED` | 1 | 통과 |

## 구조체와 함수

```c
typedef struct PurplexRulesInput {
    const uint8_t* bytes;   /* UTF-8 문서. NUL 종료 불필요. */
    size_t length;          /* 바이트 수. */
    int32_t expected_kind;  /* PURPLEX_RULES_KIND_*. */
} PurplexRulesInput;        /* x64: 24바이트(끝 4바이트 채움). */

typedef struct PurplexRulesResult PurplexRulesResult;   /* 불투명. */

uint32_t    purplex_rules_abi_version(void);
int32_t     purplex_rules_validate(const PurplexRulesInput* input, PurplexRulesResult** result);
int32_t     purplex_rules_result_verdict(const PurplexRulesResult* result);
size_t      purplex_rules_result_error_count(const PurplexRulesResult* result);
const char* purplex_rules_result_error(const PurplexRulesResult* result, size_t index);
void        purplex_rules_result_free(PurplexRulesResult* result);
```

- 모든 함수에 `PURPLEX_RULES_API`(빌드할 때 `__declspec(dllexport)`, 링크하는 쪽 `dllimport`)와 `PURPLEX_RULES_CALL`(`__cdecl`)이 붙습니다. C#은 `CallingConvention.Cdecl`이며 포인터·정수만 주고받습니다(`bool`·문자열 마샬링 없음, 문자열은 UTF-8 바이트를 직접 읽음).
- 입력·출력 모두 UTF-8이고 출력 문자열은 NUL 종료입니다. BOM 처리는 Phase 1(FR-RULE-12)입니다.

## 동작

- **버전**: `purplex_rules_abi_version()`은 1을 돌려줍니다.
- **validate 인수 오류**: `input`이 NULL, `result`가 NULL, `bytes`가 NULL인데 `length`가 0보다 큼, `expected_kind`가 0~3 밖이면 `-1`을 돌려주고 `result`가 NULL이 아니면 `*result`를 NULL로 둡니다. `bytes`가 NULL이고 `length`가 0인 입력은 정상 호출입니다.
- **정상 호출**: 상태 `0`, `*result`에 결과 개체. 문서가 거부돼도 `0`입니다(문서 판정과 호출 실패를 구분).
- **크기 규칙**: `length`가 0이면 거부이고 오류는 `offset 0: 문서가 비어 있습니다` 하나입니다. 1,048,576바이트(1MB)를 넘으면 거부이고 오류는 `offset 1048576: 문서 크기가 상한 1048576바이트를 넘었습니다 (<length>바이트)` 하나입니다. 1,048,576바이트 이하에는 이 오류가 없습니다.
- **Phase 0 임시 규칙**: 위 둘에 걸리지 않은 문서는 내용과 `expected_kind`에 관계없이 통과(오류 0개)입니다. Phase 1 RULE 스펙이 대체합니다. Phase 0 테스트는 `contracts/rules/`의 빈 규칙 문서만 "통과"로 단언합니다.
- **NULL·범위 밖 조회**: NULL 결과 개체에 판정은 `0`(거부), 오류 수 `0`, 오류 문자열 NULL입니다. 범위 밖 오류 번호도 NULL입니다. `purplex_rules_result_free(NULL)`은 아무 일도 하지 않습니다.
- **오류 형식**: `<위치>: <이유>`(FR-RULE-16).

## 안전 규칙

- **예외**: 모든 내보낸 함수는 본문 전체를 예외 울타리(`purplex-rules/core/export_fence.h`)로 감쌉니다. `std::bad_alloc`은 상태 `-2`, 그 밖의 C++ 예외는 `-3`이며 `*result`는 NULL이고 할당한 것은 해제됩니다. 상태를 돌려주지 않는 함수는 위의 안전한 값(거부/0/NULL)을 돌려줍니다. SEH(접근 위반 등)는 잡지 않습니다(`/EHsc`). LSASS 안에서 메모리 손상을 삼키고 계속 도는 것보다 멈추는 쪽을 택한 결정이며, FR-RULE-28의 "모두 잡아"가 SEH를 포함하는지는 Phase 1 퍼징 결과와 함께 다시 정합니다.
- **수명**: 오류 문자열 포인터는 같은 결과 개체를 해제할 때까지 유효합니다. 해제한 뒤 접근은 정의하지 않습니다.
- **전역 상태**: 바꿀 수 있는 전역 상태를 두지 않습니다(같은 DLL을 에이전트·LSASS·RPC 프로세스가 함께 씀). 서로 다른 결과 개체는 서로 다른 스레드에서 써도 됩니다. 한 결과 개체를 동시에 해제·조회하지 않는 것은 호출자 책임입니다.
- **할당 위치**: LSASS·RPC 프로세스 안에서는 규칙 수신 스레드에서만 부릅니다(hook 경로에서 부르지 않음, FR-RULE-28).
- **해제**: 결과 개체는 `delete`·`free`가 아니라 반드시 `purplex_rules_result_free`로 해제합니다.
- **CRT**: 정적 링크입니다. 빌드 스크립트가 VC++ 런타임 DLL을 가져오지 않는지 검사합니다(NFR-05).

## Phase 1 예고

같은 결과 개체에 경고 목록, 정규화 JSON(`const uint8_t*` + 길이), 요약(kind·`metadata.version`·규칙 수) 조회 함수를 **추가**합니다. 기존 함수의 시그니처와 의미는 바꾸지 않고, 바꿔야 하면 ABI 버전을 올리고 세 쪽을 한 변경에서 고칩니다.

## 테스트

- 네이티브: `purplex-rules/tests/`(`purplex-rules-tests`). 예외 울타리는 `export_fence_tests.cpp`.
- fixture: `contracts/rules/ldap-empty.json`, `contracts/rules/rpc-empty.json`을 네이티브와 C# 래퍼가 같은 방식으로 검증합니다.
