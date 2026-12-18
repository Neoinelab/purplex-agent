namespace Purplex.Agent.Core.Events;

/// <summary>
/// 처리 수와 차단 수(BR-63). 초당 처리량 제한을 통과한 일반 이벤트만 센다. 관리 이벤트는 세지 않고, 서비스가 시작되면 0이다.
/// 처리 스레드가 쓰고 상태 읽기가 다른 스레드에서 읽으므로 원자적으로 올린다.
/// </summary>
public sealed class RuntimeCounters
{
    private readonly TimeProvider? _clock;
    private long _processed;
    private long _blocked;
    private long _lastProcessedTicks;

    /// <summary>시계가 없으면 마지막 처리 시각을 재지 않는다(<see cref="LastProcessedAt"/>은 늘 null).</summary>
    public RuntimeCounters()
    {
    }

    /// <summary>마지막 처리 시각을 이 시계로 잰다(HEALTH-001 4.2절 lastEventAt).</summary>
    public RuntimeCounters(TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        _clock = clock;
    }

    public DllEventLossCounter DllLosses { get; } = new();

    public long Processed => Interlocked.Read(ref _processed);

    public long Blocked => Interlocked.Read(ref _blocked);

    /// <summary>처리 수에 마지막으로 들어간 이벤트의 시각. 아직 없으면 null.</summary>
    public DateTimeOffset? LastProcessedAt =>
        Interlocked.Read(ref _lastProcessedTicks) is var ticks and > 0 ? new DateTimeOffset(ticks, TimeSpan.Zero) : null;

    public void RecordGeneral(bool blocked)
    {
        if (_clock is not null)
        {
            Interlocked.Exchange(ref _lastProcessedTicks, _clock.GetUtcNow().UtcTicks);
        }

        Interlocked.Increment(ref _processed);
        if (blocked)
        {
            Interlocked.Increment(ref _blocked);
        }
    }
}
