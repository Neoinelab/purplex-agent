#include <cstdint>
#include <optional>
#include <vector>

#include "module_range.h"
#include "native_test.h"
#include "unload_policy.h"

namespace {

using purplex_hostkit::ModuleRange;
using purplex_ldap::ThreadPosition;
using purplex_ldap::UnhookAction;
using purplex_ldap::UnloadVerdict;

constexpr ModuleRange kDll{0x10000, 0x20000};
constexpr std::uint32_t kWorker = 7;

UnloadVerdict judge(const std::vector<ThreadPosition>& threads) {
    return purplex_ldap::judge_threads(threads, kDll, kWorker);
}

// 풀기 시도가 elapsed 밀리초에 끝났을 때 다음 행동을 정한다. 첫 시도는 0밀리초에 시작했다.
purplex_ldap::UnhookDecision after_unhook(std::int64_t elapsed, bool succeeded) {
    return purplex_ldap::decide_after_unhook({succeeded, elapsed});
}

void check_retry(std::int64_t elapsed) {
    const auto decision = after_unhook(elapsed, false);
    check_that(decision.action == UnhookAction::retry);
    check_that(decision.wait_ms == 100);
}

} // namespace

// Scenario: LDAP-004/S-17 풀기 실패 때 잰 시간으로 다시 시도할지 포기할지 정한다.
PURPLEX_TEST(a_failure_at_0_ms_retries_after_100_ms) {
    check_retry(0);
}

// Scenario: LDAP-004/S-17 풀기 실패 때 잰 시간으로 다시 시도할지 포기할지 정한다.
PURPLEX_TEST(a_failure_at_9999_ms_retries_after_100_ms) {
    check_retry(9999);
}

// Scenario: LDAP-004/S-17 풀기 실패 때 잰 시간으로 다시 시도할지 포기할지 정한다.
PURPLEX_TEST(a_failure_at_10000_ms_gives_up) {
    check_that(after_unhook(10000, false).action == UnhookAction::give_up);
}

// Scenario: LDAP-004/S-17 풀기 실패 때 잰 시간으로 다시 시도할지 포기할지 정한다.
PURPLEX_TEST(a_failure_at_10050_ms_gives_up) {
    check_that(after_unhook(10050, false).action == UnhookAction::give_up);
}

// Scenario: LDAP-004/S-17 풀기 실패 때 잰 시간으로 다시 시도할지 포기할지 정한다.
PURPLEX_TEST(a_success_at_9999_ms_proceeds_to_unloading) {
    check_that(after_unhook(9999, true).action == UnhookAction::proceed);
}

// Scenario: LDAP-004/S-18 스레드 목록 하나로 DLL을 내려도 되는지 판단한다.
PURPLEX_TEST(threads_outside_the_dll_range_allow_unloading) {
    check_that(judge({{1, false, 0x30000}, {2, false, 0x5000}}) == UnloadVerdict::may_unload);
}

// Scenario: LDAP-004/S-18 스레드 목록 하나로 DLL을 내려도 되는지 판단한다.
PURPLEX_TEST(a_thread_inside_the_dll_range_makes_unloading_wait) {
    check_that(judge({{1, false, 0x30000}, {2, false, 0x10010}}) == UnloadVerdict::must_wait);
}

// Scenario: LDAP-004/S-18 스레드 목록 하나로 DLL을 내려도 되는지 판단한다.
PURPLEX_TEST(the_first_address_of_the_dll_range_counts_as_inside) {
    check_that(judge({{1, false, 0x10000}}) == UnloadVerdict::must_wait);
}

// Scenario: LDAP-004/S-18 스레드 목록 하나로 DLL을 내려도 되는지 판단한다.
PURPLEX_TEST(a_finished_thread_counts_as_outside_even_with_a_last_position_inside) {
    check_that(judge({{3, true, 0x10010}}) == UnloadVerdict::may_unload);
}

// Scenario: LDAP-004/S-18 스레드 목록 하나로 DLL을 내려도 되는지 판단한다.
PURPLEX_TEST(a_thread_whose_position_cannot_be_read_counts_as_inside) {
    check_that(judge({{4, false, std::nullopt}}) == UnloadVerdict::must_wait);
}

// Scenario: LDAP-004/S-18 스레드 목록 하나로 DLL을 내려도 되는지 판단한다.
PURPLEX_TEST(the_worker_thread_is_ignored_even_inside_the_dll_range) {
    check_that(judge({{7, false, 0x10010}, {1, false, 0x30000}}) == UnloadVerdict::may_unload);
}

// Scenario: LDAP-004/S-18 스레드 목록 하나로 DLL을 내려도 되는지 판단한다.
PURPLEX_TEST(the_end_address_of_the_dll_range_counts_as_outside) {
    check_that(judge({{5, false, 0x20000}}) == UnloadVerdict::may_unload);
}
