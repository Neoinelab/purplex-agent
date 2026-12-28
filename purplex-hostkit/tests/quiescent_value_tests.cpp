// 요청이 끊이지 않아도 옛 정책을 지우고, 누군가 쓰는 동안에는 지우지 않는다.
#include <array>
#include <atomic>
#include <cstddef>
#include <memory>
#include <new>
#include <thread>
#include <vector>

#include "native_test.h"
#include "quiescent_value.h"

using purplex_hostkit::ActiveReaders;
using purplex_hostkit::kRetainedSnapshotLimit;
using purplex_hostkit::QuiescentValue;

namespace {

constexpr std::size_t kPoolSize = 4096;

// 지운 뒤에도 읽을 수 있는 자리에 만들어, 너무 일찍 지운 것을 오류 없이 확인한다. 자리는 다시 쓰지 않는다.
struct TrackedValue {
    std::atomic<bool>* alive = nullptr;

    TrackedValue() = default;
    ~TrackedValue() {
        alive->store(false);
    }
    static void* operator new(std::size_t) {
        const std::size_t at = next.fetch_add(1);
        if (at >= kPoolSize) {
            throw std::bad_alloc();
        }
        return storage.data() + at * sizeof(TrackedValue);
    }
    static void operator delete(void*) {}

    static std::unique_ptr<TrackedValue> make() {
        auto value = std::make_unique<TrackedValue>();
        const auto offset = reinterpret_cast<std::byte*>(value.get()) - storage.data();
        value->alive = &flags[static_cast<std::size_t>(offset) / sizeof(TrackedValue)];
        value->alive->store(true);
        return value;
    }

    static std::atomic<std::size_t> next;
    alignas(16) static std::array<std::byte, kPoolSize * 16> storage;
    static std::array<std::atomic<bool>, kPoolSize> flags;
};
std::atomic<std::size_t> TrackedValue::next{0};
alignas(16) std::array<std::byte, kPoolSize * 16> TrackedValue::storage{};
std::array<std::atomic<bool>, kPoolSize> TrackedValue::flags{};

} // namespace

PURPLEX_TEST(overlapping_requests_do_not_block_new_policies) {
    ActiveReaders readers;
    QuiescentValue<int> values(readers);
    check_that(values.replace(std::make_unique<int>(0)));
    // 앞 요청이 끝나기 전에 늘 다음 요청이 시작되어, 요청 수가 한 번도 0이 되지 않는다.
    auto request = std::make_unique<ActiveReaders::Pin>(readers);
    for (int at = 1; at <= 1000; ++at) {
        check_that(values.replace(std::make_unique<int>(at)));
        auto next = std::make_unique<ActiveReaders::Pin>(readers);
        request = std::move(next);
        check_that(!readers.empty());
        check_that(values.retained() <= 3);
    }
}

PURPLEX_TEST(a_policy_stays_while_an_older_request_is_running) {
    ActiveReaders readers;
    QuiescentValue<int> values(readers);
    check_that(values.replace(std::make_unique<int>(7)));
    auto old_request = std::make_unique<ActiveReaders::Pin>(readers);
    const int* seen = values.get();
    check_that(values.replace(std::make_unique<int>(8)));
    for (int at = 0; at < 10; ++at) {
        const ActiveReaders::Pin newer(readers);
        values.collect();
        check_that(values.retained() == 1);
    }
    check_that(*seen == 7);
    old_request.reset();
    const ActiveReaders::Pin newer(readers);
    values.collect();
    values.collect();
    check_that(values.retained() == 0);
}

// 세대를 읽고 세기 전에 다른 스레드가 세대를 넘긴 순서를 그대로 만든다.
PURPLEX_TEST(a_request_counted_in_a_passed_generation_starts_over) {
    ActiveReaders readers;
    const auto seen = readers.generation();
    readers.advance();
    check_that(!readers.try_enter(seen));
    check_that(readers.empty());
    const auto entered = readers.enter();
    check_that(entered == readers.generation());
    check_that(!readers.empty());
    readers.leave(entered);
    check_that(readers.empty());
}

// 정책과 이름 캐시처럼 두 스레드가 같은 요청 표시를 보며 각자 교체한다.
PURPLEX_TEST(two_writers_never_free_a_value_in_use) {
    ActiveReaders readers;
    QuiescentValue<TrackedValue> first(readers);
    QuiescentValue<TrackedValue> second(readers);
    check_that(first.replace(TrackedValue::make()));
    check_that(second.replace(TrackedValue::make()));
    std::atomic<bool> done{false};
    std::atomic<int> freed_in_use{0};
    std::vector<std::thread> requests;
    for (int at = 0; at < 4; ++at) {
        requests.emplace_back([&] {
            while (!done.load()) {
                const ActiveReaders::Pin pin(readers);
                const TrackedValue* one = first.get();
                const TrackedValue* two = second.get();
                std::this_thread::yield();
                if (!one->alive->load() || !two->alive->load()) {
                    freed_in_use.fetch_add(1);
                }
            }
        });
    }
    const auto keep_replacing = [](QuiescentValue<TrackedValue>& values) {
        for (int at = 0; at < 1500; ++at) {
            auto next = TrackedValue::make();
            while (values.retained() >= kRetainedSnapshotLimit) {
                values.collect();
                std::this_thread::yield();
            }
            values.replace(std::move(next));
        }
    };
    std::thread other([&] { keep_replacing(second); });
    keep_replacing(first);
    other.join();
    done.store(true);
    for (auto& request : requests) {
        request.join();
    }
    check_that(freed_in_use.load() == 0);
    first.collect();
    second.collect();
    check_that(first.retained() == 0 && second.retained() == 0);
}
