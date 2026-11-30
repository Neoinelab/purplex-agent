using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Service.Portal;

/// <summary>1초마다 누적 수를 칸에 옮기고, 보낼 때 다섯 숫자를 읽는다(BR-50·BR-51).</summary>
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
    }

    public int Pending => _totals.Pending;

    public void Tick() => _counter.Observe(_clock.GetUtcNow(), _totals.Processed, _totals.Lost);

    public PortalCounts Counts() => _counter.Read(_clock.GetUtcNow());
}
