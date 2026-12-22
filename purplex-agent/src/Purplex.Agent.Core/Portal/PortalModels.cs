using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Portal;

/// <summary>모든 메시지 봉투에 들어가는 에이전트 정보(BR-28·BR-29·BR-43).</summary>
public sealed record PortalIdentity(string AgentId, string AgentIp, string StartedAt);

/// <summary>heartbeat·health가 보여 주는 다섯 숫자(BR-51).</summary>
public sealed record PortalCounts(long EventsPerSecond, long EventsPerMinute, long EventsPerHour, long AcceptedPerDay, long FailedCountHour);

/// <summary>보내는 순간의 상태 사유·숫자·로그 수준. 사유는 FR-HEALTH-02 순서대로 받는다.</summary>
public sealed record PortalReport(IReadOnlyList<string> Reasons, PortalCounts Counts, int PendingQueueCount, AgentLogLevel LogLevel);

/// <summary>0~100 백분율 세 개(BR-48).</summary>
public sealed record PortalUsage(double Cpu, double Disk, double Memory);
