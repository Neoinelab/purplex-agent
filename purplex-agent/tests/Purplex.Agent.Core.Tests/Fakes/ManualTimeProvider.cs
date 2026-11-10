namespace Purplex.Agent.Core.Tests.Fakes;

/// <summary>테스트가 직접 시간을 옮기는 시계. 타이머와 Task.Delay도 옮긴 시간에 맞춰 깨운다. Communication.Tests도 링크해서 쓴다.</summary>
public sealed class ManualTimeProvider : TimeProvider
{
    private readonly object _gate = new();
    private readonly List<ManualTimer> _timers = [];
    private DateTimeOffset _now = new(2026, 11, 5, 0, 0, 0, TimeSpan.Zero);

    public int ActiveTimerCount
    {
        get { lock (_gate) { return _timers.Count; } }
    }

    public override DateTimeOffset GetUtcNow()
    {
        lock (_gate)
        {
            return _now;
        }
    }

    /// <summary>시간을 옮긴다. 1초씩 나눠 옮기고, 깨어난 코드가 새 타이머를 만들 틈을 매번 준다.</summary>
    public void Advance(TimeSpan amount)
    {
        var remaining = amount;
        while (remaining > TimeSpan.Zero)
        {
            var step = remaining > TimeSpan.FromSeconds(1) ? TimeSpan.FromSeconds(1) : remaining;
            remaining -= step;
            var fired = FireDue(step);
            if ((fired || amount <= TimeSpan.FromMinutes(1)) && amount > TimeSpan.FromMilliseconds(1500))
            {
                Thread.Sleep(15);
            }
        }
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new ManualTimer(this, callback, state);
        timer.Change(dueTime, period);
        lock (_gate)
        {
            _timers.Add(timer);
        }

        return timer;
    }

    private bool FireDue(TimeSpan step)
    {
        List<ManualTimer> due;
        lock (_gate)
        {
            _now += step;
            due = _timers.Where(timer => timer.IsDue(_now)).ToList();
        }

        foreach (var timer in due)
        {
            timer.Fire(GetUtcNow());
        }

        return due.Count > 0;
    }

    private sealed class ManualTimer : ITimer
    {
        private readonly ManualTimeProvider _owner;
        private readonly TimerCallback _callback;
        private readonly object? _state;
        private DateTimeOffset? _dueAt;
        private TimeSpan _period = Timeout.InfiniteTimeSpan;

        public ManualTimer(ManualTimeProvider owner, TimerCallback callback, object? state)
        {
            _owner = owner;
            _callback = callback;
            _state = state;
        }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            lock (_owner._gate)
            {
                _period = period;
                _dueAt = dueTime == Timeout.InfiniteTimeSpan ? null : _owner._now + dueTime;
            }

            return true;
        }

        public bool IsDue(DateTimeOffset now) => _dueAt is { } due && due <= now;

        public void Fire(DateTimeOffset now)
        {
            lock (_owner._gate)
            {
                _dueAt = _period == Timeout.InfiniteTimeSpan || _period == TimeSpan.Zero ? null : now + _period;
            }

            _callback(_state);
        }

        public void Dispose()
        {
            lock (_owner._gate)
            {
                _dueAt = null;
                _owner._timers.Remove(this);
            }
        }

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
