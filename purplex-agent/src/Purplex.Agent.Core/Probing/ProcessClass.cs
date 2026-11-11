namespace Purplex.Agent.Core.Probing;

/// <summary>RPC 프로세스 하나의 주입 분류(RPC-002 BR-3).</summary>
public enum ProcessClass
{
    Injected,
    Missing,
    Protected,
    Wow64,
    Unreadable,
}
