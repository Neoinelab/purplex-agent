#include "event_pipe.h"

#include <string>

#include "object_security.h"
#include "retry_backoff.h"

namespace purplex_hostkit {

namespace {

// 에이전트가 멈춰도 전송 스레드가 쓰기 한 번에 오래 묶이지 않게 한다(LDAP-003 BR-18, RPC-003 BR-50).
constexpr DWORD kWriteWaitMs = 500;
constexpr DWORD kIdleWaitMs = 10;
constexpr DWORD kErrorPauseMs = 100;

bool write_line(HANDLE pipe, const std::string& line) {
    const KernelResource complete(CreateEventW(nullptr, TRUE, FALSE, nullptr));
    if (!complete) {
        return false;
    }
    std::size_t at = 0;
    while (at < line.size()) {
        OVERLAPPED operation{};
        operation.hEvent = complete.get();
        ResetEvent(complete.get());
        DWORD written = 0;
        const auto left = static_cast<DWORD>(line.size() - at);
        if (!WriteFile(pipe, line.data() + at, left, &written, &operation)) {
            if (GetLastError() != ERROR_IO_PENDING) {
                return false;
            }
            if (WaitForSingleObject(complete.get(), kWriteWaitMs) != WAIT_OBJECT_0) {
                CancelIoEx(pipe, &operation);
                GetOverlappedResult(pipe, &operation, &written, TRUE);
                return false;
            }
            if (!GetOverlappedResult(pipe, &operation, &written, FALSE)) {
                return false;
            }
        }
        if (written == 0) {
            return false;
        }
        at += written;
    }
    return true;
}

// 서버 확인은 연결 뒤에야 할 수 있으므로, 가짜 서버가 이 프로세스 권한을 빌려 쓰지 못하게 식별 수준으로만 연다.
KernelResource connect_pipe(const EventPipe& pipe) {
    constexpr DWORD kOpenFlags = FILE_FLAG_OVERLAPPED | SECURITY_SQOS_PRESENT | SECURITY_IDENTIFICATION;
    KernelResource handle(
            CreateFileW(pipe.name, pipe.access, 0, nullptr, OPEN_EXISTING, kOpenFlags, nullptr)
    );
    if (handle && !trusted_pipe_server(handle.get(), pipe.server)) {
        handle.reset();
    }
    return handle;
}

} // namespace

void transmit_events(const EventPipe& pipe, const PipeFeed& feed) {
    KernelResource connection;
    RetryBackoff retry;
    while (!feed.stopping.load(std::memory_order_acquire)) {
        try {
            if (!connection) {
                connection = connect_pipe(pipe);
                if (!connection) {
                    WaitForSingleObject(feed.wake, retry.failure_delay_ms());
                    continue;
                }
            }
            const auto line = feed.queue.peek();
            if (!line) {
                WaitForSingleObject(feed.wake, kIdleWaitMs);
                continue;
            }
            if (write_line(connection.get(), *line)) {
                feed.queue.pop();
                retry.record_success();
            } else {
                connection.reset();
                WaitForSingleObject(feed.wake, retry.failure_delay_ms());
            }
        } catch (...) {
            feed.lost.fetch_add(1, std::memory_order_relaxed);
            connection.reset();
            Sleep(kErrorPauseMs);
        }
    }
}

} // namespace purplex_hostkit
