#include "call_input.h"

#include <cstddef>
#include <cstring>

#include "binding_string.h"

namespace purplex_rpc {

namespace {

PurplexRulesText text_of(const std::string& value) {
    return PurplexRulesText{value.data(), value.size()};
}

} // namespace

JudgeInput::JudgeInput(const CallFacts& facts, PurplexRulesIdentity identity) {
    const BindingParts parts = split_binding(facts.binding);
    protocol_.assign(parts.protocol);
    // 상대 주소, 바인딩 주소, 빈 글자 순서로 고릅니다.
    if (const auto peer = format_peer(facts.peer)) {
        source_address_ = peer->address;
        source_port_ = peer->port;
    } else {
        source_address_.assign(parts.address);
    }
    std::memcpy(call_.interface_uuid, facts.interface_uuid.data(), sizeof(call_.interface_uuid));
    call_.opnum = facts.opnum;
    call_.reserved = 0;
    call_.client_address = text_of(source_address_);
    call_.protocol = text_of(protocol_);
    call_.identity = identity;
}

std::string format_uuid(const std::array<std::uint8_t, 16>& uuid) {
    constexpr char kDigits[] = "0123456789abcdef";
    // 화면 순서대로 읽을 메모리 바이트 번호입니다. 앞 세 묶음은 little-endian이라 거꾸로 읽습니다.
    constexpr std::size_t kOrder[16] = {3, 2, 1, 0, 5, 4, 7, 6, 8, 9, 10, 11, 12, 13, 14, 15};
    std::string text;
    text.reserve(36);
    for (std::size_t index = 0; index < 16; ++index) {
        if (index == 4 || index == 6 || index == 8 || index == 10) {
            text.push_back('-');
        }
        const std::uint8_t value = uuid[kOrder[index]];
        text.push_back(kDigits[value >> 4]);
        text.push_back(kDigits[value & 0xf]);
    }
    return text;
}

} // namespace purplex_rpc
