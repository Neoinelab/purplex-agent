// 트랜잭션 절차(스레드 모으기, 힙 잠금, 확정·취소)는 purplex-hostkit/host/detour_batch.* 가 맡는다(RPC-003 BR-1).
// 여기에는 LDAP이 거는 ntdsai 함수와 후킹 본문의 짝만 남는다.
#include "request_hooks.h"
#include "detour_batch.h"

namespace purplex_ldap {
namespace {
struct LdapPairs {
    FunctionBindings& functions;
    bool attach;
};

void fill_pairs(purplex_hostkit::DetourBatch& batch, void* context) {
    auto& pairs = *static_cast<LdapPairs*>(context);
    auto& functions = pairs.functions;
    const auto pair = [&](auto& original, auto hook) {
        if (pairs.attach) { batch.attach(original, hook); }
        else { batch.detach(original, hook); }
    };
    pair(functions.add, &intercept_insert);
    pair(functions.erase, &intercept_erase);
    pair(functions.modify, &intercept_edit);
    pair(functions.rename, &intercept_rename);
    pair(functions.compare, &intercept_compare);
    pair(functions.search_one, &intercept_search_one);
    pair(functions.search_two, &intercept_search_two);
    pair(functions.extended_four, &intercept_extended_four);
    pair(functions.extended_five, &intercept_extended_five);
    pair(functions.connect, &intercept_connect);
    pair(functions.disconnect, &intercept_disconnect);
    pair(functions.bind, &intercept_bind);
}
} // namespace

bool update_hooks(FunctionBindings& functions, bool attach) {
    if (!purplex_hostkit::hooking_build()) { return false; }
    LdapPairs pairs{functions, attach};
    if (attach) { return purplex_hostkit::attach_detours(&fill_pairs, &pairs); }
    // 풀기는 스레드가 위험한 위치에 있으면 실패한다. 다시 시도할 때는 ModuleSession이 정한다(LDAP-004 BR-20).
    purplex_hostkit::DetourBatch batch;
    return purplex_hostkit::run_detour_batch(batch, &fill_pairs, &pairs);
}
} // namespace purplex_ldap
