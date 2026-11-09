/* purplex-rules.dll 공개 C ABI 중 후킹 설정 문서 부분. 기준 문서: docs/dev/rules-abi.md (스펙 LDAP-001 4.2절). */
#pragma once

#include "purplex_rules.h"

#ifdef __cplusplus
extern "C" {
#endif

/* x64 에서 64바이트입니다. 필드 순서는 문서의 offsets 키 순서입니다(BR-19). */
typedef struct PurplexRulesHookOffsets {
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

/* x64 에서 32바이트입니다. */
typedef struct PurplexRulesHookConfigInput {
    const uint8_t* rule_set_bytes;          /* 0   정규화된 LdapRuleSet 문서. */
    size_t rule_set_length;                 /* 8. */
    const char* log_path;                   /* 16  UTF-8, NUL 종료. */
    const PurplexRulesHookOffsets* offsets; /* 24. */
} PurplexRulesHookConfigInput;

/* 불투명하고 불변입니다. purplex_rules_hook_config_free 로만 해제합니다. */
typedef struct PurplexRulesHookConfig PurplexRulesHookConfig;

/* 문서를 거부해도 상태는 0 이고, 판정이 거부이며 오류 목록이 있습니다.
   통과 결과의 canonical_bytes 는 문서, hash 는 문서 해시, kind 는 4 입니다. */
PURPLEX_RULES_API int32_t PURPLEX_RULES_CALL
purplex_rules_hook_config_build(const PurplexRulesHookConfigInput* input, PurplexRulesResult** result);

/* input->expected_kind 는 4 입니다. 상태 0 이면 *result 는 언제나 있고, *config 는 판정이 통과일 때만
   NULL 이 아닙니다. 둘은 따로 해제합니다. */
PURPLEX_RULES_API int32_t PURPLEX_RULES_CALL purplex_rules_hook_config_parse(
        const PurplexRulesInput* input, PurplexRulesResult** result, PurplexRulesHookConfig** config
);

PURPLEX_RULES_API void PURPLEX_RULES_CALL purplex_rules_hook_config_free(PurplexRulesHookConfig* config);

/* 아래 포인터는 purplex_rules_hook_config_free 를 부르기 전까지 유효합니다. NULL 개체에는 NULL·0 입니다. */
PURPLEX_RULES_API const PurplexRulesHookOffsets* PURPLEX_RULES_CALL
purplex_rules_hook_config_offsets(const PurplexRulesHookConfig* config);

PURPLEX_RULES_API const char* PURPLEX_RULES_CALL
purplex_rules_hook_config_log_path(const PurplexRulesHookConfig* config);

/* 입력 문서의 규칙 묶음 구간을 복사한 바이트입니다. NUL 종료가 아닙니다. */
PURPLEX_RULES_API const uint8_t* PURPLEX_RULES_CALL
purplex_rules_hook_config_rule_set_bytes(const PurplexRulesHookConfig* config);

PURPLEX_RULES_API size_t PURPLEX_RULES_CALL
purplex_rules_hook_config_rule_set_length(const PurplexRulesHookConfig* config);

#ifdef __cplusplus
} /* extern "C" */
#endif
