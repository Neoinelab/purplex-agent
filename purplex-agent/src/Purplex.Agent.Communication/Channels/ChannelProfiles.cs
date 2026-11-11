using System.Security.Principal;

namespace Purplex.Agent.Communication.Channels;

public static class ChannelProfiles
{
    private const int MemoryReadAccess = 0x00020004;
    private const int SignalReadAccess = 0x00120000;

    // 파이프 인스턴스 만들기(0x4)는 일부러 뺐다. 읽기 주체가 가짜 서버를 세우지 못하게 하려는 것이다(RPC-001 BR-5).
    private const int PipeReadAccess = 0x00120082;

    private static readonly SecurityIdentifier System = new(WellKnownSidType.LocalSystemSid, null);
    private static readonly SecurityIdentifier Administrators = new(WellKnownSidType.BuiltinAdministratorsSid, null);
    private static readonly SecurityIdentifier AllServices = new("S-1-5-80-0");

    /// <summary>LDAP 운영 프로필(BR-15). SYSTEM만 쓰고 소유자는 SYSTEM 또는 Administrators다.</summary>
    public static ChannelProfile LdapProduction { get; } = new(
        new ChannelNames(@"Global\PurplexLdapRules", @"Global\PurplexLdapRulesChanged", @"\\.\pipe\PurplexLdapEvents"),
        new ChannelAccessPolicy([System], [System, Administrators]));

    /// <summary>RPC 운영 프로필(RPC-001 4.1절). SYSTEM만 쓰고 Administrators와 모든 서비스는 좁은 읽기 권한만 갖는다.</summary>
    public static ChannelProfile RpcProduction { get; } = new(
        new ChannelNames(@"Global\PurplexRpcRules", @"Global\PurplexRpcRulesChanged", @"\\.\pipe\PurplexRpcEvents"),
        new ChannelAccessPolicy([System], [System, Administrators])
        {
            Readers =
            [
                new ChannelReader(Administrators, MemoryReadAccess, SignalReadAccess, PipeReadAccess),
                new ChannelReader(AllServices, MemoryReadAccess, SignalReadAccess, PipeReadAccess),
            ],
        });
}
