using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Service.Hosting;

/// <summary>
/// 시작 경로를 배경 작업으로 띄우고(BR-57), 멈출 때 취소해 최대 10초 기다린 뒤 일꾼을 멈춘다(BR-59).
/// 취소할 수 없는 네이티브 호출이 오래 걸려도 서비스 중지가 10초를 넘기지 않게 기다림만 포기하고 결과는 버린다.
/// </summary>
public sealed class LdapProtectionHost : IDisposable
{
    private static readonly TimeSpan StopWait = TimeSpan.FromSeconds(10);

    private readonly LdapProtectionRunner _runner;
    private readonly ProtectionWorkers _workers;
    private readonly PathServices _services;
    private readonly CancellationTokenSource _stop = new();
    private Task? _running;

    public LdapProtectionHost(LdapProtectionRunner runner, ProtectionWorkers workers, PathServices services)
    {
        _runner = runner;
        _workers = workers;
        _services = services;
    }

    /// <summary>중지를 요청한 뒤에는 시작하지 않는다. 멈춘 서비스가 파이프 서버를 새로 만들지 않게 한다.</summary>
    public void Start()
    {
        if (!_stop.IsCancellationRequested)
        {
            _running = Task.Run(() => _runner.RunAsync(_stop.Token), CancellationToken.None);
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        if (_running is not null)
        {
            await WaitForRunAsync(_running, cancellationToken).ConfigureAwait(false);
        }

        if (_runner.Started)
        {
            await _workers.StopAsync().ConfigureAwait(false);
        }
    }

    public void Dispose() => _stop.Dispose();

    private async Task WaitForRunAsync(Task running, CancellationToken cancellationToken)
    {
        try
        {
            await running.WaitAsync(StopWait, _services.Clock, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            _services.Log.Warning("LDAP 보호 시작 경로가 10초 안에 끝나지 않아 기다리지 않고 멈춥니다");
        }
    }
}
