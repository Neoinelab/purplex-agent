// RULE-002용 테스트 지원: 문서와 fixture를 정책으로 컴파일하고 표의 행을 정책에 대해 확인한다.
#pragma once

#include <cstdint>
#include <string>
#include <vector>

#include "eval_probe.h"
#include "fixture_catalog.h"

namespace rules_test {

// 컴파일된 정책 하나를 소유하고 컴파일 호출이 보고한 것을 기억한다.
class CompiledPolicy {
  public:
    CompiledPolicy(const std::string& canonical, std::int32_t kind) : kind_(kind) {
        const PurplexRulesInput input = as_input(canonical, kind);
        OwnedResult owned;
        const std::int32_t status = purplex_rules_policy_compile(&input, owned.out(), &policy_);
        outcome_ = observe(status, owned.get());
        canonical_length_ = purplex_rules_result_canonical_length(owned.get());
    }
    CompiledPolicy(const CompiledPolicy&) = delete;
    CompiledPolicy& operator=(const CompiledPolicy&) = delete;
    ~CompiledPolicy() {
        purplex_rules_policy_free(policy_);
    }

    const PurplexRulesPolicy* get() const {
        return policy_;
    }
    bool ok() const {
        return policy_ != nullptr;
    }
    std::int32_t kind() const {
        return kind_;
    }
    std::size_t canonical_length() const {
        return canonical_length_;
    }
    const Outcome& outcome() const {
        return outcome_;
    }

  private:
    PurplexRulesPolicy* policy_ = nullptr;
    std::int32_t kind_;
    Outcome outcome_;
    std::size_t canonical_length_ = 0;
};

inline std::int32_t kind_of_document(const std::string& document) {
    return document.find("RpcRuleSet") != std::string::npos ? PURPLEX_RULES_KIND_RPC_RULE_SET
                                                            : PURPLEX_RULES_KIND_LDAP_RULE_SET;
}

// 규칙 문서를 공유 컨텍스트로 정규화한다. 거부된 문서는 보고하고 ""를 돌려준다.
inline std::string normalized_bytes(const std::string& document) {
    const Outcome outcome = run_normalize(document, standard_context());
    if (outcome.verdict != PURPLEX_RULES_VERDICT_ACCEPTED) {
        expect_errors(document, outcome, "");
        return "";
    }
    return outcome.canonical;
}

// P(<document>): 정규화한 문서에서 컴파일한 정책.
inline CompiledPolicy policy_of(const std::string& document) {
    return CompiledPolicy(normalized_bytes(document), kind_of_document(document));
}

// P(b1-3): 부록 B의 정본 fixture에서 컴파일한 정책.
inline CompiledPolicy policy_of_fixture(const std::string& id) {
    return CompiledPolicy(
            fixture("appendix-b/" + id + ".canonical.json"),
            id.rfind("b2", 0) == 0 ? PURPLEX_RULES_KIND_RPC_RULE_SET : PURPLEX_RULES_KIND_LDAP_RULE_SET
    );
}

struct Row {
    std::string request;
    std::string decision;
    int calls = -1;
};

inline bool policy_is_usable(const std::string& label, const CompiledPolicy& policy) {
    if (!policy.ok()) {
        fail_case(label, "no policy: " + joined(policy.outcome().errors), "a compiled policy");
    }
    return policy.ok();
}

inline Evaluated evaluate_text(const CompiledPolicy& policy, const std::string& request) {
    return policy.kind() == PURPLEX_RULES_KIND_RPC_RULE_SET ? evaluate(policy.get(), rpc_call(request))
                                                            : evaluate(policy.get(), ldap_request(request));
}

inline void check_row(const std::string& label, const CompiledPolicy& policy, const Row& row) {
    const Evaluated got = evaluate_text(policy, row.request);
    const bool with_calls = row.calls >= 0;
    const std::string expected = row.decision + (with_calls ? " calls=" + std::to_string(row.calls) : "");
    expect_equal(label + " | " + row.request, evaluated_text(got, with_calls), expected);
}

inline void check_rows(const std::string& label, const CompiledPolicy& policy, const std::vector<Row>& rows) {
    if (!policy_is_usable(label, policy)) {
        return;
    }
    for (const Row& row : rows) {
        check_row(label, policy, row);
    }
}

// 행마다 자기 문서를 가진 표.
struct DocRow {
    std::string label;
    std::string document;
    Row row;
};

inline void check_doc_rows(const std::vector<DocRow>& rows) {
    for (const DocRow& doc_row : rows) {
        const CompiledPolicy policy = policy_of(doc_row.document);
        if (policy_is_usable(doc_row.label, policy)) {
            check_row(doc_row.label, policy, doc_row.row);
        }
    }
}

} // namespace rules_test
