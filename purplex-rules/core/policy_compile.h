// 정책 컴파일(RULE-002 3.1): 다시 읽은 정규화 문서가 policy_model.h의 불변 정책이 된다.
// 할당한다. 내보낸 컴파일 함수가 내보내기 울타리 안에서 돌린다.
#pragma once

#include <memory>
#include <string_view>
#include <vector>

#include "canonical_writer.h"
#include "policy_model.h"
#include "rule_model.h"

namespace purplex_rules {

struct PolicySource {
    const RuleDocument& document;
    std::string_view canonical; // 다시 읽은 바이트이며 정규화된 문서 그 자체다.
    const std::vector<TextSpan>& rule_spans;
};

std::unique_ptr<PurplexRulesPolicy> compile_policy(const PolicySource& source);

// 문서 종류별 조건 종류(ldap_policy_compile.cpp, rpc_policy_compile.cpp).
void compile_ldap_axes(const RuleDocument& document, CompiledRules& rules);
void compile_rpc_axes(const RuleDocument& document, CompiledRules& rules);

} // namespace purplex_rules
