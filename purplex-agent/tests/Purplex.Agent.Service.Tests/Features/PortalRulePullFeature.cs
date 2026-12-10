using System.Text;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Tests.Portal;
using Purplex.Agent.Core.Tests.Portal.Rules;
using Purplex.Agent.Infrastructure.Rules;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 에이전트는 조회에 디스크 파일 그대로와 ruleUpdated를 답한다(PORTAL-002 BR-31~BR-34).</summary>
public sealed class PortalRulePullFeature
{
    private const string Pull = "ldap_config_pull";

    private static async Task<PortalRulesRig> StartedAsync(PortalRulesOptions options)
    {
        var rig = new PortalRulesRig(options);
        await rig.StartAsync();
        return rig;
    }

    private static string PullRequest() => PortalSamples.Fixture("ldap-config-pull.portal.json");

    // Scenario: PORTAL-002/S-37 LDAP 조회는 파일 바이트 그대로(BOM 제외)와 정규화한 version·updatedAt을 답한다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-37")]
    public async Task Pull_BomAndIndentedFile_ReturnsFileTextWithNormalizedMetadata()
    {
        // Given
        byte[] bom = [0xEF, 0xBB, 0xBF];
        using var rig = await StartedAsync(new PortalRulesOptions { LdapFileBytes = [.. bom, .. PortalRulesRig.Utf8(PortalRuleSamples.LdapIndented)] });
        // 포털 배포로 저장한 파일처럼 수정 시각을 문서의 updatedAt에 맞춘다.
        File.SetLastWriteTimeUtc(rig.LdapPath, new DateTime(2026, 11, 2, 9, 0, 0, DateTimeKind.Utc));
        // When
        rig.Send(PullRequest());
        // Then
        Assert.True(rig.WaitForResponses(Pull, 1));
        var payload = PortalProbe.Payload(rig.Sent(Pull)[0]);
        Assert.Equal(
            ["header", "document", "version", "updatedAt", "ruleUpdated", "message", "notInjectedReason"],
            payload.EnumerateObject().Select(p => p.Name).ToArray());
        Assert.Equal(PortalRuleSamples.LdapIndented, payload.GetProperty("document").GetString());
        Assert.Equal("9", payload.GetProperty("version").GetString());
        Assert.Equal("2026-11-02T09:00:00Z", payload.GetProperty("updatedAt").GetString());
        Assert.Equal("""{"success":true,"message":""}""", payload.GetProperty("header").GetRawText());
    }

    // Scenario: PORTAL-002/S-39 LDAP ruleUpdated는 적용 이력 맨 앞의 규칙 묶음 해시로 판단한다
    [Theory]
    [Trait("Scenario", "PORTAL-002/S-39")]
    [InlineData("current", true)]
    [InlineData("older", false)]
    [InlineData("empty", false)]
    public async Task Pull_History_DecidesRuleUpdated(string history, bool expected)
    {
        // Given
        using var rig = await StartedAsync(new PortalRulesOptions { LdapFile = PortalRuleSamples.L1, ConfirmStartup = history != "empty" });
        if (history == "older")
        {
            var now = DateTimeOffset.UtcNow;
            rig.Get<RuleApplyHistoryStore>().Record(new AppliedRecord(99, "d000000000000000", "0000000000000000", 1, null, null, now));
        }

        // When
        rig.Send(PullRequest());
        // Then
        Assert.True(rig.WaitForResponses(Pull, 1));
        Assert.Equal(expected, PortalProbe.Payload(rig.Sent(Pull)[0]).GetProperty("ruleUpdated").GetBoolean());
    }

    // Scenario: PORTAL-002/S-41 규칙 파일이 없거나 읽히지 않으면 실패로 답한다
    [Theory]
    [Trait("Scenario", "PORTAL-002/S-41")]
    [InlineData("missing")]
    [InlineData("locked")]
    public async Task Pull_FileMissingOrLocked_AnswersFailureAndWarns(string state)
    {
        // Given
        using var rig = await StartedAsync(new PortalRulesOptions { LdapFile = state == "locked" ? PortalRuleSamples.L0 : null });
        using var hold = state == "locked" ? new FileStream(rig.LdapPath, FileMode.Open, FileAccess.Read, FileShare.None) : null;
        // When
        rig.Send(PullRequest());
        // Then
        Assert.True(rig.WaitForResponses(Pull, 1));
        var message = state == "locked"
            ? $"규칙 파일을 읽지 못했습니다: {rig.LdapPath} (IOException)"
            : $"규칙 파일이 없습니다: {rig.LdapPath}";
        var payload = PortalProbe.Payload(rig.Sent(Pull)[0]);
        Assert.Equal(["header"], payload.EnumerateObject().Select(p => p.Name).ToArray());
        Assert.False(payload.GetProperty("header").GetProperty("success").GetBoolean());
        Assert.Equal(message, payload.GetProperty("header").GetProperty("message").GetString());
        Assert.Equal(1, rig.Portal.Log.CountOf("WRN", $"포털 규칙 조회에 실패로 응답했습니다: ldap_config_pull: {message}"));
    }

    // Scenario: PORTAL-002/S-42 검증을 통과하지 못하는 파일도 내용 그대로 돌려준다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-42")]
    public async Task Pull_InvalidFile_ReturnsContentWithM18AndFileTime()
    {
        // Given
        using var rig = await StartedAsync(new PortalRulesOptions { LdapFile = PortalRuleSamples.LdapUnknownKey });
        File.SetLastWriteTimeUtc(rig.LdapPath, new DateTime(2026, 11, 19, 1, 2, 3, 456, DateTimeKind.Utc));
        // When
        rig.Send(PullRequest());
        // Then
        Assert.True(rig.WaitForResponses(Pull, 1));
        var payload = PortalProbe.Payload(rig.Sent(Pull)[0]);
        Assert.True(payload.GetProperty("header").GetProperty("success").GetBoolean());
        Assert.Equal("규칙 파일이 검증을 통과하지 못했습니다 (오류 1개)", payload.GetProperty("header").GetProperty("message").GetString());
        Assert.Equal(PortalRuleSamples.LdapUnknownKey, payload.GetProperty("document").GetString());
        Assert.Equal(JsonValueKindNull, payload.GetProperty("version").ValueKind);
        Assert.Equal("2026-11-19T01:02:03Z", payload.GetProperty("updatedAt").GetString());
        Assert.False(payload.GetProperty("ruleUpdated").GetBoolean());
        Assert.Equal(["header", "document", "version", "updatedAt", "ruleUpdated", "message", "notInjectedReason"], payload.EnumerateObject().Select(p => p.Name).ToArray());
        Assert.Equal(System.Text.Json.JsonValueKind.Array, payload.GetProperty("notInjectedReason").ValueKind);
    }

    private const System.Text.Json.JsonValueKind JsonValueKindNull = System.Text.Json.JsonValueKind.Null;
}
