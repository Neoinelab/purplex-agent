#include <cstdint>
#include <string>
#include <vector>

#include "intake_rig.h"
#include "native_test.h"

namespace {

using purplex_rpc::IntakeStage;
using rpc_test::IntakeRig;
using rpc_test::ThrowAt;
using rpc_test::drain;
using rpc_test::hash_of;
using rpc_test::hash_text;
using rpc_test::kSlotOneInfo;
using rpc_test::kSlotZeroInfo;
using rpc_test::number_of;
using rpc_test::text_of;
using rpc_test::three_rule_document;

} // namespace

// Scenario: RPC-003/S-04 규칙 통로를 열면 첫 문서를 기다리지 않고 후킹하고 값이 비어 있는 보호 시작을 먼저 알린다.
PURPLEX_TEST(after_hooking_the_first_document_is_applied_with_a_config_updated_after_protection_added) {
    // Given 일련번호 1의 정상 문서가 공유 메모리에 있고 후킹을 확정한 상태.
    IntakeRig t;
    const std::string document = three_rule_document();
    t.image().publish(1, document);
    rpc_test::FakeSteps steps(t.state());
    purplex_rpc::DllStartup(steps, t.state()).run();
    // When 규칙 받기 판단이 한 번 확인한다.
    t.check();
    // Then 첫 관리 이벤트는 protection_added, 다음은 그 문서의 config_updated이다.
    const std::vector<std::string> lines = drain(t.state().events);
    check_that(lines.size() == 2);
    check_that(text_of(lines[0], "Operation") == "protection_added");
    check_that(text_of(lines[1], "Operation") == "config_updated");
    check_that(number_of(lines[1], "ConfigSequence") == 1);
    check_that(text_of(lines[1], "DocumentHash") == hash_text(hash_of(document)));
    check_that(text_of(lines[1], "RulesetHash") == hash_text(hash_of(document)));
    check_that(number_of(lines[1], "ProcessID") == 812);
    check_that(text_of(lines[1], "ProcessName") == "lsass.exe");
}

// Scenario: RPC-003/S-04 규칙 통로를 열면 첫 문서를 기다리지 않고 후킹하고 값이 비어 있는 보호 시작을 먼저 알린다.
PURPLEX_TEST(after_hooking_without_a_document_only_protection_added_is_reported) {
    // Given 문서가 없는(일련번호 0) 공유 메모리와 후킹을 확정한 상태.
    IntakeRig t;
    rpc_test::FakeSteps steps(t.state());
    purplex_rpc::DllStartup(steps, t.state()).run();
    // When 규칙 받기 판단이 한 번 확인한다.
    t.check();
    // Then 관리 이벤트는 protection_added 하나뿐이다.
    const std::vector<std::string> lines = drain(t.state().events);
    check_that(lines.size() == 1);
    check_that(text_of(lines[0], "Operation") == "protection_added");
}

// Scenario: RPC-003/S-05 후킹 뒤 첫 문서가 거부되면 DLL은 남아 거부만 알리고 다음 정상 문서로 보호를 시작한다.
PURPLEX_TEST(a_rejected_first_document_reports_only_config_rejected_and_the_next_good_one_starts_protection) {
    // Given 후킹을 확정하고 protection_added를 보낸 규칙 없음 상태.
    IntakeRig t;
    t.start_protection();
    // And 정규화 문서가 아닌 RpcRuleSet 문서가 일련번호 1로 든 공유 메모리 이미지.
    const std::string raw =
            rpc_test::free_form_document({rpc_test::rule("a", "block", rpc_test::drs_match())});
    t.image().publish(1, raw);
    // When 규칙 받기 판단이 그 문서를 읽는다.
    t.check();
    // Then 관리 이벤트는 컴파일 결과의 첫 오류 문구를 담은 config_rejected 하나이다.
    const std::vector<std::string> first = drain(t.state().events);
    check_that(first.size() == 1);
    check_that(text_of(first[0], "Operation") == "config_rejected");
    check_that(number_of(first[0], "ConfigSequence") == 1);
    check_that(text_of(first[0], "Reason") == rpc_test::first_compile_error(raw));
    // And 상태는 규칙 없음이다.
    check_that(t.state().policy.get() == nullptr);
    // When 다음 주기에 일련번호 2의 정상 문서를 읽는다.
    const std::string good = three_rule_document();
    t.apply(2, good);
    // Then config_updated 하나가 오고 지금 정책의 해시는 일련번호 2 문서의 해시이다.
    const std::vector<std::string> second = drain(t.state().events);
    check_that(second.size() == 1);
    check_that(text_of(second[0], "Operation") == "config_updated");
    check_that(number_of(second[0], "ConfigSequence") == 2);
    check_that(t.policy_hash() == hash_of(good));
}

// Scenario: RPC-003/S-09 새 정상 문서는 정책을 바꾸고 두 해시가 같은 적용 보고를 만든다.
PURPLEX_TEST(a_new_good_document_replaces_the_policy_and_reports_equal_hashes) {
    // Given 일련번호 1의 정책이 적용된 상태와 규칙 3개짜리 새 문서가 일련번호 2로 든 공유 메모리 이미지.
    IntakeRig t;
    t.apply(1, rpc_test::numbered_document(1));
    drain(t.state().events);
    const std::string document = three_rule_document();
    // When 규칙 받기 판단이 다음 주기에 문서를 읽는다.
    t.apply(2, document);
    // Then 지금 정책의 해시는 새 문서의 해시이다.
    check_that(t.policy_hash() == hash_of(document));
    // And config_updated의 일련번호는 2이고 규칙 수는 3이다.
    const std::vector<std::string> lines = drain(t.state().events);
    check_that(lines.size() == 1);
    check_that(text_of(lines[0], "Operation") == "config_updated");
    check_that(number_of(lines[0], "ConfigSequence") == 2);
    check_that(number_of(lines[0], "RuleCount") == 3);
    // And 문서 해시와 규칙 묶음 해시는 같은 값이다.
    check_that(text_of(lines[0], "DocumentHash") == text_of(lines[0], "RulesetHash"));
    check_that(text_of(lines[0], "RulesetHash") == hash_text(hash_of(document)));
}

// Scenario: RPC-003/S-10 잘못된 새 문서는 이전 정책을 바꾸지 않는다.
PURPLEX_TEST(a_document_whose_slot_hash_differs_is_rejected_and_the_old_policy_stays) {
    IntakeRig t;
    const std::string first = rpc_test::numbered_document(1);
    t.apply(1, first);
    drain(t.state().events);
    // Given 칸 정보의 해시와 문서가 다른 일련번호 2 문서.
    t.image().publish(2, rpc_test::numbered_document(2));
    t.image().put_u64(kSlotZeroInfo + 16, 0x1234);
    // When 규칙 받기 판단이 다음 주기에 문서를 읽는다.
    t.check();
    // Then 지금 정책의 해시는 일련번호 1 문서의 해시 그대로이다.
    check_that(t.policy_hash() == hash_of(first));
    // And config_rejected의 일련번호는 2이고 Reason은 머리말과 다르다는 문구이다.
    const std::vector<std::string> lines = drain(t.state().events);
    check_that(lines.size() == 1);
    check_that(text_of(lines[0], "Operation") == "config_rejected");
    check_that(number_of(lines[0], "ConfigSequence") == 2);
    check_that(text_of(lines[0], "Reason") == "문서 해시가 머리말과 다릅니다");
}

// Scenario: RPC-003/S-10 잘못된 새 문서는 이전 정책을 바꾸지 않는다.
PURPLEX_TEST(a_non_normalized_document_is_rejected_with_the_first_compile_error_and_the_old_policy_stays) {
    IntakeRig t;
    const std::string first = rpc_test::numbered_document(1);
    t.apply(1, first);
    drain(t.state().events);
    // Given 정규화 문서가 아닌 일련번호 2 문서.
    const std::string raw =
            rpc_test::free_form_document({rpc_test::rule("x", "block", rpc_test::drs_match())});
    // When 규칙 받기 판단이 다음 주기에 문서를 읽는다.
    t.apply(2, raw);
    // Then 이전 정책을 지키고 Reason은 컴파일 결과의 첫 오류 문구이다.
    check_that(t.policy_hash() == hash_of(first));
    const std::vector<std::string> lines = drain(t.state().events);
    check_that(lines.size() == 1);
    check_that(number_of(lines[0], "ConfigSequence") == 2);
    check_that(text_of(lines[0], "Reason") == rpc_test::first_compile_error(raw));
}

