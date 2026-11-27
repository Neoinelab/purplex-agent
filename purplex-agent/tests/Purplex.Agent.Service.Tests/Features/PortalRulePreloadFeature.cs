using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Portal.Rules;
using Purplex.Agent.Core.Tests.Portal.Rules;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 에이전트는 시작할 때 포털 REST로 LDAP·RPC 규칙을 미리 받는다(PORTAL-002 BR-35~BR-41).</summary>
public sealed class PortalRulePreloadFeature
{
    private const string Token = "tok-9f3a-SECRET";
    private const string AllowWithoutCondition = """{"apiVersion":"purplex/v1","kind":"LdapRuleSet","rules":[{"name":"전체 허용","action":"allow"}]}""";
    private static readonly IReadOnlyDictionary<string, string> AgentId = new Dictionary<string, string> { ["AgentId"] = "DC01" };

    private static PortalRulesRig NewRig(PortalRulesOptions? options = null) =>
        new((options ?? new PortalRulesOptions()) with { Settings = AgentId, DllConnected = false });

    private static bool HasLog(PortalRulesRig rig, string level, string text) =>
        PortalRig.WaitUntil(() => rig.Portal.Log.CountOf(level, text) > 0);

    // Scenario: PORTAL-002/S-44 첫 시도에 받은 문서가 디스크와 다르면 포털 배포처럼 적용한다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-44")]
    public async Task Preload_FirstAttemptDiffersFromDisk_AppliesLikePortalDeploy()
    {
        // Given
        using var rig = NewRig(new PortalRulesOptions { LdapFile = PortalRuleSamples.L0 });
        rig.Export.LdapFallback = ExportPlan.Json(PortalRuleSamples.L1);
        // When
        await rig.StartForPreloadAsync(DllReply.Updated);
        // Then
        rig.WaitForPortal();
        var url = "https://mgmt-server:443/api/rule/config/export?agent_id=DC01&kind=LdapRuleSet";
        Assert.True(HasLog(rig, "INF", $"포털에서 규칙을 미리 받습니다: LDAP ({url})"));
        Assert.True(HasLog(rig, "INF", "포털에서 미리 받은 규칙을 적용했습니다: LDAP: Configuration updated successfully"));
        var request = Assert.Single(rig.Export.RequestsOf(RuleDeployKind.Ldap));
        Assert.Equal($"Bearer {Token}", request.Request.Authorization);
        Assert.Equal("application/json", request.Request.Accept);
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L1), rig.LdapBytes());
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L0), File.ReadAllBytes(rig.LdapPath + ".bak"));
        Assert.Equal([ApplyOrigin.Startup, ApplyOrigin.PortalDeploy], rig.Published.Select(p => p.Origin).ToArray());
    }

    // Scenario: PORTAL-002/S-45 세 번 모두 실패하면 5초 간격 뒤 디스크 규칙으로 진행한다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-45")]
    public async Task Preload_ThreeFailures_RetriesEveryFiveSecondsThenKeepsDisk()
    {
        // Given
        using var rig = NewRig(new PortalRulesOptions { LdapFile = PortalRuleSamples.L0 });
        rig.Export.LdapFallback = ExportPlan.Status(503);
        // When
        await rig.StartForPreloadAsync();
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            Assert.True(PortalRig.WaitUntil(() => rig.Export.RequestsOf(RuleDeployKind.Ldap).Count == attempt));
            var wakeAt = rig.Export.RequestsOf(RuleDeployKind.Ldap)[attempt - 1].At + TimeSpan.FromSeconds(5);
            Assert.True(PortalRig.WaitUntil(() => rig.Portal.Host.Clock.HasTimerDueAt(wakeAt)), "재시도 대기 타이머가 가짜 시계에 등록되지 않았습니다");
            rig.Advance(5);
        }

        // Then
        rig.WaitForPortal();
        var times = rig.Export.RequestsOf(RuleDeployKind.Ldap).Select(r => r.At).ToArray();
        Assert.Equal([0.0, 5.0, 10.0], times.Select(at => (at - times[0]).TotalSeconds).ToArray());
        Assert.Equal(1, rig.Portal.Log.CountOf("WRN", "포털에서 규칙을 미리 받지 못했습니다: LDAP: HTTP 503 (시도 1/3, 5초 뒤 다시 시도)"));
        Assert.Equal(1, rig.Portal.Log.CountOf("WRN", "포털에서 규칙을 미리 받지 못했습니다: LDAP: HTTP 503 (시도 2/3, 5초 뒤 다시 시도)"));
        Assert.Equal(1, rig.Portal.Log.CountOf("WRN", "포털에서 규칙을 미리 받지 못해 디스크 규칙으로 진행합니다: LDAP: HTTP 503"));
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L0), rig.LdapBytes());
    }

    // Scenario: PORTAL-002/S-47 받은 문서가 디스크 파일과 바이트가 같으면 쓰지 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-47")]
    public async Task Preload_SameBytesAsDisk_WritesNothing()
    {
        // Given
        using var rig = NewRig(new PortalRulesOptions { LdapFile = PortalRuleSamples.L1 });
        var before = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(rig.LdapPath, before);
        rig.Export.LdapFallback = ExportPlan.Json(PortalRuleSamples.L1);
        // When
        await rig.StartForPreloadAsync(DllReply.Updated);
        // Then
        rig.WaitForPortal();
        Assert.True(HasLog(rig, "INF", "포털에서 받은 규칙이 디스크 규칙과 같아 적용하지 않습니다: LDAP"));
        Assert.Equal(before, File.GetLastWriteTimeUtc(rig.LdapPath));
        Assert.False(File.Exists(rig.LdapPath + ".bak"));
        Assert.Single(rig.Published);
    }

    // Scenario: PORTAL-002/S-48 배포된 규칙이 없다는 응답은 다시 시도하지 않는다
    [Theory]
    [Trait("Scenario", "PORTAL-002/S-48")]
    [InlineData(204)]
    [InlineData(200)]
    public async Task Preload_NoRulesDeployed_DoesNotRetry(int status)
    {
        // Given
        using var rig = NewRig(new PortalRulesOptions { LdapFile = PortalRuleSamples.L0 });
        rig.Export.LdapFallback = status == 204 ? ExportPlan.Status(204) : new ExportPlan { Body = [] };
        // When
        await rig.StartForPreloadAsync(DllReply.Updated);
        // Then
        rig.WaitForPortal();
        Assert.True(HasLog(rig, "INF", "포털에 배포된 규칙이 없어 디스크 규칙으로 진행합니다: LDAP"));
        Assert.Single(rig.Export.RequestsOf(RuleDeployKind.Ldap));
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L0), rig.LdapBytes());
    }

    // Scenario: PORTAL-002/S-49 검증에 실패한 선적재 문서는 거부하고 다시 받지 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-49")]
    public async Task Preload_InvalidDocument_RejectsAndDoesNotRetry()
    {
        // Given
        using var rig = NewRig(new PortalRulesOptions { LdapFile = PortalRuleSamples.L0 });
        rig.Export.LdapFallback = ExportPlan.Json(AllowWithoutCondition);
        // When
        await rig.StartForPreloadAsync(DllReply.Updated);
        // Then
        rig.WaitForPortal();
        Assert.True(PortalRig.WaitUntil(() => rig.Portal.Log.Warnings.Any(w => w.StartsWith("포털에서 미리 받은 규칙을 적용하지 못했습니다: LDAP: Validation failed: 1 error", StringComparison.Ordinal))));
        Assert.Contains(rig.Portal.Log.Warnings, w => w.StartsWith("포털 규칙 문서의 검증 오류: ", StringComparison.Ordinal));
        Assert.Single(rig.Export.RequestsOf(RuleDeployKind.Ldap));
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L0), rig.LdapBytes());
        Assert.Single(rig.Published);
    }

    // Scenario: PORTAL-002/S-50 한 종류의 실패가 다른 종류를 막지 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-50")]
    public async Task Preload_LdapTimesOut_RpcStillAppliesAtOnce()
    {
        // Given
        using var rig = NewRig(new PortalRulesOptions { LdapFile = PortalRuleSamples.L0, RpcFile = PortalRuleSamples.R0 });
        rig.Export.LdapFallback = ExportPlan.Hang();
        rig.Export.RpcFallback = ExportPlan.Json(PortalRuleSamples.R1);
        // When
        await rig.StartForPreloadAsync();
        // Then
        Assert.True(PortalRig.WaitUntil(() => rig.RpcBytes().SequenceEqual(PortalRulesRig.Utf8(PortalRuleSamples.R1))));
        Assert.Single(rig.Export.RequestsOf(RuleDeployKind.Rpc));
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            Assert.True(PortalRig.WaitUntil(() => rig.Export.RequestsOf(RuleDeployKind.Ldap).Count == attempt));
            var startedAt = rig.Export.RequestsOf(RuleDeployKind.Ldap)[attempt - 1].At;
            Assert.True(PortalRig.WaitUntil(() => rig.Portal.Host.Clock.HasTimerDueAt(startedAt + TimeSpan.FromSeconds(10))), "10초 제한 타이머가 등록되지 않았습니다");
            rig.Advance(10);
            if (attempt < 3)
            {
                Assert.True(PortalRig.WaitUntil(() => rig.Portal.Host.Clock.HasTimerDueAt(startedAt + TimeSpan.FromSeconds(15))), "재시도 대기 타이머가 등록되지 않았습니다");
                rig.Advance(5);
            }
        }

        rig.WaitForPortal();
        Assert.Equal(3, rig.Export.RequestsOf(RuleDeployKind.Ldap).Count);
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L0), rig.LdapBytes());
    }

    // Scenario: PORTAL-002/S-51 보호가 꺼진 종류는 미리 받지 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-51")]
    public async Task Preload_RpcProtectionOff_RequestsOnlyLdap()
    {
        // Given
        using var rig = NewRig(new PortalRulesOptions { Mode = "Ldap" });
        // When
        await rig.StartForPreloadAsync(DllReply.Updated);
        // Then
        rig.WaitForPortal();
        var request = Assert.Single(rig.Export.Requests);
        Assert.Contains("kind=LdapRuleSet", request.Request.Url, StringComparison.Ordinal);
        Assert.True(HasLog(rig, "INF", "보호가 꺼져 있거나 시작하지 않아 포털에서 규칙을 미리 받지 않습니다: RPC"));
    }
}
