#include <cstdint>
#include <cstring>
#include <new>
#include <stdexcept>
#include <string>

#include "eval_policy.h"
#include "native_test.h"

using namespace rules_test;

namespace {

enum class Thrown {
    kRuntimeError,
    kInteger,
    kBadAlloc
};

// 부르면 정해진 예외를 던지는 SID 제공 콜백 함수의 문맥이다. 불린 횟수를 센다.
struct ThrowingSupplier {
    Thrown thrown;
    int calls = 0;
};

std::int32_t PURPLEX_RULES_CALL throwing_supply(void* context, PurplexRulesSidSet*) {
    ThrowingSupplier* self = static_cast<ThrowingSupplier*>(context);
    ++self->calls;
    switch (self->thrown) {
    case Thrown::kRuntimeError:
        throw std::runtime_error("supplier failed");
    case Thrown::kInteger:
        throw 7;
    case Thrown::kBadAlloc:
        throw std::bad_alloc();
    }
    return 0;
}

PurplexRulesDecision fill_decision() {
    PurplexRulesDecision decision;
    std::memset(&decision, 0x5A, sizeof decision);
    return decision;
}

const std::string kModifyAdmins =
        R"({"action":"block","match":{"operations":["modify"],"groups":["S-1-5-32-544"]}})";

// 판정 함수 밖으로 예외가 나오면 이 try에서 잡혀 단언 실패가 된다. 프로세스가 죽으면 그것이 결함의 증거다.
void check_ldap_row(const CompiledPolicy& policy, const std::string& request, Thrown thrown, int status) {
    if (!policy_is_usable(request, policy)) {
        return;
    }
    ThrowingSupplier supplier{thrown};
    const BuiltLdap built(ldap_request(request));
    PurplexRulesLdapRequest raw = built.request();
    raw.identity = PurplexRulesIdentity{&throwing_supply, &supplier};
    PurplexRulesDecision decision = fill_decision();
    std::int32_t got = 99;
    try {
        got = purplex_rules_evaluate_ldap(policy.get(), &raw, &decision);
    } catch (...) {
        check_that(false && "exception escaped evaluate_ldap");
    }
    expect_equal(
            request, evaluated_text(Evaluated{got, decision, supplier.calls}, true),
            "status " + std::to_string(status) + ", allow a1 o0 m-1 e-1 calls=1"
    );
    check_that(decision.reserved == 0);
}

} // namespace

// Scenario: RULE-002/S-40 SID 제공 콜백 함수가 던진 C++ 예외는 판정 함수 밖으로 나오지 않는다.
PURPLEX_TEST(std_exception_from_supplier_in_ldap_evaluation_gives_status_minus_three_and_fail_open) {
    // Given 정책, 부르면 std::runtime_error를 던지는 SID 제공 콜백 함수, 0x5A로 채운 결과,
    const CompiledPolicy policy = policy_of(ldap(kModifyAdmins));
    // When 판정하면 Then 상태 -3, allow a1 o0 m-1 e-1, reserved 0, calls=1.
    check_ldap_row(policy, "op=modify", Thrown::kRuntimeError, -3);
}

// Scenario: RULE-002/S-40 SID 제공 콜백 함수가 던진 C++ 예외는 판정 함수 밖으로 나오지 않는다.
PURPLEX_TEST(non_standard_exception_value_from_supplier_gives_status_minus_three_and_fail_open) {
    // Given b1-1 정책과 int 7을 던지는 SID 제공 콜백 함수,
    const CompiledPolicy policy = policy_of_fixture("b1-1");
    // When 판정하면 Then 상태 -3, allow a1 o0 m-1 e-1, reserved 0, calls=1.
    check_ldap_row(policy, "op=search attrs=[ms-Mcs-AdmPwd]", Thrown::kInteger, -3);
}

// Scenario: RULE-002/S-40 SID 제공 콜백 함수가 던진 C++ 예외는 판정 함수 밖으로 나오지 않는다.
PURPLEX_TEST(bad_alloc_from_supplier_gives_status_minus_two_and_fail_open) {
    // Given 정책과 std::bad_alloc을 던지는 SID 제공 콜백 함수,
    const CompiledPolicy policy = policy_of(ldap(kModifyAdmins));
    // When 판정하면 Then 상태 -2, allow a1 o0 m-1 e-1, reserved 0, calls=1.
    check_ldap_row(policy, "op=modify", Thrown::kBadAlloc, -2);
}

// Scenario: RULE-002/S-40 SID 제공 콜백 함수가 던진 C++ 예외는 판정 함수 밖으로 나오지 않는다.
PURPLEX_TEST(std_exception_from_supplier_in_rpc_evaluation_gives_status_minus_three_and_fail_open) {
    // Given b2-1 정책과 std::runtime_error를 던지는 SID 제공 콜백 함수,
    const CompiledPolicy policy = policy_of_fixture("b2-1");
    if (!policy_is_usable("b2-1", policy)) {
        return;
    }
    ThrowingSupplier supplier{Thrown::kRuntimeError};
    const BuiltRpc built(rpc_call("uuid=e3514235-4b06-11d1-ab04-00c04fc2dcd2 opnum=3"));
    PurplexRulesRpcCall raw = built.call();
    raw.identity = PurplexRulesIdentity{&throwing_supply, &supplier};
    PurplexRulesDecision decision = fill_decision();
    std::int32_t got = 99;
    // When 판정하면,
    try {
        got = purplex_rules_evaluate_rpc(policy.get(), &raw, &decision);
    } catch (...) {
        check_that(false && "exception escaped evaluate_rpc");
    }
    // Then 상태 -3, allow a1 o0 m-1 e-1, reserved 0, calls=1.
    expect_equal(
            "rpc b2-1", evaluated_text(Evaluated{got, decision, supplier.calls}, true),
            "status -3, allow a1 o0 m-1 e-1 calls=1"
    );
    check_that(decision.reserved == 0);
}
