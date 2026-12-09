namespace Purplex.Agent.Core.Portal.Rules;

/// <summary>
/// 조회 응답 <c>notInjectedReason</c>의 항목 하나(PORTAL-004 BR-21). 속성 순서가 곧 JSON 키 순서다.
/// <see cref="Reason"/>은 <see cref="Applying.NotAppliedReasons"/>의 값이다.
/// </summary>
public sealed record NotInjectedItem
{
    public required string Protection { get; init; }

    public required string Reason { get; init; }

    /// <summary>대상을 정하지 못했으면 null.</summary>
    public long? ProcessId { get; init; }

    public string? ProcessName { get; init; }

    public required int Attempts { get; init; }

    public required string Detail { get; init; }

    public required DateTimeOffset OccurredAt { get; init; }
}
