#include "host_runtime.h"
#include "object_trust.h"
#include "retry_backoff.h"

namespace purplex_ldap {
namespace {

// 에이전트가 멈춰도 전송 스레드가 쓰기 한 번에 오래 묶이지 않게 한다(BR-18, PRD FR-PIPE-01).
constexpr DWORD kWriteWaitMs = 500;

bool write_event(HANDLE pipe, const std::string& line) {
    KernelResource complete(CreateEventW(nullptr, TRUE, FALSE, nullptr));
    if (!complete) { return false; }
    std::size_t at = 0;
    while (at < line.size()) {
        OVERLAPPED operation{}; operation.hEvent = complete.get();
        ResetEvent(complete.get());
        DWORD written = 0;
        if (!WriteFile(pipe, line.data() + at, static_cast<DWORD>(line.size() - at), &written, &operation)) {
            if (GetLastError() != ERROR_IO_PENDING) { return false; }
            if (WaitForSingleObject(complete.get(), kWriteWaitMs) != WAIT_OBJECT_0) {
                CancelIoEx(pipe, &operation);
                GetOverlappedResult(pipe, &operation, &written, TRUE);
                return false;
            }
            if (!GetOverlappedResult(pipe, &operation, &written, FALSE)) { return false; }
        }
        if (written == 0) { return false; }
        at += written;
    }
    return true;
}

} // namespace

void transmit_events(HostRuntime& state) {
    KernelResource pipe;
    purplex_hostkit::RetryBackoff retry;
    while (!state.stopping.load(std::memory_order_acquire)) {
        try {
            if (!pipe) {
                // 서버 확인은 연결 뒤에야 할 수 있으므로, 가짜 서버가 SYSTEM 권한을 빌려 쓰지 못하게 식별 수준으로만 연다(BR-33).
                constexpr DWORD kOpenFlags =
                        FILE_FLAG_OVERLAPPED | SECURITY_SQOS_PRESENT | SECURITY_IDENTIFICATION;
                pipe.reset(CreateFileW(
                        L"\\\\.\\pipe\\PurplexLdapEvents",
                        GENERIC_WRITE,
                        0,
                        nullptr,
                        OPEN_EXISTING,
                        kOpenFlags,
                        nullptr
                ));
                if (pipe && !trusted_pipe_server(pipe.get())) { pipe.reset(); }
                if (!pipe) { WaitForSingleObject(state.sender_wake.get(), retry.failure_delay_ms()); continue; }
            }
            const auto line = state.events.peek();
            if (!line) { WaitForSingleObject(state.sender_wake.get(), 10); continue; }
            if (write_event(pipe.get(), *line)) { state.events.pop(); retry.record_success(); }
            else { pipe.reset(); WaitForSingleObject(state.sender_wake.get(), retry.failure_delay_ms()); }
        } catch (...) {
            state.count_lost(); pipe.reset(); Sleep(100);
        }
    }
}
} // namespace purplex_ldap
