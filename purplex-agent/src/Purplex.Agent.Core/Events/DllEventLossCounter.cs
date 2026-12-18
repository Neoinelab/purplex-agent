namespace Purplex.Agent.Core.Events;

/// <summary>DLL별 누적 이벤트 유실의 증가분을 서비스 실행 동안 합친다(PORTAL-005 BR-1~BR-4).</summary>
public sealed class DllEventLossCounter
{
    private readonly object _gate = new();
    private readonly Dictionary<long, Sample> _samples = [];
    private long _total;

    public long Total => Interlocked.Read(ref _total);

    public void Started(long processId, long timestamp)
    {
        lock (_gate)
        {
            if (!_samples.TryGetValue(processId, out var previous) || timestamp > previous.StartedAt)
            {
                _samples[processId] = new Sample(timestamp, 0, 0);
            }
        }
    }

    public void Observe(long processId, long eventsLost, long otherLost)
    {
        lock (_gate)
        {
            _samples.TryGetValue(processId, out var previous);
            var delta = Increase(eventsLost, previous.EventsLost) + Increase(otherLost, previous.OtherLost);
            _samples[processId] = new Sample(previous.StartedAt, eventsLost, otherLost);
            Interlocked.Add(ref _total, delta);
        }
    }

    private static long Increase(long current, long previous) => current >= previous ? current - previous : current;

    private readonly record struct Sample(long StartedAt, long EventsLost, long OtherLost);
}
