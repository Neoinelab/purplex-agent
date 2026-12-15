/* purplex-rules.dll 공개 C ABI. 기준 문서: docs/dev/rules-abi.md (스펙 AGT-001·RULE-001·RULE-002 4.1절). */
#pragma once

#include <stddef.h>
#include <stdint.h>

#if defined(_WIN32)
#    define PURPLEX_RULES_CALL __cdecl
#    if defined(PURPLEX_RULES_BUILDING)
#        define PURPLEX_RULES_API __declspec(dllexport)
#    else
#        define PURPLEX_RULES_API __declspec(dllimport)
#    endif
#else
#    define PURPLEX_RULES_CALL
#    define PURPLEX_RULES_API
#endif

/* 상태 코드 (int32_t). */
#define PURPLEX_RULES_OK 0
#define PURPLEX_RULES_INVALID_ARGUMENT (-1)
#define PURPLEX_RULES_OUT_OF_MEMORY (-2)
#define PURPLEX_RULES_INTERNAL_ERROR (-3)

/* 기대 kind (int32_t). 0 은 문서가 적은 kind 를 그대로 받습니다(validate 명령용). */
#define PURPLEX_RULES_KIND_ANY 0
#define PURPLEX_RULES_KIND_LDAP_RULE_SET 1
#define PURPLEX_RULES_KIND_RPC_RULE_SET 2
#define PURPLEX_RULES_KIND_LDAP_HOOK_CONFIG 4 /* 후킹 설정 문서. 만들기·해석 함수만 받습니다. */

/* 판정 (int32_t). */
#define PURPLEX_RULES_VERDICT_REJECTED 0
#define PURPLEX_RULES_VERDICT_ACCEPTED 1

/* 조회 목록 원소 종류 (int32_t), RULE-001 4.1절. */
#define PURPLEX_RULES_LOOKUP_ACCOUNT_NAME 1 /* LDAP groups·except.groups 의 이름. */
#define PURPLEX_RULES_LOOKUP_SDDL_ALIAS 2   /* RPC sid 의 SDDL 별칭. */

/* 판정 값, LDAP 작업 종류, LDAP 검색 범위 (int32_t), RULE-002 4.1절. */
#define PURPLEX_RULES_ACTION_ALLOW 1
#define PURPLEX_RULES_ACTION_BLOCK 2
#define PURPLEX_RULES_LDAP_ADD 1
#define PURPLEX_RULES_LDAP_DELETE 2
#define PURPLEX_RULES_LDAP_MODIFY 3
#define PURPLEX_RULES_LDAP_MODIFYDN 4
#define PURPLEX_RULES_LDAP_SEARCH 5
#define PURPLEX_RULES_LDAP_COMPARE 6
#define PURPLEX_RULES_LDAP_EXTENDED 7
#define PURPLEX_RULES_SCOPE_NONE 0
#define PURPLEX_RULES_SCOPE_BASE 1
#define PURPLEX_RULES_SCOPE_ONE 2
#define PURPLEX_RULES_SCOPE_SUBTREE 3

#ifdef __cplusplus
extern "C" {
#endif

/* x64 에서 24바이트입니다(끝 4바이트 채움). 배치가 ABI 의 일부입니다. */
typedef struct PurplexRulesInput {
    const uint8_t* bytes;  /* UTF-8 문서. NUL 종료 불필요. */
    size_t length;         /* 바이트 수. */
    int32_t expected_kind; /* PURPLEX_RULES_KIND_*. */
} PurplexRulesInput;

/* 불투명 결과 개체. DLL 이 할당하고 purplex_rules_result_free 로만 해제합니다. */
typedef struct PurplexRulesResult PurplexRulesResult;

PURPLEX_RULES_API uint32_t PURPLEX_RULES_CALL purplex_rules_abi_version(void);

PURPLEX_RULES_API int32_t PURPLEX_RULES_CALL
purplex_rules_validate(const PurplexRulesInput* input, PurplexRulesResult** result);

/* purplex_rules_validate 에 더해, 지금 운영에서 받지 않는 규칙(allow, 조건 없는 block)도 거부합니다.
   (PRD FR-RULE-07·08). 에이전트와 두 후킹 DLL 이 문서를 적용하기 전에 부릅니다. */
PURPLEX_RULES_API int32_t PURPLEX_RULES_CALL
purplex_rules_check_enforceable(const PurplexRulesInput* input, PurplexRulesResult** result);

PURPLEX_RULES_API int32_t PURPLEX_RULES_CALL purplex_rules_result_verdict(const PurplexRulesResult* result);

PURPLEX_RULES_API size_t PURPLEX_RULES_CALL
purplex_rules_result_error_count(const PurplexRulesResult* result);

PURPLEX_RULES_API const char* PURPLEX_RULES_CALL
purplex_rules_result_error(const PurplexRulesResult* result, size_t index);

PURPLEX_RULES_API void PURPLEX_RULES_CALL purplex_rules_result_free(PurplexRulesResult* result);

/* ---- RULE-001 4.1절: 정규화, 경고, 요약, 조회 목록, 정규화 바이트, 해시. ---- */

/* x64 에서 16바이트입니다. */
typedef struct PurplexRulesSidEntry {
    const char* name; /* UTF-8, NUL 종료. 조회 목록 값과 바이트가 같아야 쓰입니다. */
    const char* sid;  /* UTF-8, NUL 종료. SID 문자열(BR-45). */
} PurplexRulesSidEntry;

/* x64 에서 48바이트입니다. */
typedef struct PurplexRulesNormalizeInput {
    PurplexRulesInput document; /* 오프셋 0, 24바이트(AGT-001). */
    int64_t default_updated_at; /* 오프셋 24. Unix 초(UTC). metadata.updatedAt 이 없을 때 씁니다. */
    const PurplexRulesSidEntry* sid_entries; /* 오프셋 32. */
    size_t sid_entry_count;                  /* 오프셋 40. */
} PurplexRulesNormalizeInput;

PURPLEX_RULES_API int32_t PURPLEX_RULES_CALL
purplex_rules_normalize(const PurplexRulesNormalizeInput* input, PurplexRulesResult** result);

PURPLEX_RULES_API size_t PURPLEX_RULES_CALL
purplex_rules_result_warning_count(const PurplexRulesResult* result);

PURPLEX_RULES_API const char* PURPLEX_RULES_CALL
purplex_rules_result_warning(const PurplexRulesResult* result, size_t index);

/* PURPLEX_RULES_KIND_* 를 돌려줍니다. 거부·NULL 이면 0 입니다. */
PURPLEX_RULES_API int32_t PURPLEX_RULES_CALL purplex_rules_result_kind(const PurplexRulesResult* result);

/* metadata.version 입니다. 없으면 NULL 입니다. */
PURPLEX_RULES_API const char* PURPLEX_RULES_CALL
purplex_rules_result_version(const PurplexRulesResult* result);

/* metadata.updatedAt 의 ISO 8601 글자입니다. 정규화 결과는 값이 없던 문서도 기본 시각으로 채웁니다.
   검증 결과에 값이 없거나, 거부됐거나, NULL 이면 NULL 입니다. */
PURPLEX_RULES_API const char* PURPLEX_RULES_CALL
purplex_rules_result_updated_at(const PurplexRulesResult* result);

PURPLEX_RULES_API size_t PURPLEX_RULES_CALL purplex_rules_result_rule_count(const PurplexRulesResult* result);

PURPLEX_RULES_API size_t PURPLEX_RULES_CALL
purplex_rules_result_lookup_count(const PurplexRulesResult* result);

PURPLEX_RULES_API const char* PURPLEX_RULES_CALL
purplex_rules_result_lookup_name(const PurplexRulesResult* result, size_t index);

/* PURPLEX_RULES_LOOKUP_* 를 돌려줍니다. 범위 밖이면 0 입니다. */
PURPLEX_RULES_API int32_t PURPLEX_RULES_CALL
purplex_rules_result_lookup_kind(const PurplexRulesResult* result, size_t index);

/* NUL 종료가 아닙니다. 길이는 purplex_rules_result_canonical_length 로 얻습니다. */
PURPLEX_RULES_API const uint8_t* PURPLEX_RULES_CALL
purplex_rules_result_canonical_bytes(const PurplexRulesResult* result);

PURPLEX_RULES_API size_t PURPLEX_RULES_CALL
purplex_rules_result_canonical_length(const PurplexRulesResult* result);

PURPLEX_RULES_API uint64_t PURPLEX_RULES_CALL purplex_rules_result_hash(const PurplexRulesResult* result);

/* ---- RULE-002 4.1절: 정책 컴파일과 판정. ---- */

/* 불투명하고 불변입니다. purplex_rules_policy_free 로만 해제합니다. */
typedef struct PurplexRulesPolicy PurplexRulesPolicy;

/* x64 에서 16바이트입니다. */
typedef struct PurplexRulesText {
    const char* data; /* UTF-8, NUL 종료 필요 없음. 값 없음은 length 0. */
    size_t length;
} PurplexRulesText;

/* x64 에서 24바이트입니다. */
typedef struct PurplexRulesSid {
    const uint8_t* bytes; /* SID 이진값. */
    size_t length;
    uint32_t attributes; /* 토큰 그룹 속성 비트(SE_GROUP_*). 사용자 SID 는 무시합니다. */
    uint32_t reserved;   /* 0. */
} PurplexRulesSid;

/* x64 에서 40바이트입니다. */
typedef struct PurplexRulesSidSet {
    PurplexRulesSid user;          /* 오프셋 0. 없으면 bytes NULL, length 0. */
    const PurplexRulesSid* groups; /* 오프셋 24. */
    size_t group_count;            /* 오프셋 32. */
} PurplexRulesSidSet;

/* 0 이면 성공입니다. *out 이 가리키는 메모리는 판정 함수가 돌아올 때까지 유효해야 합니다.
   C++ 예외나 longjmp 로 빠져나가면 안 됩니다(RULE-002 BR-42). 그래도 C++ 예외가 나오면 판정 함수가
   삼키고 -3(std::bad_alloc 은 -2)과 BR-40 결과를 돌려줍니다. SEH 는 잡지 않습니다. */
typedef int32_t(PURPLEX_RULES_CALL* PurplexRulesSidSupplier)(void* context, PurplexRulesSidSet* out);

/* x64 에서 16바이트입니다. */
typedef struct PurplexRulesIdentity {
    PurplexRulesSidSupplier supply; /* NULL 이면 요청자 SID 가 없습니다. */
    void* context;
} PurplexRulesIdentity;

/* x64 에서 120바이트입니다. */
typedef struct PurplexRulesLdapRequest {
    int32_t operation;                  /* 0   PURPLEX_RULES_LDAP_*. */
    int32_t scope;                      /* 4   PURPLEX_RULES_SCOPE_*. */
    PurplexRulesText client_address;    /* 8   포트·괄호를 뗀 IP 글자(FR-LDAP-13). */
    PurplexRulesText user;              /* 24. */
    PurplexRulesText dn;                /* 40  modifydn 은 바꾸기 전 DN. */
    PurplexRulesText filter;            /* 56  RFC 4515 글자. */
    PurplexRulesText oid;               /* 72. */
    const PurplexRulesText* attributes; /* 88. */
    size_t attribute_count;             /* 96. */
    PurplexRulesIdentity identity;      /* 104. */
} PurplexRulesLdapRequest;

/* x64 에서 72바이트입니다. */
typedef struct PurplexRulesRpcCall {
    uint8_t interface_uuid[16];      /* 0   GUID 메모리 배치(Data1·2·3 little-endian). */
    uint32_t opnum;                  /* 16. */
    uint32_t reserved;               /* 20  0. */
    PurplexRulesText client_address; /* 24. */
    PurplexRulesText protocol;       /* 40  예: ncacn_ip_tcp. */
    PurplexRulesIdentity identity;   /* 56. */
} PurplexRulesRpcCall;

/* x64 에서 24바이트입니다. */
typedef struct PurplexRulesDecision {
    int32_t action;        /* 0   PURPLEX_RULES_ACTION_*. */
    int32_t audit;         /* 4   0 또는 1. */
    int32_t overrode;      /* 8   0 또는 1. */
    int32_t matched_rule;  /* 12  대표 규칙 번호, 없으면 -1. */
    int32_t exempted_rule; /* 16  면제 대표 번호(BR-12), 없으면 -1. */
    int32_t reserved;      /* 20  언제나 0. */
} PurplexRulesDecision;

/* 상태 0 이면 *result 는 언제나 있고, *policy 는 판정이 통과일 때만 NULL 이 아닙니다. 둘은 따로 해제합니다. */
PURPLEX_RULES_API int32_t PURPLEX_RULES_CALL purplex_rules_policy_compile(
        const PurplexRulesInput* input, PurplexRulesResult** result, PurplexRulesPolicy** policy
);

PURPLEX_RULES_API void PURPLEX_RULES_CALL purplex_rules_policy_free(PurplexRulesPolicy* policy);

PURPLEX_RULES_API uint64_t PURPLEX_RULES_CALL purplex_rules_policy_hash(const PurplexRulesPolicy* policy);

PURPLEX_RULES_API size_t PURPLEX_RULES_CALL purplex_rules_policy_rule_count(const PurplexRulesPolicy* policy);

PURPLEX_RULES_API int32_t PURPLEX_RULES_CALL purplex_rules_policy_kind(const PurplexRulesPolicy* policy);

/* LDAP settings.debug 입니다. 그 밖은 0 입니다. */
PURPLEX_RULES_API int32_t PURPLEX_RULES_CALL purplex_rules_policy_debug(const PurplexRulesPolicy* policy);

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

/* 이름이 없으면 "", 범위 밖이면 NULL 입니다. */
PURPLEX_RULES_API const char* PURPLEX_RULES_CALL
purplex_rules_policy_rule_name(const PurplexRulesPolicy* policy, size_t index);

/* RPC verbose 입니다. 그 밖·범위 밖은 0 입니다. */
PURPLEX_RULES_API int32_t PURPLEX_RULES_CALL
purplex_rules_policy_rule_verbose(const PurplexRulesPolicy* policy, size_t index);

PURPLEX_RULES_API int32_t PURPLEX_RULES_CALL purplex_rules_evaluate_ldap(
        const PurplexRulesPolicy* policy,
        const PurplexRulesLdapRequest* request,
        PurplexRulesDecision* decision
);

PURPLEX_RULES_API int32_t PURPLEX_RULES_CALL purplex_rules_evaluate_rpc(
        const PurplexRulesPolicy* policy, const PurplexRulesRpcCall* call, PurplexRulesDecision* decision
);

#ifdef __cplusplus
} /* extern "C" */
#endif

/* LDAP-001 4.2절: 후킹 설정 문서. */
#include "purplex_rules_hook_config.h"
