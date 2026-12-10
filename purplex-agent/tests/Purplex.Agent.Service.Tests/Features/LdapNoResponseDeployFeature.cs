using Purplex.Agent.Core.Tests.Portal;
using Purplex.Agent.Core.Tests.Portal.Rules;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 응답하지 않는 LDAP DLL을 기다리는 동안에도 포털 메시지를 처리한다(PORTAL-004 BR-17·BR-18).</summary>
public sealed class LdapNoResponseDeployFeature
{
    private const string Push = "ldap_config_push";
    private const string Pull = "ldap_config_pull";
    private const string Success = "Configuration updated successfully";

    private static async Task<PortalRulesRig> SilentDllAsync()
    {
        var rig = new PortalRulesRig(new PortalRulesOptions { LdapFile = PortalRuleSamples.L0 });
        await rig.StartAsync();
        rig.Dll.Reply = DllReply.Silent;
        return rig;
    }

    // Scenario: PORTAL-004/S-02 응답하지 않는 DLL에 보낸 LDAP 배포는 바로 성공으로 답하고 40초에 공유 메모리를 되돌린다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-02")]
    public async Task Push_DllNeverReports_AnswersAtOnceAndRestoresMemoryAfterFortySeconds()
    {
        // Given
        using var rig = await SilentDllAsync();
        // When
        rig.PushLdap(PortalRuleSamples.L1);
        Assert.True(rig.WaitForResponses(Push, 1));
        Assert.True(PortalRig.WaitUntil(() => rig.Ldap.Writes.Count == 2));
        rig.AdvanceThroughRewrites(3);
        rig.Advance(10);
        // Then
        Assert.True(PortalRig.WaitUntil(() => rig.Ldap.Writes.Count == 6));
        Assert.Equal(rig.Ldap.Writes[0].Bytes, rig.Ldap.Writes[^1].Bytes);
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L1), rig.LdapBytes());
        Assert.Equal(Success, rig.MessageOf(Push));
        Assert.True(rig.SuccessOf(Push));
    }

    // Scenario: PORTAL-004/S-16 LDAP 배포가 응답 없는 DLL을 기다리는 동안 health와 조회에 바로 답한다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-16")]
    public async Task Request_DuringRewrites_AnswersHealthWarnAndPullWaiting()
    {
        // Given
        using var rig = await SilentDllAsync();
        rig.PushLdap(PortalRuleSamples.L1);
        Assert.True(PortalRig.WaitUntil(() => rig.Ldap.Writes.Count == 2));
        rig.AdvanceThroughRewrites(2);
        rig.Advance(5);
        // When
        rig.Send("""{"messageType":"health"}""");
        rig.Send(PortalSamples.Fixture("ldap-config-pull.portal.json"));
        // Then
        Assert.True(rig.WaitForResponses("health", 1));
        Assert.True(rig.WaitForResponses(Pull, 1));
        Assert.Single(rig.Sent(Push));
        var pull = PortalProbe.Payload(rig.Sent(Pull)[0]);
        Assert.False(pull.GetProperty("ruleUpdated").GetBoolean());
        var item = Assert.Single(pull.GetProperty("notInjectedReason").EnumerateArray());
        Assert.Equal(
            ("ldap", "waiting", 3),
            (item.GetProperty("protection").GetString(), item.GetProperty("reason").GetString(), item.GetProperty("attempts").GetInt32()));
        Assert.Equal("warn", PortalProbe.Payload(rig.Sent("health")[0]).GetProperty("status").GetString());
    }

    // Scenario: PORTAL-004/S-17 응답 없는 DLL에 몰린 LDAP 배포 셋은 기다리지 않고 모두 성공으로 답한다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-17")]
    public async Task Push_ThreeAgainstSilentDll_AllAnswerAtOnce()
    {
        // Given
        using var rig = await SilentDllAsync();
        var documents = new[] { PortalRuleSamples.Distinct("A"), PortalRuleSamples.Distinct("BB"), PortalRuleSamples.Distinct("CCC") };
        // When
        foreach (var document in documents)
        {
            rig.PushLdap(document);
        }

        // Then
        Assert.True(rig.WaitForResponses(Push, 3));
        Assert.Equal([Success, Success, Success], Enumerable.Range(0, 3).Select(index => rig.MessageOf(Push, index)));
        Assert.Equal(PortalRulesRig.Utf8(documents[2]), rig.LdapBytes());
    }
}
