using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Events;

/// <summary>RPC 처리 단계(RPC-001 BR-34)가 쓰는 협력자를 역할별로 묶은 값. LDAP과 달리 recent-events 기록과 보호 알림은 없다(BR-40).</summary>
public sealed record RpcEventStages
{
    public required string AgentId { get; init; }

    public required EventThrottle Throttle { get; init; }

    public required IRpcReportHandler Reports { get; init; }

    public required RulesetHashWatch HashWatch { get; init; }

    public required IRuntimeStatusSource Status { get; init; }

    /// <summary>처리 수·차단 수(BR-39). 빠뜨리면 상태 응답의 수가 조용히 0이 되므로 반드시 넘긴다.</summary>
    public required RuntimeCounters Counters { get; init; }

    /// <summary>적용 보고 처리가 던진 예외를 남기는 로그. 빠뜨리면 예외가 조용히 사라지므로 반드시 넘긴다.</summary>
    public required IAgentLog Log { get; init; }

    /// <summary>dll_counters 경고를 남기는 로그. 운영 조립은 종류별 60초 제한이 걸린 로그를 넘긴다(RPC-003 BR-75, RPC-001 BR-66).</summary>
    public required IAgentLog CounterLog { get; init; }
}
