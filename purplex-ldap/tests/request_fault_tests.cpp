#ifndef NOMINMAX
#define NOMINMAX
#endif
#include <Windows.h>
#include "native_test.h"
#include "checked_request_memory.h"
#include "request_lifetime.h"
#include "request_decode.h"
#include "request_memory_fixture.h"
#include "enforcement.h"
#include "request_flow.h"

namespace {
class DamagedMemory : public purplex_ldap::RequestMemory {
  public:
    ldap_test::RequestArena arena;
    void read(std::uintptr_t address, std::span<std::byte> destination) const override {
        if (address < 0x1000) { RaiseException(EXCEPTION_ACCESS_VIOLATION, 0, 0, nullptr); }
        arena.read(address, destination);
    }
};
struct LifetimeProbe {
    explicit LifetimeProbe(int& live) : live(live) { ++live; }
    ~LifetimeProbe() { --live; }
    int& live;
    std::string text = std::string(128, 'x');
};

// Scenario: LDAP-003/S-14 접근 위반도 문자열과 벡터의 C++ 정리를 거친다.
PURPLEX_TEST(decoding_access_fault_unwinds_request_allocations_one_hundred_times) {
    DamagedMemory damaged;
    damaged.arena.slice(16, 512, std::string(128, 'x'));
    damaged.arena.put<std::uint64_t>(48, 16);
    damaged.arena.put<std::uint64_t>(56, 8);
    damaged.arena.slice(64, 256, "objectClass");
    purplex_ldap::CheckedRequestMemory memory(damaged);
    purplex_hostkit::FaultCounter faults;
    int live = 0;
    int originals = 0;
    for (int at = 0; at < 100; ++at) {
        const auto result = purplex_hostkit::fault_barrier(faults, [&] { ++originals; return 7; }, [&](auto&) {
            LifetimeProbe owner(live);
            const auto decoded = purplex_ldap::decode_request(memory, {5, damaged.arena.at(0)});
            return decoded.scope;
        });
        check_that(result == 7);
        check_that(live == 0);
    }
    check_that(originals == 100);
    check_that(faults.caught() == 100);
}

void invoke_original_fault(int& live) {
    auto owner = std::make_unique<LifetimeProbe>(live);
    purplex_ldap::with_request_cleanup(owner, [](auto&) {
        RaiseException(EXCEPTION_ACCESS_VIOLATION, 0, 0, nullptr); return 0;
    });
}
bool catch_original_fault(int& live) {
    __try { invoke_original_fault(live); }
    __except (GetExceptionCode() == EXCEPTION_ACCESS_VIOLATION ? EXCEPTION_EXECUTE_HANDLER : EXCEPTION_CONTINUE_SEARCH) { return true; }
    return false;
}

// Scenario: LDAP-003/S-14 원래 함수의 SEH도 자원을 정리한 뒤 그대로 전달한다.
PURPLEX_TEST(original_hardware_fault_cleans_owned_request_without_swallowing_exception) {
    int live = 0;
    check_that(catch_original_fault(live));
    check_that(live == 0);
}

// Scenario: LDAP-003/S-14 검색 조건 쓰기 오류는 이미 내린 차단을 유지하고 자원을 정리한다.
PURPLEX_TEST(search_mask_access_fault_unwinds_and_keeps_block_result) {
    purplex_hostkit::FaultCounter faults;
    int live = 0;
    int originals = 0;
    const auto result = purplex_hostkit::fault_barrier(faults, [&] { ++originals; return 7; }, [&](auto& call) {
        LifetimeProbe owner(live);
        return purplex_ldap::enforce_request(call, {true, true, false}, purplex_ldap::RequestActions{
            [] { purplex_ldap::checked_request_access([] { RaiseException(EXCEPTION_ACCESS_VIOLATION, 0, 0, nullptr); }); },
            [] {}});
    });
    check_that(result == 50);
    check_that(originals == 0);
    check_that(live == 0);
    check_that(faults.caught() == 1);
}

// Scenario: LDAP-004/S-04 요청을 읽다 메모리 접근 오류가 나면 지금처럼 원래 함수를 부른다.
PURPLEX_TEST(access_fault_while_reading_dn_calls_the_original_once_counts_a_fault_and_sends_no_event) {
    DamagedMemory damaged;
    // DN의 포인터가 읽을 수 없는 주소(0x1000 아래)를 가리킨다.
    damaged.arena.put<std::uint64_t>(16, 10);
    damaged.arena.put<std::uintptr_t>(24, 0x10);
    purplex_ldap::CheckedRequestMemory memory(damaged);
    purplex_hostkit::FaultCounter faults;
    int originals = 0;
    int judged = 0;
    int events = 0;
    const auto result = purplex_hostkit::fault_barrier(faults, [&] { ++originals; return 7; }, [&](auto& call) {
        return purplex_ldap::process_request(
                call,
                purplex_ldap::RequestSource{memory, {5, damaged.arena.at(0)}},
                purplex_ldap::RequestHandlers{
                        [&](const purplex_ldap::DecodedRequest&) {
                            ++judged;
                            return purplex_ldap::RequestVerdict{purplex_ldap::EnforcementDecision{true, true, true}, {}};
                        },
                        [] {},
                        [&](const purplex_ldap::RequestEvent&) { ++events; }});
    });
    check_that(result == 7);
    check_that(originals == 1);
    check_that(judged == 0);
    check_that(events == 0);
    check_that(faults.caught() == 1);
}
} // namespace
