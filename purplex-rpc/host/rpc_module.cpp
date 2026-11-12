// purplex-rpc.dll 진입점입니다. DllMain은 작업 스레드 하나만 만듭니다(RPC-003 BR-58).
// 프로세스 분리 알림에서는 아무것도 하지 않습니다. loader lock 안에서 후킹을 풀거나 스레드를 기다리면 교착될 수 있습니다.
#include "protection_session.h"
#include "rules_library.h"
// delayimp.h는 windows.h 형식을 쓰므로 위 머리 파일 뒤에 둡니다.
#include <delayimp.h>

#include <memory>

namespace {

// 후킹하지 않고 끝났으면 DLL을 내려도 되면 true입니다.
bool run_session(HMODULE module) {
    try {
        auto session = std::make_unique<purplex_rpc::ProtectionSession>(module);
        if (session->run()) {
            return true;
        }
        // 걸기 도중 오류를 잡았으면 걸린 후킹이 이 상태를 가리킬 수 있어 일부러 해제하지 않습니다(BR-67).
        static_cast<void>(session.release());
        return false;
    } catch (...) {
        OutputDebugStringW(L"[purplex-rpc] DLL 작업을 시작하지 못했습니다\n");
        return true;
    }
}

DWORD WINAPI protection_thread(void* parameter) {
    const auto module = static_cast<HMODULE>(parameter);
    if (!run_session(module)) {
        return 0;
    }
    __FUnloadDelayLoadedDLL2(purplex_hostkit::kRulesDllName);
    FreeLibraryAndExitThread(module, 0);
}

} // namespace

BOOL WINAPI DllMain(HINSTANCE module, DWORD reason, void*) {
    if (reason == DLL_PROCESS_ATTACH) {
        const purplex_hostkit::KernelResource worker(
                CreateThread(nullptr, 0, &protection_thread, module, 0, nullptr)
        );
        return worker ? TRUE : FALSE;
    }
    return TRUE;
}
