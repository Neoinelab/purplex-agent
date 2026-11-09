using System.Security.AccessControl;
using System.Security.Principal;

namespace Purplex.Agent.Infrastructure.Markers;

/// <summary>표시 파일의 권한 규칙(BR-41, BR-45). 상속을 끊은 DACL에 허용 계정(<see cref="MarkerAccess"/>)만 전체 권한을 주고 소유자는 쓴 계정이다. 소유자 허용은 늘 SYSTEM·Administrators다.</summary>
internal static class MarkerFileSecurity
{
    private static readonly SecurityIdentifier System = new(WellKnownSidType.LocalSystemSid, null);
    private static readonly SecurityIdentifier Administrators = new(WellKnownSidType.BuiltinAdministratorsSid, null);

    public static FileSecurity CreateForNewFile(MarkerAccess access)
    {
        var security = new FileSecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        foreach (var account in access.Accounts)
        {
            security.AddAccessRule(new FileSystemAccessRule(account, FileSystemRights.FullControl, AccessControlType.Allow));
        }
        var owner = WindowsIdentity.GetCurrent().User;
        if (owner is not null)
        {
            security.SetOwner(owner);
        }

        return security;
    }

    /// <summary>소유자가 SYSTEM 또는 Administrators일 때만 참이다. 소유자를 알 수 없으면 거짓이다.</summary>
    public static bool IsOwnerAllowed(FileSecurity security)
    {
        var owner = security.GetOwner(typeof(SecurityIdentifier)) as SecurityIdentifier;
        return owner is not null && (owner.Equals(System) || owner.Equals(Administrators));
    }
}
