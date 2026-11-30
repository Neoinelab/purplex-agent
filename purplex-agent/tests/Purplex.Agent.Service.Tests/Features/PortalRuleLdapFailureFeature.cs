using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Hook;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Tests.Portal.Rules;
using Purplex.Agent.Infrastructure.Rules;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 에이전트는 실패한 LDAP 배포에서 이전 규칙을 지키고 원인을 답한다(PORTAL-002 BR-5~BR-9, BR-16, BR-21).</summary>
public sealed class PortalRuleLdapFailureFeature
{
    private const string Push = "ldap_config_push";
    private const string ErrorPrefix = "포털 규칙 문서의 검증 오류: ";

    private static async Task<PortalRulesRig> StartedAsync(PortalRulesOptions options)
    {
        var rig = new PortalRulesRig(options);
        await rig.StartAsync();
        return rig;
    }

    // Scenario: PORTAL-002/S-16 검증에 실패한 배포는 아무것도 바꾸지 않고 원인별로 답한다
    [Theory]
    [Trait("Scenario", "PORTAL-002/S-16")]
    [InlineData("""{"apiVersion":"purplex/v1",""", "JSON 문법 오류: offset")]
    [InlineData("""{"apiVersion":"purplex/v1","kind":"RpcRuleSet","rules":[]}""", "문서 종류가 맞지 않습니다: kind:")]
    [InlineData("""{"apiVersion":"purplex/v1","kind":"LdapRuleSet","rules":[{"action":"allow"}]}""", "Validation failed:")]
    public async Task Push_InvalidDocument_ChangesNothingAndAnswersByCause(string document, string prefix)
    {
        // Given
        using var rig = await StartedAsync(new PortalRulesOptions { LdapFile = PortalRuleSamples.L0 });
        var writesBefore = rig.Ldap.Writes.Count;
        // When
        rig.PushLdap(document);
        // Then
        Assert.True(rig.WaitForResponses(Push, 1));
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L0), rig.LdapBytes());
        Assert.False(File.Exists(rig.LdapPath + ".bak"));
        Assert.Equal(writesBefore, rig.Ldap.Writes.Count);
        Assert.StartsWith(prefix, rig.MessageOf(Push), StringComparison.Ordinal);
        var errors = rig.ValidationErrorsOf(Push);
        Assert.NotEmpty(errors);
        var logged = rig.Portal.Log.Warnings.Where(line => line.StartsWith(ErrorPrefix, StringComparison.Ordinal)).ToArray();
        Assert.Equal(errors.Select(error => ErrorPrefix + error), logged);
    }

    // Scenario: PORTAL-002/S-17 규칙 파일 저장이 실패하면 이전 규칙을 유지하고 M11로 답한다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-17")]
    public async Task Push_SaveFails_KeepsOldFileAndAnswersM11()
    {
        // Given
        using var rig = await StartedAsync(new PortalRulesOptions { LdapFile = PortalRuleSamples.L0 });
        rig.Disk.FailWrites = true;
        var writesBefore = rig.Ldap.Writes.Count;
        // When
        rig.PushLdap(PortalRuleSamples.L1);
        // Then
        Assert.True(rig.WaitForResponses(Push, 1));
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L0), rig.LdapBytes());
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(rig.LdapPath)!, "*.tmp"));
        Assert.Equal(writesBefore, rig.Ldap.Writes.Count);
        Assert.Equal("규칙 파일을 저장하지 못해 이전 규칙을 유지합니다: IOException", rig.MessageOf(Push));
    }

    // Scenario: PORTAL-002/S-18 LDAP 공유 메모리 쓰기가 실패하면 저장한 파일을 되돌리고 M12로 답한다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-18")]
    public async Task Push_MemoryWriteFails_RestoresFileAndAnswersM12()
    {
        // Given
        using var rig = await StartedAsync(new PortalRulesOptions { LdapFile = PortalRuleSamples.L0 });
        rig.Ldap.FailWith = """객체 권한이 기대와 다릅니다 (Global\PurplexLdapRules)""";
        // When
        rig.PushLdap(PortalRuleSamples.L1);
        // Then
        Assert.True(rig.WaitForResponses(Push, 1));
        Assert.Equal(PortalRulesRig.Utf8(PortalRuleSamples.L0), rig.LdapBytes());
        Assert.Equal(
            """공유 메모리에 쓰지 못했습니다: 객체 권한이 기대와 다릅니다 (Global\PurplexLdapRules) (규칙 파일을 이전 파일로 되돌렸습니다)""",
            rig.MessageOf(Push));
        Assert.Contains("""LDAP rules not applied by hook: 객체 권한이 기대와 다릅니다 (Global\PurplexLdapRules)""", rig.Portal.Reasons);
    }

    // Scenario: PORTAL-002/S-19 updatedAt이 없는 배포 문서는 받은 시각을 초 단위로 쓰고 파일 수정 시각도 맞춘다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-19")]
    public async Task Push_NoUpdatedAt_UsesReceivedSecondAndAlignsFileTime()
    {
        // Given
        var received = new DateTimeOffset(2026, 11, 19, 10, 2, 3, 987, TimeSpan.Zero);
        using var rig = await StartedAsync(new PortalRulesOptions { StartAt = received, DllConnected = false });
        // When
        rig.PushLdap(PortalRuleSamples.L1);
        // Then
        Assert.True(rig.WaitForResponses(Push, 1));
        var written = rig.Published.Last(p => p.Origin == ApplyOrigin.PortalDeploy).Document;
        Assert.Equal(new DateTimeOffset(2026, 11, 19, 10, 2, 3, TimeSpan.Zero), written.UpdatedAt);
        Assert.Equal(new DateTime(2026, 11, 19, 10, 2, 3, DateTimeKind.Utc), File.GetLastWriteTimeUtc(rig.LdapPath));
        var file = rig.Get<RuleFileStore>().ReadRulesFile()!;
        var again = rig.Get<HookDocumentFactory>().Create(file).Document!;
        Assert.Equal(written.DocumentHash, again.DocumentHash);
    }
}
