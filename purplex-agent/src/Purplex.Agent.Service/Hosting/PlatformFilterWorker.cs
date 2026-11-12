using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.PlatformFilters;

namespace Purplex.Agent.Service.Hosting;

/// <summary>
/// 내장 필터 처리를 배경 스레드에서 돌린다. 시작 처리 → 파일 감시 시작 순서이고(BR-23), 변경 알림은 100밀리초마다 처리기에 넘겨 모으기 시간(500ms)이 지났는지 보게 한다.
/// 어떤 실패도 서비스 시작을 막지 않는다(BR-27).
/// </summary>
public sealed class PlatformFilterWorker : IDisposable
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(100);

    private readonly PlatformFilterChangeProcessor _processor;
    private readonly IPlatformFilterWatcher _watcher;
    private readonly IAgentLog _log;
    private readonly CancellationTokenSource _stop = new();
    private Task? _polling;

    public PlatformFilterWorker(PlatformFilterChangeProcessor processor, IPlatformFilterWatcher watcher, IAgentLog log)
    {
        _processor = processor;
        _watcher = watcher;
        _log = log;
    }

    /// <summary><c>Ldap</c> 모드: 우리 필터를 지운다. 파일은 감시하지 않는다(BR-30).</summary>
    public Task ClearAsync() => GuardedAsync(_processor.ClearForLdapMode);

    /// <summary>
    /// 감시를 먼저 시작하고 파일을 한 번 처리한다. 처리 중에 온 변경 알림을 놓치지 않고 처리가 끝난 뒤 하나씩 처리하려는 것이다(BR-26).
    /// 처리기가 시작 처리와 변경 처리를 같은 잠금으로 직렬화하므로 두 처리는 겹치지 않는다.
    /// </summary>
    public async Task ApplyAndWatchAsync()
    {
        await Task.Run(StartWatching, CancellationToken.None).ConfigureAwait(false);
        await GuardedAsync(_processor.ProcessStartup).ConfigureAwait(false);
    }

    public async Task StopAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        if (_polling is not null)
        {
            await _polling.ConfigureAwait(false);
        }
    }

    public void Dispose() => _stop.Dispose();

    private void StartWatching()
    {
        try
        {
            _watcher.Changed += (_, _) => _processor.NotifyChanged();
            _watcher.Start();
        }
        catch (Exception exception)
        {
            // 감시가 없어도 시작 처리와 다른 보호는 계속한다(BR-27). 어떤 예외든 경고만 남긴다.
            _log.Warning($"Windows 내장 RPC 필터 파일 감시를 시작하지 못했습니다: {exception.Message}");
            return;
        }

        var token = _stop.Token;
        _polling = Task.Run(() => PollAsync(token), CancellationToken.None);
    }

    /// <summary>모으기 시간은 처리기가 주입된 시계로 재고, 이 반복은 실제 시간으로 돈다.</summary>
    private async Task PollAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(PollInterval);
        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
            {
                await GuardedAsync(_processor.Poll).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // 멈추라는 요청이다. 정상 종료다.
        }
    }

    private async Task GuardedAsync(Action work)
    {
        try
        {
            await Task.Run(work, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            // 워커 경계다. 예기치 못한 오류도 서비스를 멈추지 않고 로그로 남긴다.
            _log.Error($"Windows 내장 RPC 필터 처리 중 예기치 않은 오류가 났습니다: {exception.GetType().Name}: {exception.Message}");
        }
    }
}
