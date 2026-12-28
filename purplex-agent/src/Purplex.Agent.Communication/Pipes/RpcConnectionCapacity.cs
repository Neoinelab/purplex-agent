using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Communication.Pipes;

/// <summary>
/// 모든 파이프 서버의 연결 수를 함께 세어 빈자리가 없어지면 알린다. 자리를 얻지 못한 DLL은 버린 이벤트 수도 보내지 못하므로
/// 이 경고가 없으면 유실을 알 방법이 없다.
/// </summary>
internal sealed class RpcConnectionCapacity
{
    // 가득 찬 근처에서 프로세스가 드나들면 같은 경고가 되풀이되므로 간격을 둔다.
    private static readonly TimeSpan WarningInterval = TimeSpan.FromMinutes(10);

    private readonly object _gate = new();
    private readonly RpcPipeServerOptions _options;
    private int _connected;
    private DateTimeOffset? _lastWarning;

    public RpcConnectionCapacity(RpcPipeServerOptions options)
    {
        _options = options;
    }

    /// <summary>서버 하나의 연결 변화를 세면서 원래 받는 쪽에 그대로 넘긴다.</summary>
    public IPipeServerObserver Watch(IPipeServerObserver inner) => new CountedObserver(this, inner);

    private void Change(bool connected)
    {
        lock (_gate)
        {
            _connected += connected ? 1 : -1;
            var now = _options.Clock.GetUtcNow();
            if (!connected || _connected < _options.MaxInstances || now - _lastWarning < WarningInterval)
            {
                return;
            }

            _lastWarning = now;
        }

        _options.CapacityLog.Warning(
            $"RPC 이벤트 파이프 연결 {_options.MaxInstances}개를 모두 쓰고 있습니다. 더 연결하려는 프로세스의 이벤트와 적용 보고가 빠질 수 있습니다. "
            + "RpcPipeMaxInstances를 늘리세요 (최대 254)");
    }

    private sealed class CountedObserver(RpcConnectionCapacity owner, IPipeServerObserver inner) : IPipeServerObserver
    {
        public void LineReceived(ReadOnlyMemory<byte> line) => inner.LineReceived(line);

        public void ConnectionChanged(bool connected)
        {
            owner.Change(connected);
            inner.ConnectionChanged(connected);
        }
    }
}
