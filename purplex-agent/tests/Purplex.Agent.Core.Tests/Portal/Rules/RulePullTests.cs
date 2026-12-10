using System.Text.Json;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Portal.Rules;
using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Core.Tests.Portal.Rules;

/// <summary>조회 응답의 내용과 RPC ruleUpdated 판단(PORTAL-002 BR-31·BR-34).</summary>
public sealed class RulePullTests
{
    private static readonly RpcProcess Lsass = new("lsass.exe", 712);
    private static readonly RpcProcess Spooler = new("spoolsv.exe", 2048);
    private static readonly RpcProcess Svchost = new("svchost.exe", 900);

    // Scenario: PORTAL-002/S-38 version이 없으면 null을 적고 updatedAt이 없으면 파일 수정 시각을 쓴다
    [Fact]
    [Trait("Scenario", "PORTAL-002/S-38")]
    public void Pulled_NoMetadata_WritesNullVersionAndFileTimeWithoutFraction()
    {
        var file = PortalRuleSamples.Utf8("""{"apiVersion":"purplex/v1","kind":"RpcRuleSet","rules":[]}""");
        var modified = new DateTimeOffset(2026, 11, 19, 1, 2, 3, 456, TimeSpan.Zero);

        var response = RuleResponses.Pulled(new RulePullInput(file, modified, new RuleSummary(RuleKind.RpcRuleSet, null, 0), false));

        Assert.Contains("\"version\":null", response.Payload, StringComparison.Ordinal);
        using var payload = JsonDocument.Parse(response.Payload);
        Assert.Equal("2026-11-19T01:02:03Z", payload.RootElement.GetProperty("updatedAt").GetString());
    }

    // Scenario: PORTAL-002/S-64 직접 고친 파일은 updatedAt에 파일 수정 시각을 답한다
    [Theory]
    [Trait("Scenario", "PORTAL-002/S-64")]
    [InlineData("2026-11-20T00:00:00Z", "2026-11-20T00:00:00Z")]
    [InlineData("2026-11-02T09:00:00Z", "2026-11-19T01:02:03Z")]
    public void Pulled_DocumentTimeAndFileTime_WritesTheLaterOne(string documentTime, string expected)
    {
        var file = PortalRuleSamples.Utf8("""{"apiVersion":"purplex/v1","kind":"RpcRuleSet","rules":[]}""");
        var modified = new DateTimeOffset(2026, 11, 19, 1, 2, 3, 456, TimeSpan.Zero);
        var summary = new RuleSummary(RuleKind.RpcRuleSet, null, 0) { UpdatedAt = DateTimeOffset.Parse(documentTime, System.Globalization.CultureInfo.InvariantCulture) };

        var response = RuleResponses.Pulled(new RulePullInput(file, modified, summary, false));

        using var payload = JsonDocument.Parse(response.Payload);
        Assert.Equal(expected, payload.RootElement.GetProperty("updatedAt").GetString());
    }

    public static TheoryData<string, int, int, int, bool> Judgements => new()
    {
        { "같음", 2, 0, 0, true },
        { "같음", 0, 0, 0, false },
        { "같음", 1, 1, 0, false },
        { "같음", 1, 0, 1, false },
        { "다름", 1, 0, 0, false },
        { "현재 문서 없음", 0, 0, 0, false },
    };

    // Scenario: PORTAL-002/S-40 RPC ruleUpdated는 세 조건이 모두 맞을 때만 참이다
    [Theory]
    [MemberData(nameof(Judgements))]
    [Trait("Scenario", "PORTAL-002/S-40")]
    public void Judge_ThreeConditions_TrueOnlyWhenAllHold(string hashes, int applied, int rejected, int mismatched, bool expected)
    {
        var state = new RpcDllState(
            FileHash: "hash-file",
            CurrentHash: hashes switch { "같음" => "hash-file", "다름" => "hash-other", _ => null },
            Applied: applied == 2 ? [Lsass, Spooler] : applied == 1 ? [Lsass] : [],
            Rejected: rejected == 1 ? [Svchost] : [],
            Mismatched: mismatched == 1 ? [Svchost] : []);

        Assert.Equal(expected, RpcRuleUpdated.Judge(state));
    }
}
