using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Events;

/// <summary>consumer의 로그와, 예상하지 못한 예외 경고(L414)를 60초에 한 줄로 줄일 때 쓰는 시계(COLL-001 BR-68).</summary>
public sealed record EventConsumerReporting(IAgentLog Log, TimeProvider Clock);
