using Purplex.Agent.Core.Collector;

namespace Purplex.Agent.Service.Collector;

/// <summary>
/// 포털 배경 일과 함께 Collector 목록 묻기와 전송 대상 반영을 시작한다(COLL-001 BR-35·BR-40). 멈춤 토큰이 취소되면 둘 다 멈춘다(BR-78 1단계).
/// 전송 대상 반영은 Collector 전송 창구가 조립된 호스트(보호가 하나라도 시작된 서비스 모드)에만 있다.
/// </summary>
public sealed class CollectorWork
{
    private readonly CollectorDiscoveryLoop _discovery;
    private readonly CollectorTargetRefresher? _targets;

    public CollectorWork(CollectorDiscoveryLoop discovery, CollectorTargetRefresher? targets = null)
    {
        _discovery = discovery;
        _targets = targets;
    }

    /// <summary>기다리지 않는다. 서비스 시작은 Collector 연결이나 목록 묻기를 기다리지 않는다(BR-77).</summary>
    public void Start(CancellationToken stop)
    {
        if (_targets is { } targets)
        {
            targets.Start();
            stop.Register(targets.Dispose);
        }

        _ = _discovery.RunAsync(stop);
    }
}
