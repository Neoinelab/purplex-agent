namespace Purplex.Agent.Core.Tests.Fakes;

/// <summary>테스트가 직접 시간을 옮기는 시계. 타이머와 Task.Delay도 옮긴 시간에 맞춰 깨운다. Communication.Tests도 링크해서 쓴다.</summary>
public sealed class ManualTimeProvider : TimeProvider
{
    private readonly object _gate = new();
    private readonly List<ManualTimer> _timers = [];
    private long _elapsedTicks;
    private DateTimeOffset _now = new(2026, 11, 5, 0, 0, 0, TimeSpan.Zero);

    public int ActiveTimerCount
    {
        get { lock (_gate) { return _timers.Count; } }
    }

    /// <summary>지금 시각부터 <paramref name="span"/> 뒤에 깨어나도록 등록된 타이머가 있는가. 시계를 옮기기 전에 코드가 대기를 시작했는지 관찰하는 용도다.</summary>
    public bool HasTimerDueIn(TimeSpan span) => HasTimerDueAt(GetUtcNow() + span);

    /// <summary>정확히 <paramref name="moment"/>에 깨어나도록 등록된 타이머가 있는가.</summary>
    public bool HasTimerDueAt(DateTimeOffset moment)
    {
        lock (_gate)
        {
            return _timers.Any(timer => timer.DueAt == moment);
        }
    }

    public override DateTimeOffset GetUtcNow()
    {
        lock (_gate)
        {
            return _now;
        }
    }

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    /// <summary>흐른 시간. 실제 시계처럼 시각을 바꿔도(SetUtcNow) 변하지 않는다.</summary>
    public override long GetTimestamp() => Interlocked.Read(ref _elapsedTicks);

    /// <summary>현재 시각을 바로 정한다. 타이머는 깨우지 않는다. 시험을 시작할 때 기준 시각을 맞추는 용도다.</summary>
    public void SetUtcNow(DateTimeOffset value)
    {
        lock (_gate)
        {
            _now = value;
        }
    }

    /// <summary>실제 시계처럼 시스템 시각만 옮긴다. 흐른 시간과, 타이머가 깨어날 때까지 남은 시간은 그대로다.</summary>
    public void ShiftUtcNow(TimeSpan amount)
    {
        lock (_gate)
        {
            _now += amount;
            _timers.ForEach(timer => timer.Shift(amount));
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
            Interlocked.Add(ref _elapsedTicks, step.Ticks);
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

        public DateTimeOffset? DueAt => _dueAt;

        public void Shift(TimeSpan amount) => _dueAt += amount;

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
