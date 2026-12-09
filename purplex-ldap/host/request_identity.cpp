#include "request_identity.h"
#include <sddl.h>
#include <stdexcept>

namespace purplex_ldap {
namespace {

// 하드웨어 오류가 나도 요청 스레드에 임시 가장 상태를 남기지 않는다.
HANDLE open_request_token(FunctionBindings& functions) {
    HANDLE token = nullptr;
    __try {
        functions.impersonate();
        OpenThreadToken(GetCurrentThread(), TOKEN_QUERY, TRUE, &token);
    } __finally {
        functions.revert();
    }
    return token;
}

} // namespace

std::string RequestIdentity::sid_text() {
    void* sid = nullptr;
    if (functions_.current_sid(thread_state_, &sid) != 0 || sid == nullptr || !IsValidSid(sid)) { return {}; }
    char* raw = nullptr;
    if (!ConvertSidToStringSidA(sid, &raw)) { return {}; }
    LocalMemory text(raw);
    return raw;
}

// 사용자 SID와 그룹 중 하나만 읽어도 읽은 쪽을 돌려준다. 둘 다 못 읽으면 실패다(LDAP-007 BR-13).
bool RequestIdentity::load() {
    if (loaded_) { return known_; }
    loaded_ = true;
    const bool user = load_user();
    bool groups = false;
    try {
        groups = load_groups();
    } catch (...) {
        // 그룹 읽기 중 메모리 오류가 나도 이미 읽은 사용자 SID는 버리지 않는다(BR-13). 그룹만 비운다.
        groups = false;
    }
    if (!groups) {
        sids_.groups = nullptr;
        sids_.group_count = 0;
    }
    known_ = user || groups;
    return known_;
}

// 이벤트의 사용자 글자와 같은 출처다(BR-12). 내부 함수가 준 메모리 대신 이 요청의 칸에 복사해 판정 동안 유효하게 둔다(BR-14).
bool RequestIdentity::load_user() {
    void* sid = nullptr;
    if (functions_.current_sid(thread_state_, &sid) != 0 || sid == nullptr || !IsValidSid(sid)) {
        return false;
    }
    const DWORD length = GetLengthSid(sid);
    if (length > user_sid_.size() || !CopySid(length, user_sid_.data(), sid)) {
        return false;
    }
    sids_.user = {user_sid_.data(), length, 0, 0};
    return true;
}

bool RequestIdentity::load_groups() {
    KernelResource token(open_request_token(functions_));
    if (!token) { return false; }
    DWORD needed = 0;
    GetTokenInformation(token.get(), TokenGroups, nullptr, 0, &needed);
    if (needed < sizeof(DWORD) || needed > 1048576) { return false; }
    token_data_.resize(needed);
    if (!GetTokenInformation(token.get(), TokenGroups, token_data_.data(), needed, &needed)) { return false; }
    const auto* data = reinterpret_cast<const TOKEN_GROUPS*>(token_data_.data());
    const auto available = token_data_.size() - offsetof(TOKEN_GROUPS, Groups);
    if (data->GroupCount > available / sizeof(SID_AND_ATTRIBUTES)) { return false; }
    groups_.reserve(data->GroupCount);
    for (DWORD at = 0; at < data->GroupCount; ++at) {
        const auto& entry = data->Groups[at];
        if (IsValidSid(entry.Sid)) {
            groups_.push_back({static_cast<const std::uint8_t*>(entry.Sid), GetLengthSid(entry.Sid), entry.Attributes, 0});
        }
    }
    sids_.groups = groups_.data();
    sids_.group_count = groups_.size();
    return true;
}

std::int32_t RequestIdentity::supply(void* context, PurplexRulesSidSet* result) noexcept {
    try {
        auto& identity = *static_cast<RequestIdentity*>(context);
        if (!identity.load()) {
            return -1;
        }
        *result = identity.sids_;
        return 0;
    } catch (...) {
        // C 콜백 밖으로 C++ 예외를 내보내지 않는다. 메모리 오류는 바깥 울타리가 잡는다.
        return -1;
    }
}
} // namespace purplex_ldap
