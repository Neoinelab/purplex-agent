#include "host_clock.h"

namespace purplex_hostkit {

namespace {

// 1601-01-01부터 1970-01-01까지의 밀리초다.
constexpr std::uint64_t kUnixEpochFromFileTimeMs = 11644473600000ULL;

} // namespace

std::int64_t SystemUnixClock::now_unix_ms() const {
    FILETIME time{};
    GetSystemTimeAsFileTime(&time);
    ULARGE_INTEGER value{};
    value.LowPart = time.dwLowDateTime;
    value.HighPart = time.dwHighDateTime;
    return static_cast<std::int64_t>(value.QuadPart / 10000 - kUnixEpochFromFileTimeMs);
}

} // namespace purplex_hostkit
