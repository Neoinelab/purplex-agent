using Purplex.Agent.Core.Enrichment;
using Purplex.Agent.Core.Logging;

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

    /// <summary>처리 수·차단 수(BR-63). 생략하면 아무도 읽지 않는 새 값을 쓴다.</summary>
    public RuntimeCounters Counters { get; init; } = new();

    /// <summary>보호 시작·해제 알림을 받는 곳. 큐 전달과 무관하게 처리 단계에서 바로 알린다(LDAP-002 BR-65). 없으면 알리지 않는다.</summary>
    public IProtectionEventSink? Protection { get; init; }

    /// <summary>알림 호출이 던진 예외를 남기는 로그. 없으면 예외를 조용히 넘긴다.</summary>
    public IAgentLog? Log { get; init; }

    /// <summary>LDAP 차단 이벤트를 Windows 이벤트 로그로 넘기는 곳(PIPE-001 BR-61). 없으면 넘기지 않는다.</summary>
    public IEventLogSink? EventLog { get; init; }

    /// <summary>AD 정보 보강(PIPE-001 BR-48). 없으면 보강하지 않는다.</summary>
    public DirectoryEnricher? Enrichment { get; init; }
}
