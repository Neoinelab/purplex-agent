#include "module_session.h"
#include "release_reasons.h"
#include <delayimp.h>
#include <memory>

namespace {
// 세션을 끝낸 뒤 DLL을 내려도 되면 true다.
bool run_session(HMODULE module) {
    try {
        auto session = std::make_unique<purplex_ldap::ModuleSession>(module);
        const auto completed = purplex_hostkit::fault_barrier(session->state().faults, [] { return 0; }, [&](auto&) {
            session->run();
            return 1;
        });
        if (completed == 0) {
            try { session->state().announce_removal(purplex_ldap::kWorkerFaultReason); }
            catch (...) { session->state().count_lost(); }
        }
        session->finish();
        if (session->hooks_left_behind()) {
            // 남은 후킹이 이 객체의 정책·연결 표·이름 캐시를 계속 읽으므로 일부러 해제하지 않는다(LDAP-004 BR-24).
            static_cast<void>(session.release());
            return false;
        }
        return true;
    } catch (...) {
        // 시작 실패는 이 스레드에서 끝낸다. LSASS의 호출자로 예외를 보내지 않는다.
        OutputDebugStringW(L"Purplex LDAP DLL 작업을 시작하지 못했습니다\n");
        return true;
    }
}

DWORD WINAPI module_worker(void* parameter) {
    const auto module = static_cast<HMODULE>(parameter);
    // 후킹을 풀지 못했으면 규칙 DLL과 자기 DLL을 내리지 않고 이 스레드만 끝낸다. 재부팅하면 사라진다.
    if (!run_session(module)) { return 0; }
    __FUnloadDelayLoadedDLL2(purplex_ldap::kRulesDllName);
    FreeLibraryAndExitThread(module, 0);
}
} // namespace

BOOL WINAPI DllMain(HINSTANCE module, DWORD reason, void*) {
    if (reason == DLL_PROCESS_ATTACH) {
        purplex_ldap::KernelResource worker(CreateThread(nullptr, 0, &module_worker, module, 0, nullptr));
        if (!worker) { return FALSE; }
    }
    return TRUE;
}
