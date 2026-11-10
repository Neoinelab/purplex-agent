#include "module_session.h"
#include <delayimp.h>

namespace {
DWORD WINAPI module_worker(void* parameter) {
    const auto module = static_cast<HMODULE>(parameter);
    try {
        purplex_ldap::ModuleSession session(module);
        const auto completed = purplex_hostkit::fault_barrier(session.state().faults, [] { return 0; }, [&](auto&) {
            session.run();
            return 1;
        });
        if (completed == 0) {
            try { session.state().management({purplex_ldap::ManagementKind::protection_removed, 0, 0, 0, 0, "DLL 작업 오류"}); }
            catch (...) { session.state().count_lost(); }
        }
        session.finish();
    } catch (...) {
        // 시작 실패는 이 스레드에서 끝낸다. LSASS의 호출자로 예외를 보내지 않는다.
        OutputDebugStringW(L"Purplex LDAP DLL 작업을 시작하지 못했습니다\n");
    }
    __FUnloadDelayLoadedDLL2("purplex-rules.dll");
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
