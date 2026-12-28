// 후킹을 걸거나 풀어도 되는 순간인지 스레드의 명령 위치로 판단합니다. 스레드를 멈추고 위치를 읽는 일은 host/가 합니다.
#pragma once

#include <cstddef>
#include <cstdint>
#include <span>

#include "module_range.h"

namespace purplex_hostkit {

// x64 Detours 4.0.1이 함수마다 만드는 중간 코드의 크기입니다. 풀면 이 자리를 지웁니다.
inline constexpr std::size_t kTrampolineBytes = 96;

// Detours가 함수 앞부분에서 덮어쓸 수 있는 최대 크기입니다. 5바이트 점프를 명령 경계까지 늘리므로
// 4바이트 뒤에 가장 긴 명령(15바이트)이 올 때가 가장 큽니다.
inline constexpr std::size_t kPatchedBytes = 4 + 15;

// 걸 때 비어 있어야 하는 자리. 첫 바이트에 있는 스레드는 새 점프를 처음부터 실행하므로 안전합니다.
constexpr ModuleRange attach_zone(std::uintptr_t target) {
    return {target + 1, target + kPatchedBytes};
}

// 풀 때 비어 있어야 하는 자리.
constexpr ModuleRange detach_zone(std::uintptr_t trampoline) {
    return {trampoline, trampoline + kTrampolineBytes};
}

constexpr bool in_any_zone(std::uintptr_t instruction, std::span<const ModuleRange> zones) {
    for (const ModuleRange& zone : zones) {
        if (zone.contains(instruction)) {
            return true;
        }
    }
    return false;
}

} // namespace purplex_hostkit
