using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Service.Tests.Support;
using static Purplex.Agent.Core.Tests.Support.GroupSidSamples;

namespace Purplex.Agent.Service.Tests.Runtime;

/// <summary>다시 조회가 실제 호스트에서 무엇을 읽고 무엇을 건드리지 않는지(AGT-002 BR-5·BR-6).</summary>
public sealed class GroupSidRefreshWiringTests
{
    private const string DomainAdmins = "S-1-5-21-1-2-3-512";
    private const string RpcRules =
        """{"apiVersion":"purplex/v1","kind":"RpcRuleSet","rules":[{"name":"관리자만","action":"block","match":{"uuid":"338cd001-2244-31f1-aaaa-900038001003","sid":"DA"}}]}""";

    // Scenario: AGT-002/S-06 디스크의 적용되지 않은 파일이 아니라 지금 문서의 원본으로 만든다
    [Theory]
    [Trait("Scenario", "AGT-002/S-06")]
    [InlineData("검증에 실패하는 내용")]
    [InlineData("아직 적용하지 않은 다른 규칙")]
    public async Task Refresh_FileChangedButNotApplied_ResendsCurrentRulesWithOnlySidReplaced(string content)
    {
        var resolver = new ScriptedSidResolver();
        resolver.Found(Helpdesk, OldSid);
        using var rig = await GroupSidHost.StartAsync(resolver);
        var current = TextOf(rig.Ldap.Writes[0].Bytes);
        // 파일 감시 알림은 보내지 않는다. 디스크에만 있는 내용이다.
        StartPathRig.WriteFile(rig.LdapPath, content == "검증에 실패하는 내용" ? "{ 깨진 문서" : GroupRules("v9", Helpdesk));
        resolver.Found(Helpdesk, NewSid);

        rig.PassRefreshInterval();

        rig.WaitForWrites(2);
        Assert.Equal(current.Replace(OldSid, NewSid, StringComparison.Ordinal), TextOf(rig.Ldap.Writes[1].Bytes));
    }

    // Scenario: AGT-002/S-19 RPC 규칙은 다시 조회하지 않는다
    [Fact]
    [Trait("Scenario", "AGT-002/S-19")]
    public async Task Refresh_RpcRulesWithAlias_NeitherLooksUpNorWritesRpc()
    {
        var resolver = new ScriptedSidResolver();
        resolver.Found(Helpdesk, OldSid);
        resolver.Found("DA", DomainAdmins);
        using var rig = await GroupSidHost.StartAsync(resolver, new PortalRulesOptions { Mode = "Both", RpcFile = RpcRules });
        Assert.True(PortalRig.WaitUntil(() => rig.RpcMemory.Documents.Count == 1), "RPC 문서가 적용되지 않았습니다");
        var aliasLookups = resolver.CountOf("DA");
        var groupLookups = resolver.CountOf(Helpdesk);
        var rpcWrites = rig.RpcMemory.Calls;
        Assert.True(aliasLookups > 0);

        rig.PassRefreshInterval();

        // LDAP 쪽 다시 조회가 일어난 것을 확인해야 "RPC는 하지 않았다"가 뜻을 가진다.
        Assert.True(PortalRig.WaitUntil(() => resolver.CountOf(Helpdesk) > groupLookups), "다시 조회가 일어나지 않았습니다");
        Thread.Sleep(300);
        Assert.Equal(aliasLookups, resolver.CountOf("DA"));
        Assert.Equal(rpcWrites, rig.RpcMemory.Calls);
    }
}
