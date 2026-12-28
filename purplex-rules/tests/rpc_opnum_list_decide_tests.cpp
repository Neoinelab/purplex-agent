#include <string>

#include "eval_policy.h"
#include "native_test.h"

using namespace rules_test;

namespace {

const std::string kScmCall = "uuid=367abb81-9844-35f1-ad32-98f038001003";
const std::string kRegCall = "uuid=338cd001-2244-31f1-aaaa-900038001003";

} // namespace

// Scenario: RPC-008/S-07 목록의 opnum 하나와 같고 다른 조건도 맞으면 막는다.
PURPLEX_TEST(opnum_list_matches_any_listed_opnum_and_still_needs_the_other_conditions) {
    // Given uuid, opnum 두 개짜리 목록, ip를 가진 block 규칙 하나.
    const CompiledPolicy policy = policy_of(rpc(
            R"j({"action":"block","match":{"uuid":"367abb81-9844-35f1-ad32-98f038001003","opnum":[3,12],)j"
            R"j("ip":"10.0.20.0/24"}})j"
    ));
    const std::string inside = kScmCall + " ip=10.0.20.5";
    // When 주소, 인터페이스, 함수 번호가 다른 호출을 판정한다.
    // Then 목록 안에서는 하나만 맞으면 되고 다른 조건은 모두 맞아야 한다.
    check_rows(
            "opnum list",
            policy,
            {
                    {inside + " opnum=3", "block a1 o0 m0 e-1"},
                    {inside + " opnum=12", "block a1 o0 m0 e-1"},
                    {inside + " opnum=4", "allow a1 o0 m-1 e-1"},
                    {inside + " opnum=65539", "allow a1 o0 m-1 e-1"},
                    {kScmCall + " ip=10.0.30.5 opnum=12", "allow a1 o0 m-1 e-1"},
                    {kRegCall + " ip=10.0.20.5 opnum=12", "allow a1 o0 m-1 e-1"},
                    {kScmCall + " opnum=12", "block a1 o0 m0 e-1"},
            }
    );
}
