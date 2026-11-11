namespace Purplex.Agent.Communication.Pipes;

/// <summary>RPC 파이프 인스턴스 하나. 연결한 상대 프로세스 번호를 OS에 물을 수 있다(RPC-001 BR-30).</summary>
public interface IRpcPipeListener : IEventPipeListener
{
    /// <summary>얻지 못하면 false이고 errorCode에 OS 오류 코드가 담긴다.</summary>
    bool TryGetClientProcessId(out uint processId, out int errorCode);
}

/// <summary>RPC 파이프 인스턴스를 하나 만든다. 이름은 전체 이름이고 최대 인스턴스 수는 모든 인스턴스에 같다.</summary>
public interface IRpcPipePort
{
    IRpcPipeListener Create(string pipeName, int maxInstances);
}
