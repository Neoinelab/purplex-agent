using System.Security.AccessControl;
using System.Security.Principal;

namespace Purplex.Agent.Communication.Channels;

/// <summary>
/// 먼저 있던 객체의 DACL이 프로필과 정확히 같은지 비교한다(LDAP-001 BR-16, RPC-001 BR-6). 소유자는 보지 않는다.
/// 상속이 끊겨 있고, 허용 ACE만 있고, 전체 권한 주체와 읽기 주체마다 ACE가 하나씩이며, 읽기 권한 값이 비트까지 같아야 한다.
/// </summary>
public static class ChannelAclComparer
{
    private const int GenericAll = 0x10000000;
    private const int StandardRightsRequired = 0xF0000;

    /// <summary>같으면 null, 다르면 오류 문구.</summary>
    public static string? Compare(RawSecurityDescriptor descriptor, ChannelProfile profile, ChannelObjectKind kind) =>
        Compare(descriptor, profile.Access, new ChannelObjectTarget(NameOf(profile.Names, kind), kind));

    internal static string? Compare(RawSecurityDescriptor descriptor, ChannelAccessPolicy policy, ChannelObjectTarget target) =>
        Matches(descriptor, policy, target.Kind) ? null : ChannelOpenException.AclMismatch(target.Name).Message;

    private static string NameOf(ChannelNames names, ChannelObjectKind kind) => kind switch
    {
        ChannelObjectKind.Memory => names.MemoryName,
        ChannelObjectKind.Signal => names.ChangeSignalName,
        _ => names.PipeName,
    };

    private static bool Matches(RawSecurityDescriptor descriptor, ChannelAccessPolicy policy, ChannelObjectKind kind)
    {
        var dacl = descriptor.DiscretionaryAcl;
        if (dacl is null
            || !descriptor.ControlFlags.HasFlag(ControlFlags.DiscretionaryAclProtected)
            || dacl.Count != policy.FullControl.Count + policy.Readers.Count)
        {
            return false;
        }

        var seen = new HashSet<SecurityIdentifier>();
        foreach (var entry in dacl)
        {
            if (entry is not CommonAce { AceQualifier: AceQualifier.AccessAllowed } ace
                || !seen.Add(ace.SecurityIdentifier)
                || !MaskMatches(ace, policy, kind))
            {
                return false;
            }
        }

        return true;
    }

    private static bool MaskMatches(CommonAce ace, ChannelAccessPolicy policy, ChannelObjectKind kind)
    {
        if (policy.FullControl.Contains(ace.SecurityIdentifier))
        {
            return IsFullControl(ace.AccessMask);
        }

        var reader = policy.Readers.FirstOrDefault(candidate => candidate.Principal == ace.SecurityIdentifier);
        return reader is not null && ace.AccessMask == reader.AccessFor(kind);
    }

    private static bool IsFullControl(int mask) => (mask & GenericAll) != 0 || (mask & StandardRightsRequired) == StandardRightsRequired;
}
