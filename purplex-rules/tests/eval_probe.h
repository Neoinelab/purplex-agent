// RULE-002용 테스트 지원: 설명에서 ABI 요청을 만들고 판정을 글로 읽어 낸다.
#pragma once

#include <cstddef>
#include <cstdint>
#include <cstring>
#include <string>
#include <vector>

#include "eval_notation.h"

namespace rules_test {

inline PurplexRulesText text_of(const std::string& text) {
    return PurplexRulesText{text.empty() ? nullptr : text.data(), text.size()};
}

// 요청이 가리키는 모든 버퍼를 객체가 살아 있는 동안 유지한다.
class BuiltLdap {
  public:
    explicit BuiltLdap(const LdapSpec& spec) : spec_(spec), supplied_(spec_.identity) {
        for (const std::string& name : spec_.attributes) {
            attributes_.push_back(text_of(name));
        }
        request_.operation = spec_.operation;
        request_.scope = spec_.scope;
        request_.client_address = text_of(spec_.ip);
        request_.user = text_of(spec_.user);
        request_.dn = text_of(spec_.dn);
        request_.filter = text_of(spec_.filter);
        request_.oid = text_of(spec_.oid);
        request_.attributes = attributes_.empty() ? nullptr : attributes_.data();
        request_.attribute_count = attributes_.size();
        request_.identity = supplied_.identity();
    }
    BuiltLdap(const BuiltLdap&) = delete;
    BuiltLdap& operator=(const BuiltLdap&) = delete;

    const PurplexRulesLdapRequest& request() const {
        return request_;
    }
    int calls() const {
        return supplied_.calls();
    }

  private:
    LdapSpec spec_;
    Supplied supplied_;
    std::vector<PurplexRulesText> attributes_;
    PurplexRulesLdapRequest request_{};
};

class BuiltRpc {
  public:
    explicit BuiltRpc(const RpcSpec& spec) : spec_(spec), supplied_(spec_.identity) {
        std::memcpy(call_.interface_uuid, spec_.uuid.data(), 16);
        call_.opnum = spec_.opnum;
        call_.client_address = text_of(spec_.ip);
        call_.protocol = text_of(spec_.protocol);
        call_.identity = supplied_.identity();
    }
    BuiltRpc(const BuiltRpc&) = delete;
    BuiltRpc& operator=(const BuiltRpc&) = delete;

    const PurplexRulesRpcCall& call() const {
        return call_;
    }
    int calls() const {
        return supplied_.calls();
    }

  private:
    RpcSpec spec_;
    Supplied supplied_;
    PurplexRulesRpcCall call_{};
};

struct Evaluated {
    std::int32_t status = 0;
    PurplexRulesDecision decision{};
    int calls = 0;
};

// 판정은 쓰레기 값으로 시작하므로 채우기를 잊은 함수가 우연히 통과할 수 없다.
inline PurplexRulesDecision garbage_decision() {
    PurplexRulesDecision decision;
    std::memset(&decision, 0x55, sizeof decision);
    return decision;
}

inline Evaluated evaluate(const PurplexRulesPolicy* policy, const LdapSpec& spec) {
    const BuiltLdap built(spec);
    Evaluated out;
    out.decision = garbage_decision();
    out.status = purplex_rules_evaluate_ldap(policy, &built.request(), &out.decision);
    out.calls = built.calls();
    return out;
}

inline Evaluated evaluate(const PurplexRulesPolicy* policy, const RpcSpec& spec) {
    const BuiltRpc built(spec);
    Evaluated out;
    out.decision = garbage_decision();
    out.status = purplex_rules_evaluate_rpc(policy, &built.call(), &out.decision);
    out.calls = built.calls();
    return out;
}

// "allow a1 o0 m-1 e-1", 시나리오 표의 표기.
inline std::string decision_text(const PurplexRulesDecision& decision) {
    const char* action = decision.action == PURPLEX_RULES_ACTION_ALLOW
                                 ? "allow"
                                 : (decision.action == PURPLEX_RULES_ACTION_BLOCK ? "block" : "action?");
    std::string text = std::string(action) + " a" + std::to_string(decision.audit) + " o" +
                       std::to_string(decision.overrode) + " m" + std::to_string(decision.matched_rule) +
                       " e" + std::to_string(decision.exempted_rule);
    if (decision.reserved != 0) {
        text += " reserved=" + std::to_string(decision.reserved);
    }
    return text;
}

// 호출 전체의 글: 실패했으면 상태, 판정, 중요할 때는 SID 제공 콜백 함수 호출.
inline std::string evaluated_text(const Evaluated& got, bool with_calls) {
    std::string text = got.status != 0 ? "status " + std::to_string(got.status) + ", " : "";
    text += decision_text(got.decision);
    return with_calls ? text + " calls=" + std::to_string(got.calls) : text;
}

} // namespace rules_test
