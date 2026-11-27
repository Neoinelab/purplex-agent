namespace Purplex.Agent.Service.Portal;

/// <summary>heartbeat를 세는 주기와 시계. 시험이 가짜 시계로 시간을 옮길 수 있게 시계를 함께 둔다.</summary>
public sealed record PortalHeartbeatSchedule
{
    public required TimeSpan Interval { get; init; }

    public required TimeProvider Clock { get; init; }
}

/// <summary>서비스 시작부터 주기마다 heartbeat 차례를 센다. 연결이 없으면 그 차례를 건너뛴다(BR-44).</summary>
public sealed class PortalHeartbeatTicker
{
    private readonly PortalSessionHolder _holder;
    private readonly PortalOutgoing _outgoing;
    private readonly PortalHeartbeatSchedule _schedule;

    public PortalHeartbeatTicker(PortalSessionHolder holder, PortalOutgoing outgoing, PortalHeartbeatSchedule schedule)
    {
        _holder = holder;
        _outgoing = outgoing;
        _schedule = schedule;
    }

    /// <summary>타이머는 부르는 즉시 만들어진다. 멈추면 조용히 끝난다.</summary>
    public async Task RunAsync(CancellationToken stop)
    {
        using var timer = new PeriodicTimer(_schedule.Interval, _schedule.Clock);
        try
        {
            while (await timer.WaitForNextTickAsync(stop).ConfigureAwait(false))
            {
                await SendIfConnectedAsync(stop).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // 멈추라는 요청이다. 정상 종료다.
        }
    }

    private async Task SendIfConnectedAsync(CancellationToken stop)
    {
        if (_holder.Current is { IsAlive: true } session)
        {
            await session.SendOrFailAsync(_outgoing.Heartbeat(session.Identity), stop).ConfigureAwait(false);
        }
    }
}
