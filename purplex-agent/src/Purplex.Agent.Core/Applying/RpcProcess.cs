namespace Purplex.Agent.Core.Applying;

/// <summary>RPC DLL이 들어 있는 프로세스 하나. 이름이 같아도 PID가 다르면 다른 프로세스다.</summary>
public sealed record RpcProcess(string Name, long ProcessId);
