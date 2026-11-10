#include "host_runtime.h"
#include "diagnostic_file.h"
#include <string>

namespace purplex_ldap {
namespace {
class FileDiagnostics : public DiagnosticOutput {
  public:
    bool append(std::string_view path, std::string_view line) override {
        const auto length = MultiByteToWideChar(CP_UTF8, MB_ERR_INVALID_CHARS, path.data(), static_cast<int>(path.size()), nullptr, 0);
        if (length <= 0 || length > 32767) { return false; }
        std::wstring wide(static_cast<std::size_t>(length), L'\0');
        if (MultiByteToWideChar(CP_UTF8, MB_ERR_INVALID_CHARS, path.data(), static_cast<int>(path.size()), wide.data(), length) == 0) { return false; }
        auto file = open_diagnostic_file(wide);
        if (!file) { return false; }
        std::size_t offset = 0;
        while (offset < line.size()) {
            DWORD written = 0;
            if (!WriteFile(file.get(), line.data() + offset, static_cast<DWORD>(line.size() - offset), &written, nullptr) || written == 0) { return false; }
            offset += written;
        }
        return true;
    }
};
} // namespace

void write_diagnostics(HostRuntime& state) {
    FileDiagnostics output;
    while (!state.stopping.load(std::memory_order_acquire)) {
        if (!state.diagnostics.drain_one(output)) { Sleep(25); }
    }
    while (state.diagnostics.drain_one(output)) {}
}

} // namespace purplex_ldap
