#include "object_trust.h"
#include <aclapi.h>
#include <array>

namespace purplex_ldap {
namespace {
bool is_system(PSID sid) { return sid != nullptr && IsValidSid(sid) && IsWellKnownSid(sid, WinLocalSystemSid); }
} // namespace

bool trusted_kernel_object(HANDLE handle) {
    PSID owner = nullptr;
    PACL dacl = nullptr;
    PSECURITY_DESCRIPTOR raw = nullptr;
    const auto status = GetSecurityInfo(handle, SE_KERNEL_OBJECT, OWNER_SECURITY_INFORMATION | DACL_SECURITY_INFORMATION,
        &owner, nullptr, &dacl, nullptr, &raw);
    LocalMemory descriptor(raw);
    if (status != ERROR_SUCCESS || dacl == nullptr || owner == nullptr) { return false; }
    if (!is_system(owner) && !IsWellKnownSid(owner, WinBuiltinAdministratorsSid)) { return false; }
    SECURITY_DESCRIPTOR_CONTROL control{};
    DWORD revision = 0;
    if (!GetSecurityDescriptorControl(raw, &control, &revision) || (control & SE_DACL_PROTECTED) == 0 || dacl->AceCount != 1) { return false; }
    void* raw_ace = nullptr;
    if (!GetAce(dacl, 0, &raw_ace)) { return false; }
    const auto* ace = static_cast<const ACCESS_ALLOWED_ACE*>(raw_ace);
    return ace->Header.AceType == ACCESS_ALLOWED_ACE_TYPE && (ace->Header.AceFlags & INHERITED_ACE) == 0 &&
        ((ace->Mask & GENERIC_ALL) != 0 || (ace->Mask & STANDARD_RIGHTS_REQUIRED) == STANDARD_RIGHTS_REQUIRED) &&
        is_system(const_cast<DWORD*>(&ace->SidStart));
}

bool trusted_pipe_server(HANDLE handle) {
    ULONG server_id = 0;
    if (!GetNamedPipeServerProcessId(handle, &server_id)) { return false; }
    KernelResource process(OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE, server_id));
    HANDLE raw_token = nullptr;
    if (!process || !OpenProcessToken(process.get(), TOKEN_QUERY, &raw_token)) { return false; }
    KernelResource token(raw_token);
    alignas(TOKEN_USER) std::array<std::byte, sizeof(TOKEN_USER) + SECURITY_MAX_SID_SIZE> storage{};
    DWORD length = 0;
    if (!GetTokenInformation(token.get(), TokenUser, storage.data(), static_cast<DWORD>(storage.size()), &length)) { return false; }
    return is_system(reinterpret_cast<const TOKEN_USER*>(storage.data())->User.Sid);
}
} // namespace purplex_ldap
