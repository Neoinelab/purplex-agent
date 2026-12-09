using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Portal;
using Purplex.Agent.Service.Tests.Support;
using static Purplex.Agent.Core.Tests.Support.GroupSidSamples;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 다시 조회가 다른 상태를 어지럽히지 않는다(AGT-002 BR-9·BR-21).</summary>
public sealed class GroupSidStateFeature
{
    private const string Push = "ldap_config_push";
    private const string Pull = "ldap_config_pull";
    private const string Typo = @"CORP\Helpdsk";

    private static ScriptedSidResolver Down()
    {
        var resolver = new ScriptedSidResolver();
        resolver.Unavailable(Helpdesk);
        return resolver;
    }

    /// <summary>포털이 LDAP 규칙을 조회하고 응답의 payload를 받는다.</summary>
    private static System.Text.Json.JsonElement PullRules(PortalRulesRig rig)
    {
        var answered = rig.Sent(Pull).Count;
        rig.Send(PortalSamples.Fixture("ldap-config-pull.portal.json"));
        Assert.True(rig.WaitForResponses(Pull, answered + 1));
        return PortalProbe.Payload(rig.Sent(Pull)[answered]);
    }

    private static bool HasGroupWarning(PortalRulesRig rig) =>
        rig.Portal.Reasons.Any(reason => reason.StartsWith(Warning(string.Empty), StringComparison.Ordinal));

    private static void WaitForApply(PortalRulesRig rig) =>
        Assert.True(PortalRig.WaitUntil(() => rig.Get<ApplyTracker>().Pending is null), "적용 확인이 끝나지 않았습니다");

    private static void AdvanceUntilLookedUp(PortalRulesRig rig, ScriptedSidResolver resolver, int seconds)
    {
        var lookups = resolver.CountOf(Helpdesk);
        rig.Advance(seconds);
        Assert.True(PortalRig.WaitUntil(() => resolver.CountOf(Helpdesk) > lookups), "재시도가 없습니다");
        Thread.Sleep(200);
    }

    // Scenario: AGT-002/S-24 검증과 포털 조회의 정규화는 실패 횟수를 늘리지 않는다
    [Fact]
    [Trait("Scenario", "AGT-002/S-24")]
    public async Task Pull_FiveTimesWhileLookupFails_AddsNoFailureCount()
    {
        // Given
        var resolver = Down();
        using var rig = await GroupSidHost.StartAsync(resolver);
        // When
        for (var number = 0; number < 5; number++)
        {
            PullRules(rig);
        }

        // Then
        Assert.False(HasGroupWarning(rig));
        Assert.Equal(1, rig.Portal.Log.CountOf("WRN", FailedLog(Helpdesk, "일시 실패")));
        // 시작 때의 한 번만 세었으므로 30초 재시도는 두 번째이고, 그 60초 뒤가 세 번째다.
        AdvanceUntilLookedUp(rig, resolver, 31);
        Assert.False(HasGroupWarning(rig));
        AdvanceUntilLookedUp(rig, resolver, 60);
        Assert.True(HasGroupWarning(rig));
    }

    // Scenario: AGT-002/S-24 검증과 포털 조회의 정규화는 실패 횟수를 늘리지 않는다
    [Fact]
    [Trait("Scenario", "AGT-002/S-24")]
    public async Task Pull_FileWithUnknownNameNotYetApplied_AddsNoWarningAndNoLog()
    {
        // Given
        var resolver = new ScriptedSidResolver();
        resolver.Found(Helpdesk, OldSid);
        using var rig = await GroupSidHost.StartAsync(resolver);
        StartPathRig.WriteFile(rig.LdapPath, GroupRules("v9", Typo));
        // When
        PullRules(rig);
        // Then
        Assert.False(HasGroupWarning(rig));
        Assert.Equal(0, rig.Portal.Log.CountOf("WRN", FailedLog(Typo, "이름 없음")));
    }

    // Scenario: AGT-002/S-24 검증과 포털 조회의 정규화는 실패 횟수를 늘리지 않는다
    [Fact]
    [Trait("Scenario", "AGT-002/S-24")]
    public async Task Pull_NameResolvableAgain_LeavesWarningAsItIs()
    {
        // Given
        var resolver = new ScriptedSidResolver();
        resolver.NotFound(Helpdesk);
        using var rig = await GroupSidHost.StartAsync(resolver);
        Assert.True(HasGroupWarning(rig));
        resolver.Found(Helpdesk, OldSid);
        // When
        PullRules(rig);
        // Then
        Assert.True(HasGroupWarning(rig));
        Assert.Equal(0, rig.Portal.Log.CountOf("INF", RecoveredLog(Helpdesk)));
    }

    // Scenario: AGT-002/S-24 검증과 포털 조회의 정규화는 실패 횟수를 늘리지 않는다
    [Fact]
    [Trait("Scenario", "AGT-002/S-24")]
    public async Task Push_ValidatesAndDelivers_CountsEachNameOnce()
    {
        // Given
        var resolver = Down();
        using var rig = await GroupSidHost.StartAsync(resolver);
        rig.Dll.Reply = DllReply.Updated;
        // When
        rig.PushLdap(GroupRules("v2", Helpdesk));
        // Then
        Assert.True(rig.WaitForResponses(Push, 1));
        Assert.True(rig.SuccessOf(Push));
        WaitForApply(rig);
        Assert.False(HasGroupWarning(rig));
        // 배포가 정확히 한 번(두 번째) 세었으므로 60초 뒤의 재시도가 세 번째다.
        AdvanceUntilLookedUp(rig, resolver, 61);
        Assert.True(HasGroupWarning(rig));
    }

    // Scenario: AGT-002/S-25 다시 보내기가 확인돼도 거부된 배포의 알림은 남는다
    [Fact]
    [Trait("Scenario", "AGT-002/S-25")]
    public async Task Confirm_ResentDocumentAfterRejectedDeploy_KeepsReasonAndRecord()
    {
        // Given
        var resolver = new ScriptedSidResolver();
        resolver.Found(Helpdesk, OldSid);
        using var rig = await GroupSidHost.StartAsync(resolver);
        rig.Dll.Reply = DllReply.Rejected;
        rig.PushLdap(GroupRules("v2", Helpdesk));
        Assert.True(rig.WaitForResponses(Push, 1));
        Assert.False(rig.SuccessOf(Push));
        rig.Dll.Reply = DllReply.Silent;
        rig.WaitForWrites(3);
        Assert.True(PortalRig.WaitUntil(() => rig.Get<ApplyTracker>().Pending?.Sequence == 3));
        rig.Dll.ConfirmPending();
        WaitForApply(rig);
        var reason = Assert.Single(rig.Portal.Reasons, text => text.StartsWith("LDAP rules not applied by hook:", StringComparison.Ordinal));
        var record = PullRules(rig).GetProperty("notInjectedReason").GetRawText();
        Assert.Contains("rejected", record, StringComparison.Ordinal);
        resolver.Found(Helpdesk, NewSid);
        rig.PassRefreshInterval();
        rig.WaitForWrites(4);
        Assert.True(PortalRig.WaitUntil(() => rig.Get<ApplyTracker>().Pending?.Sequence == 4));
        // When
        rig.Dll.ConfirmPending();
        // Then
        WaitForApply(rig);
        Assert.Contains(reason, rig.Portal.Reasons);
        Assert.Equal(record, PullRules(rig).GetProperty("notInjectedReason").GetRawText());
    }
}
