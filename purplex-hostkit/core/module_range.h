// DLL이 차지하는 주소 범위의 값 형식입니다. 후킹 트랜잭션과 LDAP 내리기 판단이 함께 씁니다(RPC-003 BR-2).
#pragma once

#include <cstdint>

namespace purplex_hostkit {

// [begin, end)
struct ModuleRange {
    std::uintptr_t begin;
    std::uintptr_t end;
    constexpr bool contains(std::uintptr_t address) const {
        return address >= begin && address < end;
    }
};

} // namespace purplex_hostkit
