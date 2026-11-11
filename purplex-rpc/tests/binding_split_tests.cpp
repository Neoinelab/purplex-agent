#include <string>

#include "binding_string.h"
#include "native_test.h"

namespace {

using purplex_rpc::BindingParts;

// 역슬래시는 글자 코드로 만들어 소스 변환에서 줄어들지 않게 합니다.
const std::string kSlash(1, static_cast<char>(92));

void check_split(const std::string& binding, const std::string& protocol, const std::string& address,
                 const std::string& endpoint) {
    // When 바인딩 문자열을 나눈다.
    const BindingParts parts = purplex_rpc::split_binding(binding);
    // Then 프로토콜 이름, 바인딩 주소, 끝점이 표와 같다.
    check_that(parts.protocol == protocol);
    check_that(parts.address == address);
    check_that(parts.endpoint == endpoint);
}

} // namespace

// Scenario: RPC-001/S-11 바인딩 문자열을 4.2절의 표대로 나눈다.
PURPLEX_TEST(tcp_binding_is_split_into_protocol_address_and_port)
{
    // Given 바인딩 문자열 ncacn_ip_tcp:10.0.0.5[49667].
    check_split("ncacn_ip_tcp:10.0.0.5[49667]", "ncacn_ip_tcp", "10.0.0.5", "49667");
}

// Scenario: RPC-001/S-11 바인딩 문자열을 4.2절의 표대로 나눈다.
PURPLEX_TEST(ipv6_address_keeps_its_colons_in_the_binding_address)
{
    check_split("ncacn_ip_tcp:fe80::1[49667]", "ncacn_ip_tcp", "fe80::1", "49667");
}

// Scenario: RPC-001/S-11 바인딩 문자열을 4.2절의 표대로 나눈다.
PURPLEX_TEST(named_pipe_binding_keeps_the_pipe_name_with_backslashes)
{
    const std::string pipe = kSlash + "pipe" + kSlash + "lsarpc";
    check_split("ncacn_np:WS01[" + pipe + "]", "ncacn_np", "WS01", pipe);
}

// Scenario: RPC-001/S-11 바인딩 문자열을 4.2절의 표대로 나눈다.
PURPLEX_TEST(endpoint_stops_at_the_first_comma_inside_the_brackets)
{
    check_split("ncacn_http:10.0.0.7[593,RpcProxy=gw]", "ncacn_http", "10.0.0.7", "593");
}

// Scenario: RPC-001/S-11 바인딩 문자열을 4.2절의 표대로 나눈다.
PURPLEX_TEST(object_uuid_before_the_first_colon_is_cut_off)
{
    check_split(
            "367abb81-9844-35f1-ad32-98f038001003@ncacn_ip_tcp:10.0.0.5[49667]", "ncacn_ip_tcp", "10.0.0.5",
            "49667"
    );
}

// Scenario: RPC-001/S-11 바인딩 문자열을 4.2절의 표대로 나눈다.
PURPLEX_TEST(local_rpc_binding_has_an_empty_address)
{
    check_split("ncalrpc:[LRPC-0a1b2c]", "ncalrpc", "", "LRPC-0a1b2c");
}

// Scenario: RPC-001/S-11 바인딩 문자열을 4.2절의 표대로 나눈다.
PURPLEX_TEST(protocol_name_keeps_its_letter_case)
{
    check_split("NCACN_IP_TCP:10.0.0.5[135]", "NCACN_IP_TCP", "10.0.0.5", "135");
}

// Scenario: RPC-001/S-11 바인딩 문자열을 4.2절의 표대로 나눈다.
PURPLEX_TEST(binding_without_brackets_has_an_empty_endpoint)
{
    check_split("ncacn_ip_tcp:10.0.0.5", "ncacn_ip_tcp", "10.0.0.5", "");
}

// Scenario: RPC-001/S-11 바인딩 문자열을 4.2절의 표대로 나눈다.
PURPLEX_TEST(binding_without_a_closing_bracket_has_an_empty_endpoint)
{
    check_split("ncacn_ip_tcp:10.0.0.5[49667", "ncacn_ip_tcp", "10.0.0.5", "");
}

// Scenario: RPC-001/S-11 바인딩 문자열을 4.2절의 표대로 나눈다.
PURPLEX_TEST(at_sign_after_the_first_colon_is_not_an_object_uuid_separator)
{
    const std::string pipe = kSlash + "pipe" + kSlash + "x";
    check_split("ncacn_np:svc@host[" + pipe + "]", "ncacn_np", "svc@host", pipe);
}

// Scenario: RPC-001/S-11 바인딩 문자열을 4.2절의 표대로 나눈다.
PURPLEX_TEST(binding_without_a_colon_has_empty_protocol_address_and_endpoint)
{
    check_split("ncacn_ip_tcp", "", "", "");
}

// Scenario: RPC-001/S-11 바인딩 문자열을 4.2절의 표대로 나눈다.
PURPLEX_TEST(empty_binding_has_empty_protocol_address_and_endpoint)
{
    check_split("", "", "", "");
}
