#include "diagnostic_file.h"
#include <aclapi.h>
#include <sddl.h>
#include <string>

namespace purplex_ldap {
namespace {
bool private_owner(PSID sid) {
    return sid != nullptr && IsValidSid(sid) &&
        (IsWellKnownSid(sid, WinLocalSystemSid) || IsWellKnownSid(sid, WinBuiltinAdministratorsSid));
}

bool private_file(HANDLE file) {
    BY_HANDLE_FILE_INFORMATION info{};
    if (GetFileType(file) != FILE_TYPE_DISK || !GetFileInformationByHandle(file, &info) ||
        (info.dwFileAttributes & (FILE_ATTRIBUTE_REPARSE_POINT | FILE_ATTRIBUTE_DIRECTORY)) != 0 || info.nNumberOfLinks != 1) { return false; }
    PSID owner = nullptr;
    PACL dacl = nullptr;
    PSECURITY_DESCRIPTOR raw = nullptr;
    const auto status = GetSecurityInfo(file, SE_FILE_OBJECT, OWNER_SECURITY_INFORMATION | DACL_SECURITY_INFORMATION,
        &owner, nullptr, &dacl, nullptr, &raw);
    LocalMemory descriptor(raw);
    if (status != ERROR_SUCCESS || !private_owner(owner) || dacl == nullptr) { return false; }
    SECURITY_DESCRIPTOR_CONTROL control{};
    DWORD revision = 0;
    if (!GetSecurityDescriptorControl(raw, &control, &revision) || (control & SE_DACL_PROTECTED) == 0) { return false; }
    bool system = false;
    for (DWORD index = 0; index < dacl->AceCount; ++index) {
        void* raw_ace = nullptr;
        if (!GetAce(dacl, index, &raw_ace)) { return false; }
        const auto* ace = static_cast<const ACCESS_ALLOWED_ACE*>(raw_ace);
        auto* sid = const_cast<DWORD*>(&ace->SidStart);
        if (ace->Header.AceType != ACCESS_ALLOWED_ACE_TYPE || ace->Header.AceFlags != 0 || !private_owner(sid)) { return false; }
        if (IsWellKnownSid(sid, WinLocalSystemSid) && (ace->Mask & FILE_ALL_ACCESS) == FILE_ALL_ACCESS) { system = true; }
    }
    return system;
}

bool local_path(std::wstring_view path) {
    if (path.size() < 4 || path.size() > 32767 || path[1] != L':' || path[2] != L'\\' ||
        !((path[0] >= L'A' && path[0] <= L'Z') || (path[0] >= L'a' && path[0] <= L'z')) ||
        path.find(L':', 2) != std::wstring_view::npos || path.find(L'\0') != std::wstring_view::npos) { return false; }
    const wchar_t root[] = {path[0], L':', L'\\', L'\0'};
    return GetDriveTypeW(root) == DRIVE_FIXED;
}

bool same_destination(HANDLE file, const std::wstring& requested) {
    std::wstring absolute(32768, L'\0');
    const auto absolute_size = GetFullPathNameW(requested.c_str(), static_cast<DWORD>(absolute.size()), absolute.data(), nullptr);
    if (absolute_size == 0 || absolute_size >= absolute.size()) { return false; }
    absolute.resize(absolute_size);
    std::wstring resolved(32768, L'\0');
    const auto resolved_size = GetFinalPathNameByHandleW(file, resolved.data(), static_cast<DWORD>(resolved.size()), FILE_NAME_NORMALIZED | VOLUME_NAME_DOS);
    if (resolved_size == 0 || resolved_size >= resolved.size()) { return false; }
    resolved.resize(resolved_size);
    const std::wstring expected = L"\\\\?\\" + absolute;
    return CompareStringOrdinal(resolved.data(), static_cast<int>(resolved.size()), expected.data(), static_cast<int>(expected.size()), TRUE) == CSTR_EQUAL;
}
} // namespace

KernelResource open_diagnostic_file(std::wstring_view path) {
    if (!local_path(path)) { return KernelResource(nullptr); }
    PSECURITY_DESCRIPTOR raw = nullptr;
    if (!ConvertStringSecurityDescriptorToSecurityDescriptorW(L"D:P(A;;FA;;;SY)(A;;FA;;;BA)", SDDL_REVISION_1, &raw, nullptr)) { return KernelResource(nullptr); }
    LocalMemory descriptor(raw);
    SECURITY_ATTRIBUTES access{sizeof access, raw, FALSE};
    const std::wstring name(path);
    KernelResource file(CreateFileW(name.c_str(), FILE_APPEND_DATA | READ_CONTROL, FILE_SHARE_READ,
        &access, OPEN_ALWAYS, FILE_ATTRIBUTE_NORMAL | FILE_FLAG_OPEN_REPARSE_POINT, nullptr));
    if (!file || !same_destination(file.get(), name) || !private_file(file.get())) { return KernelResource(nullptr); }
    return file;
}

} // namespace purplex_ldap
