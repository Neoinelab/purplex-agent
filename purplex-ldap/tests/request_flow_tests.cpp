#ifndef NOMINMAX
#    define NOMINMAX
#endif
#include <Windows.h>

#include <string>
#include <vector>

#include "fault_barrier.h"
#include "limit_builders.h"
#include "native_test.h"
#include "request_flow.h"

namespace {

using ldap_test::RequestArena;
using purplex_ldap::EnforcementDecision;
using purplex_ldap::RequestEvent;

constexpr int kAdd = 1;
constexpr int kModifyDn = 4;
constexpr int kSearch = 5;
constexpr int kOriginalValue = 7;

// 요청 처리 core를 부른 뒤의 관찰 결과: 원래 함수 호출 수, 판정 호출 수, 돌려준 값, 만든 이벤트들.
struct Observed {
    int result = 0;
    int originals = 0;
    int judged = 0;
    bool masked = false;
    std::uint64_t faults = 0;
    std::vector<RequestEvent> events;
};

// 정책에 block 규칙이 하나도 없다고 보고 판정은 늘 허용(감사 없음)이다.
Observed process(RequestArena& arena, int operation) {
    Observed seen;
    purplex_hostkit::FaultCounter faults;
    seen.result = purplex_hostkit::fault_barrier(
            faults,
            [&] {
                ++seen.originals;
                return kOriginalValue;
            },
            [&](auto& call) {
                return purplex_ldap::process_request(
                        call,
                        purplex_ldap::RequestSource{arena, {operation, arena.at(0)}},
                        purplex_ldap::RequestHandlers{
                                [&](const purplex_ldap::DecodedRequest&) {
                                    ++seen.judged;
                                    return purplex_ldap::RequestVerdict{
                                            EnforcementDecision{false, false, false}, {}
                                    };
                                },
                                [&] { seen.masked = true; },
                                [&](const RequestEvent& event) { seen.events.push_back(event); }
                        }
                );
            }
    );
    seen.faults = faults.caught();
    return seen;
}

// 상한 초과 이벤트의 공통 값: 판정을 하지 않았으므로 규칙 칸은 비어 있다.
void check_limit_event(const Observed& seen, const char* limit) {
    check_that(seen.judged == 0);
    check_that(seen.faults == 0);
    check_that(seen.events.size() == 1);
    const RequestEvent& event = seen.events.front();
    check_that(event.action == "Blocked");
    check_that(event.input_limit == limit);
    check_that(event.matched_rule_name.empty());
    check_that(event.matched_rule_json.empty());
    check_that(event.exempted_rule_name.empty());
    check_that(!event.overrode);
    check_that(event.exempted_rule_index == -1);
}

} // namespace

// Scenario: LDAP-004/S-02 상한을 넘은 요청은 판정 없이 막고 상한 초과 이벤트를 하나 만든다.
PURPLEX_TEST(search_over_the_depth_limit_runs_the_original_once_with_a_masked_filter) {
    RequestArena arena(ldap_test::kBigArena);
    ldap_test::begin_search(arena);
    ldap_test::put_nested_filter(arena, 33);
    const Observed seen = process(arena, kSearch);
    check_that(seen.originals == 1);
    check_that(seen.masked);
    check_that(seen.result == kOriginalValue);
    check_limit_event(seen, "filter_depth");
    // 상한을 넘기 전까지 다 읽은 칸(Dn, Scope)만 싣고 넘은 칸 뒤는 비어 있다.
    const RequestEvent& event = seen.events.front();
    check_that(event.operation == "search");
    check_that(event.dn == "DC=corp");
    check_that(event.scope == "subtree");
    check_that(event.filter.empty());
    check_that(event.attributes.empty());
}

// Scenario: LDAP-004/S-02 상한을 넘은 요청은 판정 없이 막고 상한 초과 이벤트를 하나 만든다.
PURPLEX_TEST(add_over_the_attribute_count_limit_returns_50_without_calling_the_original) {
    RequestArena arena(ldap_test::kBigArena);
    arena.slice(16, 1024, "CN=x");
    ldap_test::put_attribute_chain(arena, 32, {65537, 8, 2, 0});
    const Observed seen = process(arena, kAdd);
    check_that(seen.originals == 0);
    check_that(!seen.masked);
    check_that(seen.result == 50);
    check_limit_event(seen, "attribute_count");
    const RequestEvent& event = seen.events.front();
    check_that(event.operation == "add");
    check_that(event.dn == "CN=x");
    // 속성 목록은 다 읽지 못했으므로 일부도 싣지 않는다.
    check_that(event.attributes.empty());
}

// Scenario: LDAP-004/S-02 상한을 넘은 요청은 판정 없이 막고 상한 초과 이벤트를 하나 만든다.
PURPLEX_TEST(modifydn_over_the_string_limit_returns_50_without_calling_the_original) {
    RequestArena arena(ldap_test::kBigArena);
    arena.slice(24, 1024, "CN=old");
    ldap_test::set_text(arena, 40, 1048577, ldap_test::kBigData);
    const Observed seen = process(arena, kModifyDn);
    check_that(seen.originals == 0);
    check_that(seen.result == 50);
    check_limit_event(seen, "string_bytes");
    const RequestEvent& event = seen.events.front();
    check_that(event.operation == "modifydn");
    check_that(event.dn == "CN=old");
    check_that(event.new_dn.empty());
}

// Scenario: LDAP-004/S-05 상한도 메모리 오류도 아닌 해석 오류는 지금처럼 판정 전 오류이다.
PURPLEX_TEST(search_scope_value_3_is_a_pre_decision_error_that_calls_the_original_once) {
    RequestArena arena;
    ldap_test::begin_search(arena);
    arena.put<std::uint32_t>(32, 3);
    const Observed seen = process(arena, kSearch);
    check_that(seen.originals == 1);
    check_that(seen.result == kOriginalValue);
    check_that(seen.events.empty());
}

// Scenario: LDAP-004/S-05 상한도 메모리 오류도 아닌 해석 오류는 지금처럼 판정 전 오류이다.
PURPLEX_TEST(search_filter_kind_11_is_a_pre_decision_error_that_calls_the_original_once) {
    RequestArena arena;
    ldap_test::begin_search(arena);
    arena.put<std::uint64_t>(56, 11);
    const Observed seen = process(arena, kSearch);
    check_that(seen.originals == 1);
    check_that(seen.result == kOriginalValue);
    check_that(seen.events.empty());
}

// Scenario: LDAP-004/S-05 상한도 메모리 오류도 아닌 해석 오류는 지금처럼 판정 전 오류이다.
PURPLEX_TEST(search_with_an_empty_and_group_is_a_pre_decision_error_that_calls_the_original_once) {
    RequestArena arena;
    ldap_test::begin_search(arena);
    arena.put<std::uint64_t>(56, 1);
    arena.put<std::uintptr_t>(64, 0);
    const Observed seen = process(arena, kSearch);
    check_that(seen.originals == 1);
    check_that(seen.result == kOriginalValue);
    check_that(seen.events.empty());
}
