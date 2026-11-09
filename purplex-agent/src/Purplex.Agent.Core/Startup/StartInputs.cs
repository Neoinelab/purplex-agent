using Purplex.Agent.Core.Settings;

namespace Purplex.Agent.Core.Startup;

/// <summary>안전 잠금이 보는 세 값. 에이전트는 프로세스 시작 때 한 번 읽는다(BR-2).</summary>
public sealed record StartInputs(bool IsService, ProtectionMode Mode, string AccountName);

/// <summary>안전 잠금의 판단. 시작하지 않으면 <see cref="InfoLog"/>를 INF로 남기고, 있으면 <see cref="StatusReason"/>을 켠다.</summary>
public sealed record StartDecision(bool ShouldStart, string? InfoLog, string? StatusReason);
