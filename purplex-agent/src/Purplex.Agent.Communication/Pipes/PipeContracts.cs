namespace Purplex.Agent.Communication.Pipes;

/// <summary>이벤트 파이프를 하나 만든다. 만들지 못하면 IOException 또는 ChannelOpenException.</summary>
public interface IEventPipePort
{
    IEventPipeListener Create();
}

/// <summary>파이프 인스턴스 하나. 연결을 기다리고, 읽고, 끊는다.</summary>
public interface IEventPipeListener : IDisposable
{
    Task WaitForConnectionAsync(CancellationToken cancellationToken);

    /// <summary>읽은 바이트 수. 0이면 상대가 끊었다.</summary>
    Task<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken);

    void Disconnect();
}

/// <summary>파이프 서버가 받은 줄과 연결 변화를 받는 쪽.</summary>
public interface IPipeServerObserver
{
    void LineReceived(ReadOnlyMemory<byte> line);

    void ConnectionChanged(bool connected);
}

public enum PipeServerState
{
    Starting,
    RetryWaiting,
    WaitingForConnection,
    Connected,
    Stopped,
}
