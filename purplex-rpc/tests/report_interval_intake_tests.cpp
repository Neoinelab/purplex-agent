// LDAP-005 RPC 규칙 받기: 적용한 문서의 보고 주기만 쓰고, 거부한 문서의 값은 쓰지 않으며, 문서가 없으면 30초를 쓴다.
#include <cstdint>
#include <string>
#include <vector>

#include "intake_rig.h"
#include "native_test.h"

namespace {

using rpc_test::IntakeRig;
using rpc_test::drain;
using rpc_test::operation_of;
using rpc_test::three_rule_document;

// 문서 첫 바이트를 바꿔 해시가 칸 정보와 어긋나게 한다. 일련번호 2는 칸 0이고 문서는 위치 128에 있다.
constexpr std::size_t kSlotZeroDocument = 128;

// 한 번 확인한 뒤 나온 관리 줄의 종류를 차례로 돌려준다.
std::vector<std::string> reports_of(IntakeRig& t) {
    std::vector<std::string> operations;
    for (const std::string& line : drain(t.state().events)) {
        operations.push_back(operation_of(line));
    }
    return operations;
}

// 보고 주기 interval_sec초 문서(일련번호 1)를 이미 적용한 상태를 만든다.
void apply_a_document_with_interval(IntakeRig& t, std::uint32_t interval_sec) {
    t.image().publish(1, three_rule_document());
    t.image().put_report_interval(interval_sec);
    t.check();
    drain(t.state().events);
}

} // namespace

// Scenario: LDAP-005/S-15 RPC 규칙 받기는 적용한 문서의 보고 주기만 쓴다.
PURPLEX_TEST(without_any_document_nothing_is_reported_and_the_interval_stays_30_seconds) {
    // Given 문서를 적용한 적 없는 규칙 없음 상태.
    IntakeRig t;
    t.start_protection();
    // When 문서가 없는(일련번호 0) 공유 메모리로 한 번 확인한다.
    const purplex_rpc::IntakeResult result = t.check();
    // Then 보내는 적용 보고는 없고 보고 주기는 30초이다.
    check_that(reports_of(t).empty());
    check_that(result.report_interval_sec == 30);
}

// Scenario: LDAP-005/S-15 RPC 규칙 받기는 적용한 문서의 보고 주기만 쓴다.
PURPLEX_TEST(applying_a_good_document_with_header_10_reports_config_updated_and_uses_10_seconds) {
    // Given 문서를 적용한 적 없는 규칙 없음 상태.
    IntakeRig t;
    t.start_protection();
    // When 머리말 +24가 10인 정상 문서로 한 번 확인한다.
    t.image().publish(1, three_rule_document());
    t.image().put_report_interval(10);
    const purplex_rpc::IntakeResult result = t.check();
    // Then 적용 보고는 config_updated이고 보고 주기는 10초이다.
    check_that(reports_of(t) == std::vector<std::string>{"config_updated"});
    check_that(result.report_interval_sec == 10);
}

// Scenario: LDAP-005/S-15 RPC 규칙 받기는 적용한 문서의 보고 주기만 쓴다.
PURPLEX_TEST(a_document_with_header_20_and_a_wrong_hash_is_rejected_and_the_interval_stays_10_seconds) {
    // Given 보고 주기 10초 문서를 적용한 상태.
    IntakeRig t;
    t.start_protection();
    apply_a_document_with_interval(t, 10);
    // When 머리말 +24가 20이고 해시가 틀린 문서로 한 번 확인한다.
    t.image().publish(2, rpc_test::numbered_document(2));
    t.image().put_report_interval(20);
    t.image().data()[kSlotZeroDocument] ^= 0x01;
    const purplex_rpc::IntakeResult result = t.check();
    // Then 적용 보고는 config_rejected이고 보고 주기는 10초로 남는다.
    check_that(reports_of(t) == std::vector<std::string>{"config_rejected"});
    check_that(result.report_interval_sec == 10);
}

// Scenario: LDAP-005/S-15 RPC 규칙 받기는 적용한 문서의 보고 주기만 쓴다.
PURPLEX_TEST(a_document_with_header_20_that_does_not_compile_is_rejected_and_the_interval_stays_10_seconds) {
    // Given 보고 주기 10초 문서를 적용한 상태.
    IntakeRig t;
    t.start_protection();
    apply_a_document_with_interval(t, 10);
    // When 머리말 +24가 20이고 해시는 맞지만 컴파일되지 않는 문서로 한 번 확인한다.
    const std::string uncompilable =
            rpc_test::free_form_document({rpc_test::rule("a", "block", rpc_test::drs_match())});
    t.image().publish(2, uncompilable);
    t.image().put_report_interval(20);
    const purplex_rpc::IntakeResult result = t.check();
    // Then 적용 보고는 config_rejected이고 보고 주기는 10초로 남는다.
    check_that(reports_of(t) == std::vector<std::string>{"config_rejected"});
    check_that(result.report_interval_sec == 10);
}
