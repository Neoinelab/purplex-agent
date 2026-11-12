#include "object_security.h"

#include <aclapi.h>

#include <array>
#include <cstddef>
#include <optional>
#include <utility>

namespace purplex_hostkit {

namespace {

// 서버 프로세스를 연 뒤 토큰 사용자를 읽지 못한 경우처럼 "권한 없음"이 아닌 실패에 쓰는 값이다.
constexpr unsigned long kFactsUnreadable = ERROR_INVALID_DATA;
// NT SERVICE\ALL SERVICES(S-1-5-80-0)에는 잘 알려진 SID 종류 값이 없어 바이트로 비교한다.
constexpr std::array<BYTE, 16> kAllServicesSid = {1, 2, 0, 0, 0, 0, 0, 5, 80, 0, 0, 0, 0, 0, 0, 0};

Principal principal_of(PSID sid) {
    if (sid == nullptr || !IsValidSid(sid)) {
        return Principal::other;
    }
    constexpr std::array<std::pair<WELL_KNOWN_SID_TYPE, Principal>, 5> kKnown = {{
            {WinLocalSystemSid, Principal::system},
            {WinBuiltinAdministratorsSid, Principal::administrators},
            {WinNetworkServiceSid, Principal::network_service},
            {WinLocalServiceSid, Principal::local_service},
            {WinWorldSid, Principal::everyone},
    }};
    for (const auto& [type, principal] : kKnown) {
        if (IsWellKnownSid(sid, type)) {
            return principal;
        }
    }
    auto* all_services = const_cast<BYTE*>(kAllServicesSid.data());
    return EqualSid(sid, all_services) ? Principal::all_services : Principal::other;
}

// 모르는 ACE 종류는 판단에서 넓게 보이도록 허용·모든 권한·other로 둔다. 그러면 어느 프로필로도 믿지 않는다.
AceFacts ace_facts(const void* raw_ace) {
    const auto* header = static_cast<const ACE_HEADER*>(raw_ace);
    const bool inherited = (header->AceFlags & INHERITED_ACE) != 0;
    if (header->AceType == ACCESS_ALLOWED_ACE_TYPE || header->AceType == ACCESS_DENIED_ACE_TYPE) {
        const auto* ace = static_cast<const ACCESS_ALLOWED_ACE*>(raw_ace);
        const Principal principal = principal_of(const_cast<DWORD*>(&ace->SidStart));
        return AceFacts{principal, ace->Mask, header->AceType == ACCESS_ALLOWED_ACE_TYPE, inherited};
    }
    return AceFacts{Principal::other, 0xFFFFFFFF, true, inherited};
}

Principal owner_of(HANDLE handle) {
    PSID owner = nullptr;
    PSECURITY_DESCRIPTOR raw = nullptr;
    const auto status = GetSecurityInfo(
            handle, SE_KERNEL_OBJECT, OWNER_SECURITY_INFORMATION, &owner, nullptr, nullptr, nullptr, &raw
    );
    const LocalMemory descriptor(raw);
    return status == ERROR_SUCCESS ? principal_of(owner) : Principal::other;
}

// 실패하면 error에 그 단계의 오류 코드를 남긴다. 핸들을 닫는 일이 마지막 오류 값을 바꿀 수 있어 바로 담는다.
std::optional<Principal> token_user_of(HANDLE process, unsigned long& error) {
    HANDLE raw_token = nullptr;
    if (!OpenProcessToken(process, TOKEN_QUERY, &raw_token)) {
        error = GetLastError();
        return std::nullopt;
    }
    const KernelResource token(raw_token);
    alignas(TOKEN_USER) std::array<std::byte, sizeof(TOKEN_USER) + SECURITY_MAX_SID_SIZE> storage{};
    DWORD length = 0;
    const auto size = static_cast<DWORD>(storage.size());
    if (!GetTokenInformation(token.get(), TokenUser, storage.data(), size, &length)) {
        error = kFactsUnreadable;
        return std::nullopt;
    }
    return principal_of(reinterpret_cast<const TOKEN_USER*>(storage.data())->User.Sid);
}

} // namespace

ObjectFacts read_object_facts(HANDLE handle) {
    ObjectFacts facts{Principal::other, false, false, {}};
    PSID owner = nullptr;
    PACL dacl = nullptr;
    PSECURITY_DESCRIPTOR raw = nullptr;
    const auto status = GetSecurityInfo(
            handle,
            SE_KERNEL_OBJECT,
            OWNER_SECURITY_INFORMATION | DACL_SECURITY_INFORMATION,
            &owner,
            nullptr,
            &dacl,
            nullptr,
            &raw
    );
    const LocalMemory descriptor(raw);
    SECURITY_DESCRIPTOR_CONTROL control{};
    DWORD revision = 0;
    if (status != ERROR_SUCCESS || !GetSecurityDescriptorControl(raw, &control, &revision)) {
        return facts;
    }
    facts.owner = principal_of(owner);
    facts.has_dacl = dacl != nullptr;
    facts.dacl_protected = (control & SE_DACL_PROTECTED) != 0;
    const WORD count = dacl == nullptr ? 0 : dacl->AceCount;
    facts.aces.reserve(count);
    for (WORD index = 0; index < count; ++index) {
        void* raw_ace = nullptr;
        if (!GetAce(dacl, index, &raw_ace)) {
            return ObjectFacts{Principal::other, false, false, {}};
        }
        facts.aces.push_back(ace_facts(raw_ace));
    }
    return facts;
}

bool trusted_kernel_object(HANDLE handle, const ObjectProfile& profile) {
    return is_trusted_object(read_object_facts(handle), profile);
}

PipeServerFacts read_pipe_server_facts(HANDLE pipe) {
    PipeServerFacts facts{false, Principal::other, kFactsUnreadable, Principal::other};
    ULONG server_id = 0;
    if (!GetNamedPipeServerProcessId(pipe, &server_id)) {
        return facts;
    }
    const KernelResource process(OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE, server_id));
    unsigned long error = process ? kFactsUnreadable : GetLastError();
    const std::optional<Principal> user = process ? token_user_of(process.get(), error) : std::nullopt;
    if (user.has_value()) {
        facts.server_opened = true;
        facts.token_user = *user;
        return facts;
    }
    facts.open_error = error;
    facts.pipe_owner = owner_of(pipe);
    return facts;
}

bool trusted_pipe_server(HANDLE pipe, const PipeServerProfile& profile) {
    return judge_pipe_server(read_pipe_server_facts(pipe), profile) == PipeServerVerdict::connect;
}

} // namespace purplex_hostkit
