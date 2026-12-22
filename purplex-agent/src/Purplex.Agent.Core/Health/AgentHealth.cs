using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Health;

/// <summary>판정 한 번의 결과(HEALTH-001 4.2절의 필드 35개와 지표 값). 상태 파일과 지표가 같은 순간의 값을 보이게 한다.</summary>
public sealed record AgentHealth
{
    public int FormatVersion { get; init; } = 1;

    public string AgentId { get; init; } = string.Empty;

    public DateTimeOffset Timestamp { get; init; }

    public int IntervalSec { get; init; }

    public string Status { get; init; } = string.Empty;

    public string Message { get; init; } = string.Empty;

    public IReadOnlyList<string> Reasons { get; init; } = [];

    public DateTimeOffset StartedAt { get; init; }

    public long UptimeSec { get; init; }

    public long PendingQueueCount { get; init; }

    public double QueueSizeMb { get; init; }

    public long EventsPerSecond { get; init; }

    public long EventsPerMinute { get; init; }

    public long EventsPerHour { get; init; }

    public long AcceptedPerDay { get; init; }

    public long FailedCount { get; init; }

    public long TotalProcessed { get; init; }

    public long AllowedCount { get; init; }

    public long BlockedCount { get; init; }

    public DateTimeOffset? LastEventAt { get; init; }

    public int LdapRuleCount { get; init; }

    public string LdapRuleVersion { get; init; } = string.Empty;

    public int RpcRuleCount { get; init; }

    public string RpcRuleVersion { get; init; } = string.Empty;

    public DateTimeOffset? LastRuleDeployedAt { get; init; }

    public double CpuUsage { get; init; }

    public double MemoryUsage { get; init; }

    public double DiskUsage { get; init; }

    public bool DebugMode { get; init; }

    public bool DllInjected { get; init; }

    public bool GrpcConnected { get; init; }

    public bool PortalConnected { get; init; }

    public int RpcInjectedCount { get; init; }

    public int RpcMissingCount { get; init; }

    /// <summary>지금 에이전트의 로그 수준 글자(DEBUG·INFO·WARN·ERROR). 포털 heartbeat와 같은 글자다.</summary>
    public AgentLogLevel LogLevel { get; init; } = AgentLogLevel.Information;

    /// <summary>상태 파일에는 쓰지 않고 지표 응답만 쓴다(BR-47).</summary>
    public HealthMetricFigures Metrics { get; init; } = HealthMetricFigures.Zero;
}
