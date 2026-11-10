#pragma once
#include "request_memory.h"
#include "fault_barrier.h"

namespace purplex_ldap {

template <class Access> void checked_request_access(Access&& access) {
    purplex_hostkit::FaultCounter faults;
    const auto copied = purplex_hostkit::fault_barrier(faults, [] { return false; }, [&](auto&) {
        access(); return true;
    });
    if (!copied) { throw std::runtime_error("요청 메모리에 접근하지 못했습니다"); }
}

// 읽기 함수는 메모리 복사만 한다. SEH가 소유 객체의 스택을 건너뛰기 전에 C++ 오류로 바꾼다.
class CheckedRequestMemory : public RequestMemory {
  public:
    explicit CheckedRequestMemory(const RequestMemory& source) : source_(source) {}
    void read(std::uintptr_t address, std::span<std::byte> destination) const override {
        checked_request_access([&] { source_.read(address, destination); });
    }
  private:
    const RequestMemory& source_;
};

} // namespace purplex_ldap
