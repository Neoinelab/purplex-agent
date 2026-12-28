using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Infrastructure.Rules;

namespace Purplex.Agent.Core.Tests.Contracts;

/// <summary>계약: 네이티브 purplex-rules-tests와 같은 contracts/rules/extra/rpc-sid-list* 예시를 C# 래퍼와 필터 계획이 읽는다. 실제 purplex-rules.dll을 쓴다.</summary>
public sealed class RpcSidListContractTests : IDisposable
{
    private readonly NativeRuleDocumentValidator _validator = new(AppContext.BaseDirectory, rejectBannedRules: false);

    public void Dispose() => _validator.Dispose();

    // Scenario: RPC-007/S-12 sid 목록 예시는 기록된 바이트와 해시와 조회 목록을 낸다
    [Fact]
    [Trait("Scenario", "RPC-007/S-12")]
    public void SidListExample_HasRecordedBytesHashLookupsAndPlan()
    {
        // Given
        var document = RuleFixtures.Bytes("extra/rpc-sid-list.json");
        // When
        var normalized = _validator.Normalize(document, RuleKind.RpcRuleSet, RuleFixtures.StandardContext());
        // Then
        Assert.True(normalized.Accepted, string.Join("; ", normalized.Errors));
        Assert.Equal(RuleFixtures.Text("extra/rpc-sid-list.canonical.json"), RuleFixtures.CanonicalText(normalized));
        Assert.Equal(RuleFixtures.Text("extra/rpc-sid-list.hash"), RuleFixtures.HashText(normalized.Hash));
        Assert.Equal(RuleFixtures.Lines("extra/rpc-sid-list.lookups.txt"), RuleFixtures.LookupLines(normalized.Lookups));

        // 판정 필터는 rules[1](가중치 2)과 rules[2](가중치 1)이고 기록 필터도 두 개다.
        var plan = PlatformFilterPlanner.Create(normalized.CanonicalBytes, windowsAcceptsOpnum: true);
        Assert.Equal([("rules[1]", 2UL), ("rules[2]", 1UL)], plan.Decisions.Select(filter => (filter.RuleLocation, filter.Weight)));
        Assert.Equal(2, plan.Audits.Count);
        Assert.Empty(plan.Skipped);
    }

    // Scenario: RPC-007/S-13 틀린 sid 목록 예시는 기록된 오류를 모두 순서대로 낸다
    [Fact]
    [Trait("Scenario", "RPC-007/S-13")]
    public void RejectedSidListExample_HasEveryRecordedErrorInOrder()
    {
        // Given
        var recorded = RuleFixtures.Lines("extra/rpc-sid-list-rejected.errors.txt");
        Assert.Equal(8, recorded.Count);
        // When
        var result = _validator.Validate(RuleFixtures.Bytes("extra/rpc-sid-list-rejected.json"), RuleKind.RpcRuleSet);
        // Then
        Assert.False(result.Accepted);
        Assert.Equal(recorded, result.Errors);
    }
}
