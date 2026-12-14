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

// Rule: allow rules and condition-less block rules are refused at intake (PRD FR-RULE-07, FR-RULE-08).
PURPLEX_TEST(a_document_with_an_allow_rule_is_rejected_and_the_old_policy_stays) {
    IntakeRig t;
    const std::string first = rpc_test::numbered_document(1);
    t.apply(1, first);
    drain(t.state().events);
    t.apply(2, rpc_test::canonical_document({rpc_test::rule("a", "allow", rpc_test::drs_match())}));
    check_that(t.policy_hash() == hash_of(first));
    const std::vector<std::string> lines = drain(t.state().events);
    check_that(lines.size() == 1);
    check_that(text_of(lines[0], "Operation") == "config_rejected");
}
