using Purplex.Agent.Core.Portal.Rules;
using Purplex.Agent.Core.Tests.Portal;
using Purplex.Agent.Core.Tests.Portal.Rules;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 선적재는 WebSocket 연결 앞에서 끝나고, 멈춤과 DLL 거부를 정해진 대로 다룬다(PORTAL-002 BR-41~BR-46).</summary>
public sealed class PortalRulePreloadOrderFeature
{
    private const string Secret = "SECRET-RULE-NAME";
    private const string Token = "tok-9f3a-SECRET";
    private const string SecretDocument = """{"apiVersion":"purplex/v1","kind":"LdapRuleSet","rules":[{"name":"SECRET-RULE-NAME","action":"block","match":{"operations":["search"],"attributes":["ms-Mcs-AdmPwd"]}}]}""";

    // Scenario: PORTAL-002/S-52 WebSocket 연결은 선적재 받기가 끝난 뒤 시작하고 적용은 기다리지 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-52")]
    public async Task Start_WebSocketWaitsForRestButNotForApply()
    {
        // Given
        using var rig = new PortalRulesRig(new PortalRulesOptions { LdapFile = PortalRuleSamples.L0, RpcFile = PortalRuleSamples.R0, DllConnected = false });
        rig.Portal.Host.Offsets.Block = new ManualResetEventSlim(false);
        rig.Export.LdapFallback = ExportPlan.Json(PortalRuleSamples.L1);
        rig.Export.RpcFallback = ExportPlan.Json(PortalRuleSamples.R1);
        // When
        await rig.StartWithoutWaitingAsync();
        // Then
        rig.WaitForPortal();
        var calls = rig.Portal.Order.Calls.ToList();
        Assert.Equal(2, calls.Count(call => call == "REST 응답"));
        Assert.True(calls.IndexOf("핸드셰이크") > calls.LastIndexOf("REST 응답"));
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L0), rig.LdapBytes());
    }

    // Scenario: PORTAL-002/S-53 본문이 1,048,576바이트를 넘으면 더 읽지 않고 거부한다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-53")]
    public async Task Preload_BodyOverLimit_StopsReadingAndRejects()
    {
        // Given
        using var rig = new PortalRulesRig(new PortalRulesOptions { LdapFile = PortalRuleSamples.L0, DllConnected = false });
        rig.Export.LdapFallback = new ExportPlan { Body = new byte[2_000_000] };
        // When
        await rig.StartWithoutWaitingAsync();
        // Then
        rig.WaitForPortal();
        Assert.True(PortalRig.WaitUntil(() => rig.Portal.Log.Warnings.Any(w => w.StartsWith("포털 규칙 문서의 검증 오류: 문서: 크기가 상한 1048576바이트를 넘었습니다", StringComparison.Ordinal))));
        Assert.True(rig.Export.BodyOf(RuleDeployKind.Ldap)!.BytesRead <= 1_048_577);
        Assert.Single(rig.Export.RequestsOf(RuleDeployKind.Ldap));
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L0), rig.LdapBytes());
    }

    // Scenario: PORTAL-002/S-54 5초 기다림 중에 서비스가 멈추면 바로 그만둔다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-54")]
    public async Task Stop_DuringRetryWait_QuitsWithoutLogOrHandshake()
    {
        // Given
        using var rig = new PortalRulesRig(new PortalRulesOptions { LdapFile = PortalRuleSamples.L0, DllConnected = false });
        rig.Export.LdapFallback = ExportPlan.Status(503);
        await rig.StartWithoutWaitingAsync();
        Assert.True(PortalRig.WaitUntil(() => rig.Portal.Log.CountOf("WRN", "포털에서 규칙을 미리 받지 못했습니다: LDAP: HTTP 503 (시도 1/3, 5초 뒤 다시 시도)") == 1));
        // When
        var finished = rig.Portal.StopWithoutAdvancing();
        // Then
        Assert.True(finished);
        Assert.Single(rig.Export.RequestsOf(RuleDeployKind.Ldap));
        Assert.DoesNotContain(rig.Portal.Log.Warnings, w => w.StartsWith("포털에서 규칙을 미리 받지 못해 디스크 규칙으로 진행합니다", StringComparison.Ordinal));
        Assert.Empty(rig.Portal.Portal.Handshakes);
    }

    // Scenario: PORTAL-002/S-55 선적재 문서를 LDAP DLL이 거부하면 포털 배포처럼 되돌리고 로그로만 남긴다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-55")]
    public async Task Preload_DllRejects_RestoresAndOnlyLogs()
    {
        // Given
        using var rig = new PortalRulesRig(new PortalRulesOptions { LdapFile = PortalRuleSamples.L0, DllConnected = false });
        rig.Export.LdapFallback = ExportPlan.Json(PortalRuleSamples.L1);
        rig.Dll.RejectReason = "rule parse failed";
        // When
        await rig.StartForPreloadAsync(DllReply.Updated, DllReply.Rejected);
        // Then
        rig.WaitForPortal();
        Assert.True(PortalRig.WaitUntil(() => rig.Portal.Log.Warnings.Any(w => w.StartsWith("포털에서 미리 받은 규칙을 적용하지 못했습니다: LDAP: LDAP DLL이 규칙을 거부했습니다", StringComparison.Ordinal))));
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L0), rig.LdapBytes());
        Assert.Empty(rig.Sent("ldap_config_push"));
    }

    // Scenario: PORTAL-002/S-57 토큰과 규칙 문서 내용은 어느 로그에도 없다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-57")]
    public async Task Logs_TokenAndRuleName_NeverAppear()
    {
        // Given
        using var rig = new PortalRulesRig(new PortalRulesOptions { DllConnected = false });
        rig.Export.Enqueue(RuleDeployKind.Ldap, ExportPlan.Status(503), ExportPlan.Status(503), ExportPlan.Json(SecretDocument));
        await rig.StartWithoutWaitingAsync();
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            Assert.True(PortalRig.WaitUntil(() => rig.Export.RequestsOf(RuleDeployKind.Ldap).Count == attempt));
            var wakeAt = rig.Export.RequestsOf(RuleDeployKind.Ldap)[attempt - 1].At + TimeSpan.FromSeconds(5);
            Assert.True(PortalRig.WaitUntil(() => rig.Portal.Host.Clock.HasTimerDueAt(wakeAt)), "재시도 대기 타이머가 등록되지 않았습니다");
            rig.Advance(5);
        }

        rig.WaitForPortal();
        // When
        rig.PushLdap(SecretDocument);
        rig.Send(PortalSamples.Fixture("ldap-config-pull.portal.json"));
        // Then
        Assert.True(rig.WaitForResponses("ldap_config_push", 1));
        Assert.True(rig.WaitForResponses("ldap_config_pull", 1));
        Assert.True(rig.Portal.Log.NeverMentions(Token));
        Assert.True(rig.Portal.Log.NeverMentions(Secret));
    }
}
