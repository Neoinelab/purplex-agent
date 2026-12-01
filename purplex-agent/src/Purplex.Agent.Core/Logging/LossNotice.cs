namespace Purplex.Agent.Core.Logging;

/// <summary>
/// 잃은 수를 모아 60초에 한 줄로 알린다(PIPE-001 L501·L512·L517). 지난 줄에서 60초가 지났으면(처음이면) 지연 0 타이머를 걸고,
/// 울릴 때 그때까지 모은 수를 한 줄로 넘긴다. 60초 안에 잃은 수는 모았다가 60초가 지난 뒤의 다음 잃음 때 함께 넘긴다.
/// 타이머로 미루는 까닭은 한꺼번에 잃은 묶음을 한 줄로 합치려는 것이다.
/// </summary>
internal sealed class LossNotice : IDisposable
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(60);

    private readonly object _gate = new();
    private readonly TimeProvider _clock;
    private readonly Action<long, string?> _emit;
    private long _count;
    private string? _cause;
    private DateTimeOffset? _lastLine;
    private ITimer? _timer;
    private bool _disposed;

    public LossNotice(TimeProvider clock, Action<long, string?> emit)
    {
        _clock = clock;
        _emit = emit;
    }

    /// <summary>잃은 수를 더한다. cause가 있으면 마지막 원인으로 둔다.</summary>
    public void Add(long count, string? cause = null)
    {
        lock (_gate)
        {
            _count += count;
            _cause = cause ?? _cause;
            if (_timer is not null || _disposed)
            {
                return;
            }

            var now = _clock.GetUtcNow();
            if (_lastLine is { } last && now - last < Interval)
            {
                return;
            }

            _timer = _clock.CreateTimer(_ => Fire(), null, TimeSpan.Zero, Timeout.InfiniteTimeSpan);
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _timer?.Dispose();
            _timer = null;
        }
    }

    private void Fire()
    {
        long count;
        string? cause;
        lock (_gate)
        {
            count = _count;
            cause = _cause;
            _count = 0;
            _lastLine = _clock.GetUtcNow();
            _timer?.Dispose();
            _timer = null;
        }

        if (count > 0)
        {
            _emit(count, cause);
        }
    }
}
