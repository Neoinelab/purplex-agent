#include <string>
#include <stdexcept>
#ifndef NOMINMAX
#define NOMINMAX
#endif
#include <windows.h>
#include "native_test.h"
#include "contract_samples.h"
#include "policy_document.h"
#include "quiescent_value.h"
#include "fault_barrier.h"
#include "enforcement.h"
#include "reader_boundary.h"

namespace {

struct EscapedOriginal { purplex_hostkit::ActiveReaders readers; purplex_hostkit::FaultCounter faults; int calls = 0; };

bool original_seh_escapes(EscapedOriginal& state) {
    __try {
        purplex_hostkit::with_readers(state.readers, [&] {
            return purplex_hostkit::fault_barrier(state.faults, [&] {
                ++state.calls; RaiseException(EXCEPTION_ACCESS_VIOLATION, 0, 0, nullptr); return 7;
            }, [](auto& call) { return call.call_original(); });
        });
    } __except (GetExceptionCode() == EXCEPTION_ACCESS_VIOLATION ? EXCEPTION_EXECUTE_HANDLER : EXCEPTION_CONTINUE_SEARCH) {
        return true;
    }
    return false;
}

// Scenario: LDAP-003/S-05 이벤트 작성 오류가 차단을 허용으로 바꾸지 않는다.
PURPLEX_TEST(original_seh_propagates_without_leaking_reader_reference) {
    EscapedOriginal state;
    check_that(original_seh_escapes(state));
    check_that(state.calls == 1);
    check_that(state.readers.empty());
    check_that(state.faults.caught() == 0);
}

// Scenario: LDAP-003/S-02 잘못된 새 문서는 이전 정책을 바꾸지 않는다.
PURPLEX_TEST(rejected_hook_policy_keeps_published_document) {
    const auto text = contract_samples::read_text("hook-config/b1-1.hook-config.json");
    auto read = purplex_ldap::read_policy_document(std::span(reinterpret_cast<const std::uint8_t*>(text.data()), text.size()));
    check_that(read.document != nullptr);
    purplex_hostkit::ActiveReaders readers;
    purplex_hostkit::QuiescentValue<purplex_ldap::PolicyDocument> versions(readers);
    const auto hash = read.document->hash;
    check_that(versions.replace(std::move(read.document)));
    const auto invalid = contract_samples::read_text("hook-config/reject-version.json");
    auto rejected = purplex_ldap::read_policy_document(std::span(reinterpret_cast<const std::uint8_t*>(invalid.data()), invalid.size()));
    check_that(rejected.document == nullptr);
    check_that(!rejected.reason.empty());
    check_that(versions.get()->hash == hash);
}

// Rule: a hook config that carries an allow rule is not applied (PRD FR-RULE-07).
PURPLEX_TEST(hook_policy_with_an_allow_rule_is_not_applied) {
    std::string text = contract_samples::read_text("hook-config/ldap-empty.hook-config.json");
    const std::string empty_rules = "\"rules\":[]";
    const auto at = text.find(empty_rules);
    check_that(at != std::string::npos);
    text.replace(at, empty_rules.size(), "\"rules\":[{\"action\":\"allow\",\"audit\":true,\"match\":{\"users\":[\"S-1-5-18\"]}}]");
    auto read = purplex_ldap::read_policy_document(std::span(reinterpret_cast<const std::uint8_t*>(text.data()), text.size()));
    check_that(read.document == nullptr);
    check_that(read.reason.find("allow 규칙은 지금 사용할 수 없습니다") != std::string::npos);
}

// Scenario: LDAP-003/S-05 이벤트 작성 오류가 차단을 허용으로 바꾸지 않는다.
PURPLEX_TEST(audit_fault_keeps_ldap_block_result) {
    purplex_hostkit::FaultCounter faults;
    int originals = 0;
    auto original = [&] { ++originals; return 0; };
    const auto result = purplex_hostkit::fault_barrier(faults, original, [&](auto& call) {
        return purplex_ldap::enforce_request(call, {true, false, true}, purplex_ldap::RequestActions{
            [] { throw std::runtime_error("검색 조건을 바꾸면 안 됨"); },
            [] { throw std::runtime_error("감사 오류"); }});
    });
    check_that(result == 50);
    check_that(originals == 0);
    check_that(faults.caught() == 1);
}

// Scenario: LDAP-003/S-05 이벤트 작성 오류가 차단을 허용으로 바꾸지 않는다.
PURPLEX_TEST(search_audit_fault_keeps_original_zero_result) {
    purplex_hostkit::FaultCounter faults;
    int originals = 0;
    bool masked = false;
    const auto result = purplex_hostkit::fault_barrier(faults, [&] { ++originals; return masked ? 0 : 7; }, [&](auto& call) {
        return purplex_ldap::enforce_request(call, {true, true, true}, purplex_ldap::RequestActions{
            [&] { masked = true; }, [] { throw std::runtime_error("감사 오류"); }});
    });
    check_that(result == 0);
    check_that(originals == 1);
    check_that(masked);
}

// Scenario: LDAP-003/S-02 잘못된 새 문서는 이전 정책을 바꾸지 않는다.
PURPLEX_TEST(old_policy_stays_alive_and_retirement_has_limit) {
    purplex_hostkit::ActiveReaders readers;
    purplex_hostkit::QuiescentValue<int> values(readers);
    check_that(values.replace(std::make_unique<int>(7)));
    {
        purplex_hostkit::ActiveReaders::Pin pin(readers);
        const auto* previous = values.get();
        for (int at = 0; at < 64; ++at) { check_that(values.replace(std::make_unique<int>(at))); }
        check_that(*previous == 7);
        check_that(!values.replace(std::make_unique<int>(100)));
    }
    values.collect();
    check_that(values.retained() == 0);
    check_that(values.replace(std::make_unique<int>(100)));
}
} // namespace
