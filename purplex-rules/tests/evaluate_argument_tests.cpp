#include <string>
#include <vector>

#include "eval_policy.h"
#include "native_test.h"

using namespace rules_test;

namespace {

const std::string kFailedDecision = "status -1, allow a1 o0 m-1 e-1";

struct LdapCall {
    std::string label;
    const PurplexRulesPolicy* policy;
    PurplexRulesLdapRequest request;
    bool null_request = false;
    bool null_decision = false;
};

struct RpcCall {
    std::string label;
    const PurplexRulesPolicy* policy;
    PurplexRulesRpcCall call;
};

void check_failed_ldap(const LdapCall& row) {
    PurplexRulesDecision decision = garbage_decision();
    const std::int32_t status = purplex_rules_evaluate_ldap(
            row.policy, row.null_request ? nullptr : &row.request, row.null_decision ? nullptr : &decision
    );
    if (row.null_decision) {
        expect_equal(row.label + " (status)", std::to_string(status), "-1");
        return;
    }
    expect_equal(row.label, evaluated_text(Evaluated{status, decision, 0}, false), kFailedDecision);
}

void check_failed_rpc(const RpcCall& row) {
    PurplexRulesDecision decision = garbage_decision();
    const std::int32_t status = purplex_rules_evaluate_rpc(row.policy, &row.call, &decision);
    expect_equal(row.label, evaluated_text(Evaluated{status, decision, 0}, false), kFailedDecision);
}

} // namespace

// Scenario: RULE-002/S-36 판정 호출 인수 오류와 실패 결과.
PURPLEX_TEST(evaluate_argument_errors_give_status_minus_one_and_the_fail_open_decision) {
    // Given P(b1-1), P(b2-1)과 정상 요청들,
    const CompiledPolicy ldap_policy = policy_of_fixture("b1-1");
    const CompiledPolicy rpc_policy = policy_of_fixture("b2-1");
    if (!policy_is_usable("b1-1", ldap_policy) || !policy_is_usable("b2-1", rpc_policy)) {
        return;
    }
    const BuiltLdap built_ldap(ldap_request("op=search attrs=[ms-Mcs-AdmPwd] groups=[-513]"));
    const BuiltRpc built_rpc(rpc_call("uuid=e3514235-4b06-11d1-ab04-00c04fc2dcd2 opnum=3 proto=ncacn_np"));
    const PurplexRulesPolicy* ldap_ptr = ldap_policy.get();
    const PurplexRulesPolicy* rpc_ptr = rpc_policy.get();
    // 바뀌지 않은 호출은 성공하므로 아래에서 바뀐 호출이 실패하는 것은 바뀐 부분 때문일 뿐입니다.
    expect_equal(
            "control ldap",
            evaluated_text(evaluate(ldap_ptr, ldap_request("op=search attrs=[cn]")), false),
            "allow a1 o0 m-1 e-1"
    );
    expect_equal(
            "control rpc",
            evaluated_text(evaluate(rpc_ptr, rpc_call("uuid=e3514235-4b06-11d1-ab04-00c04fc2dcd2 opnum=3")), false),
            "block a1 o0 m1 e-1"
    );
    const PurplexRulesLdapRequest good = built_ldap.request();
    PurplexRulesLdapRequest bad_operation = good;
    bad_operation.operation = 0;
    PurplexRulesLdapRequest high_operation = good;
    high_operation.operation = 8;
    PurplexRulesLdapRequest bad_scope = good;
    bad_scope.scope = 4;
    PurplexRulesLdapRequest bad_text = good;
    bad_text.user = PurplexRulesText{nullptr, 3};
    PurplexRulesLdapRequest bad_attributes = good;
    bad_attributes.attributes = nullptr;
    bad_attributes.attribute_count = 2;
    // When 바뀐 호출을 각각 하면, Then 상태는 -1이고 판정은 allow, 기록 1, 대표 없음이다.
    const std::vector<LdapCall> ldap_calls = {
            {"policy is NULL", nullptr, good},
            {"request is NULL", ldap_ptr, good, true, false},
            {"decision is NULL", ldap_ptr, good, false, true},
            {"policy of another kind", rpc_ptr, good},
            {"operation 0", ldap_ptr, bad_operation},
            {"operation 8", ldap_ptr, high_operation},
            {"scope 4", ldap_ptr, bad_scope},
            {"user.data NULL with length 3", ldap_ptr, bad_text},
            {"attribute_count 2 with attributes NULL", ldap_ptr, bad_attributes},
    };
    for (const LdapCall& row : ldap_calls) {
        check_failed_ldap(row);
    }
    PurplexRulesRpcCall reserved = built_rpc.call();
    reserved.reserved = 1;
    PurplexRulesRpcCall bad_protocol = built_rpc.call();
    bad_protocol.protocol = PurplexRulesText{nullptr, 1};
    const std::vector<RpcCall> rpc_calls = {
            {"rpc policy of another kind", ldap_ptr, built_rpc.call()},
            {"rpc reserved 1", rpc_ptr, reserved},
            {"rpc protocol.data NULL with length 1", rpc_ptr, bad_protocol},
    };
    for (const RpcCall& row : rpc_calls) {
        check_failed_rpc(row);
    }
}
