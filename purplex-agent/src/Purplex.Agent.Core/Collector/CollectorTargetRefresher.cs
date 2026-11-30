using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Core.Collector;

/// <summary>전송 대상을 받는 쪽(Communication의 전송 창구가 구현).</summary>
public interface ICollectorTargetSink
{
    void UseTargets(CollectorChannel channel, IReadOnlyList<string> addresses);
}

public sealed record CollectorTargetSettings(CollectorFallbacks Fallbacks, bool Tls, TimeSpan Period);

public sealed record CollectorTargetPorts(FoundCollectors Found, ICollectorTargetSink Sink, TimeProvider Clock, IAgentLog Log);

/// <summary>
/// 전송 대상 반영(COLL-001 BR-40): 주기마다 BR-33을 다시 계산해 바뀌었을 때만 바꾼다. 대상이 비어 있는 채널은 찾은 목록이 바뀌는 즉시 반영한다.
/// 시작 직후 첫 목록을 한 주기 기다리지 않으려는 것이다. 바뀌면 L401, 비게 되면 L402.
/// </summary>
public sealed class CollectorTargetRefresher : IDisposable
{
    private readonly object _gate = new();
    private readonly CollectorTargetSettings _settings;
    private readonly CollectorTargetPorts _ports;
    private readonly Dictionary<CollectorChannel, IReadOnlyList<string>> _current = new()
    {
        [CollectorChannel.Ldap] = [],
        [CollectorChannel.Rpc] = [],
    };

    private ITimer? _timer;
    private bool _disposed;

    public CollectorTargetRefresher(CollectorTargetSettings settings, CollectorTargetPorts ports)
    {
        _settings = settings;
        _ports = ports;
    }

    public void Start()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_timer is not null)
            {
                return;
            }

            _ports.Found.Changed += OnFoundChanged;
            _timer = _ports.Clock.CreateTimer(_ => Recompute(onlyEmpty: false), null, _settings.Period, _settings.Period);
        }

        Recompute(onlyEmpty: false);
    }

    public IReadOnlyList<string> Current(CollectorChannel channel)
    {
        lock (_gate)
        {
            return _current[channel];
        }
    }

    public void Dispose()
    {
        ITimer? timer;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            timer = _timer;
            _timer = null;
        }

        _ports.Found.Changed -= OnFoundChanged;
        timer?.Dispose();
    }

    private void OnFoundChanged(object? sender, EventArgs e) => Recompute(onlyEmpty: true);

    private void Recompute(bool onlyEmpty)
    {
        // 잠금 안에서 바깥(전송 창구)을 부른다. 주기 타이머와 목록 신호가 겹쳐도 채널마다 반영 순서가 뒤바뀌지 않게 하려는 것이다.
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            foreach (var channel in Enum.GetValues<CollectorChannel>())
            {
                if (!onlyEmpty || _current[channel].Count == 0)
                {
                    Apply(channel);
                }
            }
        }
    }

    private void Apply(CollectorChannel channel)
    {
        var next = CollectorTargetChoice.Choose(_ports.Found.Nodes, _settings.Fallbacks.Of(channel), _settings.Tls);
        if (next.SequenceEqual(_current[channel], StringComparer.Ordinal))
        {
            return;
        }

        _current[channel] = next;
        _ports.Sink.UseTargets(channel, next);
        if (next.Count == 0)
        {
            _ports.Log.Warning(CollectorLogText.NoTargets(channel));
        }
        else
        {
            _ports.Log.Information(CollectorLogText.TargetsChanged(channel, next));
        }
    }
}
