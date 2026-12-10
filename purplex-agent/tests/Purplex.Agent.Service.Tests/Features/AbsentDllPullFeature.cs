using System.Text.Json;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Tests.Portal;
using Purplex.Agent.Core.Tests.Portal.Rules;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>
/// Feature: LSASS에 DLL이 있는지 알 수 없으면 포털은 "적용됨"을 받지 않는다(PORTAL-004 BR-23·BR-24, BR-27의 2a줄).
/// 호스트는 실제 조립이고, 다시 시작한 상황은 앞 실행이 남긴 적용 이력 파일과 규칙 파일 시각을 옮겨 만든다.
/// </summary>
public sealed class AbsentDllPullFeature
{
    private const string Pull = "ldap_config_pull";
    private const string HistoryFileName = "rule-apply-history.json";

    // Scenario: PORTAL-004/S-49 DLL 연결이 없는 서비스 호스트의 LDAP 조회는 적용 이력이 같아도 거짓이다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-49")]
    public async Task Pull_RightAfterRestartBeforeInjectionIsDecided_IsNotUpdatedWithoutItems()
    {
        // Given: 앞 실행이 L0을 적용했고, 이번 실행의 LDAP 시작 경로는 함수 위치 계산에서 아직 나오지 못했다.
        var applied = await AppliedRunAsync();
        using var rig = RestartedWith(applied);
        rig.Portal.Host.Offsets.Block = new ManualResetEventSlim(false);
        await rig.StartWithoutWaitingAsync();
        rig.WaitForPortal();
        Assert.True(StartPathRig.WaitUntil(() => rig.Portal.Order.CountOf("함수 위치 계산") > 0));
        // When
        var payload = PullPayload(rig);
        // Then
        Assert.Empty(rig.Ldap.Writes);
        Assert.False(payload.GetProperty("ruleUpdated").GetBoolean());
        Assert.Equal("[]", payload.GetProperty("notInjectedReason").GetRawText());
        // 이력은 파일과 같으므로 DLL이 연결되면 참이다. 위의 거짓은 연결이 없어서다.
        rig.Dll.Connect();
        Assert.True(PullPayload(rig).GetProperty("ruleUpdated").GetBoolean());
    }

    // Scenario: PORTAL-004/S-49 DLL 연결이 없는 서비스 호스트의 LDAP 조회는 적용 이력이 같아도 거짓이다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-49")]
    public async Task Pull_ConnectionLostAfterConfirmation_IsNotUpdatedWithoutItems()
    {
        // Given
        using var rig = new PortalRulesRig(new PortalRulesOptions { LdapFile = PortalRuleSamples.L0 });
        await rig.StartAsync();
        Assert.True(PullPayload(rig).GetProperty("ruleUpdated").GetBoolean());
        rig.Dll.Disconnect();
        // When
        var payload = PullPayload(rig);
        // Then
        Assert.False(payload.GetProperty("ruleUpdated").GetBoolean());
        Assert.Equal("[]", payload.GetProperty("notInjectedReason").GetRawText());
    }

    // Scenario: PORTAL-004/S-51 시작 경로가 실패한 서비스 호스트의 LDAP 조회는 fail 항목을 답하고 DLL이 연결되면 그 항목이 없다
    [Fact]
    [Trait("Scenario", "PORTAL-004/S-51")]
    public async Task Pull_LdapStartPathThrew_ReportsFailItemUntilTheDllConnects()
    {
        // Given
        var applied = await AppliedRunAsync();
        using var rig = RestartedWith(applied);
        rig.Portal.Host.Offsets.Failure = new InvalidOperationException("비밀 경로");
        await rig.StartWithoutWaitingAsync();
        rig.WaitForPortal();
        Assert.True(PortalRig.WaitUntil(() => rig.Get<StatusReasons>().Get(StatusReasonSlot.Injection) is not null));
        // When
        var payload = PullPayload(rig);
        // Then
        Assert.False(payload.GetProperty("ruleUpdated").GetBoolean());
        var item = Assert.Single(payload.GetProperty("notInjectedReason").EnumerateArray());
        Assert.Equal(
            ("fail", 0, "시작 경로 오류 (InvalidOperationException)", "lsass.exe"),
            (item.GetProperty("reason").GetString()!, item.GetProperty("attempts").GetInt32(),
                item.GetProperty("detail").GetString()!, item.GetProperty("processName").GetString()!));
        rig.Dll.Connect();
        var connected = PullPayload(rig);
        Assert.Equal("[]", connected.GetProperty("notInjectedReason").GetRawText());
        Assert.True(connected.GetProperty("ruleUpdated").GetBoolean());
    }

    // 정상으로 한 번 돈 호스트가 남긴 적용 이력(맨 앞이 L0)과 그때의 규칙 파일 시각을 돌려준다.
    private static async Task<AppliedRun> AppliedRunAsync()
    {
        using var first = new PortalRulesRig(new PortalRulesOptions { LdapFile = PortalRuleSamples.L0 });
        await first.StartAsync();
        var path = Path.Combine(first.Portal.Host.ProgramData, HistoryFileName);
        Assert.True(PortalRig.WaitUntil(() => File.Exists(path)), "적용 이력 파일이 없습니다");
        return new AppliedRun(File.ReadAllBytes(path), File.GetLastWriteTimeUtc(first.LdapPath));
    }

    // 규칙 묶음 해시에 파일 시각이 들어가므로, 다시 시작해도 파일이 그대로인 상황은 시각까지 옮겨야 한다.
    private static PortalRulesRig RestartedWith(AppliedRun applied)
    {
        var rig = new PortalRulesRig(new PortalRulesOptions { LdapFile = PortalRuleSamples.L0, DllConnected = false });
        Directory.CreateDirectory(rig.Portal.Host.ProgramData);
        File.WriteAllBytes(Path.Combine(rig.Portal.Host.ProgramData, HistoryFileName), applied.History);
        File.SetLastWriteTimeUtc(rig.LdapPath, applied.RulesModified);
        return rig;
    }

    private static JsonElement PullPayload(PortalRulesRig rig)
    {
        var before = rig.Sent(Pull).Count;
        rig.Send(PortalSamples.Fixture("ldap-config-pull.portal.json"));
        Assert.True(rig.WaitForResponses(Pull, before + 1));
        return PortalProbe.Payload(rig.Sent(Pull)[before]);
    }

    private sealed record AppliedRun(byte[] History, DateTime RulesModified);
}
