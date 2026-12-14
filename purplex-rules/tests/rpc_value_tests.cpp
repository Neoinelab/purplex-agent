#include <string>
#include <vector>

#include "native_test.h"
#include "rule_text.h"

using namespace rules_test;

namespace {

const std::string kSidMessage = "SID 문자열이나 알려진 SDDL 별칭이 아닙니다";
const std::string kProtocolChoices = "ncacn_ip_tcp, ncacn_np, ncacn_http, ncalrpc, remote 중 하나여야 합니다";

struct RpcValue {
    bool is_filter; // 참이면 Windows 대상("target":"platform") 규칙이다.
    std::string key;
    std::string value;
    std::string result;
};

std::string document_of(const RpcValue& row) {
    const std::string target = row.is_filter ? R"j("target":"platform",)j" : "";
    const std::string match = R"j("match":{")j" + row.key + R"j(":)j" + row.value + "}}";
    return rpc(R"j({"action":"block",)j" + target + match);
}

std::string expected_rule(const RpcValue& row) {
    const std::string target = row.is_filter ? R"j("target":"platform",)j" : "";
    return R"j({"action":"block","audit":true,"verbose":false,)j" + target + R"j("match":{)j" + row.result + "}}";
}

std::string path_error(const std::string& key, const std::string& reason) {
    return "rules[0].match." + key + ": " + reason;
}

} // namespace

// Scenario: RULE-001/S-14 RPC·내장 필터 값(uuid·opnum·protocol·sid·ip).
PURPLEX_TEST(rpc_and_filter_values_are_accepted_and_written_in_standard_form) {
    // Given RPC와 내장 필터 집합에 쓴 올바른 uuid, opnum, protocol, ip, sid 값.
    const std::string sid_512 = sid_of(512);
    const std::vector<RpcValue> accepted = {
            {false, "uuid", R"j("{E3514235-4B06-11D1-AB04-00C04FC2DCD2}")j",
             R"j("uuid":"e3514235-4b06-11d1-ab04-00c04fc2dcd2")j"},
            {false, "uuid", R"j("E3514235-4B06-11D1-AB04-00C04FC2DCD2")j",
             R"j("uuid":"e3514235-4b06-11d1-ab04-00c04fc2dcd2")j"},
            {false, "opnum", "0", R"j("opnum":0)j"},
            {false, "opnum", "65535", R"j("opnum":65535)j"},
            {false, "protocol", R"j("ip_tcp")j", R"j("protocol":"ip_tcp")j"},
            {false, "protocol", R"j("NCACN_NP")j", R"j("protocol":"ncacn_np")j"},
            {false, "ip", R"j("10.0.70.0/28")j", R"j("ip":"10.0.70.0/28")j"},
            {false, "sid", R"j("S-1-5-32-544")j", R"j("sid":"S-1-5-32-544")j"},
            {false, "sid", R"j("s-1-5-32-544")j", R"j("sid":"S-1-5-32-544")j"},
            {false, "sid", R"j("DA")j", "\"sid\":\"" + sid_512 + "\""},
            {true, "protocol", R"j("remote")j", R"j("protocol":"remote")j"},
            {true, "protocol", R"j("NCALRPC")j", R"j("protocol":"ncalrpc")j"},
    };
    const NormalizeContext context = standard_context();
    for (const RpcValue& row : accepted) {
        // When 정규화하면, Then match는 표준 표기를 담는다.
        const std::string input = document_of(row);
        const Outcome outcome = run_normalize(input, context);
        expect_errors(input, outcome, "");
        expect_equal(input, rules_of(outcome.canonical), expected_rule(row));
    }
}

// Scenario: RULE-001/S-14 RPC·내장 필터 값(uuid·opnum·protocol·sid·ip).
PURPLEX_TEST(rpc_alias_is_looked_up_and_numeric_sid_is_not) {
    // Given 숫자 SID와 DA 별칭.
    const NormalizeContext context = standard_context();
    // When 정규화하면, Then 에이전트가 풀어야 할 별칭만 나열된다.
    const Outcome numeric = run_normalize(rpc(R"j({"action":"block","match":{"sid":"S-1-5-32-544"}})j"), context);
    const Outcome alias = run_normalize(rpc(R"j({"action":"block","match":{"sid":"DA"}})j"), context);
    expect_equal("numeric sid lookups", lookups_text(numeric.lookups), "");
    expect_equal("alias lookups", lookups_text(alias.lookups), "2:DA");
}

// Scenario: RULE-001/S-14 RPC·내장 필터 값(uuid·opnum·protocol·sid·ip).
PURPLEX_TEST(malformed_rpc_and_filter_values_are_rejected_with_the_matching_reason) {
    // Given 잘못된 uuid, opnum, protocol, ip, sid 값.
    const std::vector<RpcValue> rejected = {
            {false, "uuid", R"j("e3514235-4b06-11d1")j", path_error("uuid", "UUID 형식이 아닙니다")},
            {false, "uuid", R"j("{e3514235-4b06-11d1-ab04-00c04fc2dcd2")j", path_error("uuid", "UUID 형식이 아닙니다")},
            {false, "opnum", "70000", path_error("opnum", "0~65535 범위를 벗어났습니다 (70000)")},
            {false, "opnum", "-1", path_error("opnum", "0~65535 범위를 벗어났습니다 (-1)")},
            {false, "protocol", R"j("ncacn np")j", path_error("protocol", "값 안에 공백을 쓸 수 없습니다 (ncacn np)")},
            {false, "ip", R"j("10.0.0.1 ")j", path_error("ip", "값 안에 공백을 쓸 수 없습니다 (10.0.0.1 )")},
            {false, "sid", R"j("S-1-5-032-544")j", path_error("sid", kSidMessage + " (S-1-5-032-544)")},
            {false, "sid", R"j("S-1-5")j", path_error("sid", kSidMessage + " (S-1-5)")},
            {false, "sid", R"j("S-2-5-32")j", path_error("sid", kSidMessage + " (S-2-5-32)")},
            {false, "sid", R"j("XX")j", path_error("sid", kSidMessage + " (XX)")},
            {false, "sid", R"j("da")j", path_error("sid", kSidMessage + " (da)")},
            {true, "protocol", R"j("ip_tcp")j", path_error("protocol", kProtocolChoices + " (ip_tcp)")},
    };
    // When 정규화하면, Then 각각 정확히 그 오류로 거부된다.
    const NormalizeContext context = standard_context();
    for (const RpcValue& row : rejected) {
        const std::string input = document_of(row);
        expect_errors(input, run_normalize(input, context), row.result);
    }
}
