using Purplex.Agent.Core.Events;

namespace Purplex.Agent.Communication.Pipes;

/// <summary>
/// 서버 하나의 현재 연결이 보낸 줄을 그 연결의 줄 입구로 넘긴다. 연결 PID를 알기 전이나 끊긴 뒤에 온 줄은 버린다.
/// 서버마다 하나씩 만들고 그 서버의 흐름에서만 부르므로 잠금이 없다.
/// </summary>
internal sealed class RpcLineRouter : IPipeServerObserver
{
    private readonly IRpcConnectionSource _source;
    private IRpcLineSink? _sink;

    public RpcLineRouter(IRpcConnectionSource source)
    {
        _source = source;
    }

    public void Attach(uint processId) => _sink = _source.OpenConnection(processId);

    public void LineReceived(ReadOnlyMemory<byte> line) => _sink?.Accept(line.Span);

    public void ConnectionChanged(bool connected)
    {
        if (!connected)
        {
            _sink = null;
        }
    }
}
