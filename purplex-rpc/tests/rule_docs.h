// RPC-003 테스트 지원: 규칙 몇 개로 정규화된 RpcRuleSet 문서를 만들고 정책으로 컴파일합니다.
// 정규화는 실제 purplex-rules 라이브러리가 하므로 문서 모양을 손으로 맞추지 않습니다.
#pragma once

#include <cstdint>
#include <memory>
#include <string>
#include <vector>

#include "purplex_rules.h"
#include "rpc_policy.h"

namespace rpc_test {

inline constexpr const char* kDrsUuid = "e3514235-4b06-11d1-ab04-00c04fc2dcd2";
inline constexpr const char* kUserSid = "S-1-5-21-1-2-3-1105";

// match_json은 중괄호를 포함한 match 객체 글자입니다. 예: {"uuid":"...","opnum":3}
inline std::string
rule(const std::string& name,
     const std::string& action,
     const std::string& match_json,
     bool audit = true,
     bool verbose = false) {
    return "{\"name\":\"" + name + "\",\"action\":\"" + action +
           "\",\"audit\":" + (audit ? "true" : "false") + ",\"verbose\":" + (verbose ? "true" : "false") +
           ",\"match\":" + match_json + "}";
}

inline std::string drs_match(const std::string& extra = "") {
    return std::string("{\"uuid\":\"") + kDrsUuid + "\",\"opnum\":3" + extra + "}";
}

inline std::string free_form_document(const std::vector<std::string>& rules) {
    std::string text = R"({"apiVersion":"purplex/v1","kind":"RpcRuleSet","rules":[)";
    for (std::size_t at = 0; at < rules.size(); ++at) {
        text += (at == 0 ? "" : ",") + rules[at];
    }
    return text + "]}";
}

// 정규화 결과 바이트입니다. 정규화에 실패하면 빈 글자이고 호출한 시험이 실패합니다.
inline std::string canonical_document(const std::vector<std::string>& rules) {
    const std::string source = free_form_document(rules);
    const PurplexRulesNormalizeInput input{
            PurplexRulesInput{
                    reinterpret_cast<const std::uint8_t*>(source.data()),
                    source.size(),
                    PURPLEX_RULES_KIND_RPC_RULE_SET
            },
            1793000000,
            nullptr,
            0
    };
    PurplexRulesResult* result = nullptr;
    const std::int32_t status = purplex_rules_normalize(&input, &result);
    std::string canonical;
    if (status == PURPLEX_RULES_OK && result != nullptr) {
        const char* bytes = reinterpret_cast<const char*>(purplex_rules_result_canonical_bytes(result));
        canonical.assign(bytes, purplex_rules_result_canonical_length(result));
    }
    purplex_rules_result_free(result);
    return canonical;
}

// 이름이 서로 달라 해시가 모두 다른 문서입니다.
inline std::string numbered_document(int number) {
    return canonical_document({rule("rule-" + std::to_string(number), "block", drs_match())});
}

inline std::unique_ptr<purplex_rpc::RpcPolicy> compile_policy(const std::string& canonical) {
    std::string first_error;
    return purplex_rpc::RpcPolicy::compile(
            std::span(reinterpret_cast<const std::uint8_t*>(canonical.data()), canonical.size()), first_error
    );
}

// 정규화 문서가 아닌 글자를 컴파일할 때 규칙 DLL이 돌려주는 첫 오류 문구입니다.
inline std::string first_compile_error(const std::string& document) {
    const PurplexRulesInput input{
            reinterpret_cast<const std::uint8_t*>(document.data()),
            document.size(),
            PURPLEX_RULES_KIND_RPC_RULE_SET
    };
    PurplexRulesResult* result = nullptr;
    PurplexRulesPolicy* policy = nullptr;
    purplex_rules_policy_compile(&input, &result, &policy);
    std::string error;
    if (result != nullptr && purplex_rules_result_error_count(result) > 0) {
        error = purplex_rules_result_error(result, 0);
    }
    purplex_rules_policy_free(policy);
    purplex_rules_result_free(result);
    return error;
}

} // namespace rpc_test
