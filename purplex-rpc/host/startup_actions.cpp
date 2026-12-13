#include "startup_actions.h"

#include "detour_batch.h"
#include "entry_hooks.h"
#include "host_clock.h"
#include "rules_library.h"
#include "trust_judgement.h"

namespace purplex_rpc {

namespace {

// 이름과 읽기 주체 권한 값은 RPC-001 4.1절의 표입니다. RPC DLL에는 제거 신호가 없습니다(BR-57).
constexpr std::uint32_t kMemoryReaderAccess = 0x00020004;
constexpr std::uint32_t kSignalReaderAccess = 0x00120000;

} // namespace

StartupActions::StartupActions(HMODULE module, ProtectionState& state, SessionResources& resources) :
    module_(module),
    state_(state),
    resources_(resources),
    started_ms_(purplex_hostkit::tick_now()) {}

bool StartupActions::is_release_build() {
    return purplex_hostkit::hooking_build();
}

bool StartupActions::prepare_rules_library() {
    resources_.rules = purplex_hostkit::load_rules_library(module_);
    return resources_.rules && purplex_hostkit::bind_rules_functions();
}

std::size_t StartupActions::select_entry_points() {
    // rpcrt4.dll을 직접 불러오지 않습니다. 로드되어 있지 않으면 후킹할 진입점이 없는 것입니다(BR-24, BR-25).
    const HMODULE rpcrt4 = GetModuleHandleW(L"rpcrt4.dll");
    if (!resolve_runtime_calls(rpcrt4, resources_.calls)) {
        return 0;
    }
    return find_entry_points(rpcrt4);
}

bool StartupActions::open_trusted_channel() {
    const purplex_hostkit::ChannelSpec spec{
            {L"Global\\PurplexRpcRules", purplex_hostkit::rpc_object_profile(kMemoryReaderAccess)},
            {L"Global\\PurplexRpcRulesChanged", purplex_hostkit::rpc_object_profile(kSignalReaderAccess)},
            {nullptr, purplex_hostkit::rpc_object_profile(0)}
    };
    resources_.channel = purplex_hostkit::open_rule_channel(spec);
    return resources_.channel.has_value();
}

purplex_hostkit::MemoryWindow StartupActions::rules_window() {
    // DllStartup은 통로를 연 뒤에만 부르고, 연 통로는 다시 열지 않으므로 같은 창을 가리킵니다(BR-9).
    return resources_.channel->window();
}

bool StartupActions::attach_hooks() {
    wire_entry_hooks(state_, resources_.calls);
    // 메모리 부족 같은 C++ 예외는 트랜잭션이 확정되기 전에만 나므로 되돌린 실패로 봅니다.
    // 하드웨어 오류는 그대로 올려 DllStartup의 울타리가 DLL을 남기게 합니다(BR-67).
    try {
        purplex_hostkit::DetourBatch batch;
        return purplex_hostkit::run_detour_batch(batch, &attach_entry_points, nullptr);
    } catch (...) {
        return false;
    }
}

std::int64_t StartupActions::elapsed_ms() {
    return purplex_hostkit::tick_now() - started_ms_;
}

void StartupActions::wait_ms(std::int64_t milliseconds) {
    Sleep(static_cast<DWORD>(milliseconds > 0 ? milliseconds : 1));
}

} // namespace purplex_rpc
