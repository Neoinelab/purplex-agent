using System.Threading.Channels;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Probing;

namespace Purplex.Agent.Core.RpcInjection;

/// <summary>대기열에서 꺼낸 후보. 합친 알림 중 하나라도 정기 조사가 보냈으면 FromProbe다(PORTAL-004 BR-48).</summary>
internal sealed record RpcCandidate(ProcessEntry Entry, bool FromProbe);

/// <summary>후보가 과하게 쌓이지 않게 하고 대기열의 같은 PID 알림을 합친다. 처리 중인 PID는 끝날 때까지 다시 내주지 않는다.</summary>
internal sealed class RpcInjectionQueue
{
    private readonly object _gate = new();
    private readonly Channel<ProcessEntry> _channel = Channel.CreateBounded<ProcessEntry>(new BoundedChannelOptions(1024)
    {
        FullMode = BoundedChannelFullMode.Wait,
    });
    // PID마다 정기 조사가 보낸 알림이 섞였는지.
    private readonly Dictionary<int, bool> _pending = [];
    // 처리 중인 PID와 그동안 다시 온 후보. 두 작업이 한 프로세스에 동시에 주입하지 않게 끝난 뒤에 대기열로 돌려보낸다.
    private readonly Dictionary<int, RpcCandidate?> _running = [];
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
                return _pending.Count + _running.Values.Count(again => again is not null);
            }
        }
    }

    public void Offer(RpcCandidate candidate)
    {
        var processId = candidate.Entry.ProcessId;
        bool warn;
        lock (_gate)
        {
            if (_closed)
            {
                return;
            }

            if (_running.TryGetValue(processId, out var again))
            {
                _running[processId] = candidate with { FromProbe = candidate.FromProbe || again is { FromProbe: true } };
                return;
            }

            warn = Enqueue(candidate);
        }

        WarnIfDropped(warn);
    }

    /// <summary>꺼낸 후보는 <see cref="Complete"/>를 부를 때까지 처리 중이다.</summary>
    public async ValueTask<RpcCandidate> ReadAsync(CancellationToken cancellationToken)
    {
        var entry = await _channel.Reader.ReadAsync(cancellationToken).ConfigureAwait(false);
        lock (_gate)
        {
            _pending.Remove(entry.ProcessId, out var fromProbe);
            _running[entry.ProcessId] = null;
            return new RpcCandidate(entry, fromProbe);
        }
    }

    /// <summary>처리를 끝낸다. 대기 중이거나 처리 중인 후보가 하나도 없으면 true.</summary>
    public bool Complete(int processId)
    {
        bool warn;
        bool idle;
        lock (_gate)
        {
            _running.Remove(processId, out var again);
            warn = again is not null && Enqueue(again);
            idle = _pending.Count == 0 && _running.Count == 0;
        }

        WarnIfDropped(warn);
        return idle;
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
            foreach (var processId in _running.Keys.ToList())
            {
                _running[processId] = null;
            }
        }
    }

    // 잠금 안에서 부른다. 후보를 버렸고 경고할 때가 됐으면 true.
    private bool Enqueue(RpcCandidate candidate)
    {
        var (entry, fromProbe) = candidate;
        if (_closed)
        {
            return false;
        }

        if (_pending.TryGetValue(entry.ProcessId, out var alreadyFromProbe))
        {
            _pending[entry.ProcessId] = alreadyFromProbe || fromProbe;
            return false;
        }

        if (_channel.Writer.TryWrite(entry))
        {
            _pending.Add(entry.ProcessId, fromProbe);
            return false;
        }

        var now = _clock.GetUtcNow();
        if (now - _lastWarning < TimeSpan.FromSeconds(60))
        {
            return false;
        }

        _lastWarning = now;
        return true;
    }

    // 로그 쓰기가 느려도 후보를 넣는 쪽이 막히지 않게 잠금 밖에서 남긴다.
    private void WarnIfDropped(bool warn)
    {
        if (warn)
        {
            _log.Warning("RPC 주입 대기열이 가득 차 후보를 버렸습니다");
        }
    }
}
