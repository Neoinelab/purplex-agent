namespace Purplex.Agent.Service.Portal;

/// <summary>켜진 보호의 누적 수 원천(BR-50~BR-54). 켜지지 않은 보호는 원천에 넣지 않아 0으로 센다.</summary>
public sealed class PortalEventTotals
{
    private readonly Func<long> _processed;
    private readonly Func<long> _lost;
    private readonly Func<int> _pending;

    public PortalEventTotals(Func<long> processed, Func<long> lost, Func<int> pending)
    {
        _processed = processed;
        _lost = lost;
        _pending = pending;
    }

    public long Processed => _processed();

    public long Lost => _lost();

    public int Pending => _pending();
}
