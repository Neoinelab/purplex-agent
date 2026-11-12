#include "rules_library.h"

#include <delayimp.h>

#include <array>
#include <filesystem>
#include <string_view>

namespace purplex_hostkit {

namespace {

constexpr DWORD kDelayLoadFailures[] = {
        static_cast<DWORD>(VcppException(ERROR_SEVERITY_ERROR, ERROR_MOD_NOT_FOUND)),
        static_cast<DWORD>(VcppException(ERROR_SEVERITY_ERROR, ERROR_PROC_NOT_FOUND)),
        static_cast<DWORD>(VcppException(ERROR_SEVERITY_ERROR, ERROR_INVALID_PARAMETER)),
};

int delay_load_filter(DWORD code) {
    for (const auto failure : kDelayLoadFailures) {
        if (code == failure) {
            return EXCEPTION_EXECUTE_HANDLER;
        }
    }
    return EXCEPTION_CONTINUE_SEARCH;
}

HRESULT bind_all_imports() {
    __try {
        return __HrLoadAllImportsForDll(kRulesDllName);
    } __except (delay_load_filter(GetExceptionCode())) {
        return HRESULT_FROM_WIN32(ERROR_PROC_NOT_FOUND);
    }
}

} // namespace

LoadedModule load_rules_library(HMODULE self) {
    std::array<wchar_t, 32768> path{};
    const auto length = GetModuleFileNameW(self, path.data(), static_cast<DWORD>(path.size()));
    if (length == 0 || length >= path.size()) {
        return LoadedModule(nullptr);
    }
    const auto folder = std::filesystem::path(std::wstring_view(path.data(), length)).parent_path();
    const auto rules_path = folder / kRulesDllName;
    constexpr DWORD kSearch = LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR | LOAD_LIBRARY_SEARCH_SYSTEM32;
    return LoadedModule(LoadLibraryExW(rules_path.c_str(), nullptr, kSearch));
}

bool bind_rules_functions() {
    return SUCCEEDED(bind_all_imports());
}

} // namespace purplex_hostkit
