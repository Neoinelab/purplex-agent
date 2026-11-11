#include "native_test.h"
#include "input_limit.h"
#include "request_decode.h"
#include "request_memory_fixture.h"
#include "connection_directory.h"
#include <barrier>
#include <thread>

namespace {

// Scenario: LDAP-003/S-10 충돌한 연결을 지워도 다른 연결의 주소와 사용자는 남는다.
PURPLEX_TEST(collision_removal_then_bind_keeps_single_complete_connection) {
    purplex_ldap::ConnectionDirectory directory(8);
    directory.remember_address(0x1000, {"10.0.0.1", "101", {}});
    directory.remember_address(0x1080, {"10.0.0.2", "102", {}});
    directory.forget(0x1000);
    directory.remember_user(0x1080, "CORP\\alice");
    const auto found = directory.find(0x1080);
    check_that(found.address == "10.0.0.2");
    check_that(found.port == "102");
    check_that(found.user == "CORP\\alice");
    directory.forget(0x1080);
    check_that(directory.find(0x1080).address.empty());
}

// Scenario: LDAP-003/S-10 충돌한 연결을 지워도 다른 연결의 주소와 사용자는 남는다.
PURPLEX_TEST(concurrent_connection_insert_does_not_leave_duplicates) {
    purplex_ldap::ConnectionDirectory directory(8);
    for (int at = 0; at < 100; ++at) {
        std::barrier ready(3);
        std::thread first([&] { ready.arrive_and_wait(); directory.remember_address(0x1000, {"10.0.0.1", "101", {}}); });
        std::thread second([&] { ready.arrive_and_wait(); directory.remember_address(0x1000, {"10.0.0.2", "102", {}}); });
        ready.arrive_and_wait(); first.join(); second.join();
        check_that(!directory.find(0x1000).address.empty());
        directory.forget(0x1000);
        check_that(directory.find(0x1000).address.empty());
    }
}

// Scenario: LDAP-003/S-06 너무 깊은 검색 조건과 너무 많은 속성에는 상한을 적용한다.
PURPLEX_TEST(decodes_search_fields_and_escapes_filter_values) {
    ldap_test::RequestArena arena;
    arena.slice(16, 1024, "DC=corp");
    arena.put<std::uint32_t>(32, 2);
    arena.put<std::uint64_t>(56, 4);
    arena.slice(64, 1100, "cn");
    arena.slice(80, 1200, "a*(b)");
    const auto request = purplex_ldap::decode_request(arena, {5, arena.at(0)});
    check_that(request.scope == 3);
    check_that(request.event.dn == "DC=corp");
    check_that(request.event.filter == "(cn=a\\2a\\28b\\29)");
}

// Scenario: LDAP-003/S-06 너무 깊은 검색 조건과 너무 많은 속성에는 상한을 적용한다.
PURPLEX_TEST(deep_filter_is_rejected_before_evaluation) {
    ldap_test::RequestArena arena;
    for (std::size_t at = 0; at < 33; ++at) {
        const auto offset = 8 + at * 80;
        arena.put<std::uint64_t>(offset, 3);
        arena.put<std::uintptr_t>(offset + 8, arena.at(offset + 80));
    }
    // LDAP-004 BR-1: 깊이 33은 해석 오류가 아니라 상한 초과(filter_depth)다.
    bool exceeded = false;
    try { purplex_ldap::decode_search_filter(arena, arena.at(0)); }
    catch (const purplex_ldap::InputLimitExceeded& error) { exceeded = error.limit == purplex_ldap::InputLimit::filter_depth; }
    check_that(exceeded);
}

// Scenario: LDAP-003/S-06 너무 깊은 검색 조건과 너무 많은 속성에는 상한을 적용한다.
PURPLEX_TEST(too_many_attributes_keep_names_for_decision_but_drop_audit) {
    ldap_test::RequestArena arena;
    arena.put<std::uintptr_t>(32, arena.at(4096));
    for (std::size_t at = 0; at < 1025; ++at) {
        const auto offset = 4096 + at * 32;
        arena.put<std::uintptr_t>(offset, at == 1024 ? 0 : arena.at(offset + 32));
        arena.slice(offset + 8, 1000, "cn");
    }
    const auto request = purplex_ldap::decode_request(arena, {1, arena.at(0)});
    check_that(request.oversized_attributes);
    check_that(request.event.attributes.size() == 1025);
}

// Scenario: LDAP-003/S-06 너무 깊은 검색 조건과 너무 많은 속성에는 상한을 적용한다.
PURPLEX_TEST(connection_removal_does_not_reuse_bound_user) {
    purplex_ldap::ConnectionDirectory directory(8);
    directory.remember_address(0x1000, {"fe80::1", "389", {}});
    directory.remember_user(0x1000, "CORP\\alice");
    check_that(directory.find(0x1000).user == "CORP\\alice");
    directory.forget(0x1000);
    directory.remember_address(0x1000, {"10.0.0.1", "390", {}});
    const auto reused = directory.find(0x1000);
    check_that(reused.user.empty());
    check_that(reused.address == "10.0.0.1");
}
} // namespace
