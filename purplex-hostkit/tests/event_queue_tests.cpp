#include <cstdint>
#include <optional>
#include <string>
#include <thread>
#include <vector>

#include "event_queue.h"
#include "event_stamp.h"
#include "fake_clock.h"
#include "native_test.h"

namespace {

using purplex_hostkit::EventQueue;
using purplex_hostkit::EventQueueLimits;
using purplex_hostkit::PushResult;

// 전송 스레드처럼 보고(peek) 빼는(pop) 일을 줄이 없어질 때까지 되풀이합니다.
std::vector<std::string> drain(EventQueue& queue) {
    std::vector<std::string> lines;
    for (std::optional<std::string> line = queue.peek(); line.has_value(); line = queue.peek()) {
        lines.push_back(*line);
        queue.pop();
    }
    return lines;
}

// 줄 수는 적게, 바이트는 67108860바이트까지 채웁니다(1048576바이트 줄 63개와 1048572바이트 줄 1개).
void fill_to_67108860_bytes(EventQueue& queue) {
    for (int index = 0; index < 63; ++index) {
        check_that(queue.push(std::string(1048576, 'x')) == PushResult::accepted);
    }
    check_that(queue.push(std::string(1048572, 'x')) == PushResult::accepted);
}

void check_management_push(int existing, PushResult expected, const std::string& expected_next) {
    // Given 일반 줄이 상한까지 찬 큐와 관리 줄 existing개.
    EventQueue queue(EventQueueLimits{.max_lines = 3});
    for (const char* line : {"a", "b", "c"}) {
        queue.push(line);
    }
    for (int index = 0; index < existing; ++index) {
        queue.push_management("g" + std::to_string(index));
    }
    // When 관리 줄 m을 넣는다.
    const PushResult result = queue.push_management("m");
    // Then 넣기 결과가 기대와 같고 다음에 보는 줄은 관리 줄이다.
    check_that(result == expected);
    check_that(queue.peek() == std::optional<std::string>(expected_next));
}

std::uint64_t id_of(const std::string& line) {
    return std::stoull(line.substr(6, line.find('-', 6) - 6));
}

} // namespace

// Scenario: LDAP-001/S-25 줄 수 상한에서 새 줄을 버린다.
PURPLEX_TEST(a_fourth_line_is_dropped_by_a_three_line_limit_and_counted) {
    // Given 줄 상한 3인 큐에 줄 a, b, c가 있다.
    EventQueue queue(EventQueueLimits{.max_lines = 3});
    queue.push("a");
    queue.push("b");
    queue.push("c");
    // When 줄 d를 넣는다.
    const PushResult result = queue.push("d");
    // Then 넣기 결과는 버림이고 유실 수는 1이며 꺼낸 줄은 a, b, c이다.
    check_that(result == PushResult::dropped);
    check_that(queue.lost_count() == 1);
    check_that((drain(queue) == std::vector<std::string>{"a", "b", "c"}));
}

// Scenario: LDAP-001/S-26 바이트 상한이 먼저 닿아도 새 줄을 버린다.
PURPLEX_TEST(a_line_that_fits_the_remaining_bytes_is_accepted) {
    // Given 줄 상한 65536, 바이트 상한 67108864인 큐에 67108860바이트가 있다.
    EventQueue queue(EventQueueLimits{.max_lines = 65536, .max_bytes = 67108864});
    fill_to_67108860_bytes(queue);
    // When 4바이트 줄을 넣는다.
    // Then 넣기 결과는 성공이다.
    check_that(queue.push("abcd") == PushResult::accepted);
}

// Scenario: LDAP-001/S-26 바이트 상한이 먼저 닿아도 새 줄을 버린다.
PURPLEX_TEST(a_line_one_byte_over_the_remaining_bytes_is_dropped) {
    // Given 줄 상한 65536, 바이트 상한 67108864인 큐에 67108860바이트가 있다.
    EventQueue queue(EventQueueLimits{.max_lines = 65536, .max_bytes = 67108864});
    fill_to_67108860_bytes(queue);
    // When 5바이트 줄을 넣는다.
    const PushResult result = queue.push("abcde");
    // Then 넣기 결과는 버림이고 유실 수는 1이다.
    check_that(result == PushResult::dropped);
    check_that(queue.lost_count() == 1);
}

// Scenario: LDAP-001/S-27 전송이 성공해야 줄이 빠진다.
PURPLEX_TEST(peeking_twice_without_pop_returns_the_same_line_and_keeps_the_count) {
    // Given 줄 a, b가 있는 큐(번호가 줄 안에 들어 있다).
    EventQueue queue(EventQueueLimits{});
    queue.push("event-1-end");
    queue.push("event-2-end");
    // When 줄 a를 보기만 하고 빼지 않은 뒤 다시 본다.
    const std::optional<std::string> first = queue.peek();
    const std::optional<std::string> second = queue.peek();
    // Then 두 번 모두 같은 줄 a이고 번호도 같으며 큐의 줄 수는 2이다.
    check_that(first == std::optional<std::string>("event-1-end"));
    check_that(second == first);
    check_that(queue.line_count() == 2);
}

// Scenario: LDAP-001/S-28 관리 줄은 따로 세고 먼저 나온다.
PURPLEX_TEST(a_management_line_is_accepted_when_general_lines_are_full_and_comes_first) {
    check_management_push(0, PushResult::accepted, "m");
}

// Scenario: LDAP-001/S-28 관리 줄은 따로 세고 먼저 나온다.
PURPLEX_TEST(the_1024th_management_line_is_still_accepted) {
    check_management_push(1023, PushResult::accepted, "g0");
}

// Scenario: LDAP-001/S-28 관리 줄은 따로 세고 먼저 나온다.
PURPLEX_TEST(the_1025th_management_line_is_dropped) {
    check_management_push(1024, PushResult::dropped, "g0");
}

// Scenario: LDAP-001/S-29 여러 생산자가 넣어도 유실과 번호 겹침이 없다.
PURPLEX_TEST(eight_producers_lose_no_line_and_never_share_an_event_id) {
    // Given 상한이 충분한 큐와 넣는 스레드 8개.
    constexpr int kThreads = 8;
    constexpr int kPerThread = 10000;
    EventQueue queue(EventQueueLimits{.max_lines = 100000});
    const hostkit_test::FakeClock clock(1700000000123);
    purplex_hostkit::EventStamper stamper(clock);
    // When 스레드마다 번호를 받아 줄 10,000개를 넣는다.
    std::vector<std::thread> producers;
    for (int thread_index = 0; thread_index < kThreads; ++thread_index) {
        producers.emplace_back([&] {
            for (int count = 0; count < kPerThread; ++count) {
                const std::uint64_t id = stamper.next().event_id;
                queue.push("event-" + std::to_string(id) + "-end");
            }
        });
    }
    for (std::thread& producer : producers) {
        producer.join();
    }
    // Then 큐의 줄 수는 80,000이고 번호는 1부터 80000까지 하나씩 있으며 내용은 깨지지 않는다.
    check_that(queue.line_count() == 80000);
    check_that(queue.lost_count() == 0);
    std::vector<bool> seen(80001, false);
    int intact = 0;
    int duplicates = 0;
    for (const std::string& line : drain(queue)) {
        const std::uint64_t id = id_of(line);
        const bool well_formed = line == "event-" + std::to_string(id) + "-end" && id >= 1 && id <= 80000;
        intact += well_formed ? 1 : 0;
        duplicates += (well_formed && seen[id]) ? 1 : 0;
        if (well_formed) {
            seen[id] = true;
        }
    }
    check_that(intact == 80000);
    check_that(duplicates == 0);
}
