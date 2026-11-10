#include "request_hooks.h"
#include "request_dispatch.h"

namespace purplex_ldap {

// metrics:allow-params ntdsai의 추가 요청 호출 규약.
int intercept_insert(void* connection, void* thread, void* request, void* message, void** referrals, void** controls, void* first, void* second) {
    auto& state = runtime();
    return fault_barrier(state,
        [&] { return state.functions.add(connection, thread, request, message, referrals, controls, first, second); },
        [&](auto& call) { return dispatch_request(call, state, {1, connection, thread, message}); });
}
// metrics:allow-params ntdsai의 삭제 요청 호출 규약.
int intercept_erase(void* connection, void* thread, void* request, void* message, void** referrals, void** controls, void* first, void* second, int extra) {
    auto& state = runtime();
    return fault_barrier(state,
        [&] { return state.functions.erase(connection, thread, request, message, referrals, controls, first, second, extra); },
        [&](auto& call) { return dispatch_request(call, state, {2, connection, thread, message}); });
}
// metrics:allow-params ntdsai의 수정 요청 호출 규약.
int intercept_edit(void* connection, void* thread, void* request, void* message, void** referrals, void** controls, void* first, void* second) {
    auto& state = runtime();
    return fault_barrier(state,
        [&] { return state.functions.modify(connection, thread, request, message, referrals, controls, first, second); },
        [&](auto& call) { return dispatch_request(call, state, {3, connection, thread, message}); });
}
// metrics:allow-params ntdsai의 이름 변경 호출 규약.
int intercept_rename(void* connection, void* thread, void* request, void* message, void** referrals, void** controls, void* first, void* second, int extra) {
    auto& state = runtime();
    return fault_barrier(state,
        [&] { return state.functions.rename(connection, thread, request, message, referrals, controls, first, second, extra); },
        [&](auto& call) { return dispatch_request(call, state, {4, connection, thread, message}); });
}
// metrics:allow-params ntdsai의 비교 요청 호출 규약.
int intercept_compare(void* connection, void* thread, void* request, void* message, void** referrals, void** controls, void* first, void* second) {
    auto& state = runtime();
    return fault_barrier(state,
        [&] { return state.functions.compare(connection, thread, request, message, referrals, controls, first, second); },
        [&](auto& call) { return dispatch_request(call, state, {6, connection, thread, message}); });
}
} // namespace purplex_ldap
