using Purplex.Agent.Core.Rules;
using Purplex.Agent.Infrastructure.Rules;

namespace Purplex.Agent.Core.Tests.Contracts;

/// <summary>계약: 네이티브 purplex-rules-tests와 같은 contracts/rules/ fixture를 C# 래퍼로 확인한다. 실제 purplex-rules.dll을 쓴다.</summary>
public sealed class RuleFixtureContractTests : IDisposable
{
    private readonly NativeRuleDocumentValidator _validator = new(AppContext.BaseDirectory, rejectBannedRules: false);

    // Scenario: RULE-001/S-44 부록 B의 통과 예시
    // Scenario: RULE-002/S-02 에이전트가 정규화한 바이트와 DLL이 컴파일한 정책의 해시·규칙 수가 같다
    [Fact]
    [Trait("Scenario", "RULE-001/S-44")]
    [Trait("Scenario", "RULE-002/S-02")]
    public void AcceptedAppendixExamples_HaveRecordedBytesHashSummaryAndLookups()
    {
        var context = RuleFixtures.StandardContext();
        var accepted = RuleFixtures.Manifest().Where(row => row.Accepted).ToList();

        foreach (var row in accepted)
        {
            var stem = $"appendix-b/{row.Id}";
            var document = RuleFixtures.Bytes($"{stem}.json");

            var validated = _validator.Validate(document, row.ExpectedKind);
            var normalized = _validator.Normalize(document, row.ExpectedKind, context);

            Assert.True(validated.Accepted, row.Id);
            Assert.True(normalized.Accepted, row.Id);
            Assert.Empty(validated.Errors);
            Assert.Empty(normalized.Errors);
            var warnings = RuleFixtures.Lines($"{stem}.warnings.txt");
            Assert.Equal(warnings, validated.Warnings);
            Assert.Equal(warnings, normalized.Warnings);
            Assert.Equal(RuleFixtures.Text($"{stem}.canonical.json"), RuleFixtures.CanonicalText(normalized));
            Assert.Equal(RuleFixtures.Text($"{stem}.hash"), RuleFixtures.HashText(normalized.Hash));
            Assert.Equal(RuleFixtures.Text($"{stem}.summary.txt"), RuleFixtures.SummaryText(validated.Summary));
            Assert.Equal(RuleFixtures.Text($"{stem}.summary.txt"), RuleFixtures.SummaryText(normalized.Summary));
            var lookups = RuleFixtures.Lines($"{stem}.lookups.txt");
            Assert.Equal(lookups, RuleFixtures.LookupLines(validated.Lookups));
            Assert.Equal(lookups, RuleFixtures.LookupLines(normalized.Lookups));
        }

        Assert.Equal(20, accepted.Count);
    }

    // Scenario: RULE-001/S-45 부록 B.4의 거부 예시
    [Fact]
    [Trait("Scenario", "RULE-001/S-45")]
    public void RejectedAppendixExamples_HaveRecordedErrors()
    {
        var rejected = RuleFixtures.Manifest().Where(row => !row.Accepted).ToList();

        foreach (var row in rejected)
        {
            var stem = $"appendix-b/{row.Id}";

            var result = _validator.Validate(RuleFixtures.Bytes($"{stem}.json"), row.ExpectedKind);

            Assert.False(result.Accepted, row.Id);
            Assert.Equal(RuleFixtures.Lines($"{stem}.errors.txt"), result.Errors);
            Assert.NotEmpty(result.Errors);
        }

        Assert.Equal(9, rejected.Count);
        Assert.Equal("offset 60: 후행 쉼표는 사용할 수 없습니다", Assert.Single(RuleFixtures.Lines("appendix-b/b4-6.errors.txt")));
    }

    // Scenario: RULE-001/S-46 추가 예시(표기 변형·경고·정규화 거부)
    [Fact]
    [Trait("Scenario", "RULE-001/S-46")]
    public void ExtraExamples_HaveRecordedVariantsWarningsAndRejection()
    {
        var context = RuleFixtures.StandardContext();
        RuleNormalizationResult Normalize(string name) => _validator.Normalize(RuleFixtures.Bytes($"extra/{name}.json"), RuleKind.Any, context);

        foreach (var name in new[] { "ldap-variant-a", "ldap-variant-b" })
        {
            var variant = Normalize(name);
            Assert.True(variant.Accepted, name);
            Assert.Equal(RuleFixtures.Text("extra/ldap-variant.canonical.json"), RuleFixtures.CanonicalText(variant));
            Assert.Equal(RuleFixtures.Text("extra/ldap-variant.hash"), RuleFixtures.HashText(variant.Hash));
        }

        var unresolved = Normalize("ldap-unresolved-group");
        Assert.True(unresolved.Accepted);
        Assert.Equal(RuleFixtures.Lines("extra/ldap-unresolved-group.warnings.txt"), unresolved.Warnings);
        Assert.Equal(RuleFixtures.Text("extra/ldap-unresolved-group.canonical.json"), RuleFixtures.CanonicalText(unresolved));

        var warned = Normalize("ldap-warnings");
        Assert.True(warned.Accepted);
        Assert.Equal(RuleFixtures.Lines("extra/ldap-warnings.warnings.txt"), warned.Warnings);

        var alias = Normalize("rpc-alias-unresolved");
        Assert.False(alias.Accepted);
        Assert.Equal(RuleFixtures.Lines("extra/rpc-alias-unresolved.errors.txt"), alias.Errors);
        Assert.Equal("rules[0].match.sid: SID로 바꾸지 못했습니다 (CA)", Assert.Single(alias.Errors));
    }

    public void Dispose() => _validator.Dispose();
}
