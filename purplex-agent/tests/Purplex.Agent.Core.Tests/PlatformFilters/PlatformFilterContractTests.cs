using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Infrastructure.Rules;
using static Purplex.Agent.Core.Tests.PlatformFilters.PlatformDocuments;

namespace Purplex.Agent.Core.Tests.PlatformFilters;

/// <summary>계약: 네이티브 purplex-rules-tests와 같은 contracts/rules/appendix-b/b3.* 예시를 C# 필터 계획이 읽는다. 실제 purplex-rules.dll을 쓴다.</summary>
public sealed class PlatformFilterContractTests : IDisposable
{
    private readonly NativeRuleDocumentValidator _validator = new(AppContext.BaseDirectory, rejectBannedRules: false);

    public void Dispose() => _validator.Dispose();

    // Scenario: RPC-005/S-01 부록 B.3의 정규화 문서로 판정 필터 3개와 기록 필터 3개를 계획한다
    // Scenario: RPC-006/S-08 바뀐 b3는 RpcRuleSet으로 정규화되고 지금과 같은 Windows 필터 계획이 된다
    [Fact]
    [Trait("Scenario", "RPC-005/S-01")]
    [Trait("Scenario", "RPC-006/S-08")]
    public void Create_B3Canonical_PlansThreeDecisionAndThreeAuditFilters()
    {
        // Given
        var normalized = _validator.Normalize(RuleFixtures.Bytes("appendix-b/b3.json"), RuleKind.RpcRuleSet, RuleFixtures.StandardContext());
        Assert.Equal(RuleFixtures.Text("appendix-b/b3.canonical.json"), RuleFixtures.CanonicalText(normalized));
        Assert.Equal(RuleFixtures.Text("appendix-b/b3.hash"), RuleFixtures.HashText(normalized.Hash));
        var canonical = RuleFixtures.Bytes("appendix-b/b3.canonical.json");
        // When
        var plan = PlatformFilterPlanner.Create(canonical, windowsAcceptsOpnum: true);
        // Then
        Assert.Equal(
            [
                $"allow 3 uuid={Reg} ip=10.0.70.5 | 원격 레지스트리 허용 - 관리 서버",
                $"block 2 uuid={Efs} protocol=remote | EFSRPC 원격 호출 차단",
                $"block 1 uuid={Reg} protocol=ncacn_ip_tcp | 원격 레지스트리 차단 - TCP",
            ],
            plan.Decisions.Select(filter => filter.Line));
        Assert.Equal(
            [$"audit 3 uuid={Reg} ip=10.0.70.5", $"audit 2 uuid={Efs} protocol=remote", $"audit 1 uuid={Reg} protocol=ncacn_ip_tcp"],
            plan.Audits.Select(filter => filter.Line[..filter.Line.IndexOf(" | ", StringComparison.Ordinal)]));
        Assert.Equal(plan.Decisions.Select(filter => filter.RuleName), plan.Audits.Select(filter => filter.RuleName));
        Assert.Empty(plan.Skipped);
    }

    // Scenario: RPC-006/S-09 섞은 예시에서 DLL과 Windows가 각자의 규칙만 쓴다
    [Fact]
    [Trait("Scenario", "RPC-006/S-09")]
    public void Create_MixedExample_PlansOnlyWindowsTargetRulesAtTheirFilePositions()
    {
        // Given
        var normalized = _validator.Normalize(RuleFixtures.Bytes("extra/rpc-target-mixed.json"), RuleKind.RpcRuleSet, RuleFixtures.StandardContext());
        Assert.True(normalized.Accepted, string.Join("; ", normalized.Errors));
        Assert.Equal(RuleFixtures.Text("extra/rpc-target-mixed.canonical.json"), RuleFixtures.CanonicalText(normalized));
        Assert.Equal(RuleFixtures.Text("extra/rpc-target-mixed.hash"), RuleFixtures.HashText(normalized.Hash));
        // When
        var plan = PlatformFilterPlanner.Create(normalized.CanonicalBytes, windowsAcceptsOpnum: true);
        // Then
        Assert.Equal(
            [
                $"allow 3 uuid={Reg} ip=10.0.70.5 (rules[2])",
                $"block 2 uuid={Efs} protocol=remote (rules[1])",
                $"block 1 uuid={Reg} protocol=ncacn_ip_tcp (rules[3])",
            ],
            plan.Decisions.Select(filter => $"{filter.Line[..filter.Line.IndexOf(" | ", StringComparison.Ordinal)]} ({filter.Description})"));
        Assert.Empty(plan.Skipped);
    }
}
