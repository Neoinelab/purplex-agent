using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Tests.Portal;
using Purplex.Agent.Core.Tests.Portal.Rules;
using Purplex.Agent.Infrastructure.Rules;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 에이전트는 배포를 종류별 차례로 하나씩 처리한다(PORTAL-002 BR-22~BR-29).</summary>
public sealed class PortalRuleQueueFeature
{
    private const string Push = "ldap_config_push";
    private const string M1 = "Configuration updated successfully";

    private static int Deployed(PortalRulesRig rig) => rig.Published.Count(p => p.Origin == ApplyOrigin.PortalDeploy);

    private static async Task<PortalRulesRig> BlockedStartAsync()
    {
        var rig = new PortalRulesRig(new PortalRulesOptions { Mode = "Ldap", LdapFile = PortalRuleSamples.L0, DllConnected = false });
        rig.Portal.Host.Offsets.Block = new ManualResetEventSlim(false);
        await rig.StartWithoutWaitingAsync();
        rig.WaitForPortal();
        return rig;
    }

    private static async Task<PortalRulesRig> ConnectedStartAsync(DllReply reply)
    {
        var rig = new PortalRulesRig(new PortalRulesOptions { LdapFile = PortalRuleSamples.L0 });
        await rig.StartAsync();
        rig.Dll.Reply = reply;
        return rig;
    }

    // Scenario: PORTAL-002/S-29 시작 때 적용이 끝나지 않았으면 배포는 그 뒤에 처리된다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-29")]
    public async Task Push_StartupApplyNotDone_RunsAfterStartupDocument()
    {
        // Given
        using var rig = await BlockedStartAsync();
        rig.Dll.Connect();
        rig.Dll.Reply = DllReply.Updated;
        rig.PushLdap(PortalRuleSamples.L1);
        // When
        rig.Advance(20);
        Assert.Empty(rig.Ldap.Writes);
        rig.Portal.Host.Offsets.Block!.Set();
        // Then
        Assert.True(rig.WaitForResponses(Push, 1));
        Assert.Equal([ApplyOrigin.Startup, ApplyOrigin.PortalDeploy], rig.Published.Select(p => p.Origin).ToArray());
        Assert.Equal(M1, rig.MessageOf(Push));
        Assert.True(rig.SuccessOf(Push));
    }

    // Scenario: PORTAL-002/S-30 60초 안에 차례가 오지 않으면 처리하지 않고 M7로 답한다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-30")]
    public async Task Push_NoTurnWithin60Seconds_AnswersM7WithoutSaving()
    {
        // Given
        using var rig = await BlockedStartAsync();
        rig.PushLdap(PortalRuleSamples.L1);
        var size = System.Text.Encoding.UTF8.GetByteCount(PortalRuleSamples.L1);
        Assert.True(PortalRig.WaitUntil(() => rig.Portal.Log.CountOf("INF", $"포털 규칙 배포를 받았습니다: LDAP ({size}바이트)") == 1));
        Assert.True(PortalRig.WaitUntil(() => rig.Portal.Clock.HasTimerDueIn(TimeSpan.FromSeconds(60))), "60초 제한 타이머가 등록되지 않았습니다");
        // When
        rig.Advance(59.9);
        Assert.Empty(rig.Sent(Push));
        rig.Advance(0.1);
        // Then
        Assert.True(rig.WaitForResponses(Push, 1));
        Assert.Equal("LDAP 규칙 처리 차례를 60초 안에 얻지 못해 배포하지 않았습니다", rig.MessageOf(Push));
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L0), rig.LdapBytes());
    }

    // Scenario: PORTAL-002/S-31 같은 종류의 배포 둘은 받은 순서대로 하나씩 끝까지 처리된다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-31")]
    public async Task Push_TwoSameKind_RunOneAfterAnotherInOrder()
    {
        // Given
        using var rig = await ConnectedStartAsync(DllReply.Updated);
        rig.Dll.Delay = TimeSpan.FromSeconds(2);
        // When
        rig.PushLdap(PortalRuleSamples.Distinct("A"));
        rig.PushLdap(PortalRuleSamples.Distinct("B"));
        // Then
        Assert.True(PortalRig.WaitUntil(() => Deployed(rig) == 1));
        Thread.Sleep(100);
        rig.Advance(1.9);
        Assert.Equal(1, Deployed(rig));
        Assert.Empty(rig.Sent(Push));
        rig.Advance(0.1);
        Assert.True(rig.WaitForResponses(Push, 1));
        Assert.True(PortalRig.WaitUntil(() => Deployed(rig) == 2));
        Thread.Sleep(100);
        rig.Advance(2);
        Assert.True(rig.WaitForResponses(Push, 2));
        Assert.All(rig.Sent(Push), text => Assert.Equal(M1, PortalProbe.Payload(text).GetProperty("header").GetProperty("message").GetString()));
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.Distinct("B")), rig.LdapBytes());
    }

    // Scenario: PORTAL-002/S-32 LDAP 배포가 DLL 보고를 기다리는 동안 health와 조회에 바로 답한다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-32")]
    public async Task Request_WhilePushWaitsForDll_AnswersHealthAndPullAtOnce()
    {
        // Given
        using var rig = await ConnectedStartAsync(DllReply.Silent);
        rig.PushLdap(PortalRuleSamples.L1);
        Assert.True(PortalRig.WaitUntil(() => Deployed(rig) == 1));
        // When
        rig.Send("""{"messageType":"health"}""");
        rig.Send(PortalSamples.Fixture("ldap-config-pull.portal.json"));
        // Then
        Assert.True(rig.WaitForResponses("health", 1));
        Assert.True(rig.WaitForResponses("ldap_config_pull", 1));
        var pull = PortalProbe.Payload(rig.Sent("ldap_config_pull")[0]);
        Assert.Equal(PortalRuleSamples.L1, pull.GetProperty("document").GetString());
        Assert.False(pull.GetProperty("dllUpdated").GetBoolean());
        Assert.Empty(rig.Sent(Push));
    }

    // Scenario: PORTAL-002/S-33 다른 종류의 배포는 서로 기다리지 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-33")]
    public async Task Push_OtherKindWhileLdapWaits_AnswersRpcAtOnce()
    {
        // Given
        using var rig = await ConnectedStartAsync(DllReply.Silent);
        rig.PushLdap(PortalRuleSamples.L1);
        Assert.True(PortalRig.WaitUntil(() => Deployed(rig) == 1));
        // When
        rig.Send(PortalSamples.Fixture("rpc-config-push.portal.json"));
        // Then
        Assert.True(rig.WaitForResponses("rpc_config_push", 1));
        Assert.Equal("RPC rules updated successfully", rig.MessageOf("rpc_config_push"));
        Assert.Empty(rig.Sent(Push));
    }

    // Scenario: PORTAL-002/S-34 배포 처리 중에 온 파일 변경은 배포가 끝난 뒤 처리된다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-34")]
    public async Task Watch_ChangeDuringPush_RunsAfterPushFinishes()
    {
        // Given
        using var rig = await ConnectedStartAsync(DllReply.Silent);
        rig.PushLdap(PortalRuleSamples.L1);
        Assert.True(PortalRig.WaitUntil(() => Deployed(rig) == 1));
        File.WriteAllText(rig.LdapPath, PortalRuleSamples.L2);
        rig.Portal.Host.LdapWatch.Notify();
        rig.Advance(0.5);
        Assert.DoesNotContain(rig.Published, p => p.Origin == ApplyOrigin.OperatorEdit);
        // When
        rig.Dll.ConfirmPending();
        // Then
        Assert.True(rig.WaitForResponses(Push, 1));
        Assert.Equal(M1, rig.MessageOf(Push));
        rig.Advance(0.3);
        Assert.True(PortalRig.WaitUntil(() => rig.Published.Any(p => p.Origin == ApplyOrigin.OperatorEdit)));
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L2), rig.LdapBytes());
    }

    // Scenario: PORTAL-002/S-35 처리 중에 포털 연결이 끊기면 처리를 끝내고 응답은 다시 보내지 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-35")]
    public async Task Push_PortalDisconnectsWhileWaiting_FinishesWithoutResendingAnswer()
    {
        // Given
        using var rig = await ConnectedStartAsync(DllReply.Silent);
        rig.PushLdap(PortalRuleSamples.L1);
        Assert.True(PortalRig.WaitUntil(() => Deployed(rig) == 1));
        var first = rig.Portal.Portal.Latest!;
        first.InjectClose(1001);
        Assert.True(PortalRig.WaitUntil(() => first.IsDisposed));
        // When
        rig.Dll.ConfirmPending();
        rig.Advance(1);
        // Then
        Assert.True(rig.Portal.WaitForConnection(2));
        var hash = rig.Published.Last(p => p.Origin == ApplyOrigin.PortalDeploy).Document.RulesetHash;
        Assert.True(PortalRig.WaitUntil(() => rig.Get<RuleApplyHistoryStore>().IsAppliedByDll(hash)));
        Assert.Empty(rig.Sent(Push));
        Assert.Equal(1, rig.Portal.Log.CountOf("INF", $"포털 규칙 배포를 마쳤습니다: LDAP: {M1}"));
    }

    // Scenario: PORTAL-002/S-36 서비스가 멈추면 저장 전의 배포는 그만두고 응답하지 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-36")]
    public async Task Stop_PushStillWaitingForTurn_DropsItWithoutAnswer()
    {
        // Given
        using var rig = await BlockedStartAsync();
        rig.PushLdap(PortalRuleSamples.L1);
        var size = System.Text.Encoding.UTF8.GetByteCount(PortalRuleSamples.L1);
        Assert.True(PortalRig.WaitUntil(() => rig.Portal.Log.CountOf("INF", $"포털 규칙 배포를 받았습니다: LDAP ({size}바이트)") == 1));
        // When
        var stop = rig.Portal.BeginStop();
        rig.Portal.Host.Offsets.Block!.Set();
        // Then
        await stop.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L0), rig.LdapBytes());
        Assert.DoesNotContain(rig.Published, p => p.Origin == ApplyOrigin.PortalDeploy);
        Assert.Empty(rig.Sent(Push));
    }
}
