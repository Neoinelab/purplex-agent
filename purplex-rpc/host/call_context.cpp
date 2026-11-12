#include "call_context.h"

#include <cwchar>

#include "caller_token.h"

namespace purplex_rpc {

namespace {

constexpr std::size_t kBindingUnits = 4096;
constexpr std::size_t kAddressBufferBytes = 128;

// 상한 안에 끝 표시가 있으면 끝 표시까지, 없으면 상한보다 한 단위 긴 구간을 넘깁니다. core가 모름으로 다룹니다.
std::u16string_view bounded_units(const wchar_t* text, std::size_t limit) {
    if (text == nullptr) {
        return {};
    }
    const std::size_t length = wcsnlen(text, limit + 1);
    const std::size_t visible = length <= limit ? length + 1 : length;
    return std::u16string_view(reinterpret_cast<const char16_t*>(text), visible);
}

// 주소 버퍼는 호출마다 128바이트로 새로 시작합니다(BR-31).
std::optional<PeerAddress> query_address(ConnAddressQuery query, PRPC_MESSAGE message) {
    if (query == nullptr || message == nullptr) {
        return std::nullopt;
    }
    std::uint8_t buffer[kAddressBufferBytes] = {};
    unsigned long size = sizeof(buffer);
    unsigned long format = 0;
    if (query(message->Handle, buffer, &size, &format) != RPC_S_OK) {
        return std::nullopt;
    }
    const PeerAddress peer = decode_socket_address(buffer, size < sizeof(buffer) ? size : sizeof(buffer));
    if (peer.family == AddressFamily::unknown) {
        return std::nullopt;
    }
    return peer;
}

struct TokenInfo {
    bool read = false;
    std::size_t bytes = 0;
};

// 토큰 정보 한 종류를 읽습니다. 크기가 상한을 넘으면 읽지 않고 크기만 알립니다.
TokenInfo read_token_info(HANDLE token, TOKEN_INFORMATION_CLASS kind, std::vector<std::uint8_t>& data) {
    DWORD needed = 0;
    GetTokenInformation(token, kind, nullptr, 0, &needed);
    TokenInfo info{false, needed};
    if (needed == 0 || needed > kTokenInfoLimit) {
        return info;
    }
    data.resize(needed);
    info.read = GetTokenInformation(token, kind, data.data(), needed, &needed) != FALSE;
    return info;
}

std::vector<std::uint8_t> sid_bytes(PSID sid) {
    if (sid == nullptr || !IsValidSid(sid)) {
        return {};
    }
    const auto* bytes = static_cast<const std::uint8_t*>(sid);
    return std::vector<std::uint8_t>(bytes, bytes + GetLengthSid(sid));
}

void read_groups(const std::vector<std::uint8_t>& data, std::vector<GroupSid>& groups) {
    const auto* list = reinterpret_cast<const TOKEN_GROUPS*>(data.data());
    const std::size_t room = (data.size() - offsetof(TOKEN_GROUPS, Groups)) / sizeof(SID_AND_ATTRIBUTES);
    const std::size_t count = list->GroupCount < room ? list->GroupCount : room;
    groups.reserve(count);
    for (std::size_t at = 0; at < count; ++at) {
        std::vector<std::uint8_t> bytes = sid_bytes(list->Groups[at].Sid);
        if (!bytes.empty()) {
            groups.push_back(GroupSid{std::move(bytes), list->Groups[at].Attributes});
        }
    }
}

} // namespace

const std::uint8_t* CallContext::interface_info() {
    return message_ == nullptr ? nullptr
                               : static_cast<const std::uint8_t*>(message_->RpcInterfaceInformation);
}

std::uint32_t CallContext::opnum() {
    return message_ == nullptr ? 0 : message_->ProcNum;
}

ClientBinding CallContext::client_binding() {
    // 빈 핸들은 지금 스레드의 호출입니다. 호출이 없으면 1725를 돌려줍니다(BR-40).
    RPC_BINDING_HANDLE server = nullptr;
    const RPC_STATUS found = calls_.server_from_client(nullptr, &server);
    if (found != RPC_S_OK) {
        return ClientBinding{static_cast<unsigned long>(found), {}};
    }
    const RPC_STATUS written = calls_.to_string_binding(server, &client_text_);
    calls_.free_binding(&server);
    if (written != RPC_S_OK) {
        client_text_ = nullptr;
        return ClientBinding{static_cast<unsigned long>(written), {}};
    }
    return ClientBinding{0, bounded_units(reinterpret_cast<const wchar_t*>(client_text_), kBindingUnits)};
}

std::optional<PeerAddress> CallContext::remote_peer() {
    return query_address(calls_.remote_address, message_);
}

EventExtras CallContext::event_extras() {
    EventExtras extras;
    if (message_ != nullptr && calls_.to_string_binding(message_->Handle, &server_text_) == RPC_S_OK) {
        extras.server_binding = bounded_units(reinterpret_cast<const wchar_t*>(server_text_), kBindingUnits);
    } else {
        server_text_ = nullptr;
    }
    extras.local_peer = query_address(calls_.local_address, message_);
    RPC_AUTHZ_HANDLE privileges = nullptr;
    unsigned long level = 0;
    unsigned long service = 0;
    if (calls_.inquire_auth(nullptr, &privileges, nullptr, &level, &service, nullptr) == RPC_S_OK) {
        extras.authn_level = static_cast<std::int32_t>(level);
        extras.auth.lookup_ok = true;
        extras.auth.service = service;
        if (client_name_is_text(service)) {
            extras.auth.units = bounded_units(static_cast<const wchar_t*>(privileges), kClientNameUnitLimit);
        }
    }
    return extras;
}

bool CallContext::thread_is_impersonating() {
    HANDLE raw = nullptr;
    if (OpenThreadToken(GetCurrentThread(), TOKEN_QUERY, TRUE, &raw)) {
        const purplex_hostkit::KernelResource token(raw);
        return true;
    }
    // 토큰이 없다는 답만 가장하지 않은 것으로 봅니다. 모르면 건드리지 않는 쪽을 고릅니다(BR-38).
    return GetLastError() != ERROR_NO_TOKEN;
}

bool CallContext::impersonate_client() {
    return calls_.impersonate(nullptr) == RPC_S_OK;
}

bool CallContext::revert_client() {
    return calls_.revert() == RPC_S_OK;
}

TokenFetch CallContext::fetch_token(TokenScope scope) {
    TokenFetch fetched;
    HANDLE raw = nullptr;
    if (!OpenThreadToken(GetCurrentThread(), TOKEN_QUERY, TRUE, &raw)) {
        return fetched;
    }
    const purplex_hostkit::KernelResource token(raw);
    std::vector<std::uint8_t> data;
    // 상한을 넘으면 열린 것으로 두고 크기만 알립니다. core가 SID 없음으로 다룹니다(BR-36).
    const TokenInfo user = read_token_info(token.get(), TokenUser, data);
    fetched.info_bytes = user.bytes;
    if (!user.read) {
        fetched.opened = user.bytes > kTokenInfoLimit;
        return fetched;
    }
    fetched.user_sid = sid_bytes(reinterpret_cast<const TOKEN_USER*>(data.data())->User.Sid);
    if (scope == TokenScope::user_and_groups) {
        const TokenInfo groups = read_token_info(token.get(), TokenGroups, data);
        fetched.info_bytes = groups.bytes > fetched.info_bytes ? groups.bytes : fetched.info_bytes;
        if (!groups.read) {
            fetched.opened = groups.bytes > kTokenInfoLimit;
            return fetched;
        }
        read_groups(data, fetched.groups);
    }
    fetched.opened = true;
    return fetched;
}

std::int32_t
CallContext::judge(const RpcPolicy& policy, const PurplexRulesRpcCall& call, PurplexRulesDecision& decision) {
    return purplex_rules_evaluate_rpc(policy.handle(), &call, &decision);
}

void CallContext::raise_access_denied() {
    drop_call_data();
    calls_.raise(ERROR_ACCESS_DENIED);
}

void CallContext::drop_call_data() {
    if (client_text_ != nullptr) {
        calls_.free_string(&client_text_);
        client_text_ = nullptr;
    }
    if (server_text_ != nullptr) {
        calls_.free_string(&server_text_);
        server_text_ = nullptr;
    }
}

} // namespace purplex_rpc
