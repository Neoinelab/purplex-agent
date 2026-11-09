namespace Purplex.Agent.Core.Rules;

/// <summary>문서 머리말 요약. 거부된 문서는 <see cref="Empty"/>를 쓴다.</summary>
public sealed record RuleSummary(RuleKind Kind, string? Version, int RuleCount)
{
    /// <summary>규칙 묶음 metadata의 갱신 시각(없으면 기본 시각이 채워진 값). 적용 이력에 그대로 기록한다.</summary>
    public DateTimeOffset? UpdatedAt { get; init; }

    /// <summary>거부되어 요약이 없을 때의 값.</summary>
    public static RuleSummary Empty { get; } = new(RuleKind.Any, null, 0);
}
