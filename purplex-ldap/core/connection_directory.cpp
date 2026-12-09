#include "connection_directory.h"
#include <chrono>
#include <stdexcept>
#include <thread>

namespace purplex_ldap {
namespace {

constexpr std::size_t kProbeLimit = 32;
constexpr int kSpinLimit = 128;
// 요청 경로가 오래 멈추지 않도록 한 변경이 양보하며 기다리는 횟수와 시간에 상한을 둔다(BR-24).
constexpr int kTurnLimit = 4096;
constexpr auto kWaitLimit = std::chrono::milliseconds(2);

} // namespace

struct ConnectionDirectory::Patience {
    int turns = kTurnLimit;
    std::chrono::steady_clock::time_point deadline{};
    bool wait() {
        const auto now = std::chrono::steady_clock::now();
        if (turns == kTurnLimit) { deadline = now + kWaitLimit; }
        if (turns <= 0 || now >= deadline) { return false; }
        --turns;
        std::this_thread::yield();
        return true;
    }
};

ConnectionDirectory::ConnectionDirectory(std::size_t capacity) : capacity_(capacity), cells_(std::make_unique<Cell[]>(capacity)) {
    if (capacity == 0) { throw std::invalid_argument("연결 표 크기는 1 이상이어야 합니다"); }
}
std::size_t ConnectionDirectory::position(std::uintptr_t key, std::size_t probe) const { return ((key >> 4) + probe) % capacity_; }
std::size_t ConnectionDirectory::window() const { return capacity_ < kProbeLimit ? capacity_ : kProbeLimit; }
void ConnectionDirectory::remember_address(std::uintptr_t key, const ConnectionFacts& facts) { change({key, &facts, {}, false}); }
void ConnectionDirectory::remember_user(std::uintptr_t key, std::string_view user) { change({key, nullptr, user, false, true}); }
void ConnectionDirectory::forget(std::uintptr_t key) { change({key, nullptr, {}, true}); }
std::uint64_t ConnectionDirectory::dropped_count() const { return dropped_.load(); }

void ConnectionDirectory::change(const Change& change) {
    if (change.key == 0) { return; }
    Patience patience;
    for (;;) {
        const auto step = place(change, patience);
        if (step == Step::done) { return; }
        if (step == Step::full || !patience.wait()) { break; }
    }
    dropped_.fetch_add(1);
}

ConnectionDirectory::Step ConnectionDirectory::place(const Change& change, Patience& patience) {
    for (std::size_t probe = 0; probe < window(); ++probe) {
        auto& cell = cells_[position(change.key, probe)];
        if (cell.key.load() == change.key) { return update(cell, change, patience); }
    }
    if (change.remove) { return Step::done; }
    bool busy = false;
    for (std::size_t probe = 0; probe < window(); ++probe) {
        const auto step = claim(cells_[position(change.key, probe)], change);
        if (step == Step::busy) { busy = true; }
        else if (step != Step::next) { return step; }
    }
    // 쓰는 중이라 건너뛴 칸은 곧 빌 수 있으므로 가득 찬 것으로 보지 않는다.
    return busy ? Step::retry : Step::full;
}

ConnectionDirectory::Step ConnectionDirectory::update(Cell& cell, const Change& change, Patience& patience) {
    auto version = cell.version.load();
    while ((version & 1) != 0 || !cell.version.compare_exchange_strong(version, version + 1)) {
        if (!patience.wait()) { return Step::busy; }
        version = cell.version.load();
    }
    const bool owned = cell.key.load() == change.key;
    if (owned && change.remove) { cell.key.store(0); }
    else if (owned) { fill(cell, change, false); }
    cell.version.store(version + 2);
    return owned ? Step::done : Step::retry;
}

ConnectionDirectory::Step ConnectionDirectory::claim(Cell& cell, const Change& change) {
    // 차지한 쪽은 곧바로 키를 드러내므로 잠깐만 지켜본다. 같은 키면 그 칸을 고치고, 다른 키면 다음 칸으로 간다.
    for (int spin = 0; spin < kSpinLimit; ++spin) {
        const auto seen = cell.key.load();
        if (seen != 0) { return seen == change.key ? Step::retry : Step::next; }
        auto version = cell.version.load();
        if ((version & 1) == 0 && cell.version.compare_exchange_strong(version, version + 1)) { return occupy(cell, change, version); }
    }
    return Step::busy;
}

ConnectionDirectory::Step ConnectionDirectory::occupy(Cell& cell, const Change& change, std::uint64_t version) {
    const auto holder = cell.key.load();
    if (holder != 0) {
        cell.version.store(version + 2);
        return holder == change.key ? Step::retry : Step::next;
    }
    // 키를 먼저 드러낸 뒤 다른 칸을 본다. 같은 키를 동시에 다른 칸에 넣은 두 쪽 중 적어도 하나는 서로를 보고 물러난다.
    cell.key.store(change.key);
    if (held_elsewhere(cell, change.key)) {
        cell.key.store(0);
        cell.version.store(version + 2);
        return Step::retry;
    }
    fill(cell, change, true);
    cell.version.store(version + 2);
    return Step::done;
}

bool ConnectionDirectory::held_elsewhere(const Cell& own, std::uintptr_t key) const {
    for (std::size_t probe = 0; probe < window(); ++probe) {
        const auto& cell = cells_[position(key, probe)];
        if (&cell != &own && cell.key.load() == key) { return true; }
    }
    return false;
}

void ConnectionDirectory::fill(Cell& cell, const Change& change, bool fresh) {
    if (fresh) { cell.address.write({}); cell.port.write({}); cell.user.write({}); }
    if (change.address != nullptr) { cell.address.write(change.address->address); cell.port.write(change.address->port); cell.user.write({}); }
    if (change.set_user) { cell.user.write(change.user.size() < 1024 ? change.user : std::string_view{}); }
}

ConnectionFacts ConnectionDirectory::find(std::uintptr_t key) const {
    for (std::size_t probe = 0; key != 0 && probe < window(); ++probe) {
        const auto& cell = cells_[position(key, probe)];
        const auto version = cell.version.load();
        if ((version & 1) != 0 || cell.key.load() != key) { continue; }
        ConnectionFacts found{cell.address.read(), cell.port.read(), cell.user.read()};
        if (cell.version.load() == version) { return found; }
    }
    return {};
}

ConnectionFacts ConnectionDirectory::find_for_request(std::uintptr_t key) {
    ConnectionFacts found = find(key);
    if (found.address.empty()) { unrecorded_.fetch_add(1, std::memory_order_relaxed); }
    return found;
}
std::uint64_t ConnectionDirectory::unrecorded_count() const { return unrecorded_.load(std::memory_order_relaxed); }
} // namespace purplex_ldap
