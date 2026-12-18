using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Service.Portal;

/// <summary>매초 처리 수를 옮기고 유실 수는 10초 경계마다 옮긴다(PORTAL-005).</summary>
public sealed class PortalCounterSource
{
    private readonly PortalEventCounter _counter;
    private readonly PortalEventTotals _totals;
    private readonly TimeProvider _clock;

    public PortalCounterSource(PortalEventCounter counter, PortalEventTotals totals, TimeProvider clock)
    {
        _counter = counter;
        _totals = totals;
        _clock = clock;
        _counter.Observe(clock.GetUtcNow(), 0, 0);
    }

    public int Pending => _totals.Pending;

    public void Tick() => _counter.Observe(_clock.GetUtcNow(), _totals.Processed, _totals.Lost);

    public PortalCounts Counts() => _counter.Read(_clock.GetUtcNow());
}
