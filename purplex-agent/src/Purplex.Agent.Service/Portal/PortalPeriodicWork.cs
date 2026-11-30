using Purplex.Agent.Service.Collector;

namespace Purplex.Agent.Service.Portal;

/// <summary>배경 일들을 함께 시작한다: 숫자 세기, heartbeat(주기 일), Collector 목록 묻기와 전송 대상 반영(PORTAL-003 BR-51, COLL-001 BR-35·BR-40).</summary>
public sealed class PortalPeriodicWork
{
    private readonly PortalCounterTicker _counters;
    private readonly PortalHeartbeatTicker _heartbeats;
    private readonly CollectorWork _collectors;

    public PortalPeriodicWork(PortalCounterTicker counters, PortalHeartbeatTicker heartbeats, CollectorWork collectors)
    {
        _counters = counters;
        _heartbeats = heartbeats;
        _collectors = collectors;
    }

    /// <summary>두 타이머는 이 호출이 돌아올 때 이미 만들어져 있다. Collector 일은 기다리지 않고 배경에서 돈다.</summary>
    public Task Start(CancellationToken stop)
    {
        _collectors.Start(stop);
        return Task.WhenAll(_counters.RunAsync(stop), _heartbeats.RunAsync(stop));
    }
}
