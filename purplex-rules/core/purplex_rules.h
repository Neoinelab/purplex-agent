/* purplex-rules.dll 공개 C ABI. 정본: docs/dev/rules-abi.md (스펙 AGT-001 4.1절). */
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
#define PURPLEX_RULES_KIND_RPC_PLATFORM_FILTER_SET 3

/* 판정 (int32_t). */
#define PURPLEX_RULES_VERDICT_REJECTED 0
#define PURPLEX_RULES_VERDICT_ACCEPTED 1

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

PURPLEX_RULES_API int32_t PURPLEX_RULES_CALL purplex_rules_result_verdict(const PurplexRulesResult* result);

PURPLEX_RULES_API size_t PURPLEX_RULES_CALL
purplex_rules_result_error_count(const PurplexRulesResult* result);

PURPLEX_RULES_API const char* PURPLEX_RULES_CALL
purplex_rules_result_error(const PurplexRulesResult* result, size_t index);

PURPLEX_RULES_API void PURPLEX_RULES_CALL purplex_rules_result_free(PurplexRulesResult* result);

#ifdef __cplusplus
} /* extern "C" */
#endif
