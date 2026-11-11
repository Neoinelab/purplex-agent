#include <array>
#include <cstdint>
#include <cstring>
#include <string>

#include "call_event_line.h"
#include "call_input.h"
#include "contract_samples.h"
#include "native_test.h"
#include "peer_address.h"
#include "purplex_rules.h"

namespace {

using purplex_rpc::AddressFamily;
using purplex_rpc::CallFacts;
using purplex_rpc::JudgeInput;
using purplex_rpc::PeerAddress;

const std::string kSlash(1, static_cast<char>(92));

// DRSUAPI e3514235-4b06-11d1-ab04-00c04fc2dcd2 의 메모리 배치입니다(Data1·2·3 little-endian).
const std::array<std::uint8_t, 16> kDrsuapi = {0x35, 0x42, 0x51, 0xe3, 0x06, 0x4b, 0xd1, 0x11,
                                               0xab, 0x04, 0x00, 0xc0, 0x4f, 0xc2, 0xdc, 0xd2};

PeerAddress no_peer() {
    return PeerAddress{};
}

PeerAddress ipv4_peer(std::uint8_t last, std::uint16_t port) {
    PeerAddress peer;
    peer.family = AddressFamily::ipv4;
    peer.bytes[0] = 10;
    peer.bytes[3] = last;
    peer.port = port;
    return peer;
}

// ::ffff:10.0.0.<last> 입니다.
PeerAddress mapped_peer(std::uint8_t last) {
    PeerAddress peer;
    peer.family = AddressFamily::ipv6;
    peer.bytes[10] = 0xff;
    peer.bytes[11] = 0xff;
    peer.bytes[12] = 10;
    peer.bytes[15] = last;
    return peer;
}

CallFacts facts_of(const std::string& binding, const PeerAddress& peer) {
    CallFacts facts;
    facts.binding = binding;
    facts.peer = peer;
    facts.interface_uuid = kDrsuapi;
    facts.opnum = 3;
    return facts;
}

PurplexRulesIdentity no_identity() {
    return PurplexRulesIdentity{nullptr, nullptr};
}

void check_source(const std::string& binding, const PeerAddress& peer, const std::string& source,
                  const std::string& port) {
    // When 판정 입력을 채운다.
    const JudgeInput input(facts_of(binding, peer), no_identity());
    // Then client_address는 기대 값이고 이벤트의 SrcPort는 기대 값이다.
    const PurplexRulesText address = input.call().client_address;
    check_that(std::string(address.data == nullptr ? "" : address.data, address.length) == source);
    check_that(input.source_port() == port);
}

struct CompiledPolicy {
    PurplexRulesResult* result = nullptr;
    PurplexRulesPolicy* policy = nullptr;

    explicit CompiledPolicy(const std::string& document) {
        const PurplexRulesInput input{
                reinterpret_cast<const std::uint8_t*>(document.data()), document.size(),
                PURPLEX_RULES_KIND_RPC_RULE_SET};
        const std::int32_t status = purplex_rules_policy_compile(&input, &result, &policy);
        check_that(status == PURPLEX_RULES_OK);
    }
    CompiledPolicy(const CompiledPolicy&) = delete;
    CompiledPolicy& operator=(const CompiledPolicy&) = delete;
    ~CompiledPolicy() {
        purplex_rules_policy_free(policy);
        purplex_rules_result_free(result);
    }
};

void check_verdict(const std::string& binding, const PeerAddress& peer, std::int32_t action,
                   const std::string& rule) {
    // Given b2-2 문서를 kind 2로 컴파일한 정책.
    const CompiledPolicy compiled(contract_samples::read_text("rules/appendix-b/b2-2.canonical.json"));
    check_that(compiled.policy != nullptr);
    // And 인터페이스 DRSUAPI, opnum 3인 호출.
    const JudgeInput input(facts_of(binding, peer), no_identity());
    // When 판정 입력을 채워 purplex_rules_evaluate_rpc를 부른다.
    PurplexRulesDecision decision{};
    const std::int32_t status = purplex_rules_evaluate_rpc(compiled.policy, &input.call(), &decision);
    // Then 판정과 대표 규칙 이름이 표와 같다.
    check_that(status == PURPLEX_RULES_OK);
    check_that(decision.action == action);
    const char* name = purplex_rules_policy_rule_name(
            compiled.policy, static_cast<std::size_t>(decision.matched_rule)
    );
    check_that(name != nullptr && std::string(name) == rule);
}

} // namespace

// Scenario: RPC-001/S-13 발신 주소는 상대 주소, 바인딩 주소, 빈 글자 순서로 고른다.
PURPLEX_TEST(peer_address_wins_over_the_binding_address_and_supplies_the_port)
{
    // Given 바인딩 문자열 ncacn_ip_tcp:10.0.0.5[49667]과 상대 주소 10.0.0.9:50123.
    check_source("ncacn_ip_tcp:10.0.0.5[49667]", ipv4_peer(9, 50123), "10.0.0.9", "50123");
}

// Scenario: RPC-001/S-13 발신 주소는 상대 주소, 바인딩 주소, 빈 글자 순서로 고른다.
PURPLEX_TEST(binding_address_is_the_source_when_there_is_no_peer_address)
{
    check_source("ncacn_ip_tcp:10.0.0.5[49667]", no_peer(), "10.0.0.5", "");
}

// Scenario: RPC-001/S-13 발신 주소는 상대 주소, 바인딩 주소, 빈 글자 순서로 고른다.
PURPLEX_TEST(computer_name_in_a_named_pipe_binding_is_the_source_without_a_peer)
{
    check_source("ncacn_np:WS01[" + kSlash + "pipe" + kSlash + "lsarpc]", no_peer(), "WS01", "");
}

// Scenario: RPC-001/S-13 발신 주소는 상대 주소, 바인딩 주소, 빈 글자 순서로 고른다.
PURPLEX_TEST(local_rpc_without_a_peer_has_an_empty_source_and_port)
{
    check_source("ncalrpc:[LRPC-0a1b2c]", no_peer(), "", "");
}

// Scenario: RPC-001/S-14 채운 판정 입력으로 부록 B.2.2 규칙을 판정한다.
PURPLEX_TEST(tcp_call_from_the_allowed_binding_address_is_allowed)
{
    check_verdict("ncacn_ip_tcp:10.0.0.1[49667]", no_peer(), PURPLEX_RULES_ACTION_ALLOW, "DRSUAPI 허용 - DC1");
}

// Scenario: RPC-001/S-14 채운 판정 입력으로 부록 B.2.2 규칙을 판정한다.
PURPLEX_TEST(tcp_call_from_another_binding_address_is_blocked)
{
    check_verdict("ncacn_ip_tcp:10.0.0.5[49667]", no_peer(), PURPLEX_RULES_ACTION_BLOCK, "DRSUAPI 차단 - 그 밖");
}

// Scenario: RPC-001/S-14 채운 판정 입력으로 부록 B.2.2 규칙을 판정한다.
PURPLEX_TEST(named_pipe_call_with_only_a_computer_name_is_an_unknown_ip_and_blocked)
{
    check_verdict(
            "ncacn_np:DC1[" + kSlash + "pipe" + kSlash + "lsass]", no_peer(), PURPLEX_RULES_ACTION_BLOCK,
            "DRSUAPI 차단 - 그 밖"
    );
}

// Scenario: RPC-001/S-14 채운 판정 입력으로 부록 B.2.2 규칙을 판정한다.
PURPLEX_TEST(named_pipe_call_with_a_peer_address_uses_the_peer_address)
{
    check_verdict(
            "ncacn_np:DC1[" + kSlash + "pipe" + kSlash + "lsass]", ipv4_peer(2, 50000),
            PURPLEX_RULES_ACTION_ALLOW, "DRSUAPI 허용 - DC2"
    );
}

// Scenario: RPC-001/S-14 채운 판정 입력으로 부록 B.2.2 규칙을 판정한다.
PURPLEX_TEST(ipv4_mapped_peer_is_judged_as_its_ipv4_address)
{
    check_verdict("ncacn_ip_tcp:10.0.0.5[49667]", mapped_peer(1), PURPLEX_RULES_ACTION_ALLOW, "DRSUAPI 허용 - DC1");
}

// Scenario: RPC-001/S-15 인터페이스 UUID는 판정 입력에 바이트 그대로, 이벤트에 소문자 글자로 들어간다.
PURPLEX_TEST(interface_uuid_is_passed_as_given_bytes_and_reserved_is_zero)
{
    // Given 메모리 배치가 35 42 51 e3 06 4b d1 11 ab 04 00 c0 4f c2 dc d2인 인터페이스 GUID.
    // When 판정 입력을 만든다.
    const JudgeInput input(facts_of("ncacn_ip_tcp:10.0.0.5[49667]", no_peer()), no_identity());
    // Then 판정 입력의 interface_uuid 16바이트는 주어진 바이트와 같다.
    check_that(std::memcmp(input.call().interface_uuid, kDrsuapi.data(), 16) == 0);
    // And 판정 입력의 reserved는 0이다.
    check_that(input.call().reserved == 0);
    check_that(input.call().opnum == 3);
    check_that(std::string(input.call().protocol.data, input.call().protocol.length) == "ncacn_ip_tcp");
}

// Scenario: RPC-001/S-15 인터페이스 UUID는 판정 입력에 바이트 그대로, 이벤트에 소문자 글자로 들어간다.
PURPLEX_TEST(interface_uuid_is_written_in_the_event_as_lowercase_dashed_text)
{
    // When 이벤트 줄을 만든다.
    const std::string uuid = purplex_rpc::format_uuid(kDrsuapi);
    purplex_rpc::CallEvent event;
    event.process_id = 1;
    event.action = "Allowed";
    event.uuid_string = uuid;
    const std::string line = purplex_rpc::build_call_line(event);
    // Then 이벤트의 UuidString은 "e3514235-4b06-11d1-ab04-00c04fc2dcd2"이다.
    check_that(uuid == "e3514235-4b06-11d1-ab04-00c04fc2dcd2");
    check_that(line.find("\"UuidString\":\"e3514235-4b06-11d1-ab04-00c04fc2dcd2\",") != std::string::npos);
}
