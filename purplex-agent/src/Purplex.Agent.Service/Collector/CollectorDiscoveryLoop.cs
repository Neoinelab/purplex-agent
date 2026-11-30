using Purplex.Agent.Core.Collector;

namespace Purplex.Agent.Service.Collector;

/// <summary>목록 다시 묻기 주기. Period가 null이면 시작 때 한 번만 묻는다(COLL-001 BR-35).</summary>
public sealed record CollectorDiscoverySchedule(TimeSpan? Period, TimeProvider Clock);

/// <summary>
/// 서비스 시작 때 한 번, 그 뒤 앞의 묻기가 끝난 때부터 주기마다 Collector 목록을 묻는다(COLL-001 BR-35). 묻기는 동시에 하나만 한다.
/// 묻기 한 번이 끝날 때마다 로그 묶음을 내보내 앞 묻기와 같은 로그를 되풀이하지 않는다(BR-39).
/// 묻기 한 번에서 예외가 나도 반복은 이어진다(BR-84). 멈추면 로그 없이 끝난다(BR-42).
/// </summary>
public sealed class CollectorDiscoveryLoop
{
    private readonly CollectorDiscovery _discovery;
    private readonly CollectorLogBatch _batch;
    private readonly CollectorDiscoverySchedule _schedule;

    public CollectorDiscoveryLoop(CollectorDiscovery discovery, CollectorLogBatch batch, CollectorDiscoverySchedule schedule)
    {
        _discovery = discovery;
        _batch = batch;
        _schedule = schedule;
    }

    public async Task RunAsync(CancellationToken stop)
    {
        try
        {
            while (true)
            {
                await RefreshOnceAsync(stop).ConfigureAwait(false);
                if (_schedule.Period is not { } period)
                {
                    return;
                }

                await Task.Delay(period, _schedule.Clock, stop).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // 서비스가 멈추는 중이다. 진행 중이던 묻기의 로그는 남기지 않는다.
        }
    }

    /// <summary>묻기 한 번. 어떤 예외가 나도 반복을 멈추지 않고 다음 주기에 다시 묻는다(BR-84). 멈춤 취소만 밖으로 보낸다.</summary>
    private async Task RefreshOnceAsync(CancellationToken stop)
    {
        try
        {
            await _discovery.RefreshAsync(stop).ConfigureAwait(false);
        }
        catch (Exception exception) when (!stop.IsCancellationRequested && exception is not OutOfMemoryException)
        {
            _batch.Warning($"Collector 목록을 묻다가 예상하지 못한 예외가 났습니다: {CollectorCause.Unexpected(exception)}");
        }

        _batch.Flush();
    }
}
