// 후킹 함수 안의 오류가 LSASS를 죽이지 않게 막는 울타리입니다(LDAP-001 3.9절, FR-LDAP-15).
//
// 안전 방향(스펙 8절 승인 항목):
//   판정 전 오류: 원래 함수를 한 번 부릅니다(fail-open).
//   판정 뒤 오류: 이미 내린 판정을 유지합니다. 기록 실패가 차단을 허용으로 바꾸지 않습니다.
//   원래 함수의 오류와 정해진 코드 밖의 오류: 잡지 않습니다. hook이 없을 때와 같아야 합니다.
//
// 본문 주의: 프로젝트는 /EHsc로 빌드하므로 하드웨어 오류가 나면 본문의 소멸자가 불리지 않을 수 있습니다.
// 본문은 잠금을 쥔 채로 오류가 날 수 있는 코드를 부르면 안 됩니다.
#pragma once

#include <excpt.h>
#include <malloc.h>

#include <array>
#include <atomic>
#include <cstdint>
#include <memory>
#include <optional>
#include <type_traits>

namespace purplex_hostkit {

// 값은 BR-42의 표입니다. Windows.h 없이 쓰려고 상수로 둡니다(BR-43).
inline constexpr unsigned long kStackOverflowCode = 0xC00000FD;
inline constexpr std::array<unsigned long, 8> kHardwareFaultCodes = {
        0xC0000005, // 잘못된 메모리 접근.
        0x80000002, // 정렬되지 않은 메모리 접근.
        0xC000008C, // 배열 범위 초과.
        0xC0000006, // 페이지 읽기 실패.
        0xC000001D, // 잘못된 명령어.
        0xC0000096, // 특권 명령어.
        kStackOverflowCode,
        0xC0000094, // 정수를 0으로 나눔.
};

constexpr bool is_hardware_fault(unsigned long code) {
    for (const unsigned long known : kHardwareFaultCodes) {
        if (known == code) {
            return true;
        }
    }
    return false;
}

class FaultCounter {
  public:
    std::uint64_t caught() const {
        return caught_.load(std::memory_order_relaxed);
    }
    void record() {
        caught_.fetch_add(1, std::memory_order_relaxed);
    }

  private:
    std::atomic<std::uint64_t> caught_{0};
};

// 요청 하나의 판정 상태입니다. 후킹 본문은 판정을 내릴 때 이 객체에 알립니다.
template <class Result> class BarrierCall {
    // 복사가 실패할 수 있으면 원래 함수의 값을 저장하다 오류가 나 원래 함수를 두 번 부를 수 있습니다.
    static_assert(std::is_trivially_copyable_v<Result>, "후킹 함수는 정수나 포인터를 돌려줍니다.");

  public:
    using OriginalThunk = Result (*)(void*);

    BarrierCall(OriginalThunk thunk, void* original) : thunk_(thunk), original_(original) {}

    void allow() {
        decision_ = Decision::allowed;
        publish_to_filter();
    }

    void block(Result blocked) {
        blocked_.emplace(blocked);
        decision_ = Decision::blocked;
        publish_to_filter();
    }

    // 원래 함수의 오류는 호출자에게 그대로 가고, 이미 부른 함수는 다시 부르지 않습니다.
    Result call_original() {
        if (original_result_.has_value()) {
            return *original_result_;
        }
        original_running_ = true;
        publish_to_filter();
        Result value = thunk_(original_);
        original_running_ = false;
        publish_to_filter();
        original_result_.emplace(value);
        return value;
    }

    bool original_running() const {
        return original_running_;
    }

    // 잡은 오류 뒤의 결과입니다. 울타리 밖에서 불리므로 여기서 부른 원래 함수의 오류도 그대로 나갑니다.
    Result result_after_fault() {
        if (decision_ == Decision::blocked) {
            return *blocked_;
        }
        return call_original();
    }

  private:
    enum class Decision {
        none,
        allowed,
        blocked
    };

    // 필터는 같은 스레드에서 오류 지점의 상태를 읽습니다. 이 값이 오류를 낼 수 있는 다음 코드보다
    // 뒤로 밀리면 차단 판정이 fail-open으로 바뀌므로, 컴파일러가 순서를 바꾸지 못하게 막습니다.
    static void publish_to_filter() {
        std::atomic_signal_fence(std::memory_order_seq_cst);
    }

    OriginalThunk thunk_;
    void* original_;
    Decision decision_ = Decision::none;
    bool original_running_ = false;
    std::optional<Result> blocked_;
    std::optional<Result> original_result_;
};

namespace barrier_detail {

template <class Result, class Body>
bool run_catching_exceptions(BarrierCall<Result>& call, Body& body, std::optional<Result>& returned) {
    try {
        returned.emplace(body(call));
        return true;
    } catch (...) {
        if (call.original_running()) {
            throw;
        }
        return false;
    }
}

inline int fault_filter(unsigned long code, bool original_running) {
    const bool ours = is_hardware_fault(code) && !original_running;
    return ours ? EXCEPTION_EXECUTE_HANDLER : EXCEPTION_CONTINUE_SEARCH;
}

// __try와 C++ try는 한 함수에 함께 쓸 수 없고, __try가 있는 함수에는 소멸자가 있는 지역 객체를 둘 수 없습니다.
template <class Result, class Body>
bool run_fenced(BarrierCall<Result>& call, Body& body, std::optional<Result>& returned) {
    __try {
        return run_catching_exceptions(call, body, returned);
    } __except (fault_filter(GetExceptionCode(), call.original_running())) {
        // 진짜 스택 넘침이면 보호 페이지가 사라진 채로 남습니다. 복구하지 않으면 이 스레드의 다음 넘침은
        // 잡을 수 없는 오류로 프로세스를 끝내고, 요청 스레드는 풀에서 재사용됩니다.
        if (GetExceptionCode() == kStackOverflowCode) {
            _resetstkoflw();
        }
        return false;
    }
}

} // namespace barrier_detail

// original은 인자 없는 호출 가능 객체, body는 Result(BarrierCall<Result>&)입니다.
template <class Original, class Body>
auto fault_barrier(FaultCounter& counter, Original&& original, Body&& body) {
    using Target = std::remove_reference_t<Original>;
    using Result = std::invoke_result_t<Target&>;
    const auto thunk = [](void* target) -> Result {
        return (*static_cast<Target*>(target))();
    };
    BarrierCall<Result> call(thunk, const_cast<void*>(static_cast<const void*>(std::addressof(original))));
    std::optional<Result> returned;
    if (barrier_detail::run_fenced(call, body, returned)) {
        return *returned;
    }
    counter.record();
    return call.result_after_fault();
}

} // namespace purplex_hostkit
