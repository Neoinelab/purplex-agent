// 컴파일된 정책의 RPC 조건 종류(RULE-002 3.5).
#include <array>
#include <cstdint>
#include <optional>
#include <string>
#include <string_view>

#include "axis_builders.h"
#include "policy_compile.h"
#include "requester_sids.h"

namespace purplex_rules {

namespace {

int hex_value(char letter) {
    if (letter >= '0' && letter <= '9') {
        return letter - '0';
    }
    if (letter >= 'a' && letter <= 'f') {
        return letter - 'a' + 10;
    }
    if (letter >= 'A' && letter <= 'F') {
        return letter - 'A' + 10;
    }
    return -1;
}

// BR-5, 4.1: 16바이트를 메모리에 놓이는 대로 본 GUID이며 Data1 ~ Data3은 리틀엔디언이다.
std::optional<std::string> guid_layout(std::string_view uuid) {
    std::array<std::uint8_t, 16> raw{};
    std::size_t count = 0;
    for (std::size_t at = 0; at < uuid.size(); ++at) {
        if (uuid[at] == '-') {
            continue;
        }
        const int high = hex_value(uuid[at]);
        const int low = at + 1 < uuid.size() ? hex_value(uuid[at + 1]) : -1;
        if (high < 0 || low < 0 || count == raw.size()) {
            return std::nullopt;
        }
        raw[count++] = static_cast<std::uint8_t>(high * 16 + low);
        ++at;
    }
    if (count != raw.size()) {
        return std::nullopt;
    }
    constexpr std::array<std::size_t, 16> kOrder = {3, 2, 1, 0, 5, 4, 7, 6, 8, 9, 10, 11, 12, 13, 14, 15};
    std::string layout(16, '\0');
    for (std::size_t index = 0; index < kOrder.size(); ++index) {
        layout[index] = static_cast<char>(raw[kOrder[index]]);
    }
    return layout;
}

struct RpcBuilders {
    explicit RpcBuilders(std::size_t count) :
        uuid(KeyMatch::Exact, count),
        opnum(KeyMatch::Exact, count),
        ip(count),
        protocol(count),
        sid(KeyMatch::Exact, count) {}

    ValueAxisBuilder uuid;
    ValueAxisBuilder opnum;
    AddressAxisBuilder ip;
    PatternAxisBuilder protocol;
    ValueAxisBuilder sid;
};

void add_match(RpcBuilders& axes, std::uint16_t rule, const RuleEntry& entry) {
    const RpcMatch& match = entry.rpc;
    if (match.uuid) {
        const std::optional<std::string> layout = guid_layout(*match.uuid);
        if (layout) {
            axes.uuid.add(rule, *layout);
        } else {
            axes.uuid.mark(rule);
        }
    }
    for (const std::uint32_t opnum : match.opnums) {
        const std::array<char, 2> key = opnum_key(opnum);
        axes.opnum.add(rule, std::string_view(key.data(), key.size()));
    }
    if (match.ip) {
        axes.ip.add(rule, *match.ip);
        if (!entry.allow) {
            axes.ip.match_unknown(rule); // BR-28: 알 수 없는 호출자 주소는 차단 쪽이다.
        }
    }
    if (match.protocol) {
        axes.protocol.add(rule, *match.protocol);
    }
    for (const SidValue& sid : match.sids) {
        // 별칭은 여기 오지 않는다(재읽기가 거부한다, RULE-001 BR-54). 온다면 누구와도 일치하지 않는다.
        const std::optional<std::string> binary = sid.is_alias ? std::nullopt : binary_sid(sid.text);
        if (binary) {
            axes.sid.add(rule, *binary);
        } else {
            axes.sid.mark(rule);
        }
    }
}

} // namespace

void compile_rpc_axes(const RuleDocument& document, CompiledRules& rules) {
    RpcBuilders axes(document.rules.size());
    for (std::size_t index = 0; index < document.rules.size(); ++index) {
        // platform 규칙은 판정 묶음에 없으므로 조건 값도 올리지 않는다(RPC-006 BR-10).
        if (document.rules[index].target != RuleTarget::Platform) {
            add_match(axes, static_cast<std::uint16_t>(index), document.rules[index]);
        }
    }
    const std::size_t words = rules.words;
    RpcAxes& out = rules.rpc;
    out.uuid = axes.uuid.finish(words);
    out.opnum = axes.opnum.finish(words);
    out.ip = axes.ip.finish(words);
    out.protocol = axes.protocol.finish(words);
    out.sid = axes.sid.finish(words);
}

} // namespace purplex_rules
