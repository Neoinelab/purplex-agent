using Purplex.Agent.Core.Rules;

namespace Purplex.Agent.Core.Portal.Rules;

/// <summary>조회 응답 입력. Summary는 정규화 결과의 요약(version·UpdatedAt)이고, 정규화하지 못했으면 null이다.</summary>
public sealed record RulePullInput(ReadOnlyMemory<byte> FileBytes, DateTimeOffset FileModified, RuleSummary? Summary, bool RuleUpdated)
{
    public string? UserSidFailure { get; init; }
    /// <summary>조회한 종류의 그 순간 미적용 항목. 하나라도 있으면 응답의 ruleUpdated는 false다(PORTAL-004 BR-23).</summary>
    public IReadOnlyList<NotInjectedItem> NotInjected { get; init; } = [];

    /// <summary>Windows 내장 RPC 필터를 적용하지 못한 이유. 없으면 null이다.</summary>
    public string? FilterFailure { get; init; }

    /// <summary>미적용 항목으로 드러나지 않는 규칙 적용 실패의 이유. 없으면 null이다.</summary>
    public string? ApplyFailure { get; init; }
}
