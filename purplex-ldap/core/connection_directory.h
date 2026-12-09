#pragma once
#include <array>
#include <atomic>
#include <cstdint>
#include <memory>
#include <string>
#include <string_view>

namespace purplex_ldap {

struct ConnectionFacts { std::string address; std::string port; std::string user; };

template <std::size_t Size> class AtomicText {
  public:
    void write(std::string_view value) {
        for (std::size_t at = 0; at < Size; ++at) {
            bytes_[at].store(at < value.size() && at + 1 < Size ? value[at] : '\0');
        }
    }
    std::string read() const {
        std::array<char, Size> text{};
        for (std::size_t at = 0; at < Size; ++at) { text[at] = bytes_[at].load(); }
        return std::string(text.data());
    }
  private:
    std::array<std::atomic<char>, Size> bytes_{};
};

class ConnectionDirectory {
  public:
    explicit ConnectionDirectory(std::size_t capacity = 8192);
    void remember_address(std::uintptr_t key, const ConnectionFacts& facts);
    void remember_user(std::uintptr_t key, std::string_view user);
    void forget(std::uintptr_t key);
    ConnectionFacts find(std::uintptr_t key) const;
    // 요청 하나의 주소를 찾는다. 주소가 없으면 기록 없는 연결 요청으로 한 번 센다(LDAP-007 BR-16, BR-18). 요청당 한 번만 부른다.
    ConnectionFacts find_for_request(std::uintptr_t key);
    std::uint64_t unrecorded_count() const;
    // 기록하지 못한 변경 수. 탐색 구간이 다른 연결로 가득 찼거나 재시도 상한에 걸린 경우를 센다.
    std::uint64_t dropped_count() const;

  private:
    enum class Step {
        done,
        retry,
        busy,
        next,
        full
    };
    struct Cell {
        std::atomic<std::uint64_t> version{0};
        std::atomic<std::uintptr_t> key{0};
        AtomicText<64> address;
        AtomicText<8> port;
        AtomicText<1024> user;
    };
    struct Patience;
    struct Change { std::uintptr_t key; const ConnectionFacts* address = nullptr; std::string_view user; bool remove = false; bool set_user = false; };
    void change(const Change& change);
    Step place(const Change& change, Patience& patience);
    Step update(Cell& cell, const Change& change, Patience& patience);
    Step claim(Cell& cell, const Change& change);
    Step occupy(Cell& cell, const Change& change, std::uint64_t version);
    bool held_elsewhere(const Cell& own, std::uintptr_t key) const;
    static void fill(Cell& cell, const Change& change, bool fresh);
    std::size_t position(std::uintptr_t key, std::size_t probe) const;
    std::size_t window() const;
    std::size_t capacity_;
    std::unique_ptr<Cell[]> cells_;
    std::atomic<std::uint64_t> dropped_{0};
    std::atomic<std::uint64_t> unrecorded_{0};
};

} // namespace purplex_ldap
