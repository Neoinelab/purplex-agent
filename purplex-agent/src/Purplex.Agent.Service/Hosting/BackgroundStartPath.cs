using Purplex.Agent.Core.Logging;

namespace Purplex.Agent.Service.Hosting;

/// <summary>
/// 시작 경로 하나를 배경 작업으로 띄우고(LDAP-002 BR-57), 멈출 때 취소해 최대 10초 기다린다(BR-59, RPC-004 BR-22).
/// 취소할 수 없는 호출이 오래 걸려도 서비스 중지가 10초를 넘기지 않게 기다림만 포기하고 결과는 버린다. 보호마다 하나씩 가진다.
/// </summary>
public sealed class BackgroundStartPath : IDisposable
{
    private static readonly TimeSpan StopWait = TimeSpan.FromSeconds(10);

    private readonly TimeProvider _clock;
    private readonly IAgentLog _log;
    private readonly CancellationTokenSource _stop = new();
    private Task? _running;

    public BackgroundStartPath(TimeProvider clock, IAgentLog log)
    {
        _clock = clock;
        _log = log;
    }

    /// <summary>중지를 요청한 뒤에는 시작하지 않는다. 멈춘 서비스가 파이프 서버를 새로 만들지 않게 한다.</summary>
    public void Launch(Func<CancellationToken, Task> run)
    {
        if (!_stop.IsCancellationRequested)
        {
            _running = Task.Run(() => run(_stop.Token), CancellationToken.None);
        }
    }

    public async Task CancelAndWaitAsync(string timeoutWarning, CancellationToken cancellationToken)
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        if (_running is null)
        {
            return;
        }

        try
        {
            await _running.WaitAsync(StopWait, _clock, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            _log.Warning(timeoutWarning);
        }
    }

    public Task RequestCancellationAsync() => _stop.CancelAsync();

    public void Dispose() => _stop.Dispose();
}
