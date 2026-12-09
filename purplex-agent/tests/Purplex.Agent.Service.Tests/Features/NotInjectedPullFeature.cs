using System.Text.Json;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Tests.Portal;
using Purplex.Agent.Core.Tests.Portal.Rules;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 포털은 조회 응답에서 적용되지 않은 대상과 이유를 본다(PORTAL-004 BR-23~BR-31).</summary>
public sealed class NotInjectedPullFeature
{
    private const string Pull = "ldap_config_pull";
    private const string HistoryFileName = "rule-apply-history.json";

    private static string PullRequest() => PortalSamples.Fixture("ldap-config-pull.portal.json");

    private static async Task<PortalRulesRig> StartedAsync(PortalRulesOptions options)
    {
        var rig = new PortalRulesRig(options);
        await rig.StartAsync();
        return rig;
    }

    // L0이 적용 이력 맨 앞인 상태에서 L1을 배포해 거부당하고, 되돌린 L0을 DLL이 확인한 호스트를 만든다.
    private static async Task<PortalRulesRig> RolledBackAfterRejectionAsync()
    {
        var rig = await StartedAsync(new PortalRulesOptions { LdapFile = PortalRuleSamples.L0 });
        rig.Dll.Reply = DllReply.Rejected;
        rig.Dll.RejectReason = "rule parse failed";
        rig.PushLdap(PortalRuleSamples.L1);
        Assert.True(rig.WaitForResponses("ldap_config_push", 1));
        Assert.StartsWith("LDAP DLL이 규칙을 거부했습니다: rule parse failed", rig.MessageOf("ldap_config_push"), StringComparison.Ordinal);
        Assert.True(PortalRig.WaitUntil(() => rig.Get<ApplyTracker>().Pending?.Origin == ApplyOrigin.Rollback));
        rig.Dll.ConfirmPending();
        rig.Dll.Reply = DllReply.Silent;
        return rig;
    }

    private static JsonElement PullPayload(PortalRulesRig rig, string kind = Pull)
    {
        var before = rig.Sent(kind).Count;
        rig.Send(kind == Pull ? PullRequest() : PortalRuleSamples.Pull("rpc"));
        Assert.True(rig.WaitForResponses(kind, before + 1));
        return PortalProbe.Payload(rig.Sent(kind)[before]);
    }

    private static void AssertRejectedItem(JsonElement payload)
    {
        Assert.False(payload.GetProperty("dllUpdated").GetBoolean());
        var item = Assert.Single(payload.GetProperty("notInjectedReason").EnumerateArray());
        Assert.Equal("rejected", item.GetProperty("reason").GetString());
        Assert.Equal("lsass.exe", item.GetProperty("processName").GetString());
        Assert.Equal(1234, item.GetProperty("processId").GetInt32());
        var detail = item.GetProperty("detail").GetString()!;
        Assert.StartsWith("LDAP DLL이 규칙을 거부했습니다 (일련번호", detail, StringComparison.Ordinal);
        Assert.EndsWith(": rule parse failed", detail, StringComparison.Ordinal);
    }

    // Scenario: PORTAL-004/S-21 LDAP 배포가 거부되어 되돌린 뒤의 조회는 거짓과 rejected 항목을 답한다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-21")]
    public async Task Pull_AfterRejectedDeployRolledBack_IsNotUpdatedWithRejectedItem()
    {
        // Given
        using var rig = await RolledBackAfterRejectionAsync();
        // When
        var payload = PullPayload(rig);
        // Then
        Assert.Equal(PortalRuleSamples.L0, payload.GetProperty("document").GetString());
        AssertRejectedItem(payload);
    }

    // Scenario: PORTAL-004/S-25 거부로 되돌린 기록은 다시 시작한 뒤의 조회에도 보인다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-25")]
    public async Task Pull_AfterRestart_StillShowsRejectedRecordWithoutStatusReasons()
    {
        // Given
        byte[] history;
        using (var first = await RolledBackAfterRejectionAsync())
        {
            history = File.ReadAllBytes(Path.Combine(first.Portal.Host.ProgramData, HistoryFileName));
        }

        using var rig = new PortalRulesRig(new PortalRulesOptions { LdapFile = PortalRuleSamples.L0 });
        Directory.CreateDirectory(rig.Portal.Host.ProgramData);
        File.WriteAllBytes(Path.Combine(rig.Portal.Host.ProgramData, HistoryFileName), history);
        await rig.StartAsync();
        // When
        var payload = PullPayload(rig);
        // Then
        AssertRejectedItem(payload);
        var reasons = rig.Get<StatusReasons>();
        Assert.Null(reasons.Get(StatusReasonSlot.RulesNotApplied));
        Assert.Null(reasons.Get(StatusReasonSlot.RulesApplyWarning));
    }

    // Scenario: PORTAL-004/S-26 기록은 포털 배포와 운영자 편집의 확인으로만 지워진다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-26")]
    public async Task Pull_AfterNextDeployConfirmed_IsUpdatedWithNoItems()
    {
        // Given
        using var rig = await RolledBackAfterRejectionAsync();
        rig.Dll.Reply = DllReply.Updated;
        rig.PushLdap(PortalRuleSamples.L2);
        Assert.True(rig.WaitForResponses("ldap_config_push", 2));
        // When
        var payload = PullPayload(rig);
        // Then
        Assert.True(payload.GetProperty("dllUpdated").GetBoolean());
        Assert.Equal("[]", payload.GetProperty("notInjectedReason").GetRawText());
        Assert.DoesNotContain("notApplied", File.ReadAllText(Path.Combine(rig.Portal.Host.ProgramData, HistoryFileName)), StringComparison.Ordinal);
    }

    // Scenario: PORTAL-004/S-22 LDAP 상황마다 이유와 시도 수와 글자가 정해진다
    [Theory]
    [Trait("Scenario", "PORTAL-004/S-22")]
    [InlineData(0, "waiting", "LSASS에 DLL을 주입하는 중입니다")]
    [InlineData(31, "time_over", "protection_added 시간 초과 (30초)")]
    public async Task Pull_NoProtectionReport_ShowsInjectionSituationFromTheStartPath(int elapsed, string reason, string detail)
    {
        // Given
        using var rig = await StartedAsync(new PortalRulesOptions { LdapFile = PortalRuleSamples.L0, ReportProtection = false });
        Assert.True(StartPathRig.WaitUntil(() => rig.Portal.Order.CountOf("주입 시도") > 0));
        rig.Portal.Settle();
        rig.Advance(elapsed);
        rig.Portal.Settle();
        // When
        var payload = PullPayload(rig);
        // Then
        Assert.False(payload.GetProperty("dllUpdated").GetBoolean());
        var item = Assert.Single(payload.GetProperty("notInjectedReason").EnumerateArray());
        Assert.Equal(
            (reason, 1, detail, 1234),
            (item.GetProperty("reason").GetString()!, item.GetProperty("attempts").GetInt32(),
                item.GetProperty("detail").GetString()!, item.GetProperty("processId").GetInt32()));
    }

    // Scenario: PORTAL-004/S-22 LDAP 상황마다 이유와 시도 수와 글자가 정해진다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-22")]
    public async Task Pull_AccountIsNotSystem_ShowsSkippedItem()
    {
        // Given
        using var rig = await StartedAsync(new PortalRulesOptions { LdapFile = PortalRuleSamples.L0, Account = "operator" });
        // When
        var payload = PullPayload(rig);
        // Then
        Assert.False(payload.GetProperty("dllUpdated").GetBoolean());
        var item = Assert.Single(payload.GetProperty("notInjectedReason").EnumerateArray());
        Assert.Equal(
            ("skipped", 0, "실행 계정이 SYSTEM이 아닙니다"),
            (item.GetProperty("reason").GetString()!, item.GetProperty("attempts").GetInt32(), item.GetProperty("detail").GetString()!));
        Assert.Equal(JsonValueKind.Null, item.GetProperty("processId").ValueKind);
    }
}
