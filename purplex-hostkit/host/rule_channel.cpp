#include "rule_channel.h"

#include "object_security.h"

namespace purplex_hostkit {

namespace {

// 읽기와 권한 확인에 필요한 만큼만 연다. 쓰기 권한을 요청하지 않는다(LDAP-001 BR-8, RPC-003 BR-14).
constexpr DWORD kMemoryAccess = FILE_MAP_READ | READ_CONTROL;
constexpr DWORD kSignalAccess = SYNCHRONIZE | READ_CONTROL;

bool open_signal(const ChannelObject& object, KernelResource& handle) {
    if (object.name == nullptr) {
        return true;
    }
    handle.reset(OpenEventW(kSignalAccess, FALSE, object.name));
    return handle && trusted_kernel_object(handle.get(), object.profile);
}

} // namespace

std::optional<OpenedChannel> open_rule_channel(const ChannelSpec& spec) {
    OpenedChannel channel;
    channel.mapping.reset(OpenFileMappingW(kMemoryAccess, FALSE, spec.memory.name));
    if (!channel.mapping || !trusted_kernel_object(channel.mapping.get(), spec.memory.profile)) {
        return std::nullopt;
    }
    if (!open_signal(spec.changed, channel.changed) || !open_signal(spec.unload, channel.unload)) {
        return std::nullopt;
    }
    channel.view.reset(MapViewOfFile(channel.mapping.get(), FILE_MAP_READ, 0, 0, kSharedTotalSize));
    if (!channel.view) {
        return std::nullopt;
    }
    return channel;
}

} // namespace purplex_hostkit
