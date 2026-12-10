using System.Text.Json;
using Purplex.Agent.Core.Tests.Portal;
using Purplex.Agent.Core.Tests.Portal.Rules;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 에이전트는 보호가 꺼지거나 시작하지 못한 종류의 배포를 받지 않는다(PORTAL-002 BR-3, BR-20).</summary>
public sealed class PortalRuleProtectionFeature
{
    private static string RequestOf(string name) => name switch
    {
        "rpc-push" => PortalSamples.Fixture("rpc-config-push.portal.json"),
        "rpc-pull" => PortalRuleSamples.Pull("rpc"),
        "ldap-push" => PortalRuleSamples.LdapPush(PortalRuleSamples.L1),
        _ => PortalSamples.Fixture("ldap-config-pull.portal.json"),
    };

    private static void AssertOnlyHeader(string payloadText, bool success, string message)
    {
        using var payload = JsonDocument.Parse(payloadText);
        Assert.Equal(["header"], payload.RootElement.EnumerateObject().Select(p => p.Name).ToArray());
        Assert.Equal(success, payload.RootElement.GetProperty("header").GetProperty("success").GetBoolean());
        Assert.Equal(message, payload.RootElement.GetProperty("header").GetProperty("message").GetString());
    }

    // Scenario: PORTAL-002/S-26 ProtectionMode가 켜지 않은 종류의 배포와 조회는 M5로 답한다
    [Theory]
    [Trait("Scenario", "PORTAL-002/S-26")]
    [InlineData("Ldap", "rpc-push", "rpc_config_push", "RPC 보호가 꺼져 있습니다 (ProtectionMode=Ldap)")]
    [InlineData("Ldap", "rpc-pull", "rpc_config_pull", "RPC 보호가 꺼져 있습니다 (ProtectionMode=Ldap)")]
    [InlineData("Rpc", "ldap-push", "ldap_config_push", "LDAP 보호가 꺼져 있습니다 (ProtectionMode=Rpc)")]
    [InlineData("Rpc", "ldap-pull", "ldap_config_pull", "LDAP 보호가 꺼져 있습니다 (ProtectionMode=Rpc)")]
    public async Task Request_KindProtectionOff_AnswersM5AndKeepsFile(string mode, string request, string messageType, string message)
    {
        // Given
        using var rig = new PortalRulesRig(new PortalRulesOptions { Mode = mode, LdapFile = PortalRuleSamples.L0, RpcFile = PortalRuleSamples.R0 });
        await rig.StartAsync();
        // When
        rig.Send(RequestOf(request));
        // Then
        Assert.True(rig.WaitForResponses(messageType, 1));
        AssertOnlyHeader(PortalProbe.Payload(rig.Sent(messageType)[0]).GetRawText(), success: false, message);
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L0), rig.LdapBytes());
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.R0), rig.RpcBytes());
    }

    // Scenario: PORTAL-002/S-27 SYSTEM이 아닌 계정이면 배포는 거부하고 조회는 파일을 돌려준다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-27")]
    public async Task Request_AccountNotSystem_RejectsPushButAnswersPullWithFile()
    {
        // Given
        using var rig = new PortalRulesRig(new PortalRulesOptions { Account = "alice", LdapFile = PortalRuleSamples.L0, DllConnected = false });
        await rig.StartAsync();
        // When
        rig.PushLdap(PortalRuleSamples.L1);
        rig.Send(PortalSamples.Fixture("ldap-config-pull.portal.json"));
        // Then
        Assert.True(rig.WaitForResponses("ldap_config_push", 1));
        Assert.True(rig.WaitForResponses("ldap_config_pull", 1));
        Assert.Equal("LDAP 보호가 시작되지 않았습니다 (실행 계정이 SYSTEM이 아닙니다)", rig.MessageOf("ldap_config_push"));
        var pull = PortalProbe.Payload(rig.Sent("ldap_config_pull")[0]);
        Assert.True(pull.GetProperty("header").GetProperty("success").GetBoolean());
        Assert.Equal(PortalRuleSamples.L0, pull.GetProperty("document").GetString());
        Assert.False(pull.GetProperty("ruleUpdated").GetBoolean());
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L0), rig.LdapBytes());
    }

    // Scenario: PORTAL-002/S-28 LDAP 시작 경로가 함수 위치를 구하지 못했으면 배포를 거부한다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-28")]
    public async Task Push_OffsetsNotFound_AnswersM6AndKeepsFile()
    {
        // Given
        using var rig = new PortalRulesRig(new PortalRulesOptions { Mode = "Ldap", LdapFile = PortalRuleSamples.L0, DllConnected = false });
        rig.Portal.Host.Rules.OffsetsAvailable = false;
        await rig.StartWithoutWaitingAsync();
        rig.WaitForPortal();
        Assert.True(PortalRig.WaitUntil(() => rig.Portal.Reasons.Any(reason => reason.Contains("함수 위치를 구하지 못했습니다", StringComparison.Ordinal))));
        // When
        rig.PushLdap(PortalRuleSamples.L1);
        // Then
        Assert.True(rig.WaitForResponses("ldap_config_push", 1));
        Assert.Equal("LDAP 보호가 시작되지 않았습니다 (함수 위치를 구하지 못했습니다)", rig.MessageOf("ldap_config_push"));
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L0), rig.LdapBytes());
    }
}
