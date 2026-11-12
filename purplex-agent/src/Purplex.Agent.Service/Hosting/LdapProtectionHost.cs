namespace Purplex.Agent.Service.Hosting;

/// <summary>
/// LDAP 시작 경로를 배경 작업으로 띄우고(BR-57), 멈출 때 취소해 기다린 뒤 일꾼을 멈춘다(BR-59).
/// 시작했을 수 있을 때만 일꾼을 멈춘다. 기다림은 <see cref="BackgroundStartPath"/>가 맡는다.
/// </summary>
public sealed class LdapProtectionHost
{
    private const string TimeoutWarning = "LDAP 보호 시작 경로가 10초 안에 끝나지 않아 기다리지 않고 멈춥니다";

    private readonly LdapProtectionRunner _runner;
    private readonly ProtectionWorkers _workers;
    private readonly BackgroundStartPath _path;

    public LdapProtectionHost(LdapProtectionRunner runner, ProtectionWorkers workers, BackgroundStartPath path)
    {
        _runner = runner;
        _workers = workers;
        _path = path;
    }

    public void Start() => _path.Launch(_runner.RunAsync);

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await _path.CancelAndWaitAsync(TimeoutWarning, cancellationToken).ConfigureAwait(false);
        if (_runner.Started)
        {
            await _workers.StopAsync().ConfigureAwait(false);
        }
    }
}
