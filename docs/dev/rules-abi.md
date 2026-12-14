# purplex-rules.dll C ABI (기준 문서)

`purplex-rules.dll`은 규칙 문서를 해석하고 요청을 판정하는 C++ DLL입니다. 이 문서는 이 DLL이 C로 내보내는 함수·구조체·상수의 이진 약속을 정합니다. 이런 약속을 ABI라고 합니다. ABI는 컴파일이 끝난 프로그램끼리 함수를 부를 때 지키는 약속으로, 함수 이름, 구조체의 메모리 배치, 반환값이 여기에 들어갑니다. 소스 코드가 달라도 빌드는 되므로, ABI가 어긋나면 실행할 때에야 깨집니다.

이 DLL의 함수를 부르는 코드, 구조체 선언, 내보내기 구현을 쓰거나 고칠 때 이 문서를 읽습니다. 처음이라면 "설계 결정"과 "동작"의 "공통"부터 보고, 상수와 구조체는 필요할 때 찾아보면 됩니다.

내용은 스펙 `docs/specs/AGT-001-phase0-skeleton`(4.1절), `docs/specs/RULE-001-rule-document`(4.1절), `docs/specs/RULE-002-rule-evaluation`(4.1절), `docs/specs/LDAP-001-ldap-channels`(4.2절)에서 옮겼습니다. 이 문서가 ABI 기준 문서이므로, 다른 문서와 내용이 다르면 이 문서가 맞습니다.

- 쓰는 쪽(약속을 구현하는 쪽)은 `purplex-rules/core/purplex_rules.h`와 같은 폴더의 내보내기 구현(`rules_exports.cpp` 등)입니다. 후킹 설정 문서 부분은 `purplex_rules_hook_config.h`에 있고, `purplex_rules.h`가 이 파일을 포함하므로 부르는 쪽은 `purplex_rules.h`만 포함하면 됩니다.
- 읽는 쪽(함수를 부르는 쪽)은 에이전트 `purplex-agent/src/Purplex.Agent.Infrastructure/Rules/`의 `*NativeMethods.cs`와 래퍼입니다.
- Phase 2·3부터는 `purplex-ldap/host`·`purplex-rpc/host`가 가져오기 라이브러리로 링크해 같은 함수를 부릅니다. Phase는 PRD에서 나눈 개발 단계입니다.

시그니처나 의미를 바꾸면 헤더, C# 선언, 이 문서, 두 후킹 DLL 호출부를 **한 변경에서** 고치고 ABI 버전을 올립니다(`cross-boundary-contracts` Skill). 후킹 DLL은 다른 프로세스 안에서 요청을 가로채는 `purplex-ldap.dll`·`purplex-rpc.dll`입니다. 여러 버전을 받아 주는 분기는 두지 않습니다. 문서 형식·오류 문구는 `docs/dev/rule-format.md`, 판정 규칙은 `docs/dev/rule-semantics.md`에 있습니다.

## 설계 결정

ABI를 왜 이렇게 만들었는지 정리한 표입니다. 표의 말은 다음 뜻입니다.

- **결과 개체**: 검증·정규화 결과를 담아 DLL이 돌려주는 메모리입니다.
- **정규화**: 표기만 다른 문서가 언제나 같은 바이트가 되도록 표기를 하나로 맞추는 일입니다.
- **정책**: 정규화 문서를 판정하기 좋게 바꾼 메모리 안의 데이터입니다.
- **판정**: 요청 하나를 허용할지 차단할지 정하는 일입니다.
- **CRT**: C 런타임 라이브러리입니다.

| 결정 | 선택 | 이유 |
| --- | --- | --- |
| 결과 메모리 소유권 | DLL이 결과 개체·정책을 할당하고 호출자는 `purplex_rules_result_free`·`purplex_rules_policy_free`로만 해제 | CRT가 정적이라 DLL과 호출자의 힙이 다릅니다. 해제 함수를 DLL에 두면 힙이 섞이지 않습니다. 길이가 변하는 결과를 한 번 호출로 받습니다 |
| 오류 표현 | 상태 코드(호출 실패) + 결과 개체 안의 판정·오류 문자열(문서 거부) | 문서 거부는 호출 실패가 아닙니다. 결과를 JSON 문자열 하나로 돌려주면 양쪽에 파서가 하나 더 생깁니다 |
| 입력 전달 | 입력 구조체 포인터 하나 | 파라미터 수 제한(R2)을 지키기 위해 정한 모양입니다. 구조체 배치가 ABI의 일부입니다 |
| ABI 버전 | `purplex_rules_abi_version()` = 1, 에이전트는 같음만 확인 | 설치 폴더에 다른 빌드의 DLL이 남은 경우를 바로 드러냅니다. Phase 1과 LDAP-001은 함수만 **추가**하고 기존 시그니처를 바꾸지 않아 1을 유지했습니다(RULE-001 Q13, LDAP-001 4.2절). 새 함수가 없는 옛 DLL은 C#이 내보내기를 찾을 때 드러납니다. LDAP-008도 구조체 하나·함수 하나(`purplex_rules_policy_ldap_input_limits`)만 더해 1을 유지했습니다(LDAP-008 BR-15). COLL-001은 `purplex_rules_policy_rule_json` 하나를 없앴지만 1을 유지했습니다. 에이전트(C#)는 이 함수를 부르지 않고, 세 DLL은 한 MSI로 함께 바뀌기 때문입니다(COLL-001 BR-6, Q2) |
| SID 변환 | DLL은 OS 조회를 하지 않음. 검증 결과의 조회 목록 → 에이전트가 OS 조회 → 정규화 호출에 SID 표 | 규칙 해석 DLL을 순수 로직으로 유지합니다(FR-RULE-10·34, D-25). 콜백보다 경계가 단순합니다 |
| 판정 위치 | 판정은 이 DLL의 C ABI로 내보내고 후킹 DLL이 부름. 에이전트는 판정 함수를 바인딩하지 않음 | 판정 코드가 한 바이너리에만 있어 버전 어긋남이 없습니다(D-1·D-11, RULE-002 Q1) |
| 후킹 설정 문서 위치 | 만들기와 해석을 모두 이 DLL에 둠. 에이전트는 만들기만 부름 | 만드는 코드와 해석하는 코드가 한 곳에 있어 형식이 어긋나지 않습니다(LDAP-001 Q19) |

## 상수

함수가 주고받는 번호입니다. 상태 코드(`PURPLEX_RULES_OK`부터 `PURPLEX_RULES_INTERNAL_ERROR`까지)는 호출 자체가 성공했는지를 나타냅니다. 문서가 통과했는지는 `PURPLEX_RULES_VERDICT_*`로 따로 나타냅니다.

| 이름 | 값 | 뜻 |
| --- | --- | --- |
| `PURPLEX_RULES_OK` | 0 | 호출 성공(문서가 거부돼도 0) |
| `PURPLEX_RULES_INVALID_ARGUMENT` | -1 | 호출 인수가 잘못됨 |
| `PURPLEX_RULES_OUT_OF_MEMORY` | -2 | `std::bad_alloc` |
| `PURPLEX_RULES_INTERNAL_ERROR` | -3 | 그 밖의 C++ 예외 |
| `PURPLEX_RULES_KIND_ANY` | 0 | 문서가 적은 kind를 그대로 받음(`validate` 명령용) |
| `PURPLEX_RULES_KIND_LDAP_RULE_SET` | 1 | `LdapRuleSet` |
| `PURPLEX_RULES_KIND_RPC_RULE_SET` | 2 | `RpcRuleSet` |
| `PURPLEX_RULES_KIND_LDAP_HOOK_CONFIG` | 4 | `LdapHookConfig`. 후킹 설정 문서 함수만 받습니다. 검증·정규화 함수에 넘기면 인수 오류입니다 |
| `PURPLEX_RULES_VERDICT_REJECTED` | 0 | 거부 |
| `PURPLEX_RULES_VERDICT_ACCEPTED` | 1 | 통과 |
| `PURPLEX_RULES_LOOKUP_ACCOUNT_NAME` | 1 | 조회 목록 원소: LDAP `groups`·`except.groups`의 계정 이름 |
| `PURPLEX_RULES_LOOKUP_SDDL_ALIAS` | 2 | 조회 목록 원소: RPC·내장 필터 `sid`의 SDDL 별칭 |
| `PURPLEX_RULES_ACTION_ALLOW` / `_BLOCK` | 1 / 2 | 판정 값 |
| `PURPLEX_RULES_LDAP_ADD` … `_EXTENDED` | 1~7 | LDAP 작업: add 1, delete 2, modify 3, modifydn 4, search 5, compare 6, extended 7 |
| `PURPLEX_RULES_SCOPE_NONE` … `_SUBTREE` | 0~3 | 검색 범위: 없음 0, base 1, one 2, subtree 3 |

## 구조체

구조체의 배치·크기(x64)가 ABI의 일부이며, 테스트가 `offsetof`·`sizeof`로 확인합니다. 아래 코드에서 `typedef` 줄의 주석은 구조체 전체 크기이고, 필드 주석 맨 앞의 숫자는 그 필드가 시작하는 바이트 위치입니다.

```c
typedef struct PurplexRulesInput {          /* 24바이트(끝 4바이트 채움) */
    const uint8_t* bytes;                   /* 0  UTF-8 문서. NUL 종료 불필요 */
    size_t length;                          /* 8  바이트 수 */
    int32_t expected_kind;                  /* 16 PURPLEX_RULES_KIND_* */
} PurplexRulesInput;

typedef struct PurplexRulesResult PurplexRulesResult;   /* 불투명 결과 개체 */
typedef struct PurplexRulesPolicy PurplexRulesPolicy;   /* 불투명, 만든 뒤 바뀌지 않음 */

/* ---- 정규화 입력 (RULE-001) ---- */
typedef struct PurplexRulesSidEntry {       /* 16바이트 */
    const char* name;                       /* 0  UTF-8, NUL 종료. 조회 목록 값과 바이트가 같아야 쓰임 */
    const char* sid;                        /* 8  UTF-8, NUL 종료 SID 문자열 */
} PurplexRulesSidEntry;

typedef struct PurplexRulesNormalizeInput { /* 48바이트 */
    PurplexRulesInput document;             /* 0 */
    int64_t default_updated_at;             /* 24 Unix 초(UTC). metadata.updatedAt이 없을 때 */
    const PurplexRulesSidEntry* sid_entries;/* 32 */
    size_t sid_entry_count;                 /* 40 */
} PurplexRulesNormalizeInput;

/* ---- 판정 입력·출력 (RULE-002) ---- */
typedef struct PurplexRulesText {           /* 16바이트 */
    const char* data;                       /* UTF-8, NUL 종료 불필요. 값 없음 = length 0 */
    size_t length;
} PurplexRulesText;

typedef struct PurplexRulesSid {            /* 24바이트 */
    const uint8_t* bytes;                   /* SID 이진값 */
    size_t length;
    uint32_t attributes;                    /* 토큰 그룹 속성(SE_GROUP_*). 사용자 SID는 무시 */
    uint32_t reserved;                      /* 0 */
} PurplexRulesSid;

typedef struct PurplexRulesSidSet {         /* 40바이트 */
    PurplexRulesSid user;                   /* 0  없으면 bytes NULL, length 0 */
    const PurplexRulesSid* groups;          /* 24 */
    size_t group_count;                     /* 32 */
} PurplexRulesSidSet;

/* 0이면 성공. *out이 가리키는 메모리는 판정 함수가 돌아올 때까지 유효해야 함 */
typedef int32_t (PURPLEX_RULES_CALL* PurplexRulesSidSupplier)(void* context, PurplexRulesSidSet* out);

typedef struct PurplexRulesIdentity {       /* 16바이트 */
    PurplexRulesSidSupplier supply;         /* NULL이면 요청자 SID 없음 */
    void* context;
} PurplexRulesIdentity;

typedef struct PurplexRulesLdapRequest {    /* 120바이트 */
    int32_t operation;                      /* 0   PURPLEX_RULES_LDAP_* */
    int32_t scope;                          /* 4   PURPLEX_RULES_SCOPE_* */
    PurplexRulesText client_address;        /* 8   포트·괄호를 뗀 IP 글자 */
    PurplexRulesText user;                  /* 24 */
    PurplexRulesText dn;                    /* 40  modifydn은 바꾸기 전 DN */
    PurplexRulesText filter;                /* 56  RFC 4515 글자 */
    PurplexRulesText oid;                   /* 72 */
    const PurplexRulesText* attributes;     /* 88 */
    size_t attribute_count;                 /* 96 */
    PurplexRulesIdentity identity;          /* 104 */
} PurplexRulesLdapRequest;

typedef struct PurplexRulesRpcCall {        /* 72바이트 */
    uint8_t interface_uuid[16];             /* 0   GUID 메모리 배치(Data1·2·3 little-endian) */
    uint32_t opnum;                         /* 16 */
    uint32_t reserved;                      /* 20  0 */
    PurplexRulesText client_address;        /* 24 */
    PurplexRulesText protocol;              /* 40  예: ncacn_ip_tcp */
    PurplexRulesIdentity identity;          /* 56 */
} PurplexRulesRpcCall;

typedef struct PurplexRulesDecision {       /* 24바이트 */
    int32_t action;                         /* 0   PURPLEX_RULES_ACTION_* */
    int32_t audit;                          /* 4   0 또는 1 */
    int32_t overrode;                       /* 8   0 또는 1 */
    int32_t matched_rule;                   /* 12  대표 규칙 번호, 없으면 -1 */
    int32_t exempted_rule;                  /* 16  면제 대표 번호, 없으면 -1 */
    int32_t reserved;                       /* 20  언제나 0 */
} PurplexRulesDecision;

/* ---- 후킹 설정 문서 (LDAP-001) ---- */
typedef struct PurplexRulesHookOffsets {    /* 64바이트. uint32_t 16개, 순서는 문서의 offsets 키 순서 */
    uint32_t add_request;
    uint32_t del_request;
    uint32_t modify_request;
    uint32_t modify_dn_request;
    uint32_t compare_request;
    uint32_t search_request;
    uint32_t search_request_version;
    uint32_t extended_request;
    uint32_t extended_request_version;
    uint32_t init;
    uint32_t cleanup;
    uint32_t set_security_context_atts;
    uint32_t get_user_name_a;
    uint32_t get_user_sid_from_current_token;
    uint32_t impersonate_any_client;
    uint32_t un_impersonate_any_client;
} PurplexRulesHookOffsets;

typedef struct PurplexRulesHookConfigInput { /* 32바이트 */
    const uint8_t* rule_set_bytes;          /* 0  정규화된 LdapRuleSet 문서 */
    size_t rule_set_length;                 /* 8 */
    const char* log_path;                   /* 16 UTF-8, NUL 종료 */
    const PurplexRulesHookOffsets* offsets; /* 24 */
} PurplexRulesHookConfigInput;

typedef struct PurplexRulesHookConfig PurplexRulesHookConfig; /* 불투명, 만든 뒤 바뀌지 않음 */

/* ---- LDAP 입력 상한 (LDAP-008) ---- */
typedef struct PurplexRulesLdapInputLimits { /* 24바이트. 순서는 settings.inputLimits 의 정규화 키 순서 */
    uint32_t max_field_bytes;               /* 0   maxFieldBytes */
    uint32_t max_filter_depth;              /* 4   maxFilterDepth */
    uint32_t max_filter_items;              /* 8   maxFilterItems */
    uint32_t max_filter_bytes;              /* 12  maxFilterBytes */
    uint32_t max_attribute_count;           /* 16  maxAttributeCount */
    uint32_t max_attribute_bytes;           /* 20  maxAttributeBytes */
} PurplexRulesLdapInputLimits;
```

- `PurplexRulesResult`, `PurplexRulesPolicy`, `PurplexRulesHookConfig`는 안을 들여다볼 수 없는 형식입니다. 호출자는 포인터만 들고, 내용은 아래 함수로 조회합니다.
- `PurplexRulesSidSupplier`는 요청자의 SID를 판정 함수에 넘겨주는 콜백입니다. 이 문서에서는 SID 제공 콜백 함수라고 부릅니다.

## 함수 (내보내기 37개)

모든 함수에 `PURPLEX_RULES_API`(빌드할 때 `__declspec(dllexport)`, 링크하는 쪽 `dllimport`)와 `PURPLEX_RULES_CALL`(`__cdecl`)이 붙습니다. C#은 `CallingConvention.Cdecl`로 부르며 포인터와 정수만 주고받습니다. `bool`·문자열 마샬링(언어 사이의 자동 변환)은 쓰지 않고, 문자열은 UTF-8 바이트를 직접 읽습니다.

```c
/* 기본 (AGT-001, 6개) */
uint32_t       purplex_rules_abi_version(void);
int32_t        purplex_rules_validate(const PurplexRulesInput* input, PurplexRulesResult** result);
int32_t        purplex_rules_result_verdict(const PurplexRulesResult* result);
size_t         purplex_rules_result_error_count(const PurplexRulesResult* result);
const char*    purplex_rules_result_error(const PurplexRulesResult* result, size_t index);
void           purplex_rules_result_free(PurplexRulesResult* result);

/* 정규화·경고·요약·조회 목록·정규화 바이트·해시 (RULE-001, 12개) */
int32_t        purplex_rules_normalize(const PurplexRulesNormalizeInput* input, PurplexRulesResult** result);
size_t         purplex_rules_result_warning_count(const PurplexRulesResult* result);
const char*    purplex_rules_result_warning(const PurplexRulesResult* result, size_t index);
int32_t        purplex_rules_result_kind(const PurplexRulesResult* result);          /* 거부·NULL이면 0 */
const char*    purplex_rules_result_version(const PurplexRulesResult* result);       /* 없으면 NULL */
size_t         purplex_rules_result_rule_count(const PurplexRulesResult* result);
size_t         purplex_rules_result_lookup_count(const PurplexRulesResult* result);
const char*    purplex_rules_result_lookup_name(const PurplexRulesResult* result, size_t index);
int32_t        purplex_rules_result_lookup_kind(const PurplexRulesResult* result, size_t index); /* 범위 밖 0 */
const uint8_t* purplex_rules_result_canonical_bytes(const PurplexRulesResult* result); /* NUL 종료 아님 */
size_t         purplex_rules_result_canonical_length(const PurplexRulesResult* result);
uint64_t       purplex_rules_result_hash(const PurplexRulesResult* result);

/* 정책 컴파일·판정 (RULE-002, 10개 + LDAP-008 1개) */
int32_t        purplex_rules_policy_compile(const PurplexRulesInput* input, PurplexRulesResult** result, PurplexRulesPolicy** policy);
void           purplex_rules_policy_free(PurplexRulesPolicy* policy);
uint64_t       purplex_rules_policy_hash(const PurplexRulesPolicy* policy);
size_t         purplex_rules_policy_rule_count(const PurplexRulesPolicy* policy);
int32_t        purplex_rules_policy_kind(const PurplexRulesPolicy* policy);
int32_t        purplex_rules_policy_debug(const PurplexRulesPolicy* policy);                     /* LDAP settings.debug, 그 밖 0 */
int32_t        purplex_rules_policy_ldap_input_limits(const PurplexRulesPolicy* policy, PurplexRulesLdapInputLimits* out); /* LDAP 유효 상한, 그 밖 -1 */
const char*    purplex_rules_policy_rule_name(const PurplexRulesPolicy* policy, size_t index);   /* 이름 없으면 "", 범위 밖 NULL */
int32_t        purplex_rules_policy_rule_verbose(const PurplexRulesPolicy* policy, size_t index);/* RPC verbose, 그 밖·범위 밖 0 */
int32_t        purplex_rules_evaluate_ldap(const PurplexRulesPolicy* policy, const PurplexRulesLdapRequest* request, PurplexRulesDecision* decision);
int32_t        purplex_rules_evaluate_rpc(const PurplexRulesPolicy* policy, const PurplexRulesRpcCall* call, PurplexRulesDecision* decision);

/* 규칙 결과의 updatedAt과 후킹 설정 문서 (LDAP-001, 8개) */
const char*    purplex_rules_result_updated_at(const PurplexRulesResult* result);    /* 없으면 NULL */
int32_t        purplex_rules_hook_config_build(const PurplexRulesHookConfigInput* input, PurplexRulesResult** result);
int32_t        purplex_rules_hook_config_parse(const PurplexRulesInput* input, PurplexRulesResult** result, PurplexRulesHookConfig** config);
void           purplex_rules_hook_config_free(PurplexRulesHookConfig* config);
const PurplexRulesHookOffsets* purplex_rules_hook_config_offsets(const PurplexRulesHookConfig* config);
const char*    purplex_rules_hook_config_log_path(const PurplexRulesHookConfig* config);
const uint8_t* purplex_rules_hook_config_rule_set_bytes(const PurplexRulesHookConfig* config); /* NUL 종료 아님 */
size_t         purplex_rules_hook_config_rule_set_length(const PurplexRulesHookConfig* config);
```

어느 쪽이 어떤 함수를 쓰는지는 아래와 같습니다. P/Invoke는 C# 코드에서 네이티브 DLL 함수를 부르는 .NET 기능입니다.

| 쓰는 곳 | 바인딩하는 함수 |
| --- | --- |
| 에이전트(C#, P/Invoke) | 기본 6개 + RULE-001 12개 + `purplex_rules_result_updated_at` + `purplex_rules_hook_config_build` = 20개. 판정 함수는 부르지 않음(D-1) |
| 후킹 DLL(Phase 2·3, 링크) | 정책 컴파일·판정 11개, 결과 조회·해제, 후킹 설정 문서 해석·조회·해제 6개. LDAP DLL은 `purplex_rules_policy_ldap_input_limits`도 부름(LDAP-008). 에이전트(C#)는 이 함수를 부르지 않음(BR-18) |

## 동작

함수를 불렀을 때 어떤 값이 돌아오는지 정합니다. 인수 오류는 함수에 잘못된 값을 넘긴 경우이고, 상태 코드 -1을 돌려줍니다.

### 공통

- **버전**: `purplex_rules_abi_version()`은 1을 돌려줍니다.
- **정상 호출**: 검증·정규화·컴파일은 어떤 문서든 상태 `0`과 결과 개체를 돌려줍니다. 문서가 거부돼도 `0`입니다. 문서 판정과 호출 실패를 구분하기 위해서입니다. 거부된 결과는 오류가 1개 이상이고, 통과한 결과는 0개입니다.
- **입력**: 입력은 UTF-8(BOM 허용)이고, 출력 문자열은 UTF-8이며 NUL로 끝납니다(NUL 종료). 오류·경고 형식은 `<위치>: <이유>`입니다(FR-RULE-16, 문구는 `docs/dev/rule-format.md` 7절).
- **NULL·범위 밖 조회**: 잘못된 대상을 조회해도 함수는 안전한 값을 돌려줍니다.
  - NULL 결과 개체를 조회하면 판정 `0`(거부), 개수 `0`, 문자열 NULL, kind `0`, 해시 `0`, 정규화 바이트 NULL·길이 0입니다.
  - 범위 밖 번호도 NULL·0입니다.
  - 정책 조회 함수는 NULL 정책에 0·NULL을 돌려줍니다. 후킹 설정 개체 조회 함수도 NULL 개체에 같은 값을 돌려줍니다.
  - `purplex_rules_result_free(NULL)`·`purplex_rules_policy_free(NULL)`·`purplex_rules_hook_config_free(NULL)`은 아무 일도 하지 않습니다.

### 검증 `purplex_rules_validate`

`purplex_rules_check_enforceable`은 입력과 결과 모양이 `purplex_rules_validate`와 같고, 지금 운영에서 받지 않는 규칙(allow, 조건 없는 block)까지 거부합니다(PRD FR-RULE-07·08). 에이전트와 두 후킹 DLL이 문서를 적용하기 전에 부릅니다. ABI 버전은 바꾸지 않았습니다(함수 추가).


- **인수 오류**(-1, `result`가 NULL이 아니면 `*result` = NULL): 아래 중 하나에 해당하는 경우입니다.
  - `input`·`result` NULL
  - `bytes`가 NULL인데 `length` > 0
  - `expected_kind`가 0~2 밖
- `bytes` NULL·`length` 0은 정상 호출이며, 빈 문서로 거부합니다.
- 검증 1~5단계(`docs/dev/rule-format.md` 5절)를 합니다. 길이 0은 `offset 0: 문서가 비어 있습니다`, 1MB 초과는 `offset 1048576: 문서 크기가 상한 1048576바이트를 넘었습니다 (<length>바이트)` 하나입니다.
- 결과에는 판정·오류·경고·요약(kind·version·규칙 수)·조회 목록이 있습니다. 정규화 바이트·해시는 NULL·0입니다.
- Phase 0의 임시 규칙(AGT-001 BR-6, 크기만 보고 통과)은 RULE-001이 대체했습니다.

### 정규화 `purplex_rules_normalize`

- **인수 오류**(-1, `*result` = NULL): 아래 중 하나에 해당하는 경우입니다.
  - `input`·`result` NULL
  - `document`가 위 검증 인수 오류에 해당
  - `sid_entry_count` > 0인데 `sid_entries` NULL
  - 원소의 `name`·`sid` NULL
  - `sid`가 SID 문자열이 아님
  - 표 안에 바이트가 같은 `name` 둘
  - `default_updated_at`이 −62135596800~253402300799(0001-01-01T00:00:00Z~9999-12-31T23:59:59Z) 밖
- **SID 표**: 조회 목록 값과 바이트가 같은 이름에만 쓰입니다. LDAP 그룹 이름이 표에 없으면 이름을 그대로 두고 경고를 남깁니다. RPC SDDL 별칭이 표에 없으면 문서를 거부합니다.
- **기본 시각**: `metadata.updatedAt`이 없을 때 정규화 문서에 적을 시각입니다. 에이전트 래퍼는 시각 값(오프셋 포함)을 받아 UTC Unix 초로 넘기며, 1초 미만은 내림입니다. 예를 들어 1969-12-31T23:59:59.5Z는 −1이 됩니다.
- 통과하면 결과에 정규화 바이트(`docs/dev/rule-format.md` 6절)와 해시(FNV-1a 64)가 있습니다.
- **`purplex_rules_result_updated_at`**: 규칙 문서의 `metadata.updatedAt`을 ISO 8601 글자로 돌려줍니다(예: `2026-11-02T09:00:00Z`). 에이전트가 규칙 문서를 다시 해석하지 않게 하려는 함수입니다(LDAP-001 BR-99). 돌려주는 값은 아래와 같습니다.
  - 정규화 결과: 언제나 글자입니다. 문서에 값이 없으면 기본 시각으로 채운 글자이고, 정규화 문서에 쓴 값과 같습니다.
  - 검증 결과: 문서에 값이 있으면 글자이고, 없으면 NULL입니다.
  - 거부된 결과와 NULL 결과: NULL입니다.
- **흐름**: 에이전트는 다음 순서로 정규화합니다.
  1. `validate`(또는 빈 표로 `normalize`)를 불러 조회 목록을 얻습니다.
  2. 에이전트가 OS로 조회합니다. 조회 실패한 이름은 표에서 뺍니다.
  3. SID 표를 넣어 `normalize`를 부르고, 나온 정규화 바이트·해시를 공유 메모리에 씁니다.

### 정책 컴파일 `purplex_rules_policy_compile`

여기서 컴파일은 정규화 문서로 정책을 만드는 일입니다. 소스 코드 컴파일과는 다른 말입니다.

- **인수 오류**(-1, `*result`·`*policy` = NULL): 아래 중 하나에 해당하는 경우입니다.
  - `input`·`result`·`policy` NULL
  - `input`이 검증 인수 오류에 해당
  - `expected_kind`가 1·2가 아님. `target`이 `platform`인 규칙은 컴파일 결과에서 allow에도 block에도 넣지 않음(규칙 번호는 그대로, RPC-006 BR-10·BR-11)
- 컴파일은 입력이 정규화 문서인지 먼저 재읽기로 확인합니다. 재읽기는 받은 문서를 다시 해석해 확인하는 일입니다. 빈 SID 표와 기본 시각 0으로 다시 정규화해 봅니다. 거부되거나 한 바이트라도 다르면 정책을 만들지 않고, 그 이유를 결과 오류로 둡니다(`문서: 정규화 문서가 아닙니다 (offset <n>에서 다름)` 등).
- 상태 0이면 `*result`는 언제나 있고, `*policy`는 통과일 때만 NULL이 아닙니다. 둘은 따로 해제합니다. 통과 결과의 경고·요약·해시는 정규화 결과와 같고, 정규화 바이트는 NULL·0입니다.
- 정책 해시는 입력 바이트 전체의 FNV-1a 64입니다. 이 값은 에이전트가 정규화 결과에서 받은 해시와 같습니다.
- 정책은 입력 버퍼와 결과 개체를 가리키지 않습니다. 그래서 컴파일 뒤 둘을 해제해도 정책은 그대로 쓸 수 있습니다. 정책끼리도 서로 독립입니다.
- **`purplex_rules_policy_ldap_input_limits`**: LDAP 정책의 유효 상한 여섯 개를 `*out`에 채우고 0을 돌려줍니다. 유효 상한은 문서에 적은 값이고, 적지 않은 항목은 기본값입니다(`docs/dev/rule-format.md` 3.3절 표). 예를 들어 `contracts/rules/ldap-empty.canonical.json`의 정책은 `1048576, 32, 65536, 1048576, 65536, 4194304`입니다. `policy`·`out`이 NULL이거나 LDAP 정책이 아니면 -1을 돌려주고 `*out`을 바꾸지 않습니다. 허용 범위 검증은 컴파일 때 이미 끝났으므로, LDAP DLL은 받은 값을 다시 검사하지 않고 씁니다(LDAP-008 BR-16·BR-17).
- 맞은 규칙의 JSON 한 줄을 돌려주던 `purplex_rules_policy_rule_json`은 COLL-001에서 없앴습니다(PRD D-47). 이벤트에는 맞은 규칙의 이름(`purplex_rules_policy_rule_name`)만 실립니다.

### 판정 `purplex_rules_evaluate_ldap`·`purplex_rules_evaluate_rpc`

- **인수 오류**(-1): 아래 중 하나에 해당하는 경우입니다.
  - 정책·요청·결과 포인터 NULL
  - 정책 kind와 함수 종류가 다름
  - LDAP 작업 종류가 1~7 밖
  - 범위가 0~3 밖
  - `length` > 0인데 `data` NULL인 글자
  - `attribute_count` > 0인데 `attributes` NULL
  - 예약 칸이 0이 아님
- 상태가 0이 아니면(-1, -2, -3) `decision`이 NULL이 아닐 때 **allow, 기록 1, Overrode 0, 대표 -1, 면제 대표 -1**로 채웁니다. 이것은 fail-open(문제가 생기면 요청을 허용하는 동작)이며, 기록을 남겨 실패를 드러냅니다. 기록은 `audit`, Overrode는 `overrode`, 대표는 `matched_rule`, 면제 대표는 `exempted_rule` 필드입니다.
- 요청 글자 값에는 길이 상한이 없습니다. 호출자가 FR-LDAP-16의 1MiB 상한을 지킵니다.
- 판정 규칙은 `docs/dev/rule-semantics.md`에 있습니다.

### 후킹 설정 문서 만들기 `purplex_rules_hook_config_build`

후킹 설정 문서는 함수 위치, 로그 경로, 정규화된 규칙을 함께 담아 공유 메모리에 올리는 JSON 문서입니다. 바이트 모양은 LDAP-001 BR-19에 있습니다. 규칙 묶음은 문서의 `ruleSet` 부분이고, 정규화된 규칙 문서 바이트를 한 바이트도 바꾸지 않고 끼워 넣습니다. 그래서 그 구간의 해시는 정규화 해시와 같습니다.

- **인수 오류**(-1, `result`가 NULL이 아니면 `*result` = NULL): 아래 중 하나에 해당하는 경우입니다.
  - `input`·`result`·`log_path`·`offsets` NULL
  - `rule_set_bytes`가 NULL인데 `rule_set_length` > 0
- 입력이 틀려도 호출은 성공입니다. 상태는 0이고, 판정은 거부이며, 오류 목록이 있고, 정규화 바이트는 없습니다. 예를 들어 `add_request`가 0이면 `offsets.addRequest: 함수 위치는 1~4294967295여야 합니다 (0)` 한 줄이 나옵니다. 입력 하나가 틀리면 오류도 한 줄입니다.
- 확인은 규칙 묶음 재읽기, 함수 위치 16개, `logPath`, 완성된 문서 크기(1,048,576바이트 이하) 순서입니다. 크기는 앞의 확인이 모두 통과했을 때만 봅니다.
- 통과 결과의 `purplex_rules_result_canonical_bytes`는 문서이고, `purplex_rules_result_hash`는 문서 해시이고, `purplex_rules_result_kind`는 4입니다. 경고, 규칙 수, 조회 목록은 비어 있고 `purplex_rules_result_updated_at`은 NULL입니다. 규칙의 요약은 정규화 결과에서 읽습니다.

### 후킹 설정 문서 해석 `purplex_rules_hook_config_parse`

- **인수 오류**(-1, `*result`·`*config` = NULL): 아래 중 하나에 해당하는 경우입니다.
  - `input`·`result`·`config` NULL
  - `bytes`가 NULL인데 `length` > 0
  - `expected_kind`가 4가 아님
- 상태 0이면 `*result`는 언제나 있고, `*config`는 판정이 통과일 때만 NULL이 아닙니다. 둘은 따로 해제합니다.
- 해석은 세 단계입니다. 먼저 엄격한 JSON 규칙으로 읽고, 머리 키와 16개 키를 확인하고, 읽은 값으로 문서를 다시 만들어 입력과 바이트를 비교합니다. 다르면 `문서: 정규화 문서가 아닙니다 (offset <n>에서 다름)`로 거부합니다.
- 규칙 내용은 해석하지 않습니다. 규칙 묶음 구간을 `purplex_rules_policy_compile`에 넘겨 확인합니다.
- 통과 결과의 `purplex_rules_result_hash`는 문서 해시이고, `purplex_rules_result_kind`는 4이며, 정규화 바이트는 없습니다.
- 조회 함수가 돌려준 포인터는 `purplex_rules_hook_config_free`를 부르기 전까지 유효합니다. 규칙 묶음 바이트는 입력 문서의 복사본이므로 입력 버퍼를 먼저 해제해도 됩니다.

## 안전 규칙

이 DLL은 LSASS(로그인을 처리하는 프로세스로, 죽으면 서버가 재부팅됩니다)와 RPC 프로세스 안에서도 돕니다. 그래서 아래 규칙을 지킵니다.

- **예외**: 모든 내보낸 함수는 본문 전체를 예외 울타리(`purplex-rules/core/export_fence.h`)로 감쌉니다. 예외 울타리는 C++ 예외가 함수 밖으로 나가지 못하게 막는 코드입니다. `std::bad_alloc`은 상태 `-2`, 그 밖의 C++ 예외는 `-3`이며, `*result`·`*policy`는 NULL이고 할당한 것은 해제됩니다. 상태를 돌려주지 않는 함수는 위의 안전한 값(거부/0/NULL)을 돌려줍니다.
- **SEH**: SEH(접근 위반 같은 Windows 구조적 예외)는 잡지 않습니다(`/EHsc`). LSASS 안에서 접근 위반을 삼키면 손상된 힙으로 계속 돌 수 있어 멈추는 쪽을 택했습니다(RULE-001 Q8). 접근 위반이 없다는 것은 고정 시드 퍼징(같은 씨앗값으로 만든 무작위 입력을 넣는 시험)과 최악 입력 테스트로 보입니다.
- **상한**: 문서 1MB, 중첩 깊이 32, 규칙 8,192개, 검색 조건식 깊이 32·항목 512입니다. 재귀 깊이는 입력 크기와 관계없이 32로 묶입니다.
- **수명**: 결과 개체의 문자열·바이트 포인터는 그 결과 개체를 해제할 때까지 유효합니다. 정책의 이름·JSON 포인터는 그 정책을 해제할 때까지 유효합니다. 해제한 뒤 접근은 정의하지 않습니다. 곧 어떤 동작도 보장하지 않습니다.
- **전역 상태**: 바꿀 수 있는 전역 상태를 두지 않습니다. 같은 DLL을 에이전트·LSASS·RPC 프로세스가 함께 쓰기 때문입니다.
- **스레드**:
  - 서로 다른 결과 개체는 서로 다른 스레드에서 써도 됩니다.
  - 한 결과 개체를 동시에 해제·조회하지 않는 것은 호출자 책임입니다.
  - 정책은 만든 뒤 바뀌지 않습니다. 그래서 여러 스레드가 한 정책으로 동시에 판정해도 각 판정은 혼자 부른 것과 같습니다.
  - 판정 중인 정책을 해제하지 않는 것(교체 뒤 해제 시점)은 호출자(Phase 2·3) 책임입니다.
- **부르는 스레드**: LSASS·RPC 프로세스 안에서 검증·정규화·컴파일과 후킹 설정 문서 해석은 규칙 수신 스레드에서만 부릅니다. 요청 스레드(hook 경로)에서는 판정 함수만 부릅니다. hook 경로는 요청이 들어올 때마다 실행되는 코드입니다.
- **판정 경로**: 판정 함수는 정책을 바꾸지 않고 잠금·파일·네트워크·OS 조회·힙 할당을 하지 않습니다(FR-LDAP-14). 스택은 판정 한 번에 64KiB 이하입니다. SID 제공 콜백 함수는 요청당 최대 한 번, 필요할 때만 부릅니다.
- **SID 제공 콜백 함수 예외 계약**(RULE-002 BR-42): SID 제공 콜백 함수는 C++ 예외나 `longjmp`로 판정 함수 밖으로 빠져나가면 안 됩니다. hook 쪽은 SID 제공 콜백 함수를 예외가 나가지 않는 경계로 감쌉니다. 그래도 C++ 예외가 나오면 판정 함수가 밖으로 내보내지 않습니다. 대신 상태 `-3`(`std::bad_alloc`은 `-2`)과 BR-40 결과(allow, 기록 1, 대표·면제 규칙 -1)를 돌려주며, SID 제공 콜백 함수를 다시 부르지 않습니다. SEH는 잡지 않습니다.
- **해제**: 결과 개체·정책·후킹 설정 개체는 `delete`·`free`가 아니라 반드시 `purplex_rules_result_free`·`purplex_rules_policy_free`·`purplex_rules_hook_config_free`로 해제합니다.
- **CRT**: 정적 링크입니다. 빌드 스크립트가 VC++ 런타임 DLL을 가져오지 않는지 검사합니다(NFR-05).

## 테스트

- 네이티브 테스트는 `purplex-rules/tests/`(`purplex-rules-tests`)에 있습니다. 예외 울타리는 `export_fence_tests.cpp`가 확인합니다. 판정 성능은 `purplex-rules-perf-tests`가 잽니다. 이 테스트는 라벨 `perf`가 붙어 게이트와 기본 test preset에서 빠지므로, Release에서 `ctest --preset perf`로 손으로 실행합니다.
- fixture(테스트가 읽는 예시 파일)는 `contracts/rules/`(빈 문서, 부록 B 예시, `extra/`, `normalize-context.tsv`)에 있습니다. 네이티브와 C# 래퍼가 같은 방식으로 검증·정규화해 같은 바이트·해시·오류가 나오는지 확인합니다(`contracts/rules/README.md`).
