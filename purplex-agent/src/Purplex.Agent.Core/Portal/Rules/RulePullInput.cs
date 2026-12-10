using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Core.Portal.Rules;

/// <summary>조회 응답 입력. Summary는 정규화 결과의 요약(version·UpdatedAt)이고, 정규화하지 못했으면 null이다.</summary>
public sealed record RulePullInput(ReadOnlyMemory<byte> FileBytes, DateTimeOffset FileModified, RuleSummary? Summary, bool RuleUpdated)
{
    /// <summary>조회한 종류의 그 순간 미적용 항목. 하나라도 있으면 응답의 ruleUpdated는 false다(PORTAL-004 BR-23).</summary>
    public IReadOnlyList<NotInjectedItem> NotInjected { get; init; } = [];
}
