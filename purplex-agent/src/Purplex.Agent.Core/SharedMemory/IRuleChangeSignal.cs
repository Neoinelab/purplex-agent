namespace Purplex.Agent.Core.SharedMemory;

/// <summary>규칙이 바뀌었음을 DLL에 알리는 포트(이름 있는 이벤트 켜기).</summary>
public interface IRuleChangeSignal
{
    void Notify();
}
