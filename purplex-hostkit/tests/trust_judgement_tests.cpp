#include <cstdint>
#include <vector>

#include "native_test.h"
#include "trust_judgement.h"

namespace {

using purplex_hostkit::AceFacts;
using purplex_hostkit::ObjectFacts;
using purplex_hostkit::PipeServerFacts;
using purplex_hostkit::PipeServerVerdict;
using purplex_hostkit::Principal;

constexpr std::uint32_t kFullControl = 0x001F01FF;
constexpr std::uint32_t kMemoryReadMask = 0x00020004; // RPC-001의 공유 메모리 읽기 권한.
constexpr unsigned long kAccessDenied = 5;
constexpr unsigned long kInvalidParameter = 87;

ObjectFacts only_system(Principal owner) {
    return ObjectFacts{owner, true, true, {AceFacts{Principal::system, kFullControl}}};
}

bool ldap_trusts(const ObjectFacts& object) {
    return purplex_hostkit::is_trusted_object(object, purplex_hostkit::ldap_object_profile());
}

bool rpc_trusts(const ObjectFacts& object) {
    return purplex_hostkit::is_trusted_object(object, purplex_hostkit::rpc_object_profile(kMemoryReadMask));
}

ObjectFacts rpc_standard_object() {
    return ObjectFacts{
            Principal::system,
            true,
            true,
            {AceFacts{Principal::system, kFullControl},
             AceFacts{Principal::administrators, kMemoryReadMask},
             AceFacts{Principal::all_services, kMemoryReadMask}}
    };
}

PipeServerVerdict ldap_pipe(const PipeServerFacts& facts) {
    return purplex_hostkit::judge_pipe_server(facts, purplex_hostkit::ldap_pipe_server_profile());
}

PipeServerVerdict rpc_pipe(const PipeServerFacts& facts) {
    return purplex_hostkit::judge_pipe_server(facts, purplex_hostkit::rpc_pipe_server_profile());
}

PipeServerFacts opened_as(Principal user, Principal owner) {
    return PipeServerFacts{true, user, 0, owner};
}

PipeServerFacts open_failed(unsigned long error, Principal owner) {
    return PipeServerFacts{false, Principal::other, error, owner};
}

} // namespace

// Scenario: RPC-003/S-01 LDAP 프로필은 SYSTEM 전체 권한 ACE 하나만 믿는다.
PURPLEX_TEST(ldap_profile_trusts_system_owner_with_one_system_full_control_ace) {
    check_that(ldap_trusts(only_system(Principal::system)));
}

// Scenario: RPC-003/S-01 LDAP 프로필은 SYSTEM 전체 권한 ACE 하나만 믿는다.
PURPLEX_TEST(ldap_profile_trusts_administrators_owner_with_the_same_ace) {
    check_that(ldap_trusts(only_system(Principal::administrators)));
}

// Scenario: RPC-003/S-01 LDAP 프로필은 SYSTEM 전체 권한 ACE 하나만 믿는다.
PURPLEX_TEST(ldap_profile_rejects_an_extra_administrators_read_ace) {
    ObjectFacts object = only_system(Principal::system);
    object.aces.push_back(AceFacts{Principal::administrators, kMemoryReadMask});
    check_that(!ldap_trusts(object));
}

// Scenario: RPC-003/S-01 LDAP 프로필은 SYSTEM 전체 권한 ACE 하나만 믿는다.
PURPLEX_TEST(ldap_profile_rejects_a_null_dacl) {
    ObjectFacts object = only_system(Principal::system);
    object.has_dacl = false;
    object.aces.clear();
    check_that(!ldap_trusts(object));
}

// Scenario: RPC-003/S-01 LDAP 프로필은 SYSTEM 전체 권한 ACE 하나만 믿는다.
PURPLEX_TEST(ldap_profile_rejects_a_dacl_that_still_inherits) {
    ObjectFacts object = only_system(Principal::system);
    object.dacl_protected = false;
    check_that(!ldap_trusts(object));
}

// Scenario: RPC-003/S-01 LDAP 프로필은 SYSTEM 전체 권한 ACE 하나만 믿는다.
PURPLEX_TEST(ldap_profile_rejects_a_network_service_owner) {
    check_that(!ldap_trusts(only_system(Principal::network_service)));
}

// Scenario: RPC-003/S-02 RPC 프로필은 쓰기 권한이 SYSTEM에만 있을 때 믿는다.
PURPLEX_TEST(rpc_profile_trusts_read_only_administrators_and_all_services) {
    check_that(rpc_trusts(rpc_standard_object()));
}

// Scenario: RPC-003/S-02 RPC 프로필은 쓰기 권한이 SYSTEM에만 있을 때 믿는다.
PURPLEX_TEST(rpc_profile_rejects_a_write_right_on_the_all_services_ace) {
    ObjectFacts object = rpc_standard_object();
    object.aces[2].access_mask = kMemoryReadMask | 0x2;
    check_that(!rpc_trusts(object));
}

// Scenario: RPC-003/S-02 RPC 프로필은 쓰기 권한이 SYSTEM에만 있을 때 믿는다.
PURPLEX_TEST(rpc_profile_rejects_an_everyone_read_ace_outside_the_profile) {
    ObjectFacts object = rpc_standard_object();
    object.aces.push_back(AceFacts{Principal::everyone, kMemoryReadMask});
    check_that(!rpc_trusts(object));
}

// Scenario: RPC-003/S-02 RPC 프로필은 쓰기 권한이 SYSTEM에만 있을 때 믿는다.
PURPLEX_TEST(rpc_profile_rejects_a_null_dacl) {
    ObjectFacts object = rpc_standard_object();
    object.has_dacl = false;
    object.aces.clear();
    check_that(!rpc_trusts(object));
}

// Scenario: RPC-003/S-02 RPC 프로필은 쓰기 권한이 SYSTEM에만 있을 때 믿는다.
PURPLEX_TEST(rpc_profile_rejects_a_local_service_owner) {
    ObjectFacts object = rpc_standard_object();
    object.owner = Principal::local_service;
    check_that(!rpc_trusts(object));
}

// Scenario: RPC-003/S-45 LDAP 프로필의 파이프 서버 확인은 서버 토큰만 보고 파이프 소유자는 보지 않는다.
PURPLEX_TEST(ldap_pipe_connects_to_a_system_server_process) {
    check_that(ldap_pipe(opened_as(Principal::system, Principal::system)) == PipeServerVerdict::connect);
}

// Scenario: RPC-003/S-45 LDAP 프로필의 파이프 서버 확인은 서버 토큰만 보고 파이프 소유자는 보지 않는다.
PURPLEX_TEST(ldap_pipe_drops_a_network_service_server_even_if_system_owns_the_pipe) {
    check_that(
            ldap_pipe(opened_as(Principal::network_service, Principal::system)) ==
            PipeServerVerdict::disconnect_and_retry
    );
}

// Scenario: RPC-003/S-45 LDAP 프로필의 파이프 서버 확인은 서버 토큰만 보고 파이프 소유자는 보지 않는다.
PURPLEX_TEST(ldap_pipe_ignores_the_owner_when_the_server_cannot_be_opened) {
    check_that(
            ldap_pipe(open_failed(kAccessDenied, Principal::system)) ==
            PipeServerVerdict::disconnect_and_retry
    );
    check_that(
            ldap_pipe(open_failed(kAccessDenied, Principal::administrators)) ==
            PipeServerVerdict::disconnect_and_retry
    );
}

// Scenario: RPC-003/S-36 파이프 서버 확인은 서버 토큰을 먼저 보고 열 수 없으면 소유자를 본다.
PURPLEX_TEST(rpc_pipe_connects_to_a_system_server_process) {
    check_that(rpc_pipe(opened_as(Principal::system, Principal::system)) == PipeServerVerdict::connect);
}

// Scenario: RPC-003/S-36 파이프 서버 확인은 서버 토큰을 먼저 보고 열 수 없으면 소유자를 본다.
PURPLEX_TEST(rpc_pipe_drops_a_network_service_server_that_also_owns_the_pipe) {
    check_that(
            rpc_pipe(opened_as(Principal::network_service, Principal::network_service)) ==
            PipeServerVerdict::disconnect_and_retry
    );
}

// Scenario: RPC-003/S-36 파이프 서버 확인은 서버 토큰을 먼저 보고 열 수 없으면 소유자를 본다.
PURPLEX_TEST(rpc_pipe_trusts_the_owner_when_opening_the_server_is_denied) {
    check_that(rpc_pipe(open_failed(kAccessDenied, Principal::system)) == PipeServerVerdict::connect);
    check_that(rpc_pipe(open_failed(kAccessDenied, Principal::administrators)) == PipeServerVerdict::connect);
}

// Scenario: RPC-003/S-36 파이프 서버 확인은 서버 토큰을 먼저 보고 열 수 없으면 소유자를 본다.
PURPLEX_TEST(rpc_pipe_drops_a_denied_server_whose_pipe_owner_is_local_service) {
    check_that(
            rpc_pipe(open_failed(kAccessDenied, Principal::local_service)) ==
            PipeServerVerdict::disconnect_and_retry
    );
}

// Scenario: RPC-003/S-36 파이프 서버 확인은 서버 토큰을 먼저 보고 열 수 없으면 소유자를 본다.
PURPLEX_TEST(rpc_pipe_ignores_the_owner_for_errors_other_than_access_denied) {
    check_that(
            rpc_pipe(open_failed(kInvalidParameter, Principal::system)) ==
            PipeServerVerdict::disconnect_and_retry
    );
}
