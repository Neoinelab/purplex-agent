#include "connection_directory.h"
#include <stdexcept>

namespace purplex_ldap {

ConnectionDirectory::ConnectionDirectory(std::size_t capacity) : capacity_(capacity), cells_(std::make_unique<Cell[]>(capacity)) {
    if (capacity == 0) { throw std::invalid_argument("연결 표 크기는 1 이상이어야 합니다"); }
}
std::size_t ConnectionDirectory::position(std::uintptr_t key, std::size_t probe) const { return ((key >> 4) + probe) % capacity_; }
void ConnectionDirectory::remember_address(std::uintptr_t key, const ConnectionFacts& facts) { change({key, &facts, {}, false}); }
void ConnectionDirectory::remember_user(std::uintptr_t key, std::string_view user) { change({key, nullptr, user, false, true}); }
void ConnectionDirectory::forget(std::uintptr_t key) { change({key, nullptr, {}, true}); }

void ConnectionDirectory::change(const Change& change) {
    if (change.key == 0) { return; }
    for (std::size_t probe = 0; probe < capacity_ && probe < 32; ++probe) {
        auto& cell = cells_[position(change.key, probe)];
        if (cell.key.load() == change.key) { apply(cell, change, false); return; }
    }
    if (!change.remove) {
        for (std::size_t probe = 0; probe < capacity_ && probe < 32; ++probe) {
            auto& cell = cells_[position(change.key, probe)];
            // 같은 키의 동시 삽입이 바쁜 첫 빈 칸을 건너뛰어 중복을 만들지 못하게 한다.
            if (cell.key.load() == 0) { apply(cell, change, true); return; }
        }
    }
}

void ConnectionDirectory::apply(Cell& cell, const Change& change, bool fresh) {
    auto version = cell.version.load();
    if ((version & 1) != 0 || !cell.version.compare_exchange_strong(version, version + 1)) { return; }
    const auto previous = cell.key.load();
    bool usable = fresh ? previous == 0 : previous == change.key;
    if (fresh && usable) {
        for (std::size_t probe = 0; probe < capacity_ && probe < 32; ++probe) {
            if (cells_[position(change.key, probe)].key.load() == change.key) { usable = false; break; }
        }
    }
    if (usable) {
        if (change.remove) { cell.key.store(0); }
        else {
            if (fresh) { cell.address.write({}); cell.port.write({}); cell.user.write({}); }
            if (change.address != nullptr) { cell.address.write(change.address->address); cell.port.write(change.address->port); cell.user.write({}); }
            if (change.set_user) { cell.user.write(change.user.size() < 1024 ? change.user : std::string_view{}); }
            cell.key.store(change.key);
        }
    }
    cell.version.store(version + 2);
}

ConnectionFacts ConnectionDirectory::find(std::uintptr_t key) const {
    for (std::size_t probe = 0; key != 0 && probe < capacity_ && probe < 32; ++probe) {
        const auto& cell = cells_[position(key, probe)];
        const auto version = cell.version.load();
        if ((version & 1) != 0 || cell.key.load() != key) { continue; }
        ConnectionFacts found{cell.address.read(), cell.port.read(), cell.user.read()};
        if (cell.version.load() == version) { return found; }
    }
    return {};
}
} // namespace purplex_ldap
