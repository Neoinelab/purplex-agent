// 정책 스냅샷을 한 번에 바꾸고, 쓰는 중인 요청이 있는 동안 이전 스냅샷을 해제하지 않는 부품입니다.
// LDAP·RPC DLL이 함께 씁니다(RPC-003 BR-2, LDAP-003 BR-10·BR-25).
#pragma once

#include <array>
#include <atomic>
#include <cstddef>
#include <cstdint>
#include <memory>
#include <vector>

namespace purplex_hostkit {

// 정책을 쓰는 중인 요청을 시작한 세대로 나눠 셉니다.
// 요청이 겹쳐 이어지면 전체 수는 0이 되지 않습니다. 그래서 "교체 전에 시작한 요청이 모두 끝났는지"만 따로 알 수 있게 합니다.
// 세대는 바로 앞 세대의 요청이 모두 끝나야 넘어가므로, 살아 있는 요청은 지금 세대나 바로 앞 세대에만 있습니다.
class ActiveReaders {
  public:
    // enter가 돌려준 세대를 leave에 그대로 넘겨야 합니다.
    using Generation = std::uint64_t;

    class Pin {
      public:
        explicit Pin(ActiveReaders& owner) : owner_(owner), entered_(owner.enter()) {}
        Pin(const Pin&) = delete;
        Pin& operator=(const Pin&) = delete;
        ~Pin() {
            owner_.leave(entered_);
        }

      private:
        ActiveReaders& owner_;
        const Generation entered_;
    };

    bool empty() const {
        return counts_[0].load() == 0 && counts_[1].load() == 0;
    }
    Generation enter() {
        for (;;) {
            const Generation now = generation_.load();
            if (try_enter(now)) {
                return now;
            }
        }
    }
    // 세는 사이에 세대가 넘어갔으면 넘긴 쪽이 이 요청을 못 봤을 수 있으므로 되돌리고 false다. 부르는 쪽이 새 세대로 다시 센다.
    bool try_enter(Generation seen) {
        counter(seen).fetch_add(1);
        if (generation_.load() == seen) {
            return true;
        }
        counter(seen).fetch_sub(1);
        return false;
    }
    void leave(Generation entered) {
        counter(entered).fetch_sub(1);
    }

    Generation generation() const {
        return generation_.load();
    }
    // 바로 앞 세대의 요청이 모두 끝났으면 다음 세대로 넘어간다. 교체하는 스레드가 여럿이어도 한 번에 하나만 넘긴다.
    void advance() {
        Generation now = generation_.load();
        if (counter(now + 1).load() == 0) {
            generation_.compare_exchange_strong(now, now + 1);
        }
    }
    // 세대가 두 번 넘어갔으면 retired 때까지 시작한 요청은 모두 끝났다.
    bool finished_since(Generation retired) const {
        return generation_.load() - retired >= 2;
    }

  private:
    std::atomic<std::size_t>& counter(Generation generation) {
        return counts_[generation % 2];
    }

    std::atomic<Generation> generation_{0};
    std::array<std::atomic<std::size_t>, 2> counts_{};
};

inline constexpr std::size_t kRetainedSnapshotLimit = 64;

// 쓰기는 소유 스레드 하나만 한다. 읽기는 사용 중 표시를 켠 요청에서만 한다.
template <class Value> class QuiescentValue {
  public:
    explicit QuiescentValue(ActiveReaders& readers) : readers_(readers) {
        retired_.reserve(kRetainedSnapshotLimit);
    }

    const Value* get() const {
        return published_.load();
    }

    // 보관 상한에 걸리면 바꾸지 않고 false다. 호출자는 이전 정책을 그대로 쓴다.
    bool replace(std::unique_ptr<Value> next) {
        collect();
        if (retired_.size() >= kRetainedSnapshotLimit) {
            return false;
        }
        const Value* previous = published_.exchange(next.get());
        if (previous != nullptr) {
            // 세대는 반드시 새 값을 공개한 뒤에 읽는다. 먼저 읽으면 그 사이 다른 스레드가 세대를 넘기고, 넘어간 세대에서
            // 이전 값을 잡은 요청이 끝나기 전에 해제할 수 있다.
            retired_.push_back({std::move(current_), readers_.generation()});
        }
        current_ = std::move(next);
        collect();
        return true;
    }

    // 이전 값을 쓰던 요청이 끝난 것만 해제한다. 세대를 넘기기 전에 시작한 요청도 함께 기다리지만, 그 뒤의 요청은 기다리지 않는다.
    void collect() {
        if (retired_.empty()) {
            return;
        }
        readers_.advance();
        readers_.advance();
        auto in_use = retired_.begin();
        while (in_use != retired_.end() && readers_.finished_since(in_use->generation)) {
            ++in_use;
        }
        retired_.erase(retired_.begin(), in_use);
    }

    std::size_t retained() const {
        return retired_.size();
    }

  private:
    // 먼저 물러난 값이 앞이다.
    struct Retired {
        std::unique_ptr<Value> value;
        ActiveReaders::Generation generation;
    };

    ActiveReaders& readers_;
    std::atomic<const Value*> published_{nullptr};
    std::unique_ptr<Value> current_;
    std::vector<Retired> retired_;
};

} // namespace purplex_hostkit
