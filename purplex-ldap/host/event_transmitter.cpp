#include "host_runtime.h"
#include "event_pipe.h"

namespace purplex_ldap {

// 전송 절차는 purplex-hostkit/host/event_pipe.* 가 맡고, LDAP은 파이프 이름·권한·서버 확인 프로필만 넘긴다(RPC-003 BR-4).
void transmit_events(HostRuntime& state) {
    const purplex_hostkit::EventPipe pipe{
            L"\\\\.\\pipe\\PurplexLdapEvents", GENERIC_WRITE, purplex_hostkit::ldap_pipe_server_profile()};
    purplex_hostkit::transmit_events(pipe, {state.events, state.stopping, state.sender_wake.get(), state.extra_lost});
}

} // namespace purplex_ldap
