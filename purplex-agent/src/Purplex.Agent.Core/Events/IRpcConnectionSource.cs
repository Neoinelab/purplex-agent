namespace Purplex.Agent.Core.Events;

/// <summary>연결이 맺어질 때마다 그 연결 전용 줄 받는 곳을 만들어 준다. 연결 PID는 OS가 알려 준 상대 프로세스 번호다(RPC-001 BR-30).</summary>
public interface IRpcConnectionSource
{
    IRpcLineSink OpenConnection(uint processId);
}
