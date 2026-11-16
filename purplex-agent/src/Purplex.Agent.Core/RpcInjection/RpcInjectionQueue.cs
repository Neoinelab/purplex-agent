using System.Threading.Channels;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Probing;

namespace Purplex.Agent.Core.RpcInjection;

/// <summary>후보가 과하게 쌓이지 않게 하고 대기열의 같은 PID 알림을 합친다.</summary>
internal sealed class RpcInjectionQueue
{
    private readonly object _gate = new();
    private readonly Channel<ProcessEntry> _channel = Channel.CreateBounded<ProcessEntry>(new BoundedChannelOptions(1024)
    {
        SingleReader = true,
        FullMode = BoundedChannelFullMode.Wait,
    });
    private readonly HashSet<int> _pending = [];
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

    public void Offer(ProcessEntry entry)
    {
        var warn = false;
        lock (_gate)
        {
            if (_closed || _pending.Contains(entry.ProcessId))
            {
                return;
            }

            if (_channel.Writer.TryWrite(entry))
            {
                _pending.Add(entry.ProcessId);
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

    public async ValueTask<ProcessEntry> ReadAsync(CancellationToken cancellationToken)
    {
        var entry = await _channel.Reader.ReadAsync(cancellationToken).ConfigureAwait(false);
        lock (_gate)
        {
            _pending.Remove(entry.ProcessId);
        }

        return entry;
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
