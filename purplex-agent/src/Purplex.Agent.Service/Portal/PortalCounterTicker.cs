namespace Purplex.Agent.Service.Portal;

/// <summary>1초마다 누적 수를 읽어 칸에 옮긴다(BR-50).</summary>
public sealed class PortalCounterTicker
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);

    private readonly PortalCounterSource _counters;
    private readonly TimeProvider _clock;

    public PortalCounterTicker(PortalCounterSource counters, TimeProvider clock)
    {
        _counters = counters;
        _clock = clock;
    }

    /// <summary>타이머는 부르는 즉시 만들어진다. 멈추면 조용히 끝난다.</summary>
    public async Task RunAsync(CancellationToken stop)
    {
        using var timer = new PeriodicTimer(Interval, _clock);
        try
        {
            while (await timer.WaitForNextTickAsync(stop).ConfigureAwait(false))
            {
                _counters.Tick();
            }
        }
        catch (OperationCanceledException)
        {
            // 멈추라는 요청이다. 정상 종료다.
        }
    }
}
