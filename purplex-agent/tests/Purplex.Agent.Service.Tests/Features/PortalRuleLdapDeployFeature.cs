using System.Text;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Tests.Portal.Rules;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 에이전트는 LDAP 배포를 저장하고 DLL의 적용을 확인한 뒤 답한다(PORTAL-002 BR-5~BR-9, BR-12~BR-15).</summary>
public sealed class PortalRuleLdapDeployFeature
{
    private const string Push = "ldap_config_push";
    private const string Restored = "규칙 파일과 공유 메모리를 이전 규칙으로 되돌렸습니다";
    private const string NoResponse = "LDAP DLL의 적용 보고가 없습니다 (no_response, 같은 규칙을 4번 쓰고 40초 기다림)";

    private static PortalRulesOptions WithL0() => new() { LdapFile = PortalRuleSamples.L0 };

    private static async Task<PortalRulesRig> StartedAsync(PortalRulesOptions options, DllReply reply)
    {
        var rig = new PortalRulesRig(options);
        await rig.StartAsync();
        rig.Dll.Reply = reply;
        return rig;
    }

    // Scenario: PORTAL-002/S-08 정상 LDAP 배포는 저장과 공유 메모리 쓰기 뒤 DLL 확인을 받고 성공으로 답한다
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

    // Scenario: PORTAL-002/S-10 LDAP DLL이 거부하면 되돌리고 거부와 되돌린 사실을 답한다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-10")]
    public async Task Push_DllRejects_RestoresFileAndMemoryAndAnswersM14()
    {
        // Given
        using var rig = await StartedAsync(WithL0(), DllReply.Rejected);
        rig.Dll.RejectReason = "rule parse failed";
        // When
        rig.PushLdap(PortalRuleSamples.L1);
        // Then
        Assert.True(rig.WaitForResponses(Push, 1));
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L0), rig.LdapBytes());
        var writes = rig.Ldap.Writes;
        Assert.Equal(writes[0].Bytes, writes[^1].Bytes);
        Assert.Equal(ApplyOrigin.Rollback, rig.Get<ApplyTracker>().Pending!.Origin);
        Assert.False(rig.SuccessOf(Push));
        Assert.Equal($"LDAP DLL이 규칙을 거부했습니다: rule parse failed ({Restored})", rig.MessageOf(Push));
    }

    // Scenario: PORTAL-002/S-11 LDAP 보고가 없으면 같은 규칙을 3번 다시 쓴 뒤 되돌리고 응답 없음으로 답한다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-11")]
    public async Task Push_NoReportWithinFourTimeouts_RewritesRestoresAndAnswersM15()
    {
        // Given
        using var rig = await StartedAsync(WithL0(), DllReply.Silent);
        // When
        rig.PushLdap(PortalRuleSamples.L1);
        Assert.True(PortalRig.WaitUntil(() => rig.Published.Any(p => p.Origin == ApplyOrigin.PortalDeploy) && rig.Ldap.Writes.Count == 2));
        rig.AdvanceThroughRewrites(3);
        rig.Advance(9.9);
        Assert.Empty(rig.Sent(Push));
        rig.Advance(0.1);
        // Then
        Assert.True(rig.WaitForResponses(Push, 1));
        var deployed = rig.Ldap.Writes.Skip(1).Take(4).ToList();
        Assert.All(deployed, write => Assert.Equal(deployed[0].Bytes, write.Bytes));
        Assert.Equal([2UL, 3UL, 4UL, 5UL], deployed.Select(write => write.Sequence));
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L0), rig.LdapBytes());
        Assert.Equal($"{NoResponse} ({Restored})", rig.MessageOf(Push));
    }

    // Scenario: PORTAL-002/S-12 .bak이 없는 첫 배포에 응답이 없으면 파일을 되돌리지 못한 사실을 밝힌다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-12")]
    public async Task Push_FirstDeployNoResponse_SaysFileAndMemoryNotRestored()
    {
        // Given
        using var rig = await StartedAsync(new PortalRulesOptions { ConfirmStartup = false }, DllReply.Silent);
        // When
        rig.PushLdap(PortalRuleSamples.L1);
        Assert.True(PortalRig.WaitUntil(() => rig.Published.Any(p => p.Origin == ApplyOrigin.PortalDeploy) && rig.Ldap.Writes.Count == 2));
        rig.AdvanceThroughRewrites(3);
        rig.Advance(10);
        // Then
        Assert.True(rig.WaitForResponses(Push, 1));
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L1), rig.LdapBytes());
        Assert.Equal($"{NoResponse} (규칙 파일과 공유 메모리를 되돌리지 못했습니다)", rig.MessageOf(Push));
    }

    // Scenario: PORTAL-002/S-13 해시가 다른 보고는 되돌리지 않고 불일치로 답한다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-13")]
    public async Task Push_ReportWithOtherHash_KeepsNewDocumentAndAnswersM16()
    {
        // Given
        using var rig = await StartedAsync(WithL0(), DllReply.Mismatch);
        // When
        rig.PushLdap(PortalRuleSamples.L1);
        // Then
        Assert.True(rig.WaitForResponses(Push, 1));
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L1), rig.LdapBytes());
        Assert.Equal(2, rig.Ldap.Writes.Count);
        Assert.NotEqual(rig.Ldap.Writes[0].Bytes, rig.Ldap.Writes[1].Bytes);
        Assert.False(rig.SuccessOf(Push));
        Assert.Equal("LDAP DLL이 보고한 해시가 에이전트와 다릅니다 (DLL은 이 규칙을 적용했고 되돌리지 않았습니다)", rig.MessageOf(Push));
    }

    // Scenario: PORTAL-002/S-14 LDAP DLL이 연결돼 있지 않으면 기다리지 않고 M3으로 답한다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-14")]
    public async Task Push_DllNotConnected_AnswersM3WithoutWaiting()
    {
        // Given
        using var rig = await StartedAsync(new PortalRulesOptions { DllConnected = false }, DllReply.Silent);
        // When
        rig.PushLdap(PortalRuleSamples.L1);
        // Then
        Assert.True(rig.WaitForResponses(Push, 1));
        Assert.True(rig.SuccessOf(Push));
        Assert.Equal("Configuration updated successfully (LDAP DLL이 연결되어 있지 않아 적용은 DLL이 연결된 뒤 확인합니다)", rig.MessageOf(Push));
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L1), rig.LdapBytes());
        Assert.Single(rig.Published, p => p.Origin == ApplyOrigin.PortalDeploy);
    }

    // Scenario: PORTAL-002/S-15 보고를 기다리는 중 DLL 연결이 끊기면 바로 M3으로 답한다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-15")]
    public async Task Push_DllDisconnectsWhileWaiting_AnswersM3()
    {
        // Given
        using var rig = await StartedAsync(WithL0(), DllReply.Silent);
        rig.PushLdap(PortalRuleSamples.L1);
        Assert.True(PortalRig.WaitUntil(() => rig.Published.Any(p => p.Origin == ApplyOrigin.PortalDeploy)));
        Assert.Equal(0, rig.SettledCount(Push));
        // When
        rig.Dll.Disconnect();
        // Then
        Assert.True(rig.WaitForResponses(Push, 1));
        Assert.True(rig.SuccessOf(Push));
        Assert.StartsWith("Configuration updated successfully (LDAP DLL이 연결되어 있지 않아", rig.MessageOf(Push), StringComparison.Ordinal);
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L1), rig.LdapBytes());
    }
}
