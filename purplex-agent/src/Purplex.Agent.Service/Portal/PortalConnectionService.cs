using Microsoft.Extensions.Hosting;

namespace Purplex.Agent.Service.Portal;

/// <summary>
/// 포털 연결을 배경에서 시작하고(서비스 시작을 기다리게 하지 않는다, BR-62·BR-63), 멈출 때 보호 경로보다 먼저 멈춘다(BR-55).
/// 호스트는 등록의 반대 순서로 멈추므로 보호 시작 경로 서비스보다 나중에 등록한다.
/// </summary>
public sealed class PortalConnectionService : IHostedService, IDisposable
{
    private readonly PortalStartSequence _start;
    private readonly PortalPeriodicWork _work;
    private readonly PortalShutdown _shutdown;
    private readonly CancellationTokenSource _stop = new();
    private Task<PortalSession?>? _running;
    private bool _started;

    public PortalConnectionService(PortalStartSequence start, PortalPeriodicWork work, PortalShutdown shutdown)
    {
        _start = start;
        _work = work;
        _shutdown = shutdown;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        var token = _stop.Token;
        _ = _work.Start(token);
        _started = true;
        _running = Task.Run(() => _start.RunAsync(token), CancellationToken.None);
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_running is null || !_started)
        {
            return;
        }

        _stop.Cancel();
        await _shutdown.RunAsync(_running).ConfigureAwait(false);
    }

    public void Dispose() => _stop.Dispose();
}
