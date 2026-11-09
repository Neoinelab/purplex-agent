namespace Purplex.Agent.Core.Events;

/// <summary>초당 처리량 제한(BR-83). 0이면 제한이 없다. 1초 창마다 한도까지만 통과시키고 나머지는 실패로 센다.</summary>
public sealed class EventThrottle
{
    private static readonly TimeSpan Window = TimeSpan.FromSeconds(1);

    private readonly object _gate = new();
    private readonly int _maxPerSecond;
    private readonly TimeProvider _clock;
    private DateTimeOffset _windowStart;
    private int _passedInWindow;
    private long _failedCount;

    public EventThrottle(int maxPerSecond, TimeProvider clock)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxPerSecond);
        _maxPerSecond = maxPerSecond;
        _clock = clock;
        _windowStart = clock.GetUtcNow();
    }

    public long FailedCount
    {
        get
        {
            lock (_gate)
            {
                return _failedCount;
            }
        }
    }

    public bool TryPass()
    {
        if (_maxPerSecond == 0)
        {
            return true;
        }

        lock (_gate)
        {
            var now = _clock.GetUtcNow();
            if (now - _windowStart >= Window)
            {
                _windowStart = now;
                _passedInWindow = 0;
            }

            if (_passedInWindow >= _maxPerSecond)
            {
                _failedCount++;
                return false;
            }

            _passedInWindow++;
            return true;
        }
    }
}
