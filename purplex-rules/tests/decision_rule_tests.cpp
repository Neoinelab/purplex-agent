#include <string>
#include <vector>

#include "eval_policy.h"
#include "native_test.h"

using namespace rules_test;

// Scenario: RULE-002/S-07 PRD 5.3.1 LAPS 예시와 모든 속성 search (D-26).
PURPLEX_TEST(laps_example_and_search_without_attribute_list_follow_the_prd_5_3_1_rules) {
    // Given PRD의 LAPS 차단 규칙과 CORP\laps-reader를 위한 허용 규칙,
    const CompiledPolicy policy = policy_of(ldap(
            R"j({"name":"LAPS 비밀번호 읽기 차단","action":"block","match":{"operations":["search"],"attributes":["ms-Mcs-AdmPwd"]}},)j"
            R"j({"name":"LAPS 관리자 허용","action":"allow","match":{"operations":["search"],"attributes":["ms-Mcs-AdmPwd"],"users":["CORP\\laps-reader"]}})j"
    ));
    // When 검색 요청을 판정하면, Then allow가 이기고 빈 속성 목록이나 *는 모든 속성으로 센다.
    check_rows(
            "LAPS",
            policy,
            {
                    {R"(op=search user=CORP\alice sidUser=S-1-5-21-1-2-3-1105 attrs=[ms-Mcs-AdmPwd])", "block a1 o0 m0 e-1"},
                    {R"(op=search user=CORP\laps-reader sidUser=S-1-5-21-1-2-3-1401 attrs=[ms-Mcs-AdmPwd])", "allow a1 o1 m1 e-1"},
                    {R"(op=search user=CORP\alice sidUser=S-1-5-21-1-2-3-1105 attrs=[cn])", "allow a1 o0 m-1 e-1"},
                    {R"(op=search user=CORP\alice sidUser=S-1-5-21-1-2-3-1105 attrs=[MS-MCS-ADMPWD])", "block a1 o0 m0 e-1"},
                    {R"(op=search user=CORP\alice sidUser=S-1-5-21-1-2-3-1105 attrs=[])", "block a1 o0 m0 e-1"},
                    {R"(op=search user=CORP\alice sidUser=S-1-5-21-1-2-3-1105 attrs=[*])", "block a1 o0 m0 e-1"},
                    {R"(op=search user=CORP\alice sidUser=S-1-5-21-1-2-3-1105 attrs=[cn, *])", "block a1 o0 m0 e-1"},
                    {R"(op=search user=CORP\alice sidUser=S-1-5-21-1-2-3-1105 attrs=[+])", "allow a1 o0 m-1 e-1"},
                    {R"(op=search user=CORP\alice sidUser=S-1-5-21-1-2-3-1105 attrs=[1.1])", "allow a1 o0 m-1 e-1"},
                    {R"(op=search user=CORP\laps-reader sidUser=S-1-5-21-1-2-3-1401 attrs=[])", "allow a1 o1 m1 e-1"},
            }
    );
}

// Scenario: RULE-002/S-08 기록 = audit || Overrode || 면제됨.
PURPLEX_TEST(the_audit_flag_is_audit_or_overrode_or_exempted) {
    // Given 조용한 규칙들(audit false)과 감사하는 규칙 하나,
    const CompiledPolicy policy = policy_of(ldap(
            R"j({"action":"block","audit":false,"match":{"operations":["delete"]}},)j"
            R"j({"action":"allow","audit":false,"match":{"operations":["delete"],"users":["CORP\\ops"]}},)j"
            R"j({"action":"allow","audit":false,"match":{"operations":["compare"],"users":["CORP\\ops"]}},)j"
            R"j({"action":"block","audit":false,"match":{"operations":["modify"]},"except":{"users":["CORP\\ops"]}},)j"
            R"j({"action":"block","audit":true,"match":{"operations":["add"]}})j"
    ));
    // When 요청을 판정하면, Then audit, Overrode, 면제 중 하나일 때만 기록 플래그가 켜진다.
    check_rows(
            "audit",
            policy,
            {
                    {R"(op=delete user=CORP\alice sidUser=S-1-5-21-1-2-3-1105)", "block a0 o0 m0 e-1"},
                    {R"(op=delete user=CORP\ops sidUser=S-1-5-21-1-2-3-1402)", "allow a1 o1 m1 e-1"},
                    {R"(op=compare user=CORP\ops sidUser=S-1-5-21-1-2-3-1402)", "allow a0 o0 m2 e-1"},
                    {R"(op=modify user=CORP\ops sidUser=S-1-5-21-1-2-3-1402)", "allow a1 o0 m-1 e3"},
                    {R"(op=modify user=CORP\alice sidUser=S-1-5-21-1-2-3-1105)", "block a0 o0 m3 e-1"},
                    {R"(op=add user=CORP\alice sidUser=S-1-5-21-1-2-3-1105)", "block a1 o0 m4 e-1"},
                    {R"(op=search user=CORP\alice sidUser=S-1-5-21-1-2-3-1105)", "allow a1 o0 m-1 e-1"},
            }
    );
}

// Scenario: RULE-002/S-09 같은 쪽에서는 목록 앞 규칙이 대표다.
PURPLEX_TEST(among_rules_of_the_same_side_the_earliest_rule_is_the_representative) {
    // Given 범위가 겹치는 block, allow, block, allow 규칙,
    const CompiledPolicy policy = policy_of(ldap(
            R"j({"name":"b0","action":"block","match":{"operations":["search"],"ips":["10.0.0.0/8"]}},)j"
            R"j({"name":"a1","action":"allow","match":{"operations":["search"],"ips":["10.1.0.0/16"]}},)j"
            R"j({"name":"b2","action":"block","match":{"operations":["search"]}},)j"
            R"j({"name":"a3","action":"allow","match":{"ips":["10.1.2.3"]}})j"
    ));
    // When 요청을 판정하면, Then 이긴 쪽의 가장 작은 번호가 판정을 대표한다.
    check_rows(
            "order",
            policy,
            {
                    {"op=search ip=10.1.2.3", "allow a1 o1 m1 e-1"},
                    {"op=search ip=10.2.0.1", "block a1 o0 m0 e-1"},
                    {"op=search ip=192.168.0.1", "block a1 o0 m2 e-1"},
                    {"op=delete ip=10.1.2.3", "allow a1 o0 m3 e-1"},
            }
    );
}

// Scenario: RULE-002/S-10 빈 정책과 조건 없는 block.
PURPLEX_TEST(empty_policies_allow_with_record_and_an_unconditional_block_blocks_every_operation) {
    // Given 빈 정책, b1-10(조건 없는 block), 조용한 조건 없는 RPC block,
    const CompiledPolicy empty_ldap = policy_of(fixture("ldap-empty.json"));
    const CompiledPolicy empty_rpc = policy_of(fixture("rpc-empty.json"));
    const CompiledPolicy block_all = policy_of_fixture("b1-10");
    const CompiledPolicy silent_rpc = policy_of(rpc(R"j({"action":"block","audit":false})j"));
    const std::string rpc_call_text = "uuid=e3514235-4b06-11d1-ab04-00c04fc2dcd2 opnum=3";
    std::vector<Row> empty_rows;
    std::vector<Row> block_rows;
    for (const char* operation : {"add", "delete", "modify", "modifydn", "search", "compare", "extended"}) {
        const std::string request = std::string("op=") + operation;
        empty_rows.push_back({request + R"( user=CORP\alice sidUser=S-1-5-21-1-2-3-1105 groups=[-512])", "allow a1 o0 m-1 e-1", 0});
        block_rows.push_back({request, "block a1 o0 m0 e-1", 0});
    }
    // When 각 operation을 판정하면, Then SID 제공 콜백 함수 호출은 없고 판정은 문서화된 그대로다.
    check_rows("empty ldap", empty_ldap, empty_rows);
    check_rows("empty rpc", empty_rpc, {{rpc_call_text, "allow a1 o0 m-1 e-1", 0}});
    check_rows("b1-10", block_all, block_rows);
    check_rows("silent rpc block", silent_rpc, {{rpc_call_text, "block a0 o0 m0 e-1", 0}});
}

// Scenario: RULE-002/S-11 조건끼리는 AND, 목록 안은 OR.
PURPLEX_TEST(conditions_of_a_rule_are_anded_and_values_inside_a_list_are_ored) {
    // Given operations 둘과 users 둘을 가진 규칙 하나,
    const CompiledPolicy policy = policy_of(ldap(
            R"j({"action":"block","match":{"operations":["search","compare"],"users":["CORP\\a","CORP\\b"]}})j"
    ));
    // When 요청을 판정하면, Then 각 목록에서 값이 하나씩 맞아야 한다.
    check_rows(
            "and/or",
            policy,
            {
                    {R"(op=search user=CORP\a sidUser=S-1-5-21-1-2-3-1403)", "block a1 o0 m0 e-1"},
                    {R"(op=compare user=CORP\b sidUser=S-1-5-21-1-2-3-1404)", "block a1 o0 m0 e-1"},
                    {R"(op=search user=CORP\c)", "allow a1 o0 m-1 e-1"},
                    {R"(op=modify user=CORP\a sidUser=S-1-5-21-1-2-3-1403)", "allow a1 o0 m-1 e-1"},
            }
    );
}
