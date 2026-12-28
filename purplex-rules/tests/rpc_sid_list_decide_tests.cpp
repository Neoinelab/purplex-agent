#include <string>
#include <vector>

#include "eval_policy.h"
#include "native_test.h"

using namespace rules_test;

namespace {

const std::string kRegCall = "uuid=338cd001-2244-31f1-aaaa-900038001003";
const std::string kDrsCall = "uuid=e3514235-4b06-11d1-ab04-00c04fc2dcd2";

std::string sid_array(int first_rid, int count) {
    std::string values = "[";
    for (int number = 0; number < count; ++number) {
        values += std::string(number == 0 ? "" : ",") + "\"" + sid_of(first_rid + number) + "\"";
    }
    return values + "]";
}

} // namespace

// Scenario: RPC-007/S-09 목록의 SID 하나와 같고 다른 조건도 맞으면 막는다.
PURPLEX_TEST(sid_list_matches_any_listed_sid_and_still_needs_the_other_conditions) {
    // Given uuid, ip, SID 두 개짜리 목록을 가진 block 규칙 하나.
    const CompiledPolicy policy = policy_of(rpc(
            R"j({"action":"block","match":{"uuid":"338cd001-2244-31f1-aaaa-900038001003","ip":"10.0.20.0/24",)j"
            R"j("sid":[")j" +
            sid_of(1105) + R"j(",")j" + sid_of(512) + R"j("]}})j"
    ));
    const std::string inside = kRegCall + " ip=10.0.20.5";
    // When 요청자, 주소, 인터페이스가 다른 호출을 판정한다.
    // Then 목록 안에서는 하나만 맞으면 되고 다른 조건은 모두 맞아야 한다.
    check_rows(
            "sid list",
            policy,
            {
                    {inside + " sidUser=-1105 groups=[]", "block a1 o0 m0 e-1"},
                    {inside + " groups=[-512]", "block a1 o0 m0 e-1"},
                    {inside + " groups=[-512 deny]", "allow a1 o0 m-1 e-1"},
                    {inside + " sidUser=-1106 groups=[]", "allow a1 o0 m-1 e-1"},
                    {kRegCall + " ip=10.0.30.5 sidUser=-1105", "allow a1 o0 m-1 e-1"},
                    {kDrsCall + " ip=10.0.20.5 sidUser=-1105", "allow a1 o0 m-1 e-1"},
                    {kRegCall + " sidUser=-1105", "block a1 o0 m0 e-1"},
                    {inside + " groups=fail", "allow a1 o0 m-1 e-1"},
            }
    );
}

// Scenario: RPC-007/S-10 목록이 길어도 요청자 SID는 한 번만 묻는다.
PURPLEX_TEST(long_sid_lists_ask_for_the_requester_sids_only_once) {
    // Given SID 1000개짜리 dll block 규칙 두 개와 목록에 없는 SID를 가진 요청자.
    const CompiledPolicy policy = policy_of(rpc(
            R"j({"action":"block","match":{"sid":)j" + sid_array(10000, 1000) +
            R"j(}},{"action":"block","match":{"sid":)j" + sid_array(20000, 1000) + "}}"
    ));
    // When 두 규칙의 다른 조건이 모두 맞는 호출을 판정한다.
    // Then 동작은 allow이고 SID 제공 콜백 함수는 한 번 불린다.
    check_rows("1000 sids", policy, {{kRegCall + " groups=[-5]", "allow a1 o0 m-1 e-1", 1}});
}
