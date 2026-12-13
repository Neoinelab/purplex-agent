// RPC-003 빈 규칙 문서를 첫 문서로 적용한 DLL의 호출 처리(BR-76).
#include <string>
#include <vector>

#include "call_rig.h"
#include "dll_startup.h"
#include "fake_startup_steps.h"
#include "native_test.h"
#include "rule_intake.h"

namespace {

using rpc_test::CallRig;
using rpc_test::drain;
using rpc_test::hash_text;
using rpc_test::terminated;
using rpc_test::text_of;

constexpr unsigned long kNoCallActive = 1725;
constexpr unsigned long kOtherBindingError = 1702;

// 일련번호 1의 빈 규칙 문서로 시작 판단을 거쳐 보호를 시작하고 그 문서의 해시 글자를 돌려준다.
std::string start_with_empty_rules(CallRig& t) {
    const std::string document = rpc_test::canonical_document({});
    rpc_test::FakeSteps steps(t.state());
    steps.image.publish(1, document);
    purplex_rpc::RuleIntake intake(t.state());
    const purplex_rpc::StartupVerdict verdict = purplex_rpc::DllStartup(steps, t.state(), intake).run();
    check_that(verdict == purplex_rpc::StartupVerdict::hooked);
    drain(t.state().events);
    return hash_text(rpc_test::compile_policy(document)->hash());
}

// 판정 함수 1번, 원래 함수 1번, 대표 규칙 없는 Allowed 이벤트 1개인지 본다.
void check_judged_and_recorded(CallRig& t, const std::string& hash, const std::string& protocol) {
    const rpc_test::RunOutcome outcome = t.call("NdrServerCallAll");
    check_that(!outcome.raised);
    check_that(t.env.judge_calls == 1);
    check_that(t.original_calls == 1);
    const std::vector<std::string> lines = t.events();
    check_that(lines.size() == 1);
    if (lines.size() != 1) {
        return;
    }
    check_that(text_of(lines[0], "Action") == "Allowed");
    check_that(text_of(lines[0], "MatchedRuleName").empty());
    check_that(text_of(lines[0], "RulesetHash") == hash);
    check_that(text_of(lines[0], "Protocol") == protocol);
    check_that(text_of(lines[0], "FunctionName") == "NdrServerCallAll");
    check_that(t.state().diagnostics.line_count() == 0);
    check_that(t.faults() == 0);
}

// 로컬 호출과 호출 문맥 없음은 판정과 이벤트 없이 원래 함수만 부르는지 본다.
void check_passed_without_event(CallRig& t) {
    const rpc_test::RunOutcome outcome = t.call("NdrServerCallAll");
    check_that(!outcome.raised);
    check_that(t.env.judge_calls == 0);
    check_that(t.original_calls == 1);
    check_that(t.events().empty());
    check_that(t.state().diagnostics.line_count() == 0);
    check_that(t.faults() == 0);
}

} // namespace

// Scenario: RPC-003/S-63 빈 규칙 문서를 적용한 DLL은 원격 호출을 판정 함수로 허용하고 기록한다.
PURPLEX_TEST(empty_rules_judge_and_record_a_tcp_call_as_allowed) {
    // Given 빈 규칙 문서로 보호를 시작한 상태와 ncacn_ip_tcp 바인딩의 호출.
    CallRig t;
    const std::string hash = start_with_empty_rules(t);
    t.env.binding_text = terminated(u"ncacn_ip_tcp:10.0.0.5[49731]");
    // When 호출을 처리한다. Then 판정 함수로 허용하고 빈 규칙 문서의 해시로 기록한다.
    check_judged_and_recorded(t, hash, "ncacn_ip_tcp");
}

// Scenario: RPC-003/S-63 빈 규칙 문서를 적용한 DLL은 원격 호출을 판정 함수로 허용하고 기록한다.
PURPLEX_TEST(empty_rules_pass_a_local_call_without_judgement) {
    CallRig t;
    start_with_empty_rules(t);
    t.env.binding_text = terminated(u"ncalrpc:[LRPC-0a1b2c]");
    check_passed_without_event(t);
}

// Scenario: RPC-003/S-63 빈 규칙 문서를 적용한 DLL은 원격 호출을 판정 함수로 허용하고 기록한다.
PURPLEX_TEST(empty_rules_pass_a_call_without_context_without_judgement) {
    CallRig t;
    start_with_empty_rules(t);
    t.env.binding_status = kNoCallActive;
    t.env.binding_text.clear();
    check_passed_without_event(t);
}

// Scenario: RPC-003/S-63 빈 규칙 문서를 적용한 DLL은 원격 호출을 판정 함수로 허용하고 기록한다.
PURPLEX_TEST(empty_rules_judge_and_record_other_binding_errors_with_an_empty_protocol) {
    CallRig t;
    const std::string hash = start_with_empty_rules(t);
    t.env.binding_status = kOtherBindingError;
    t.env.binding_text.clear();
    check_judged_and_recorded(t, hash, "");
}
