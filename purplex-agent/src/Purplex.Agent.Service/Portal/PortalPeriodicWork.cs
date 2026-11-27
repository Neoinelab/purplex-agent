using Purplex.Agent.Service.Portal.Collectors;

namespace Purplex.Agent.Service.Portal;

/// <summary>배경 일들을 함께 시작한다: 숫자 세기, heartbeat(주기 일), 시작 때 한 번의 Collector 목록 묻기(PORTAL-003 BR-51).</summary>
public sealed class PortalPeriodicWork
{
    private readonly PortalCounterTicker _counters;
    private readonly PortalHeartbeatTicker _heartbeats;
    private readonly CollectorListTask _collectors;

    public PortalPeriodicWork(PortalCounterTicker counters, PortalHeartbeatTicker heartbeats, CollectorListTask collectors)
    {
        _counters = counters;
        _heartbeats = heartbeats;
        _collectors = collectors;
    }

    /// <summary>두 타이머는 이 호출이 돌아올 때 이미 만들어져 있다. 목록 묻기는 기다리지 않고 배경에서 한 번 돈다.</summary>
    public Task Start(CancellationToken stop)
    {
        _ = _collectors.RunAsync(stop);
        return Task.WhenAll(_counters.RunAsync(stop), _heartbeats.RunAsync(stop));
    }
}
