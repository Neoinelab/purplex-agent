// 정책 스냅샷을 한 번에 바꾸고, 쓰는 중인 요청이 있는 동안 이전 스냅샷을 해제하지 않는 부품입니다.
// LDAP·RPC DLL이 함께 씁니다(RPC-003 BR-2, LDAP-003 BR-10·BR-25).
#pragma once

#include <atomic>
#include <cstddef>
#include <memory>
#include <vector>

namespace purplex_hostkit {

// 정책 사용 중 표시의 수입니다. 0이 되면 이전 스냅샷을 해제해도 됩니다.
class ActiveReaders {
  public:
    class Pin {
      public:
        explicit Pin(ActiveReaders& owner) : owner_(owner) {
            owner_.enter();
        }
        Pin(const Pin&) = delete;
        Pin& operator=(const Pin&) = delete;
        ~Pin() {
            owner_.leave();
        }

      private:
        ActiveReaders& owner_;
    };

    bool empty() const {
        return count_.load() == 0;
    }
    void enter() {
        count_.fetch_add(1);
    }
    void leave() {
        count_.fetch_sub(1);
    }

  private:
    std::atomic<std::size_t> count_{0};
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
            retired_.push_back(std::move(current_));
        }
        current_ = std::move(next);
        collect();
        return true;
    }

    void collect() {
        if (readers_.empty()) {
            retired_.clear();
        }
    }

    std::size_t retained() const {
        return retired_.size();
    }

  private:
    ActiveReaders& readers_;
    std::atomic<const Value*> published_{nullptr};
    std::unique_ptr<Value> current_;
    std::vector<std::unique_ptr<Value>> retired_;
};

} // namespace purplex_hostkit
