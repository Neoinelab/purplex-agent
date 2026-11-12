// 규칙 통로(공유 메모리와 신호 객체)를 정해진 권한으로 열고, 신뢰 확인을 통과한 것만 매핑합니다(RPC-003 BR-1·BR-14·BR-15).
// 문서 읽기는 purplex-hostkit/core/shared_rule_header.* 가 합니다.
#pragma once

#include <optional>

#include "kernel_handles.h"
#include "shared_rule_header.h"
#include "trust_judgement.h"

namespace purplex_hostkit {

struct ChannelObject {
    const wchar_t* name; // nullptr이면 열지 않습니다.
    ObjectProfile profile;
};

struct ChannelSpec {
    ChannelObject memory;
    ChannelObject changed;
    ChannelObject unload; // RPC DLL에는 제거 신호가 없습니다(RPC-003 BR-57).
};

struct OpenedChannel {
    KernelResource mapping;
    MemoryView view;
    KernelResource changed;
    KernelResource unload;

    MemoryWindow window() const {
        return {static_cast<const std::uint8_t*>(view.get()), kSharedTotalSize};
    }
};

// 하나라도 열지 못하거나 믿지 못하면 모두 닫고 빈 값이다. 호출자는 다음 주기에 다시 시도한다.
std::optional<OpenedChannel> open_rule_channel(const ChannelSpec& spec);

} // namespace purplex_hostkit
