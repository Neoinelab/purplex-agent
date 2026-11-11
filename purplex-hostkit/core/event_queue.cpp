#include "event_queue.h"

#include <memory>

namespace purplex_hostkit {

namespace {

// 값을 먼저 확인하고 더하므로 잠깐이라도 상한을 넘지 않습니다. 상한 안의 값끼리만 빼서 넘침도 없습니다.
bool try_add(std::atomic<std::size_t>& counter, std::size_t amount, std::size_t limit) noexcept {
    std::size_t current = counter.load(std::memory_order_relaxed);
    do {
        if (current > limit || amount > limit - current) {
            return false;
        }
    } while (!counter.compare_exchange_weak(current, current + amount, std::memory_order_relaxed));
    return true;
}

} // namespace

LineLane::~LineLane() {
    // 줄이 수만 개일 수 있어 재귀로 해제하면 스택이 넘칩니다.
    for (Node* list : {ready_, inbox_.load(std::memory_order_acquire)}) {
        while (list != nullptr) {
            const std::unique_ptr<Node> reclaimed(list);
            list = reclaimed->next;
        }
    }
}

bool LineLane::reserve(std::size_t bytes) noexcept {
    if (!try_add(lines_, 1, max_lines_.load(std::memory_order_relaxed))) {
        return false;
    }
    if (!try_add(bytes_, bytes, max_bytes_)) {
        lines_.fetch_sub(1, std::memory_order_relaxed);
        return false;
    }
    return true;
}

void LineLane::release(std::size_t bytes) noexcept {
    lines_.fetch_sub(1, std::memory_order_relaxed);
    bytes_.fetch_sub(bytes, std::memory_order_relaxed);
}

PushResult LineLane::push(std::string_view line) noexcept {
    if (!reserve(line.size())) {
        return PushResult::dropped;
    }
    try {
        auto node = std::make_unique<Node>();
        node->line.assign(line);
        Node* head = inbox_.load(std::memory_order_relaxed);
        do {
            node->next = head;
        } while (!inbox_.compare_exchange_weak(
                head, node.get(), std::memory_order_release, std::memory_order_relaxed
        ));
        node.release();
        return PushResult::accepted;
    } catch (...) {
        // 이 함수 밖으로 예외가 나가면 noexcept가 프로세스를 끝냅니다. LSASS에서는 줄을 버리는 편이 낫습니다.
        release(line.size());
        return PushResult::dropped;
    }
}

const std::string* LineLane::front() {
    if (ready_ == nullptr) {
        // 하나씩 꺼내지 않고 통째로 가져오므로, 노드 재사용으로 생기는 ABA 문제가 없습니다.
        Node* taken = inbox_.exchange(nullptr, std::memory_order_acquire);
        while (taken != nullptr) {
            Node* following = taken->next;
            taken->next = ready_;
            ready_ = taken;
            taken = following;
        }
    }
    return ready_ != nullptr ? &ready_->line : nullptr;
}

void LineLane::pop_front() {
    if (front() == nullptr) {
        return;
    }
    const std::unique_ptr<Node> reclaimed(ready_);
    ready_ = reclaimed->next;
    release(reclaimed->line.size());
}

PushResult EventQueue::counted(PushResult result, std::atomic<std::uint64_t>& lost) noexcept {
    if (result == PushResult::dropped) {
        lost.fetch_add(1, std::memory_order_relaxed);
    }
    return result;
}

PushResult EventQueue::push(std::string_view line) noexcept {
    return counted(general_.push(line), general_lost_);
}

PushResult EventQueue::push_management(std::string_view line) noexcept {
    return counted(management_.push(line), management_lost_);
}

std::optional<std::string> EventQueue::peek() const {
    for (LineLane* lane : {&management_, &general_}) {
        if (const std::string* line = lane->front()) {
            peeked_ = lane;
            return *line;
        }
    }
    peeked_ = nullptr;
    return std::nullopt;
}

void EventQueue::pop() {
    if (peeked_ != nullptr) {
        peeked_->pop_front();
        peeked_ = nullptr;
    }
}

} // namespace purplex_hostkit
