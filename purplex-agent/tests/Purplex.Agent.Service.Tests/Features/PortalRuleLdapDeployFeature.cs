using System.Text;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Tests.Portal.Rules;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 에이전트는 LDAP 배포를 저장하면 바로 답하고 DLL 적용은 뒤에서 확인한다(PORTAL-002 BR-5~BR-9, BR-12~BR-15).</summary>
public sealed class PortalRuleLdapDeployFeature
{
    private const string Push = "ldap_config_push";
    private const string Success = "Configuration updated successfully";

    private static PortalRulesOptions WithL0() => new() { LdapFile = PortalRuleSamples.L0 };

    private static async Task<PortalRulesRig> StartedAsync(PortalRulesOptions options, DllReply reply)
    {
        var rig = new PortalRulesRig(options);
        await rig.StartAsync();
        rig.Dll.Reply = reply;
        return rig;
    }

    // Scenario: PORTAL-002/S-08 정상 LDAP 배포는 저장과 공유 메모리 쓰기 뒤 성공으로 답한다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-08")]
    public async Task Push_ValidDocumentConfirmedByDll_SavesWritesAndAnswersM1()
    {
        // Given
        using var rig = await StartedAsync(WithL0(), DllReply.Updated);
        // When
        rig.PushLdap(PortalRuleSamples.L1);
        // Then
        Assert.True(rig.WaitForResponses(Push, 1));
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L1), rig.LdapBytes());
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L0), File.ReadAllBytes(rig.LdapPath + ".bak"));
        Assert.Single(rig.Published, p => p.Origin == ApplyOrigin.PortalDeploy);
        Assert.Equal(
            """{"header":{"success":true,"message":"Configuration updated successfully"}}""",
            PortalProbe.Payload(rig.Sent(Push)[0]).GetRawText());
        Assert.Equal(1, rig.SettledCount(Push));
        var size = Encoding.UTF8.GetByteCount(PortalRuleSamples.L1);
        Assert.Equal(1, rig.Portal.Log.CountOf("INF", $"포털 규칙 배포를 받았습니다: LDAP ({size}바이트)"));
        Assert.Equal(1, rig.Portal.Log.CountOf("INF", "포털 규칙 배포를 마쳤습니다: LDAP: Configuration updated successfully"));
    }

    // Scenario: PORTAL-002/S-09 파일 감시는 배포가 저장한 파일을 운영자 편집으로 다시 처리하지 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-09")]
    public async Task Watch_ChangeNoticeAfterDeploy_DoesNotWriteAgain()
    {
        // Given
        using var rig = await StartedAsync(WithL0(), DllReply.Updated);
        rig.PushLdap(PortalRuleSamples.L1);
        Assert.True(rig.WaitForResponses(Push, 1));
        var writes = rig.Ldap.Writes.Count;
        // When
        rig.Portal.Host.LdapWatch.Notify();
        rig.Advance(0.6);
        // Then
        Thread.Sleep(200);
        Assert.Equal(writes, rig.Ldap.Writes.Count);
    }

    // Scenario: PORTAL-002/S-10 LDAP DLL이 거부해도 성공으로 답하고 파일은 새 문서로, 공유 메모리는 이전 문서로 둔다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-10")]
    public async Task Push_DllRejects_AnswersSuccessKeepsFileAndRestoresMemory()
    {
        // Given
        using var rig = await StartedAsync(WithL0(), DllReply.Rejected);
        // When
        rig.PushLdap(PortalRuleSamples.L1);
        // Then
        Assert.True(rig.WaitForResponses(Push, 1));
        Assert.True(rig.SuccessOf(Push));
        Assert.Equal(Success, rig.MessageOf(Push));
        Assert.True(PortalRig.WaitUntil(() => rig.Ldap.Writes.Count == 3));
        Assert.Equal(rig.Ldap.Writes[0].Bytes, rig.Ldap.Writes[^1].Bytes);
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L1), rig.LdapBytes());
    }

    // Scenario: PORTAL-002/S-11 LDAP 보고를 기다리지 않고 바로 답하며 보고가 없어도 파일은 새 문서로 남는다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-11")]
    public async Task Push_NoReport_AnswersAtOnceAndKeepsFile()
    {
        // Given
        using var rig = await StartedAsync(WithL0(), DllReply.Silent);
        // When
        rig.PushLdap(PortalRuleSamples.L1);
        // Then
        Assert.True(rig.WaitForResponses(Push, 1));
        Assert.Equal(Success, rig.MessageOf(Push));
        Assert.True(PortalRig.WaitUntil(() => rig.Ldap.Writes.Count == 2));
        rig.AdvanceThroughRewrites(3);
        rig.Advance(10);
        Assert.True(PortalRig.WaitUntil(() => rig.Ldap.Writes.Count == 6));
        Assert.Equal(rig.Ldap.Writes[0].Bytes, rig.Ldap.Writes[^1].Bytes);
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L1), rig.LdapBytes());
        Assert.Equal(1, rig.SettledCount(Push));
    }

    // Scenario: PORTAL-002/S-14 LDAP DLL이 연결돼 있지 않아도 저장하면 성공으로 답한다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-14")]
    public async Task Push_DllNotConnected_AnswersSuccess()
    {
        // Given
        using var rig = await StartedAsync(new PortalRulesOptions { DllConnected = false }, DllReply.Silent);
        // When
        rig.PushLdap(PortalRuleSamples.L1);
        // Then
        Assert.True(rig.WaitForResponses(Push, 1));
        Assert.True(rig.SuccessOf(Push));
        Assert.Equal(Success, rig.MessageOf(Push));
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L1), rig.LdapBytes());
        Assert.Single(rig.Published, p => p.Origin == ApplyOrigin.PortalDeploy);
    }

    // Scenario: PORTAL-002/S-12 첫 배포에 DLL 보고가 없어도 성공으로 답하고 파일은 남는다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-12")]
    public async Task Push_FirstDeployNoReport_AnswersSuccessAndKeepsFile()
    {
        // Given
        using var rig = await StartedAsync(new PortalRulesOptions { ConfirmStartup = false }, DllReply.Silent);
        // When
        rig.PushLdap(PortalRuleSamples.L1);
        // Then
        Assert.True(rig.WaitForResponses(Push, 1));
        Assert.Equal(Success, rig.MessageOf(Push));
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L1), rig.LdapBytes());
    }

    // Scenario: PORTAL-002/S-13 해시가 다른 보고가 와도 성공으로 답하고 되돌리지 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-13")]
    public async Task Push_ReportWithOtherHash_AnswersSuccessAndKeepsNewDocument()
    {
        // Given
        using var rig = await StartedAsync(WithL0(), DllReply.Mismatch);
        // When
        rig.PushLdap(PortalRuleSamples.L1);
        // Then
        Assert.True(rig.WaitForResponses(Push, 1));
        Assert.True(rig.SuccessOf(Push));
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L1), rig.LdapBytes());
        Assert.Equal(2, rig.Ldap.Writes.Count);
        Assert.NotEqual(rig.Ldap.Writes[0].Bytes, rig.Ldap.Writes[1].Bytes);
    }

    // Scenario: PORTAL-002/S-15 답한 뒤에 DLL 연결이 끊겨도 다시 답하지 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-15")]
    public async Task Push_DllDisconnectsAfterAnswer_DoesNotAnswerAgain()
    {
        // Given
        using var rig = await StartedAsync(WithL0(), DllReply.Silent);
        rig.PushLdap(PortalRuleSamples.L1);
        Assert.True(rig.WaitForResponses(Push, 1));
        // When
        rig.Dll.Disconnect();
        // Then
        Assert.Equal(1, rig.SettledCount(Push));
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L1), rig.LdapBytes());
    }
}
