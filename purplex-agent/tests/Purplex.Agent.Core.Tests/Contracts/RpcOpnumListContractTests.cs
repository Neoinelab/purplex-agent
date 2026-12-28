using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Infrastructure.Rules;

namespace Purplex.Agent.Core.Tests.Contracts;

/// <summary>계약: 네이티브 purplex-rules-tests와 같은 contracts/rules/extra/rpc-opnum-list* 예시를 C# 래퍼와 필터 계획이 읽는다. 실제 purplex-rules.dll을 쓴다.</summary>
public sealed class RpcOpnumListContractTests : IDisposable
{
    private const string Scm = "uuid=367abb81-9844-35f1-ad32-98f038001003";
    private const string Reg = "uuid=338cd001-2244-31f1-aaaa-900038001003";

    private readonly NativeRuleDocumentValidator _validator = new(AppContext.BaseDirectory, rejectBannedRules: false);

    public void Dispose() => _validator.Dispose();

    // Scenario: RPC-008/S-08 opnum 목록 예시는 기록된 바이트와 해시와 필터 계획을 낸다
    [Fact]
    [Trait("Scenario", "RPC-008/S-08")]
    public void OpnumListExample_HasRecordedBytesHashAndPlanLines()
    {
        // Given
        var document = RuleFixtures.Bytes("extra/rpc-opnum-list.json");
        // When
        var normalized = _validator.Normalize(document, RuleKind.RpcRuleSet, RuleFixtures.StandardContext());
        // Then
        Assert.True(normalized.Accepted, string.Join("; ", normalized.Errors));
        Assert.Equal(RuleFixtures.Text("extra/rpc-opnum-list.canonical.json"), RuleFixtures.CanonicalText(normalized));
        Assert.Equal(RuleFixtures.Text("extra/rpc-opnum-list.hash"), RuleFixtures.HashText(normalized.Hash));
        Assert.Empty(normalized.Lookups);

        var plan = PlatformFilterPlanner.Create(normalized.CanonicalBytes, windowsAcceptsOpnum: true);
        string[] expected =
        [
            $"block 3 {Scm} opnum=19 protocol=ncacn_np | 서비스 제어 차단",
            $"block 3 {Scm} opnum=12 protocol=ncacn_np | 서비스 제어 차단",
            $"block 3 {Scm} opnum=24 protocol=ncacn_np | 서비스 제어 차단",
            $"block 2 {Reg} protocol=ncacn_ip_tcp | 원격 레지스트리 차단",
            "block 1 uuid=86d35949-83c9-4044-b424-db363231fd0c opnum=1 | 예약 작업 등록 차단",
            $"audit 3 {Scm} opnum=19 protocol=ncacn_np | 서비스 제어 차단",
            $"audit 3 {Scm} opnum=12 protocol=ncacn_np | 서비스 제어 차단",
            $"audit 3 {Scm} opnum=24 protocol=ncacn_np | 서비스 제어 차단",
            $"audit 2 {Reg} protocol=ncacn_ip_tcp | 원격 레지스트리 차단",
        ];
        Assert.Equal(expected, plan.Decisions.Concat(plan.Audits).Select(filter => filter.Line));
        Assert.Empty(plan.Skipped);
    }

    // Scenario: RPC-008/S-09 틀린 opnum 목록 예시는 기록된 오류를 모두 순서대로 낸다
    [Fact]
    [Trait("Scenario", "RPC-008/S-09")]
    public void RejectedOpnumListExample_HasEveryRecordedErrorInOrder()
    {
        // Given
        var recorded = RuleFixtures.Lines("extra/rpc-opnum-list-rejected.errors.txt");
        Assert.Equal(8, recorded.Count);
        // When
        var result = _validator.Validate(RuleFixtures.Bytes("extra/rpc-opnum-list-rejected.json"), RuleKind.RpcRuleSet);
        // Then
        Assert.False(result.Accepted);
        Assert.Equal(recorded, result.Errors);
    }
}
