#include "request_hooks.h"
#include "host_runtime.h"
#include "hook_barrier.h"
#include <ws2tcpip.h>
#include <array>
#include <stdexcept>

namespace purplex_ldap {
namespace {

ConnectionFacts socket_facts(const sockaddr* address, DWORD length) {
    ConnectionFacts facts;
    if (address == nullptr) { return facts; }
    std::array<char, 64> text{};
    const void* binary = nullptr;
    unsigned short port = 0;
    if (length >= sizeof(sockaddr_in) && address->sa_family == AF_INET) {
        const auto* socket = reinterpret_cast<const sockaddr_in*>(address);
        binary = &socket->sin_addr; port = socket->sin_port;
    } else if (length >= sizeof(sockaddr_in6) && address->sa_family == AF_INET6) {
        const auto* socket = reinterpret_cast<const sockaddr_in6*>(address);
        binary = &socket->sin6_addr; port = socket->sin6_port;
    }
    if (binary != nullptr && InetNtopA(address->sa_family, binary, text.data(), text.size()) != nullptr) {
        facts.address = text.data();
        facts.port = std::to_string(ntohs(port));
    }
    return facts;
}

std::wstring_view bounded_name(const wchar_t* value) {
    std::size_t length = 0;
    while (length < 524288 && value[length] != L'\0') { ++length; }
    if (length == 524288) { throw std::runtime_error("사용자 이름 상한 초과"); }
    return {value, length};
}
} // namespace

// metrics:allow-params ntdsai의 연결 생성 호출 규약.
int intercept_connect(void* connection, sockaddr* address, DWORD length, void* context, void* extra) {
    auto& state = runtime();
    return fault_barrier(state,
        [&] { return state.functions.connect(connection, address, length, context, extra); },
        [&](auto& call) {
            const auto result = call.call_original();
            state.connections.remember_address(reinterpret_cast<std::uintptr_t>(connection), socket_facts(address, length));
            return result;
        });
}

void intercept_disconnect(void* connection) {
    auto& state = runtime();
    fault_barrier(state,
        [&] { state.functions.disconnect(connection); return 0; },
        [&](auto& call) {
            state.connections.forget(reinterpret_cast<std::uintptr_t>(connection));
            return call.call_original();
        });
}

// metrics:allow-params ntdsai의 인증 정보 설정 호출 규약.
HRESULT intercept_bind(void* connection, void* security, ULONG first, ULONG flags, int extra, void* text) {
    auto& state = runtime();
    return fault_barrier(state,
        [&] { return state.functions.bind(connection, security, first, flags, extra, text); },
        [&](auto& call) {
            const auto result = call.call_original();
            state.connections.remember_user(reinterpret_cast<std::uintptr_t>(connection), {});
            if ((flags & 2) != 0 && result == 0) {
                wchar_t* name = nullptr;
                state.functions.bound_name(security, &name);
                if (name != nullptr) { state.connections.remember_user(reinterpret_cast<std::uintptr_t>(connection), utf8_text(bounded_name(name))); }
            }
            return result;
        });
}
} // namespace purplex_ldap
