#include "caller_token.h"

#include <span>
#include <utility>

namespace purplex_rpc {

namespace {

struct FetchRequest {
    CallEnvironment& env;
    TokenScope scope;
    TokenFetch& out;
};

// __try가 있는 함수에는 소멸자가 있는 임시 값을 둘 수 없어 대입을 따로 뺍니다.
void fetch_into(const FetchRequest& request) {
    request.out = request.env.fetch_token(request.scope);
}

// 토큰 읽기가 하드웨어 오류로 끝나도 복귀는 정리 구간에서 반드시 합니다(BR-37).
bool fetch_then_revert(const FetchRequest& request) {
    bool reverted = false;
    __try {
        fetch_into(request);
    } __finally {
        reverted = request.env.revert_client();
    }
    return reverted;
}

PurplexRulesSid sid_entry(const std::vector<std::uint8_t>& bytes, std::uint32_t attributes) {
    return PurplexRulesSid{bytes.empty() ? nullptr : bytes.data(), bytes.size(), attributes, 0};
}

} // namespace

const TokenFetch* CallerToken::fetch(TokenScope scope) {
    if (attempted_) {
        return fetched_ ? &*fetched_ : nullptr;
    }
    attempted_ = true;
    // 이미 가장 중인 스레드는 원래 가장 상태를 지키려고 건드리지 않습니다(BR-38).
    if (env_.thread_is_impersonating() || !env_.impersonate_client()) {
        return nullptr;
    }
    TokenFetch token;
    if (!fetch_then_revert({env_, scope, token})) {
        faults_.record();
    }
    if (!token.opened || token.info_bytes > kTokenInfoLimit || token.user_sid.empty()) {
        return nullptr;
    }
    fetched_ = std::move(token);
    return &*fetched_;
}

bool CallerToken::fill_sid_set(PurplexRulesSidSet& out) {
    const TokenFetch* token = fetch(TokenScope::user_and_groups);
    if (token == nullptr) {
        return false;
    }
    groups_.clear();
    groups_.reserve(token->groups.size());
    for (const GroupSid& group : token->groups) {
        groups_.push_back(sid_entry(group.sid, group.attributes));
    }
    out.user = sid_entry(token->user_sid, 0);
    out.groups = groups_.empty() ? nullptr : groups_.data();
    out.group_count = groups_.size();
    return true;
}

std::int32_t PURPLEX_RULES_CALL CallerToken::supply(void* context, PurplexRulesSidSet* out) {
    // C 콜백 밖으로 C++ 예외를 내보내지 않습니다. 하드웨어 오류는 바깥 울타리가 잡습니다.
    try {
        return static_cast<CallerToken*>(context)->fill_sid_set(*out) ? 0 : -1;
    } catch (...) {
        return -1;
    }
}

std::optional<std::string> CallerToken::user_sid_text() {
    const TokenFetch* token = fetch(TokenScope::user_only);
    if (token == nullptr) {
        return std::nullopt;
    }
    return sid_to_text(std::span<const std::uint8_t>(token->user_sid));
}

} // namespace purplex_rpc
