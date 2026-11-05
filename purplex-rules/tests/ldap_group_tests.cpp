#include <string>

#include "eval_policy.h"
#include "native_test.h"

using namespace rules_test;

// Scenario: RULE-002/S-15 groups는 켜진 그룹 SID만 본다.
PURPLEX_TEST(groups_condition_sees_only_enabled_groups_not_deny_only_ones_and_never_the_user_sid) {
    // Given Domain Admins, Administrators, SID로 바꿀 수 없던 그룹 이름에 대한 block 규칙,
    const CompiledPolicy policy = policy_of(ldap(
            R"j({"action":"block","match":{"operations":["search"],"groups":["CORP\\Domain Admins","S-1-5-32-544","CORP\\Ghost Group"]}})j"
    ));
    const std::string blocked = "block a1 o0 m0 e-1";
    const std::string allowed = "allow a1 o0 m-1 e-1";
    // When 요청자의 그룹이 다르면, Then 켜져 있고 SID가 같은 그룹만 맞는다.
    check_rows(
            "groups",
            policy,
            {
                    {"op=search groups=[-512]", blocked},
                    {"op=search groups=[-513, -512]", blocked},
                    {"op=search groups=[S-1-5-32-544]", blocked},
                    {"op=search groups=[-513]", allowed},
                    {"op=search groups=[-512 deny]", allowed},
                    {"op=search groups=[-512 enabled+deny]", allowed},
                    {"op=search groups=[-512 off]", allowed},
                    {"op=search sidUser=-512 groups=[]", allowed},
                    {"op=search groups=fail", allowed},
                    {"op=search groups=none", allowed},
                    {"op=search groups=[raw:010500]", allowed},
            }
    );
}

// Scenario: RULE-002/S-16 요청자 SID는 필요할 때만, 최대 한 번 읽는다.
PURPLEX_TEST(the_requester_sid_supplier_is_called_only_when_needed_and_at_most_once) {
    // Given 규칙 넷, 그중 둘은 그룹에 의존(하나는 면제),
    const CompiledPolicy policy = policy_of(ldap(
            R"j({"action":"block","match":{"operations":["modify"],"groups":["S-1-5-32-544"]}},)j"
            R"j({"action":"allow","match":{"operations":["modify"],"groups":["S-1-5-32-551"]}},)j"
            R"j({"action":"block","match":{"operations":["delete"]},"except":{"groups":["S-1-5-32-544"]}},)j"
            R"j({"action":"block","match":{"operations":["add"]}})j"
    ));
    // When 요청을 판정하면, Then SID 제공 콜백 함수는 다른 조건이 맞은 뒤 한 번 또는 전혀 불리지 않는다.
    check_rows(
            "supplier calls",
            policy,
            {
                    {"op=search groups=[S-1-5-32-544]", "allow a1 o0 m-1 e-1", 0},
                    {"op=add groups=[S-1-5-32-544]", "block a1 o0 m3 e-1", 0},
                    {"op=modify groups=[S-1-5-32-544]", "block a1 o0 m0 e-1", 1},
                    {"op=modify groups=[S-1-5-32-544, S-1-5-32-551]", "allow a1 o1 m1 e-1", 1},
                    {"op=delete groups=[S-1-5-32-544]", "allow a1 o0 m-1 e2", 1},
                    {"op=delete groups=fail", "block a1 o0 m2 e-1", 1},
                    {"op=modify groups=fail", "allow a1 o0 m-1 e-1", 1},
            }
    );
}
