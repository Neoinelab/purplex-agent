#include <string>

#include "eval_policy.h"
#include "native_test.h"

using namespace rules_test;

namespace {

const std::string kReplication = "uuid=e3514235-4b06-11d1-ab04-00c04fc2dcd2";
const std::string kOther = "uuid=12345678-1234-abcd-ef00-0123456789ab";

} // namespace

// Scenario: RULE-002/S-25 부록 B.2.1 DCSync 방지.
PURPLEX_TEST(dcsync_example_blocks_replication_calls_unless_the_caller_is_in_an_enabled_allowed_group) {
    // Given P(b2-1), When 요청자 그룹이 다른 복제 호출을 판정하면,
    const CompiledPolicy policy = policy_of_fixture("b2-1");
    // Then 켜진 그룹이 허용을 만들고(block이 있었다면 Overrode가 된다) SID 제공 콜백 함수는 한 번 불린다.
    check_rows(
            "b2-1",
            policy,
            {
                    {kReplication + " opnum=3 groups=[-516]", "allow a1 o1 m0 e-1", 1},
                    {kReplication + " opnum=3 groups=[-513]", "block a1 o0 m1 e-1", 1},
                    {kReplication + " opnum=3 sidUser=-516 groups=[]", "allow a1 o1 m0 e-1", 1},
                    {kReplication + " opnum=3 groups=[-516 deny]", "block a1 o0 m1 e-1", 1},
                    {kReplication + " opnum=3 groups=fail", "block a1 o0 m1 e-1", 1},
                    {kReplication + " opnum=4 groups=[-516]", "allow a1 o0 m-1 e-1", 0},
                    {kOther + " opnum=3 groups=[-516]", "allow a1 o0 m-1 e-1", 0},
            }
    );
}

// Scenario: RULE-002/S-26 uuid는 GUID 메모리 배치 16바이트, opnum은 0~65535.
PURPLEX_TEST(uuid_is_compared_as_the_16_byte_guid_layout_and_opnum_only_up_to_65535) {
    // Given opnum 65535에서 인터페이스 하나에 대한 규칙과 opnum 0에 대한 규칙,
    const CompiledPolicy policy = policy_of(rpc(
            R"j({"action":"block","match":{"uuid":"E3514235-4B06-11D1-AB04-00C04FC2DCD2","opnum":65535}},)j"
            R"j({"action":"block","match":{"opnum":0}})j"
    ));
    const std::string guid = "bytes=354251e3064bd111ab0400c04fc2dcd2";
    const std::string zeros = "bytes=" + std::string(32, '0');
    // When 호출을 판정하면, Then 리틀 엔디언 배치는 맞고 빅 엔디언은 맞지 않는다.
    check_rows(
            "uuid and opnum",
            policy,
            {
                    {guid + " opnum=65535", "block a1 o0 m0 e-1"},
                    {guid + " opnum=65534", "allow a1 o0 m-1 e-1"},
                    {"bytes=e35142354b0611d1ab0400c04fc2dcd2 opnum=65535", "allow a1 o0 m-1 e-1"},
                    {zeros + " opnum=0", "block a1 o0 m1 e-1"},
                    {zeros + " opnum=65536", "allow a1 o0 m-1 e-1"},
                    {guid + " opnum=4294967295", "allow a1 o0 m-1 e-1"},
            }
    );
}

// Scenario: RULE-002/S-27 부록 B.2.2 IP 기준 복제 허용과 IP를 모르는 호출.
PURPLEX_TEST(replication_by_ip_allows_listed_hosts_and_an_unknown_address_falls_to_the_block_rule) {
    // Given P(b2-2), When 주소가 다른 호출을 판정하면,
    const CompiledPolicy policy = policy_of_fixture("b2-2");
    // Then ip allow 규칙은 모르는 주소에 맞지 않고, 매핑된 IPv4 주소는 IPv4로 센다.
    check_rows(
            "b2-2",
            policy,
            {
                    {kReplication + " ip=10.0.0.1", "allow a1 o1 m0 e-1"},
                    {kReplication + " ip=10.0.0.2", "allow a1 o1 m1 e-1"},
                    {kReplication + " ip=10.0.0.3", "block a1 o0 m2 e-1"},
                    {kReplication, "block a1 o0 m2 e-1"},
                    {kReplication + " ip=::ffff:10.0.0.2", "allow a1 o1 m1 e-1"},
                    {kReplication + " ip=10.0.0.01", "block a1 o0 m2 e-1"},
                    {kOther, "allow a1 o0 m-1 e-1"},
            }
    );
}

// Scenario: RULE-002/S-28 protocol은 대소문자 무시 부분 일치.
PURPLEX_TEST(protocol_is_a_case_insensitive_substring_match_and_a_missing_protocol_never_matches) {
    // Given P(b2-4)와 ip_tcp 규칙 하나,
    const CompiledPolicy named_pipe = policy_of_fixture("b2-4");
    const CompiledPolicy tcp = policy_of(rpc(R"j({"action":"block","match":{"protocol":"ip_tcp"}})j"));
    const std::string call = kOther + " opnum=65";
    // When protocol 문자열이 다른 호출을 판정하면, Then 규칙 값이 요청 값 안에 있어야 한다.
    check_rows(
            "b2-4",
            named_pipe,
            {
                    {call + " proto=ncacn_np", "block a1 o0 m1 e-1"},
                    {call + " proto=ncacn_ip_tcp", "allow a1 o0 m-1 e-1"},
                    {call + " proto=NCACN_NP", "block a1 o0 m1 e-1"},
                    {call, "allow a1 o0 m-1 e-1"},
                    {kOther + " opnum=89 proto=ncacn_ip_tcp", "block a1 o0 m0 e-1"},
            }
    );
    check_rows(
            "ip_tcp",
            tcp,
            {
                    {"proto=ncacn_ip_tcp", "block a1 o0 m0 e-1"},
                    {"proto=ncacn_np", "allow a1 o0 m-1 e-1"},
            }
    );
}

// Scenario: RULE-002/S-29 sid는 사용자 SID와 켜진 그룹 SID로 맞춘다 (부록 B.2.6).
PURPLEX_TEST(sid_condition_matches_the_user_sid_or_an_enabled_group_and_asks_the_supplier_once) {
    // Given P(b2-6), When 요청자가 다른 호출을 판정하면,
    const CompiledPolicy policy = policy_of_fixture("b2-6");
    const std::string registry = "uuid=338cd001-2244-31f1-aaaa-900038001003";
    // Then 사용자 SID는 sid로 센다(LDAP 그룹과 다르게). 꺼진 그룹은 세지 않고 SID 제공 콜백 함수가 없으면 SID도 없다.
    check_rows(
            "b2-6",
            policy,
            {
                    {registry + " proto=ncacn_np groups=[-512]", "allow a1 o1 m0 e-1", 1},
                    {registry + " proto=ncacn_np groups=[-512 off]", "block a1 o0 m1 e-1", 1},
                    {registry + " proto=ncacn_np sidUser=-512", "allow a1 o1 m0 e-1", 1},
                    {registry + " proto=ncacn_np groups=none", "block a1 o0 m1 e-1", 0},
                    {registry + " proto=ncacn_ip_tcp groups=[-513]", "allow a1 o0 m-1 e-1", 1},
                    {"uuid=86d35949-83c9-4044-b424-db363231fd0c opnum=1 groups=[-512]",
                     "block a1 o0 m2 e-1",
                     0},
            }
    );
}
