using System.Security.Principal;

namespace Purplex.Agent.Communication.Channels;

public static class ChannelProfiles
{
    /// <summary>LDAP 운영 프로필(BR-15). SYSTEM만 쓰고 소유자는 SYSTEM 또는 Administrators다.</summary>
    public static ChannelProfile LdapProduction { get; } = new(
        new ChannelNames(@"Global\PurplexLdapRules", @"Global\PurplexLdapRulesChanged", @"\\.\pipe\PurplexLdapEvents"),
        new ChannelAccessPolicy(
            [new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null)],
            [new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null)]));
}
