#include <string>
#include <vector>

#include "call_rig.h"
#include "native_test.h"

namespace {

using rpc_test::CallRig;
using rpc_test::number_of;
using rpc_test::rule;
using rpc_test::terminated;
using rpc_test::text_of;

constexpr unsigned long kAccessDenied = 5;
constexpr unsigned long kNoCallActive = 1725;
constexpr unsigned long kOtherBindingError = 1702;
const std::string kUuidOnly = std::string("{\"uuid\":\"") + rpc_test::kDrsUuid + "\"}";

// protocol ncalrpc 조건의 block 규칙과 조건 없는 audit block 규칙.
void use_local_and_catch_all_rules(CallRig& t) {
    t.use_rules(
            {rule("local-block", "block", "{\"protocol\":\"ncalrpc\"}", false),
             rule("all-block", "block", "{}", true)}
    );
}

void check_passed_without_judgement(CallRig& t, const rpc_test::RunOutcome& outcome) {
    check_that(t.env.judge_calls == 0);
    check_that(t.original_calls == 1);
    check_that(!outcome.raised);
}

} // namespace

// Scenario: RPC-003/S-24 프로토콜 자리가 ncalrpc인 호출만 판정 없이 통과한다.
PURPLEX_TEST(a_lowercase_ncalrpc_binding_passes_without_judgement) {
    CallRig t;
    use_local_and_catch_all_rules(t);
    t.env.binding_text = terminated(u"ncalrpc:[LRPC-0a1b2c]");
    check_passed_without_judgement(t, t.call());
}

// Scenario: RPC-003/S-24 프로토콜 자리가 ncalrpc인 호출만 판정 없이 통과한다.
PURPLEX_TEST(an_uppercase_ncalrpc_binding_passes_without_judgement) {
    CallRig t;
    use_local_and_catch_all_rules(t);
    t.env.binding_text = terminated(u"NCALRPC:[LRPC-0a1b2c]");
    check_passed_without_judgement(t, t.call());
}

// Scenario: RPC-003/S-24 프로토콜 자리가 ncalrpc인 호출만 판정 없이 통과한다.
PURPLEX_TEST(an_object_uuid_prefixed_ncalrpc_binding_passes_without_judgement) {
    CallRig t;
    use_local_and_catch_all_rules(t);
    t.env.binding_text = terminated(u"12345678-1234-abcd-ef00-0123456789ab@ncalrpc:");
    check_passed_without_judgement(t, t.call());
}

// Scenario: RPC-003/S-24 프로토콜 자리가 ncalrpc인 호출만 판정 없이 통과한다.
PURPLEX_TEST(ncalrpc_text_outside_the_protocol_slot_is_still_judged) {
    CallRig t;
    use_local_and_catch_all_rules(t);
    t.env.binding_text = terminated(u"ncacn_ip_tcp:10.0.0.5[ncalrpc-endpoint]");
    const rpc_test::RunOutcome outcome = t.call();
    check_that(t.env.judge_calls == 1);
    check_that(t.original_calls == 0);
    check_that(outcome.raised && outcome.code == kAccessDenied);
}

// Scenario: RPC-003/S-25 클라이언트 바인딩 조회 실패는 오류 코드에 따라 다르게 다룬다.
PURPLEX_TEST(binding_error_1725_passes_without_judgement_or_event) {
    CallRig t;
    t.use_rules({rule("uuid-block", "block", kUuidOnly, true)});
    t.env.binding_status = kNoCallActive;
    t.env.binding_text.clear();
    check_passed_without_judgement(t, t.call());
    check_that(t.events().empty());
}

// Scenario: RPC-003/S-25 클라이언트 바인딩 조회 실패는 오류 코드에 따라 다르게 다룬다.
PURPLEX_TEST(binding_error_1702_is_judged_with_empty_protocol_and_unknown_ip_and_blocked) {
    CallRig t;
    t.use_rules({rule("uuid-block", "block", kUuidOnly, true)});
    t.env.binding_status = kOtherBindingError;
    t.env.binding_text.clear();
    t.env.peer = std::nullopt;
    const rpc_test::RunOutcome outcome = t.call();
    check_that(t.env.judged_protocol.empty());
    check_that(t.env.judged_address.empty());
    check_that(outcome.raised && outcome.code == kAccessDenied);
    check_that(t.events().size() == 1);
}

// Scenario: RPC-003/S-57 규칙 없음 상태의 원격 호출은 판정 함수 없이 허용하고 기록한다.
PURPLEX_TEST(no_rules_state_allows_a_tcp_call_without_judgement_and_records_it) {
    // Given 보호 시작 표시가 켜진 규칙 없음 상태와 ncacn_ip_tcp 바인딩의 호출.
    CallRig t;
    t.use_no_rules_state();
    // When NdrServerCallAll 진입점으로 호출을 처리한다.
    const rpc_test::RunOutcome outcome = t.call("NdrServerCallAll");
    // Then 판정 함수는 0번 불리고 원래 함수는 1번 불린다.
    check_that(t.env.judge_calls == 0);
    check_that(t.original_calls == 1);
    check_that(!outcome.raised);
    // And 일반 이벤트는 비어 있는 규칙 이름·해시의 Allowed 이벤트 1개이다.
    const std::vector<std::string> lines = t.events();
    check_that(lines.size() == 1);
    check_that(text_of(lines[0], "Action") == "Allowed");
    check_that(text_of(lines[0], "MatchedRuleName").empty());
    check_that(text_of(lines[0], "RulesetHash").empty());
    check_that(text_of(lines[0], "Protocol") == "ncacn_ip_tcp");
    check_that(text_of(lines[0], "FunctionName") == "NdrServerCallAll");
    // And 가장 횟수는 1이고 verbose 진단은 0줄이며 잡은 오류 수는 0이다.
    check_that(t.env.impersonate_calls == 1);
    check_that(t.state().diagnostics.line_count() == 0);
    check_that(t.faults() == 0);
}

// Scenario: RPC-003/S-57 규칙 없음 상태의 원격 호출은 판정 함수 없이 허용하고 기록한다.
PURPLEX_TEST(no_rules_state_passes_a_local_call_without_event_or_impersonation) {
    CallRig t;
    t.use_no_rules_state();
    t.env.binding_text = terminated(u"ncalrpc:[LRPC-0a1b2c]");
    const rpc_test::RunOutcome outcome = t.call("NdrServerCallAll");
    check_passed_without_judgement(t, outcome);
    check_that(t.events().empty());
    check_that(t.env.impersonate_calls == 0);
    check_that(t.state().diagnostics.line_count() == 0);
    check_that(t.faults() == 0);
}

// Scenario: RPC-003/S-57 규칙 없음 상태의 원격 호출은 판정 함수 없이 허용하고 기록한다.
PURPLEX_TEST(no_rules_state_passes_a_no_call_active_binding_without_event_or_impersonation) {
    CallRig t;
    t.use_no_rules_state();
    t.env.binding_status = kNoCallActive;
    t.env.binding_text.clear();
    const rpc_test::RunOutcome outcome = t.call("NdrServerCallAll");
    check_passed_without_judgement(t, outcome);
    check_that(t.events().empty());
    check_that(t.env.impersonate_calls == 0);
    check_that(t.faults() == 0);
}

// Scenario: RPC-003/S-57 규칙 없음 상태의 원격 호출은 판정 함수 없이 허용하고 기록한다.
PURPLEX_TEST(no_rules_state_records_other_binding_errors_with_an_empty_protocol) {
    CallRig t;
    t.use_no_rules_state();
    t.env.binding_status = kOtherBindingError;
    t.env.binding_text.clear();
    const rpc_test::RunOutcome outcome = t.call("NdrServerCallAll");
    check_that(t.env.judge_calls == 0);
    check_that(t.original_calls == 1);
    check_that(!outcome.raised);
    const std::vector<std::string> lines = t.events();
    check_that(lines.size() == 1);
    check_that(text_of(lines[0], "Action") == "Allowed");
    check_that(text_of(lines[0], "Protocol").empty());
    check_that(number_of(lines[0], "OpNum") == 3);
    check_that(t.env.impersonate_calls == 1);
    check_that(t.state().diagnostics.line_count() == 0);
    check_that(t.faults() == 0);
}
