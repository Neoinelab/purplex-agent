namespace Purplex.Agent.Service.Tests.Support;

/// <summary>
/// 시험 시계를 그대로 쓰되, 목록 묻기 반복이 건 대기가 언제 깨어나는지 기록하는 시계(COLL-001 S-23).
/// 같은 시각에 깨어나는 다른 타이머(전송 대상 반영 등)와 섞이지 않게 묻기 반복의 대기만 따로 본다.
/// </summary>
public sealed class WatchedDiscoveryClock : TimeProvider
{
    private readonly TimeProvider _inner;
    private readonly List<DateTimeOffset> _wakeUps = [];

    public WatchedDiscoveryClock(TimeProvider inner)
    {
        _inner = inner;
    }

    /// <summary>묻기 반복이 건 대기가 깨어날 시각. 건 순서대로.</summary>
    public IReadOnlyList<DateTimeOffset> WakeUps
    {
        get { lock (_wakeUps) { return [.. _wakeUps]; } }
    }

    public override TimeZoneInfo LocalTimeZone => _inner.LocalTimeZone;

    public override long TimestampFrequency => _inner.TimestampFrequency;

    public override DateTimeOffset GetUtcNow() => _inner.GetUtcNow();

    public override long GetTimestamp() => _inner.GetTimestamp();

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = _inner.CreateTimer(callback, state, dueTime, period);
        lock (_wakeUps)
        {
            _wakeUps.Add(_inner.GetUtcNow() + dueTime);
        }

        return timer;
    }
}
