// DLL 안의 이벤트 줄 큐입니다(BR-34~37). 후킹 스레드 여럿이 넣고 전송 스레드 하나가 뺍니다.
// 넣기는 잠금 없이 원자 연산만 쓰므로 LSASS 요청 스레드가 서로를 기다리지 않습니다(FR-LDAP-14).
#pragma once

#include <atomic>
#include <cstddef>
#include <cstdint>
#include <optional>
#include <string>
#include <string_view>

namespace purplex_hostkit {

struct EventQueueLimits {
    std::size_t max_lines = 65536;
    std::size_t max_bytes = 67108864;
    std::size_t max_management_lines = 1024;
};

enum class PushResult {
    accepted,
    dropped
};

// 줄 한 종류의 차선입니다. push는 어느 스레드에서나, 나머지는 전송 스레드에서만 부릅니다.
class LineLane {
  public:
    LineLane(std::size_t max_lines, std::size_t max_bytes) : max_lines_(max_lines), max_bytes_(max_bytes) {}
    LineLane(const LineLane&) = delete;
    LineLane& operator=(const LineLane&) = delete;
    ~LineLane();

    // 넣기 경로에서 예외가 나가지 않습니다. 메모리가 없으면 버림입니다.
    PushResult push(std::string_view line) noexcept;
    const std::string* front();
    void pop_front();
    std::size_t line_count() const {
        return lines_.load(std::memory_order_relaxed);
    }
    void set_line_limit(std::size_t maximum) { max_lines_.store(maximum, std::memory_order_relaxed); }

  private:
    struct Node {
        std::string line;
        Node* next = nullptr;
    };

    bool reserve(std::size_t bytes) noexcept;
    void release(std::size_t bytes) noexcept;

    std::atomic<std::size_t> max_lines_;
    const std::size_t max_bytes_;
    std::atomic<std::size_t> lines_{0};
    std::atomic<std::size_t> bytes_{0};
    std::atomic<Node*> inbox_{nullptr}; // 넣은 순서의 반대로 쌓입니다.
    Node* ready_ = nullptr;             // 전송 스레드만 만지는, 넣은 순서의 목록입니다.
};

class EventQueue {
  public:
    explicit EventQueue(const EventQueueLimits& limits) :
        general_(limits.max_lines, limits.max_bytes),
        management_(limits.max_management_lines, SIZE_MAX) {}

    PushResult push(std::string_view line) noexcept;
    PushResult push_management(std::string_view line) noexcept;
    void set_line_limit(std::size_t maximum) { general_.set_line_limit(maximum); }

    // 전송 스레드에서만 부릅니다. 빼기 전까지는 같은 줄을 다시 돌려주어 실패한 줄이 그대로 재전송됩니다.
    std::optional<std::string> peek() const;
    void pop();

    std::size_t line_count() const {
        return general_.line_count();
    }
    std::uint64_t lost_count() const {
        return general_lost_count() + management_lost_count();
    }
    // 일반 줄(상한: 줄 수 설정값, 줄 수, 바이트)과 관리 줄의 유실을 따로 셉니다. 보고 칸이 다릅니다(LDAP-004 BR-26).
    std::uint64_t general_lost_count() const { return general_lost_.load(std::memory_order_relaxed); }
    std::uint64_t management_lost_count() const { return management_lost_.load(std::memory_order_relaxed); }
    std::size_t management_line_count() const { return management_.line_count(); }

  private:
    static PushResult counted(PushResult result, std::atomic<std::uint64_t>& lost) noexcept;

    // peek은 호출자에게 읽기로 보이지만 넣기 목록을 전송 쪽 목록으로 옮기는 일을 함께 합니다.
    mutable LineLane general_;
    mutable LineLane management_;
    // 보낸 줄과 빼는 줄이 같아야 합니다. 그 사이에 관리 줄이 들어와도 그 줄을 지우면 안 됩니다.
    mutable LineLane* peeked_ = nullptr;
    std::atomic<std::uint64_t> general_lost_{0};
    std::atomic<std::uint64_t> management_lost_{0};
};

} // namespace purplex_hostkit
