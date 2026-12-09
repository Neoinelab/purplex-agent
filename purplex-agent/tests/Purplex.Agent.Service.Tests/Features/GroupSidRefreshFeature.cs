using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Service.Tests.Support;
using static Purplex.Agent.Core.Tests.Support.GroupSidSamples;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 그룹을 다시 만들면 서비스를 다시 시작하지 않아도 반영된다(AGT-002 3.2·3.3절).</summary>
public sealed class GroupSidRefreshFeature
{
    private const string Push = "ldap_config_push";

    private static ScriptedSidResolver Answering(string sid)
    {
        var resolver = new ScriptedSidResolver();
        resolver.Found(Helpdesk, sid);
        return resolver;
    }

    private static void WaitForApply(PortalRulesRig rig) =>
        Assert.True(PortalRig.WaitUntil(() => rig.Get<ApplyTracker>().Pending is null), "적용 확인이 끝나지 않았습니다");

    // Scenario: AGT-002/S-04 SID가 바뀌면 새 문서를 보낸다
    [Fact]
    [Trait("Scenario", "AGT-002/S-04")]
    public async Task Interval_SidChanged_SendsNewDocumentWithoutTouchingFilesOrDeployTime()
    {
        // Given
        var resolver = Answering(OldSid);
        using var rig = await GroupSidHost.StartAsync(resolver);
        rig.Dll.Reply = DllReply.Updated;
        rig.PushLdap(GroupRules("v2", Helpdesk));
        Assert.True(rig.WaitForResponses(Push, 1));
        Assert.True(rig.SuccessOf(Push));
        WaitForApply(rig);
        var before = rig.Ldap.Writes;
        var file = rig.LdapBytes();
        var backup = File.ReadAllBytes(rig.LdapPath + ".bak");
        var ledger = rig.Get<PublishedRuleLedger>();
        var deployedAt = ledger.Read(EventOrigin.Ldap)!.WrittenAt;
        resolver.Found(Helpdesk, NewSid);
        // When
        rig.PassRefreshInterval();
        // Then
        rig.WaitForWrites(before.Count + 1);
        WaitForApply(rig);
        var sent = rig.Ldap.Writes[^1];
        Assert.Equal(before[^1].Sequence + 1, sent.Sequence);
        Assert.Equal([NewSid], GroupsOf(sent.Bytes));
        Assert.Equal(file, rig.LdapBytes());
        Assert.Equal(backup, File.ReadAllBytes(rig.LdapPath + ".bak"));
        Assert.Equal(deployedAt, ledger.Read(EventOrigin.Ldap)!.WrittenAt);
        Assert.Equal(1, rig.Portal.Log.CountOf("INF", ChangedLog(Helpdesk, OldSid, NewSid)));
    }

    // Scenario: AGT-002/S-07 다시 보낸 문서를 DLL이 거부하면 공유 메모리만 되돌린다
    [Fact]
    [Trait("Scenario", "AGT-002/S-07")]
    public async Task Rejection_OfResentDocument_RestoresMemoryOnly()
    {
        // Given
        var resolver = Answering(OldSid);
        using var rig = await GroupSidHost.StartAsync(resolver);
        var applied = rig.Ldap.Writes[0].Bytes;
        var file = rig.LdapBytes();
        resolver.Found(Helpdesk, NewSid);
        rig.PassRefreshInterval();
        rig.WaitForWrites(2);
        Assert.True(PortalRig.WaitUntil(() => rig.Get<ApplyTracker>().Pending?.Sequence == 2));
        // When
        rig.Dll.RejectPending("bad");
        // Then
        rig.WaitForWrites(3);
        Assert.Equal(applied, rig.Ldap.Writes[2].Bytes);
        Assert.Equal(file, rig.LdapBytes());
        Assert.False(File.Exists(rig.LdapPath + ".bak"));
        Assert.Contains(rig.Portal.Reasons, reason => reason.StartsWith("LDAP rules not applied by hook:", StringComparison.Ordinal));
    }

    // Scenario: AGT-002/S-13 늦게 성공하면 새 문서를 보낸다
    [Fact]
    [Trait("Scenario", "AGT-002/S-13")]
    public async Task Retry_SucceedsAfterThirtySeconds_SendsDocumentWithSid()
    {
        // Given
        var resolver = new ScriptedSidResolver();
        resolver.Unavailable(Helpdesk);
        using var rig = await GroupSidHost.StartAsync(resolver);
        Assert.Equal([Helpdesk], GroupsOf(rig.Ldap.Writes[0].Bytes));
        resolver.Found(Helpdesk, OldSid);
        // When
        rig.Advance(31);
        // Then
        rig.WaitForWrites(2);
        Assert.Equal(2UL, rig.Ldap.Writes[1].Sequence);
        Assert.Equal([OldSid], GroupsOf(rig.Ldap.Writes[1].Bytes));
        Assert.Equal(1, rig.Portal.Log.CountOf("INF", ChangedLog(Helpdesk, "없음", OldSid)));
    }

    // Scenario: AGT-002/S-10 조회하는 동안 새 규칙이 배포되면 옛 문서로 덮지 않는다
    [Theory]
    [Trait("Scenario", "AGT-002/S-10")]
    [InlineData("포털 배포")]
    [InlineData("파일 변경")]
    public async Task SlowLookup_NewRulesArrive_AreAppliedAndNotOverwritten(string how)
    {
        // Given
        var resolver = Answering(OldSid);
        using var rig = await GroupSidHost.StartAsync(resolver);
        var hold = resolver.HoldNext(ScriptedSidResolver.Resolved(NewSid));
        rig.PassRefreshInterval();
        await hold.Entered.WaitAsync(TimeSpan.FromSeconds(10));
        resolver.Unavailable(Helpdesk);
        rig.Dll.Reply = DllReply.Updated;
        // When
        if (how == "포털 배포")
        {
            rig.PushLdap(GroupRules("v2", Helpdesk));
        }
        else
        {
            StartPathRig.WriteFile(rig.LdapPath, GroupRules("v2", Helpdesk));
            rig.Get<RuleChangeProcessor>().NotifyChanged();
            rig.Advance(1);
        }

        rig.WaitForWrites(2);
        WaitForApply(rig);
        hold.Release();
        // Then
        Thread.Sleep(300);
        Assert.Equal(2, rig.Ldap.Writes.Count);
        Assert.Equal("v2", RuleNameOf(rig.Ldap.Writes[1].Bytes));
        Assert.Equal([OldSid], GroupsOf(rig.Ldap.Writes[1].Bytes));
    }
}
