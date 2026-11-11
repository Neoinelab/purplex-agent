using System.Security.AccessControl;
using System.Security.Principal;
using Purplex.Agent.Communication.Channels;

namespace Purplex.Agent.Communication.Tests;

/// <summary>
/// RPC 운영 프로필의 이름·권한과 먼저 있던 객체의 DACL 비교(RPC-001 BR-3~6). 계약(Communication.Channels):
/// <c>ChannelProfiles.RpcProduction</c>, <c>ChannelAccessPolicy.Readers</c>(<c>IReadOnlyList&lt;ChannelReader&gt;</c>, 기본 빈 목록),
/// <c>ChannelReader(SecurityIdentifier Principal, int MemoryAccess, int SignalAccess, int PipeAccess)</c>,
/// <c>ChannelAclComparer.Compare(RawSecurityDescriptor, ChannelProfile, ChannelObjectKind)</c>는 같으면 null, 다르면 오류 문구를 돌려준다.
/// </summary>
public sealed class RpcProfileTests
{
    private static readonly SecurityIdentifier System = new("S-1-5-18");
    private static readonly SecurityIdentifier Administrators = new("S-1-5-32-544");
    private static readonly SecurityIdentifier AllServices = new("S-1-5-80-0");

    // Scenario: RPC-001/S-01 RPC 운영 프로필의 이름이 4.1절과 같다
    [Fact]
    [Trait("Scenario", "RPC-001/S-01")]
    public void RpcProduction_Names_AreExactlyTheDocumentedText()
    {
        var names = ChannelProfiles.RpcProduction.Names;

        Assert.Equal(@"Global\PurplexRpcRules", names.MemoryName);
        Assert.Equal(@"Global\PurplexRpcRulesChanged", names.ChangeSignalName);
        Assert.Equal(@"\\.\pipe\PurplexRpcEvents", names.PipeName);
    }

    // Scenario: RPC-001/S-02 RPC 운영 프로필의 주체와 권한 값이 4.1절과 같다
    [Theory]
    [Trait("Scenario", "RPC-001/S-02")]
    [InlineData(ChannelObjectKind.Memory, 0x00020004)]
    [InlineData(ChannelObjectKind.Signal, 0x00120000)]
    [InlineData(ChannelObjectKind.Pipe, 0x00120082)]
    public void RpcProduction_Access_HasSystemWriterTwoReadersAndTwoOwners(ChannelObjectKind kind, int mask)
    {
        var access = ChannelProfiles.RpcProduction.Access;

        Assert.Equal([System], access.FullControl);
        Assert.Equal([Administrators, AllServices], access.Readers.Select(reader => reader.Principal).Order());
        Assert.All(access.Readers, reader => Assert.Equal(mask, reader.AccessFor(kind)));
        Assert.Equal([System, Administrators], access.AllowedOwners.Order());
    }

    // Scenario: RPC-001/S-03 읽기 주체를 더해도 LDAP 운영 프로필은 바뀌지 않는다
    [Fact]
    [Trait("Scenario", "RPC-001/S-03")]
    public void LdapProduction_AfterReaderSupport_KeepsNamesWritersOwnersAndHasNoReaders()
    {
        var profile = ChannelProfiles.LdapProduction;

        Assert.Equal(@"Global\PurplexLdapRules", profile.Names.MemoryName);
        Assert.Equal(@"Global\PurplexLdapRulesChanged", profile.Names.ChangeSignalName);
        Assert.Equal(@"\\.\pipe\PurplexLdapEvents", profile.Names.PipeName);
        Assert.Equal([System], profile.Access.FullControl);
        Assert.Equal([System, Administrators], profile.Access.AllowedOwners.Order());
        Assert.Empty(profile.Access.Readers);
    }

    // Scenario: RPC-001/S-04 먼저 있던 객체의 DACL은 읽기 권한 값까지 같아야 쓴다
    [Theory]
    [Trait("Scenario", "RPC-001/S-04")]
    [InlineData("same", true)]
    [InlineData("services-write-mask", false)]
    [InlineData("administrators-missing", false)]
    [InlineData("extra-everyone", false)]
    [InlineData("services-full", false)]
    [InlineData("inherited", false)]
    [InlineData("extra-deny", false)]
    public void Compare_PreExistingMemoryDacl_MatchesOnlyWhenExactlyTheProfile(string dacl, bool same)
    {
        var descriptor = new RawSecurityDescriptor(Sddl(dacl));

        var error = ChannelAclComparer.Compare(descriptor, ChannelProfiles.RpcProduction, ChannelObjectKind.Memory);

        Assert.Equal(same ? null : @"객체 권한이 기대와 다릅니다 (Global\PurplexRpcRules)", error);
    }

    private static string Sddl(string dacl)
    {
        const string system = "(A;;GA;;;SY)";
        const string administrators = "(A;;0x20004;;;BA)";
        const string services = "(A;;0x20004;;;S-1-5-80-0)";
        return dacl switch
        {
            "same" => "O:SYD:P" + system + administrators + services,
            "services-write-mask" => "O:SYD:P" + system + administrators + "(A;;0x20006;;;S-1-5-80-0)",
            "administrators-missing" => "O:SYD:P" + system + services,
            "extra-everyone" => "O:SYD:P" + system + administrators + services + "(A;;0x20004;;;WD)",
            "services-full" => "O:SYD:P" + system + administrators + "(A;;GA;;;S-1-5-80-0)",
            "inherited" => "O:SYD:" + system + administrators + services,
            _ => "O:SYD:P" + system + administrators + services + "(D;;0x2;;;S-1-5-80-0)",
        };
    }
}
