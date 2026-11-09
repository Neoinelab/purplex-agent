namespace Purplex.Agent.Core.Events;

/// <summary>처리 단계(BR-81)가 쓰는 협력자를 역할별로 묶은 값. 단계마다 필요한 것만 꺼내 쓴다.</summary>
public sealed record EventStages
{
    public required string AgentId { get; init; }

    public required EventThrottle Throttle { get; init; }

    public required IApplyReportHandler Reports { get; init; }

    public required RulesetHashWatch HashWatch { get; init; }

    public required IRuntimeStatusSource Status { get; init; }

    public required IRecentEventSink RecentEvents { get; init; }
}
