namespace Purplex.Agent.Core.Events;

/// <summary>보호 시작·해제 이벤트에 붙이는 에이전트 상태(BR-85).</summary>
public sealed record StatusAttachment(int RuleCount, long UptimeSeconds, long ProcessedCount, long BlockedCount);
