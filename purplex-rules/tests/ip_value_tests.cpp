#include <string>
#include <vector>

#include "native_test.h"
#include "rule_text.h"

using namespace rules_test;

namespace {

struct IpCase {
    std::string written;
    std::string canonical;
};

std::string ips_rule(const std::string& value) {
    return ldap(R"j({"action":"block","match":{"ips":[")j" + value + R"j("]}})j");
}

std::string ip_error(const std::string& reason, const std::string& value) {
    return "rules[0].match.ips[0]: " + reason + " (" + value + ")";
}

} // namespace

// Scenario: RULE-001/S-13 IP·CIDR 값의 형식과 표준 표기.
PURPLEX_TEST(valid_ip_and_cidr_values_are_written_in_standard_notation) {
    // Given 여러 표기의 주소와 CIDR.
    const std::vector<IpCase> cases = {
            {"10.0.0.1", "10.0.0.1"},
            {"10.0.0.0/24", "10.0.0.0/24"},
            {"10.0.0.5/24", "10.0.0.0/24"},
            {"2001:DB8:0:0:0:0:0:1", "2001:db8::1"},
            {"2001:0db8::0001", "2001:db8::1"},
            {"2001:db8:0:0:1:0:0:1", "2001:db8::1:0:0:1"},
            {"2001:db8:0:1:1:1:1:1", "2001:db8:0:1:1:1:1:1"},
            {"0:0:0:0:0:0:0:1", "::1"},
            {"::", "::"},
            {"2001:db8::1/32", "2001:db8::/32"},
    };
    const NormalizeContext context = standard_context();
    for (const IpCase& row : cases) {
        // When 정규화하면, Then 규칙은 표준 표기를 담는다.
        const Outcome outcome = run_normalize(ips_rule(row.written), context);
        expect_errors(row.written, outcome, "");
        expect_equal(row.written, rules_of(outcome.canonical),
                     R"j({"action":"block","audit":true,"match":{"ips":[")j" + row.canonical + R"j("]}})j");
    }
}

// Scenario: RULE-001/S-13 IP·CIDR 값의 형식과 표준 표기.
PURPLEX_TEST(malformed_ip_and_cidr_values_are_rejected_with_the_matching_reason) {
    // Given IPv4, IPv6, CIDR 규칙을 어기는 주소.
    const std::string bad_format = "IP 주소나 CIDR 형식이 아닙니다";
    const std::string out_of_range = "CIDR 접두 길이가 범위를 벗어났습니다";
    const std::vector<std::string> format_errors = {"10.0.0.256", "10.0.0", "dc01.corp.local", "10.0.0.1 ",
                                                    "10.0.0.0/08", "1:2:3:4:5:6:7:8:9", "12345::1"};
    // When 정규화하면, Then 이유가 문제에 맞게 구체적이고 쓴 값을 보여 준다.
    const NormalizeContext context = standard_context();
    for (const std::string& value : format_errors) {
        expect_errors(value, run_normalize(ips_rule(value), context), ip_error(bad_format, value));
    }
    const std::vector<ErrorCase> specific = {
            {ips_rule("10.0.0.01"), ip_error("IPv4 주소에 앞자리 0을 쓸 수 없습니다", "10.0.0.01")},
            {ips_rule("10.0.0.0/33"), ip_error(out_of_range, "10.0.0.0/33")},
            {ips_rule("2001:db8::/129"), ip_error(out_of_range, "2001:db8::/129")},
            {ips_rule("fe80::1%3"), ip_error("IPv6 존(%) 표기는 쓸 수 없습니다", "fe80::1%3")},
            {ips_rule("::ffff:10.0.0.5"), ip_error("IPv4 대응 IPv6 주소는 IPv4로 쓰세요", "::ffff:10.0.0.5")},
    };
    check_normalize_cases(specific);
}
