#include "request_hooks.h"
#include "request_dispatch.h"

namespace purplex_ldap {

// metrics:allow-params ntdsai의 검색 버전 1 호출 규약.
int intercept_search_one(void* connection, void* thread, void* a, void* b, void* request, ULONG flags, void* message,
    void** referrals, void** controls, void* c, void* d, void* e, void** values) {
    auto& state = runtime();
    return fault_barrier(state,
        [&] { return state.functions.search_one(connection, thread, a, b, request, flags, message, referrals, controls, c, d, e, values); },
        [&](auto& call) { return dispatch_request(call, state, {5, connection, thread, message}); });
}
// metrics:allow-params ntdsai의 검색 버전 2 호출 규약.
int intercept_search_two(void* connection, void* thread, void* a, void* b, void* request, ULONG flags, void* message,
    void** referrals, void** controls, void* c, void* d, void* logging, void* e, void** values) {
    auto& state = runtime();
    return fault_barrier(state,
        [&] { return state.functions.search_two(connection, thread, a, b, request, flags, message, referrals, controls, c, d, logging, e, values); },
        [&](auto& call) { return dispatch_request(call, state, {5, connection, thread, message}); });
}
// metrics:allow-params ntdsai의 확장 버전 4 호출 규약.
int intercept_extended_four(void* connection, void* thread, void* request, void* message, void** referrals, void* a, void* b, void* oid, void* c) {
    auto& state = runtime();
    return fault_barrier(state,
        [&] { return state.functions.extended_four(connection, thread, request, message, referrals, a, b, oid, c); },
        [&](auto& call) { return dispatch_request(call, state, {7, connection, thread, message}); });
}
// metrics:allow-params ntdsai의 확장 버전 5 호출 규약.
int intercept_extended_five(void* connection, void* thread, void* request, void* message, void** referrals, void** controls, void* a, void* b, void* oid, void* c) {
    auto& state = runtime();
    return fault_barrier(state,
        [&] { return state.functions.extended_five(connection, thread, request, message, referrals, controls, a, b, oid, c); },
        [&](auto& call) { return dispatch_request(call, state, {7, connection, thread, message}); });
}
} // namespace purplex_ldap
