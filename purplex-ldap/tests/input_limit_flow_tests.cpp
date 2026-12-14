// LDAP-008: 요청 흐름이 요청을 시작할 때 잡은 정책 하나의 상한과 해시를 쓴다.
#ifndef NOMINMAX
#    define NOMINMAX
#endif
#include <Windows.h>

#include <cstdint>
#include <memory>
#include <string>
#include <vector>

#include "contract_samples.h"
#include "fault_barrier.h"
#include "limit_builders.h"
#include "native_test.h"
#include "policy_document.h"
#include "quiescent_value.h"
#include "request_flow.h"

namespace {

using ldap_test::RequestArena;
using purplex_ldap::RequestEvent;

constexpr int kDelete = 2;
constexpr int kSearch = 5;
constexpr int kOriginalValue = 7;

struct Observed {
    int result = 0;
    int originals = 0;
    int judged = 0;
    bool masked = false;
    std::vector<RequestEvent> events;
};

// 판정 함수는 불리면 허용한다. 상한 초과 요청은 여기까지 오지 않아야 한다.
Observed process(const purplex_ldap::RequestSource& source) {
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
                        source,
                        purplex_ldap::RequestHandlers{
                                [&](const purplex_ldap::DecodedRequest&) {
                                    ++seen.judged;
                                    return purplex_ldap::RequestVerdict{{false, false, false}, {}};
                                },
                                [&] { seen.masked = true; },
                                [&](const RequestEvent& event) { seen.events.push_back(event); }
                        }
                );
            }
    );
    return seen;
}

std::unique_ptr<purplex_ldap::PolicyDocument> read_document(const std::string& text) {
    purplex_ldap::PolicyRead read = purplex_ldap::read_policy_document(
            {reinterpret_cast<const std::uint8_t*>(text.data()), text.size()}
    );
    check_that(read.document != nullptr);
    return std::move(read.document);
}

std::string hook_sample(const std::string& name) {
    return contract_samples::read_text("hook-config/" + name);
}

// 깊이 상한을 8로 낮춘 후킹 설정 문서다. 예시의 16만 바꾸므로 정규화 모양이 그대로다.
std::string depth_eight_document() {
    std::string text = hook_sample("ldap-input-limits.hook-config.json");
    const std::string sixteen = "\"maxFilterDepth\":16";
    const std::size_t at = text.find(sixteen);
    check_that(at != std::string::npos);
    if (at != std::string::npos) {
        text.replace(at, sixteen.size(), "\"maxFilterDepth\":8");
    }
    return text;
}

// 요청을 처음 읽는 순간에 DLL의 지금 정책을 바꾸는 요청 메모리다.
class PolicySwappingMemory : public purplex_ldap::RequestMemory {
  public:
    PolicySwappingMemory(
            const RequestArena& arena,
            purplex_hostkit::QuiescentValue<purplex_ldap::PolicyDocument>& store,
            std::unique_ptr<purplex_ldap::PolicyDocument>& next
    ) :
        arena_(arena),
        store_(store),
        next_(next) {}

    void read(std::uintptr_t address, std::span<std::byte> destination) const override {
        if (next_ != nullptr) {
            check_that(store_.replace(std::move(next_)));
        }
        arena_.read(address, destination);
    }

  private:
    const RequestArena& arena_;
    purplex_hostkit::QuiescentValue<purplex_ldap::PolicyDocument>& store_;
    std::unique_ptr<purplex_ldap::PolicyDocument>& next_;
};

void check_blocked_by(const Observed& seen, const std::string& limit) {
    check_that(seen.judged == 0);
    check_that(seen.events.size() == 1);
    if (seen.events.size() != 1) {
        return;
    }
    check_that(seen.events.front().action == "Blocked");
    check_that(seen.events.front().input_limit == limit);
}

void check_hash(const Observed& seen, std::uint64_t hash) {
    check_that(seen.events.size() == 1 && seen.events.front().ruleset_hash.has_value());
    if (seen.events.size() == 1 && seen.events.front().ruleset_hash.has_value()) {
        check_that(seen.events.front().ruleset_hash.value() == hash);
    }
}

} // namespace

// Scenario: LDAP-008/S-15 상한을 적지 않은 규칙에서는 지금 기본값으로 막는다.
PURPLEX_TEST(a_dn_over_the_default_is_blocked_without_a_decision_under_a_policy_without_limits) {
    // Given 빈 규칙 문서로 읽은 정책과 DN이 1,048,577바이트인 삭제 요청.
    const auto policy = read_document(hook_sample("ldap-empty.hook-config.json"));
    if (policy == nullptr) {
        return;
    }
    RequestArena arena(ldap_test::kBigArena);
    ldap_test::set_text(arena, 16, 1048577, 1u << 20);
    // When 요청 흐름으로 처리한다.
    const Observed seen = process({arena, {kDelete, arena.at(0)}, purplex_ldap::applied_policy(*policy)});
    // Then 판정 없이 막고 이벤트에 string_bytes 와 정책 해시가 있다.
    check_that(seen.originals == 0);
    check_that(seen.result == 50);
    check_blocked_by(seen, "string_bytes");
    check_hash(seen, policy->hash);
}

// Scenario: LDAP-008/S-15 상한을 적지 않은 규칙에서는 지금 기본값으로 막는다.
PURPLEX_TEST(a_filter_over_the_default_depth_is_blocked_under_a_policy_without_limits) {
    // Given 빈 규칙 문서로 읽은 정책과 깊이 33인 조건의 검색.
    const auto policy = read_document(hook_sample("ldap-empty.hook-config.json"));
    if (policy == nullptr) {
        return;
    }
    RequestArena arena(ldap_test::kBigArena);
    ldap_test::begin_search(arena);
    ldap_test::put_nested_filter(arena, 33);
    // When 요청 흐름으로 처리한다.
    const Observed seen = process({arena, {kSearch, arena.at(0)}, purplex_ldap::applied_policy(*policy)});
    // Then 판정 없이 검색 조건을 비우고 막으며 이벤트에 filter_depth 가 있다.
    check_that(seen.masked);
    check_blocked_by(seen, "filter_depth");
    check_hash(seen, policy->hash);
}

// Scenario: LDAP-008/S-16 처리 중에 정책이 바뀌어도 요청은 시작 때 잡은 정책의 상한과 해시를 쓴다.
PURPLEX_TEST(a_request_keeps_the_limits_and_hash_of_the_policy_it_started_with) {
    // Given DLL의 지금 정책이 깊이 상한 8인 P1이고, 다음 정책 P2는 깊이 상한 32다.
    auto first = read_document(depth_eight_document());
    auto second = read_document(hook_sample("ldap-empty.hook-config.json"));
    if (first == nullptr || second == nullptr) {
        return;
    }
    const std::uint64_t first_hash = first->hash;
    const std::uint64_t second_hash = second->hash;
    check_that(first_hash != second_hash);
    purplex_hostkit::ActiveReaders readers;
    purplex_hostkit::QuiescentValue<purplex_ldap::PolicyDocument> store(readers);
    check_that(store.replace(std::move(first)));
    const purplex_hostkit::ActiveReaders::Pin pin(readers);
    RequestArena arena(ldap_test::kBigArena);
    ldap_test::begin_search(arena);
    ldap_test::put_nested_filter(arena, 9);
    const PolicySwappingMemory memory(arena, store, second);
    // And 깊이 9인 조건의 검색이 P1을 잡고 처리를 시작하며, 읽는 사이 정책이 P2로 바뀐다.
    const purplex_ldap::AppliedPolicy held = purplex_ldap::applied_policy(*store.get());
    // When 그 검색의 처리가 끝난다.
    const Observed seen = process({memory, {kSearch, arena.at(0)}, held});
    // Then P1의 상한으로 막히고 해시는 h1이다.
    check_that(store.get()->hash == second_hash);
    check_blocked_by(seen, "filter_depth");
    check_hash(seen, first_hash);
}
