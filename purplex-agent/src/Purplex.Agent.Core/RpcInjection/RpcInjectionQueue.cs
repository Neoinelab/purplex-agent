using System.Threading.Channels;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Probing;

namespace Purplex.Agent.Core.RpcInjection;

/// <summary>대기열에서 꺼낸 후보. 합친 알림 중 하나라도 정기 조사가 보냈으면 FromProbe다(PORTAL-004 BR-48).</summary>
internal sealed record RpcCandidate(ProcessEntry Entry, bool FromProbe);

/// <summary>후보가 과하게 쌓이지 않게 하고 대기열의 같은 PID 알림을 합친다.</summary>
internal sealed class RpcInjectionQueue
{
    private readonly object _gate = new();
    private readonly Channel<ProcessEntry> _channel = Channel.CreateBounded<ProcessEntry>(new BoundedChannelOptions(1024)
    {
        SingleReader = true,
        FullMode = BoundedChannelFullMode.Wait,
    });
    // PID마다 정기 조사가 보낸 알림이 섞였는지.
    private readonly Dictionary<int, bool> _pending = [];
    private readonly TimeProvider _clock;
    private readonly IAgentLog _log;
    private DateTimeOffset? _lastWarning;
    private bool _closed;

    public RpcInjectionQueue(TimeProvider clock, IAgentLog log)
    {
        _clock = clock;
        _log = log;
    }

    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _pending.Count;
            }
        }
    }

    public void Offer(RpcCandidate candidate)
    {
        var (entry, fromProbe) = candidate;
        var warn = false;
        lock (_gate)
        {
            if (_closed)
            {
                return;
            }

            if (_pending.TryGetValue(entry.ProcessId, out var alreadyFromProbe))
            {
                _pending[entry.ProcessId] = alreadyFromProbe || fromProbe;
                return;
            }

            if (_channel.Writer.TryWrite(entry))
            {
                _pending.Add(entry.ProcessId, fromProbe);
            }
            else if (_lastWarning is null || _clock.GetUtcNow() - _lastWarning >= TimeSpan.FromSeconds(60))
            {
                _lastWarning = _clock.GetUtcNow();
                warn = true;
            }
        }

        if (warn)
        {
            _log.Warning("RPC 주입 대기열이 가득 차 후보를 버렸습니다");
        }
    }

    public async ValueTask<RpcCandidate> ReadAsync(CancellationToken cancellationToken)
    {
        var entry = await _channel.Reader.ReadAsync(cancellationToken).ConfigureAwait(false);
        lock (_gate)
        {
            _pending.Remove(entry.ProcessId, out var fromProbe);
            return new RpcCandidate(entry, fromProbe);
        }
    }

    public void Close()
    {
        lock (_gate)
        {
            _closed = true;
            _channel.Writer.TryComplete();
            while (_channel.Reader.TryRead(out _))
            {
                // 중지 뒤에는 남은 후보를 실행하지 않는다.
            }

            _pending.Clear();
        }
    }
}
