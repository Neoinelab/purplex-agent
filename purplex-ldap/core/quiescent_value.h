#pragma once
#include <atomic>
#include <cstddef>
#include <memory>
#include <vector>

namespace purplex_ldap {

class ActiveReaders {
  public:
    class Pin {
      public:
        explicit Pin(ActiveReaders& owner) : owner_(owner) { owner_.count_.fetch_add(1); }
        Pin(const Pin&) = delete;
        Pin& operator=(const Pin&) = delete;
        ~Pin() { owner_.count_.fetch_sub(1); }
      private:
        ActiveReaders& owner_;
    };
    bool empty() const { return count_.load() == 0; }
    void enter() { count_.fetch_add(1); }
    void leave() { count_.fetch_sub(1); }
  private:
    std::atomic<std::size_t> count_{0};
};

// 쓰기는 소유 스레드 하나만 한다. 읽기는 Pin을 잡은 요청에서만 한다.
template <class Value> class QuiescentValue {
  public:
    explicit QuiescentValue(ActiveReaders& readers) : readers_(readers) { retired_.reserve(64); }
    const Value* get() const { return published_.load(); }
    bool replace(std::unique_ptr<Value> next) {
        collect();
        if (retired_.size() >= 64) { return false; }
        const Value* previous = published_.exchange(next.get());
        if (previous != nullptr) { retired_.push_back(std::move(current_)); }
        current_ = std::move(next);
        collect();
        return true;
    }
    void collect() {
        if (readers_.empty()) { retired_.clear(); }
    }
    std::size_t retained() const { return retired_.size(); }
  private:
    ActiveReaders& readers_;
    std::atomic<const Value*> published_{nullptr};
    std::unique_ptr<Value> current_;
    std::vector<std::unique_ptr<Value>> retired_;
};

} // namespace purplex_ldap
