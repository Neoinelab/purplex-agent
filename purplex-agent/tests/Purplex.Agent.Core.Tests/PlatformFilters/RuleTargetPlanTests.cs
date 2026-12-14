using Purplex.Agent.Core.PlatformFilters;
using static Purplex.Agent.Core.Tests.PlatformFilters.PlatformDocuments;

namespace Purplex.Agent.Core.Tests.PlatformFilters;

/// <summary>
/// 정규화 문서의 <c>target</c>에 따라 Windows 대상 규칙만 계획한다(RPC-006 BR-14, BR-15).
/// 결과는 계획의 필터와 만들지 않은 규칙 목록, 읽기 결과의 위치로만 본다.
/// </summary>
public sealed class RuleTargetPlanTests
{
    // Scenario: RPC-006/S-10 dll 규칙은 계획에도 만들지 않은 규칙 목록에도 들지 않는다
    [Fact]
    [Trait("Scenario", "RPC-006/S-10")]
    public void Create_DllRules_AreNeitherPlannedNorListedAsSkipped()
    {
        // Given
        var document = Document(
            Rule("DCSync", "block", "{\"uuid\":\"" + Drs + "\",\"opnum\":3}", targetJson: null),
            Rule("E", "block", "{\"uuid\":\"" + Efs + "\"}"),
            Rule("DLL 허용", "allow", "{\"uuid\":\"" + Reg + "\",\"protocol\":\"ip_tcp\",\"ip\":\"10.0.70.5\"}", targetJson: null));
        // When
        var plan = PlatformFilterPlanner.Create(document, windowsAcceptsOpnum: false);
        // Then
        var decision = Assert.Single(plan.Decisions);
        Assert.Equal($"block 1 uuid={Efs} | E", decision.Line);
        Assert.Equal("rules[1]", decision.Description);
        Assert.Empty(plan.Skipped);
    }

    // Scenario: RPC-006/S-11 both의 조건 없는 block은 Windows 층에서만 빠진다
    [Fact]
    [Trait("Scenario", "RPC-006/S-11")]
    public void Create_BothBlockWithoutCondition_IsSkippedForTheWindowsLayer()
    {
        // Given
        var document = Document(
            Rule("모두 차단", "block", matchJson: null, targetJson: "\"both\""),
            Rule("R", "allow", "{\"uuid\":\"" + Reg + "\",\"ip\":\"10.0.70.5\"}"));
        // When
        var plan = PlatformFilterPlanner.Create(document, windowsAcceptsOpnum: true);
        // Then
        var decision = Assert.Single(plan.Decisions);
        Assert.Equal($"allow 1 uuid={Reg} ip=10.0.70.5 | R", decision.Line);
        Assert.Equal("rules[1]", decision.Description);
        Assert.Equal(new SkippedRule("모두 차단", "rules[0]", SkipReason.NoCondition), Assert.Single(plan.Skipped));
    }

    // Scenario: RPC-006/S-12 정규화 문서의 target을 읽는다
    [Theory]
    [Trait("Scenario", "RPC-006/S-12")]
    [InlineData(null, "rules[0]")]
    [InlineData("\"platform\"", "rules[0],rules[1]")]
    [InlineData("\"both\"", "rules[0],rules[1]")]
    public void Create_KnownTarget_PlansOnlyWindowsTargetRules(string? targetJson, string expected)
    {
        // Given
        var document = TwoRules(targetJson);
        // When
        var read = CanonicalRuleReader.Read(document);
        // Then
        Assert.True(read.Readable, read.ErrorLocation);
        var plan = PlatformFilterPlanner.Create(document, windowsAcceptsOpnum: true);
        Assert.Equal(expected.Split(','), plan.Decisions.Select(filter => filter.RuleLocation));
    }

    // Scenario: RPC-006/S-12 정규화 문서의 target을 읽는다
    [Theory]
    [Trait("Scenario", "RPC-006/S-12")]
    [InlineData("\"web\"")]
    [InlineData("1")]
    public void Read_UnknownTarget_FailsAndNamesTheLocation(string targetJson)
    {
        // Given
        var document = TwoRules(targetJson);
        // When
        var read = CanonicalRuleReader.Read(document);
        // Then
        Assert.False(read.Readable);
        Assert.Equal("rules[1].target", read.ErrorLocation);
    }

    private static byte[] TwoRules(string? secondTargetJson) => Document(
        Rule("EFS", "block", "{\"uuid\":\"" + Efs + "\"}"),
        Rule("REG", "block", "{\"uuid\":\"" + Reg + "\"}", targetJson: secondTargetJson));
}
