#include "background_work.h"

namespace purplex_hostkit {

namespace {

constexpr DWORD kDrainPollMs = 10;
constexpr DWORD kJoinRetryMs = 1000;

} // namespace

void wait_management_drained(const EventQueue& queue, DWORD limit_ms) {
    const auto deadline = GetTickCount64() + limit_ms;
    while (queue.management_line_count() != 0 && GetTickCount64() < deadline) {
        Sleep(kDrainPollMs);
    }
}

void stop_background(std::atomic<bool>& stopping, HANDLE wake, std::initializer_list<std::jthread*> workers) {
    stopping.store(true, std::memory_order_release);
    SetEvent(wake);
    for (std::jthread* worker : workers) {
        while (worker->joinable()) {
            try {
                worker->join();
            } catch (...) {
                Sleep(kJoinRetryMs);
            }
        }
    }
}

} // namespace purplex_hostkit
