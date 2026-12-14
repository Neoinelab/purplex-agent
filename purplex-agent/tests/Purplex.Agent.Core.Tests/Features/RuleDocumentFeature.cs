using System.Globalization;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Infrastructure.Rules;

namespace Purplex.Agent.Core.Tests.Features;

/// <summary>Feature: 에이전트는 P/Invoke로 같은 검증·정규화 결과를 바이트 그대로 받는다. 대체 없음: 실제 purplex-rules.dll을 쓴다.</summary>
public sealed class RuleDocumentFeature : IDisposable
{
    private readonly NativeRuleDocumentValidator _validator = new(AppContext.BaseDirectory, rejectBannedRules: false);

    // Scenario: RULE-001/S-41 검증 결과에 경고·요약·조회 목록이 실린다
    [Fact]
    [Trait("Scenario", "RULE-001/S-41")]
    public void LdapExample_IsAcceptedWithSummaryAndLookups()
    {
        // Given
        var document = RuleFixtures.Bytes("appendix-b/b1-1.json");
        // When
        var result = _validator.Validate(document, RuleKind.LdapRuleSet);
        // Then
        Assert.True(result.Accepted);
        Assert.Empty(result.Errors);
        Assert.Empty(result.Warnings);
        Assert.Equal(new RuleSummary(RuleKind.LdapRuleSet, "2026.11.02-1", 2), result.Summary);
        Assert.Equal(new[] { new RuleLookup(RuleLookupKind.AccountName, "CORP\\LAPS Readers"), new RuleLookup(RuleLookupKind.AccountName, "CORP\\svc-entraconnect") }, result.Lookups);
    }

    // Scenario: RULE-001/S-41 검증 결과에 경고·요약·조회 목록이 실린다
    [Fact]
    [Trait("Scenario", "RULE-001/S-41")]
    public void RejectedExample_ReportsRecordedErrorsInOrder()
    {
        // Given
        var document = RuleFixtures.Bytes("appendix-b/b4-5.json");
        // When
        var result = _validator.Validate(document, RuleKind.Any);
        // Then
        Assert.False(result.Accepted);
        Assert.Equal(RuleFixtures.Lines("appendix-b/b4-5.errors.txt"), result.Errors);
        Assert.Equal(3, result.Errors.Count);
    }

    // Scenario: RULE-001/S-41 검증 결과에 경고·요약·조회 목록이 실린다
    [Fact]
    [Trait("Scenario", "RULE-001/S-41")]
    public void WarningFixture_IsAcceptedWithRecordedWarnings()
    {
        // Given
        var document = RuleFixtures.Bytes("extra/ldap-warnings.json");
        // When
        var result = _validator.Validate(document, RuleKind.Any);
        // Then
        Assert.True(result.Accepted);
        Assert.Equal(RuleFixtures.Lines("extra/ldap-warnings.warnings.txt"), result.Warnings);
        Assert.Equal(3, result.Warnings.Count);
    }

    // Scenario: RULE-001/S-42 정규화 결과의 바이트·해시와 기본 시각
    [Fact]
    [Trait("Scenario", "RULE-001/S-42")]
    public void NormalizedExample_HasRecordedBytesAndHash()
    {
        // Given
        var document = RuleFixtures.Bytes("appendix-b/b1-1.json");
        var context = new RuleNormalizationContext(
            DateTimeOffset.Parse("2026-11-04T00:00:00Z", CultureInfo.InvariantCulture),
            RuleFixtures.StandardContext().SidTable);
        // When
        var result = _validator.Normalize(document, RuleKind.Any, context);
        // Then
        Assert.True(result.Accepted);
        Assert.Equal(RuleFixtures.Text("appendix-b/b1-1.canonical.json"), RuleFixtures.CanonicalText(result));
        Assert.Equal(Convert.ToUInt64(RuleFixtures.Text("appendix-b/b1-1.hash"), 16), result.Hash);
    }

    // Scenario: RULE-001/S-42 정규화 결과의 바이트·해시와 기본 시각
    [Fact]
    [Trait("Scenario", "RULE-001/S-42")]
    public void DefaultTimeWithOffsetAndFraction_IsWrittenAsUtcSeconds()
    {
        // Given
        var document = RuleFixtures.Bytes("rpc-empty.json");
        var context = new RuleNormalizationContext(
            DateTimeOffset.Parse("2026-11-04T09:00:00.999+09:00", CultureInfo.InvariantCulture),
            RuleFixtures.StandardContext().SidTable);
        // When
        var result = _validator.Normalize(document, RuleKind.Any, context);
        // Then
        Assert.True(result.Accepted);
        Assert.Equal(RuleFixtures.Text("rpc-empty.canonical.json"), RuleFixtures.CanonicalText(result));
    }

    // Scenario: RULE-001/S-43 DLL이 돌려준 호출 실패 상태는 문서 거부가 아니라 오류다
    [Fact]
    [Trait("Scenario", "RULE-001/S-43")]
    public void InvalidSidInTable_FailsTheCallInsteadOfRejectingTheDocument()
    {
        // Given
        var document = RuleFixtures.Bytes("ldap-empty.json");
        var table = new Dictionary<string, string> { ["CORP\\A"] = "not-a-sid" };
        var context = new RuleNormalizationContext(DateTimeOffset.UnixEpoch, table);
        // When
        var failure = Assert.Throws<RulesLibraryException>(() => _validator.Normalize(document, RuleKind.Any, context));
        // Then
        Assert.Equal("규칙 해석 DLL 호출에 실패했습니다 (상태 -1)", failure.Message);
    }

    public void Dispose() => _validator.Dispose();
}
