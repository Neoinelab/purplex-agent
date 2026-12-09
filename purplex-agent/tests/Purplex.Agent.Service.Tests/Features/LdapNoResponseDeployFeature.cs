using System.Text;
using Purplex.Agent.Core.Tests.Portal;
using Purplex.Agent.Core.Tests.Portal.Rules;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 응답하지 않는 LDAP DLL을 기다리는 동안에도 포털 메시지를 처리한다(PORTAL-004 BR-17·BR-18).</summary>
public sealed class LdapNoResponseDeployFeature
{
    private const string Push = "ldap_config_push";
    private const string Pull = "ldap_config_pull";
    private const string Rejected = "LDAP 규칙 처리 차례를 60초 안에 얻지 못해 배포하지 않았습니다";
    private const string NoResponse =
        "LDAP DLL의 적용 보고가 없습니다 (no_response, 같은 규칙을 4번 쓰고 40초 기다림) (규칙 파일과 공유 메모리를 이전 규칙으로 되돌렸습니다)";

    private static async Task<PortalRulesRig> SilentDllAsync()
    {
        var rig = new PortalRulesRig(new PortalRulesOptions { LdapFile = PortalRuleSamples.L0 });
        await rig.StartAsync();
        rig.Dll.Reply = DllReply.Silent;
        return rig;
    }

    private static void Received(PortalRulesRig rig, string document)
    {
        var size = Encoding.UTF8.GetByteCount(document);
        Assert.True(PortalRig.WaitUntil(() => rig.Portal.Log.CountOf("INF", $"포털 규칙 배포를 받았습니다: LDAP ({size}바이트)") == 1));
    }

    private static void AdvanceToWrites(PortalRulesRig rig, double seconds, int writes)
    {
        rig.Advance(seconds);
        Assert.True(PortalRig.WaitUntil(() => rig.Ldap.Writes.Count == writes), $"공유 메모리 쓰기가 {writes}번이 아닙니다: {rig.Ldap.Writes.Count}");
    }

    // Scenario: PORTAL-004/S-02 응답하지 않는 DLL에 보낸 LDAP 배포는 40초에 되돌리고 바뀐 M15로 답한다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-02")]
    public async Task Push_DllNeverReports_RestoresAfterFortySecondsAndAnswersM15()
    {
        // Given
        using var rig = await SilentDllAsync();
        // When
        rig.PushLdap(PortalRuleSamples.L1);
        Assert.True(PortalRig.WaitUntil(() => rig.Ldap.Writes.Count == 2));
        rig.AdvanceThroughRewrites(3);
        rig.Advance(9.9);
        var answeredEarly = rig.Sent(Push).Count;
        rig.Advance(0.1);
        // Then
        Assert.True(rig.WaitForResponses(Push, 1));
        Assert.Equal(0, answeredEarly);
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L0), rig.LdapBytes());
        Assert.Equal(NoResponse, rig.MessageOf(Push));
        Assert.False(rig.SuccessOf(Push));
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
        Assert.Empty(rig.Sent(Push));
        var pull = PortalProbe.Payload(rig.Sent(Pull)[0]);
        Assert.False(pull.GetProperty("dllUpdated").GetBoolean());
        var item = Assert.Single(pull.GetProperty("notInjectedReason").EnumerateArray());
        Assert.Equal(
            ("ldap", "waiting", 3),
            (item.GetProperty("protection").GetString(), item.GetProperty("reason").GetString(), item.GetProperty("attempts").GetInt32()));
        Assert.Equal("warn", PortalProbe.Payload(rig.Sent("health")[0]).GetProperty("status").GetString());
    }

    // Scenario: PORTAL-004/S-17 응답 없는 DLL 앞에 몰린 세 번째 LDAP 배포는 차례를 얻지 못한다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-17")]
    public async Task Push_ThreeAgainstSilentDll_ThirdGivesUpAtSixtyTwoSeconds()
    {
        // Given
        using var rig = await SilentDllAsync();
        var (a, b, c) = (PortalRuleSamples.Distinct("A"), PortalRuleSamples.Distinct("BB"), PortalRuleSamples.Distinct("CCC"));
        // When
        rig.PushLdap(a);
        Assert.True(PortalRig.WaitUntil(() => rig.Ldap.Writes.Count == 2));
        rig.Advance(1);
        rig.PushLdap(b);
        Received(rig, b);
        Assert.True(PortalRig.WaitUntil(() => rig.Portal.Clock.HasTimerDueIn(TimeSpan.FromSeconds(60))));
        rig.Advance(1);
        rig.PushLdap(c);
        Received(rig, c);
        Assert.True(PortalRig.WaitUntil(() => rig.Portal.Clock.HasTimerDueIn(TimeSpan.FromSeconds(60))));
        AdvanceToWrites(rig, 8, 3);
        AdvanceToWrites(rig, 10, 4);
        AdvanceToWrites(rig, 10, 5);
        rig.Advance(9.9);
        var before40 = rig.Sent(Push).Count;
        // A의 응답과 함께 되돌림과 B의 첫 쓰기가 일어난다.
        AdvanceToWrites(rig, 0.1, 7);
        Assert.True(rig.WaitForResponses(Push, 1));
        AdvanceToWrites(rig, 10, 8);
        AdvanceToWrites(rig, 10, 9);
        rig.Advance(1.9);
        var before62 = rig.Sent(Push).Count;
        rig.Advance(0.1);
        Assert.True(rig.WaitForResponses(Push, 2));
        AdvanceToWrites(rig, 8, 10);
        rig.Advance(10);
        // Then
        Assert.True(rig.WaitForResponses(Push, 3));
        Assert.Equal((0, 1), (before40, before62));
        Assert.Equal([NoResponse, Rejected, NoResponse], Enumerable.Range(0, 3).Select(index => rig.MessageOf(Push, index)));
    }
}
