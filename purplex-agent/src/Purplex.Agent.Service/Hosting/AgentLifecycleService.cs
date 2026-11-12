using Microsoft.Extensions.Hosting;

namespace Purplex.Agent.Service.Hosting;

/// <summary>
/// 시작 줄을 쓰고 보호 시작 경로들을 배경에서 띄운 뒤 곧바로 돌아온다(LDAP-002 BR-57, RPC-004 BR-11). 멈출 때는 시작 경로를 취소하고 일꾼을 멈춘다(BR-59).
/// 보호 시작 경로는 서비스 모드로 조립된 호스트에만 있으므로 없을 수 있다.
/// </summary>
public sealed class AgentLifecycleService : IHostedService
{
    private readonly AgentStartLog _startLog;
    private readonly HostStartSignal _signal;
    private readonly ProtectionSupervisor? _protection;

    public AgentLifecycleService(AgentStartLog startLog, HostStartSignal signal, ProtectionSupervisor? protection = null)
    {
        _startLog = startLog;
        _signal = signal;
        _protection = protection;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _startLog.Starting();
        _protection?.Start();
        _signal.MarkStarted();
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        _startLog.Stopping();
        if (_protection is not null)
        {
            await _protection.StopAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
