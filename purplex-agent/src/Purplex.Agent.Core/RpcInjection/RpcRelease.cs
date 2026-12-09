using Purplex.Agent.Core.Applying;

namespace Purplex.Agent.Core.RpcInjection;

/// <summary>DLL이 스스로 빠졌다는 보고 하나. 이유는 DLL이 보낸 글자 그대로다(PORTAL-004 BR-52).</summary>
public sealed record RpcRelease(RpcProcess Process, string Reason, DateTimeOffset At);
