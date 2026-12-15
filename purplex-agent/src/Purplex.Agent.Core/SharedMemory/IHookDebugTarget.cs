namespace Purplex.Agent.Core.SharedMemory;

/// <summary>실행 중에 debug 모드가 바뀌면 DLL에 다시 알리는 포트(DIAG-001 BR-4).</summary>
public interface IHookDebugTarget
{
    void PublishDebugFlag();
}
