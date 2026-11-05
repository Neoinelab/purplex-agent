// RULE-002용 테스트 지원: 동시성·시간 시나리오가 함께 쓰는 큰 시드 정책과 요청 집합.
#pragma once

#include <cstddef>
#include <string>
#include <vector>

#include "eval_policy.h"
#include "random_requests.h"
#include "rule_json.h"

namespace rules_test {

inline std::vector<LdapSpec> random_ldap_requests(Rng& rng, std::size_t count, const Pools& pools) {
    std::vector<LdapSpec> requests;
    for (std::size_t index = 0; index < count; ++index) {
        requests.push_back(random_ldap_request(rng, pools));
    }
    return requests;
}

inline std::vector<RpcSpec> random_rpc_calls(Rng& rng, std::size_t count, const Pools& pools) {
    std::vector<RpcSpec> calls;
    for (std::size_t index = 0; index < count; ++index) {
        calls.push_back(random_rpc_call(rng, pools));
    }
    return calls;
}

// 일반 도메인 사용자처럼 그룹 50개를 가진 토큰. SID 제공 콜백 함수가 한 번에 넘긴다.
inline IdentitySpec fifty_group_identity() {
    IdentitySpec identity;
    for (std::size_t index = 0; index < 4; ++index) {
        identity.groups.push_back(GroupSpec{sid_binary(kSidPool[index]), kGroupEnabled});
    }
    for (std::size_t index = 0; index < 46; ++index) {
        identity.groups.push_back(
                GroupSpec{sid_binary("S-1-5-21-9-9-9-" + std::to_string(1000 + index)), kGroupEnabled}
        );
    }
    return identity;
}

// 생성한 8,192개 규칙 LDAP 문서를 컴파일한다. 거부(예: 1 MiB를 넘는 문서)는 보고한다.
inline CompiledPolicy large_ldap_policy(std::uint64_t seed, const Pools& pools) {
    Rng rng(seed);
    return policy_of(ldap_document(random_ldap_rules(rng, 8192, pools)));
}

inline CompiledPolicy large_rpc_policy(std::uint64_t seed, const Pools& pools) {
    Rng rng(seed);
    return policy_of(rpc_document(random_rpc_rules(rng, 8192, pools)));
}

} // namespace rules_test
