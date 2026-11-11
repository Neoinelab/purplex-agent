namespace Purplex.Agent.Core.Events;

/// <summary>RPC 수신 버퍼(일반 이벤트)와 관리 버퍼의 용량.</summary>
public sealed record RpcIntakeLimits(int ReceiveCapacity, int ManagementCapacity);
