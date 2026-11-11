#include "native_test.h"
#include "connection_directory.h"
#include <barrier>
#include <string>
#include <thread>
#include <vector>

namespace {

// 같은 시작 위치(capacity 64 기준 (key>>4)%64 가 같음)를 쓰는 서로 다른 키를 만든다.
std::vector<std::uintptr_t> same_start_keys(std::size_t count) {
    std::vector<std::uintptr_t> keys;
    for (std::size_t at = 0; at < count; ++at) { keys.push_back(0x1000 + at * 64 * 16); }
    return keys;
}

// Scenario: LDAP-003/S-18 다른 연결과 같은 빈 칸을 두고 경합해도 연결 기록이 빠지지 않는다.
PURPLEX_TEST(same_start_position_inserts_from_many_threads_lose_no_connection) {
    const auto keys = same_start_keys(8);
    purplex_ldap::ConnectionDirectory directory(64);
    for (int round = 0; round < 200; ++round) {
        std::barrier ready(static_cast<std::ptrdiff_t>(keys.size()));
        std::vector<std::thread> writers;
        for (std::size_t at = 0; at < keys.size(); ++at) {
            writers.emplace_back([&, at] {
                ready.arrive_and_wait();
                directory.remember_address(keys[at], {"10.0.0." + std::to_string(at + 1), std::to_string(1000 + at), {}});
            });
        }
        for (auto& writer : writers) { writer.join(); }
        for (std::size_t at = 0; at < keys.size(); ++at) {
            const auto found = directory.find(keys[at]);
            check_that(found.address == "10.0.0." + std::to_string(at + 1));
            check_that(found.port == std::to_string(1000 + at));
        }
        for (const auto key : keys) { directory.forget(key); }
    }
    check_that(directory.dropped_count() == 0);
}

// Scenario: LDAP-003/S-19 탐색할 칸이 모두 차면 기록하지 않고 유실 수를 늘린다.
PURPLEX_TEST(full_probe_window_drops_new_connection_and_counts_it) {
    // 표(64칸)가 탐색 구간(32칸)보다 커야 빈 칸이 남아 있어도 32칸에서 멈추는지 확인할 수 있다.
    const auto keys = same_start_keys(33);
    purplex_ldap::ConnectionDirectory directory(64);
    for (std::size_t at = 0; at < 32; ++at) {
        directory.remember_address(keys[at], {"10.0.1." + std::to_string(at + 1), std::to_string(2000 + at), {}});
    }
    const auto before = directory.dropped_count();
    directory.remember_address(keys[32], {"10.9.9.9", "9999", {}});
    check_that(directory.find(keys[32]).address.empty());
    check_that(directory.dropped_count() == before + 1);
    for (std::size_t at = 0; at < 32; ++at) {
        const auto found = directory.find(keys[at]);
        check_that(found.address == "10.0.1." + std::to_string(at + 1));
        check_that(found.port == std::to_string(2000 + at));
    }
}

} // namespace
