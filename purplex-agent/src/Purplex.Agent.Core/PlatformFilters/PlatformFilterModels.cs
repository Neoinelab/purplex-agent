namespace Purplex.Agent.Core.PlatformFilters;

/// <summary>Windows 필터 조건 하나. 값 표기는 RPC-005 4.3절을 따른다.</summary>
public sealed record WindowsCondition(WindowsConditionField Field, WindowsComparison Comparison, string Value);

/// <summary>필터로 만들지 않은 규칙. <paramref name="RuleLocation"/>은 <c>rules[1]</c> 꼴이다.</summary>
public sealed record SkippedRule(string RuleName, string RuleLocation, SkipReason Reason);

/// <summary>계획에 든 필터 하나. 판정 필터와 기록 필터가 같은 모양이다.</summary>
public sealed record PlannedFilter
{
    public required PlatformFilterKind Kind { get; init; }

    public required ulong Weight { get; init; }

    public required PlatformFilterAction Action { get; init; }

    public required PlatformSublayer Sublayer { get; init; }

    public ulong RawContext { get; init; }

    public required MappedConditions Mapped { get; init; }

    public IReadOnlyList<WindowsCondition> Conditions => Mapped.Windows;

    public required string RuleName { get; init; }

    public required string RuleLocation { get; init; }

    public required string DisplayName { get; init; }

    public required string Description { get; init; }

    /// <summary><c>allow 3 uuid=.. ip=.. | 이름</c>. 시험과 <c>filters</c> 출력이 같은 글자를 쓴다.</summary>
    public string Line => $"{KindText} {Weight} {Mapped.Text} | {RuleName}";

    private string KindText => Kind switch
    {
        PlatformFilterKind.Allow => "allow",
        PlatformFilterKind.Block => "block",
        _ => "audit",
    };
}

/// <summary>필터 계획. 같은 입력이면 늘 같다(BR-4).</summary>
public sealed record PlatformFilterPlan(
    IReadOnlyList<PlannedFilter> Decisions,
    IReadOnlyList<PlannedFilter> Audits,
    IReadOnlyList<SkippedRule> Skipped)
{
    /// <summary>정규화 문서의 규칙 수(로그 L1에 쓴다).</summary>
    public int RuleCount { get; init; }
}
