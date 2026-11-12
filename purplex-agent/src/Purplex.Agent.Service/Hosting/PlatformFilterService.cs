using Microsoft.Extensions.Hosting;
using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Service.Bootstrap;

namespace Purplex.Agent.Service.Hosting;

/// <summary>
/// Windows 내장 RPC 필터를 서비스 시작 때 맞추고 파일 변경을 따라간다. 안전 잠금(서비스 실행, SYSTEM 계정, 보호 모드)을 통과하지 못하면 Windows 필터 엔진을 열지 않는다(BR-29).
/// 서비스를 멈춰도 필터는 지우지 않는다(BR-33).
/// </summary>
public sealed class PlatformFilterService : IHostedService
{
    private readonly ExecutionEnvironment _environment;
    private readonly AgentSettings _settings;
    private readonly PlatformFilterWorker _worker;

    public PlatformFilterService(ExecutionEnvironment environment, AgentSettings settings, PlatformFilterWorker worker)
    {
        _environment = environment;
        _settings = settings;
        _worker = worker;
    }

    /// <summary>시작 처리가 끝나면 완료된다. 처리하지 않은 경우(안전 잠금 거절)에는 이미 완료되어 있다.</summary>
    public Task StartupCompleted { get; private set; } = Task.CompletedTask;

    /// <summary>시작 처리를 기다리지 않고 돌아온다. 트랜잭션 대기가 길어도 서비스 시작이 늦어지지 않게 하려는 것이다(BR-23).</summary>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        // 호스트와 같은 두 잠금을 쓰고, 할 일은 Core 한 곳에서 정한다(BR-32). 거절 로그는 호스트 몫이라 여기서 남기지 않는다(BR-29).
        var inputs = new StartInputs(_environment.IsService, _settings.ProtectionMode, _environment.AccountName);
        var action = PlatformFilterStartChoice.Decide(_settings.ProtectionMode, new StartGate().Decide(inputs), new RpcStartGate().Decide(inputs));
        StartupCompleted = action switch
        {
            PlatformFilterStartAction.ApplyAndWatch => _worker.ApplyAndWatchAsync(),
            PlatformFilterStartAction.Clear => _worker.ClearAsync(),
            _ => Task.CompletedTask,
        };

        return Task.CompletedTask;
    }

    /// <summary>진행 중인 시작 처리를 멈춤 토큰이 허락하는 동안 기다린다. 필터는 지우지 않는다(BR-33).</summary>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        try
        {
            await StartupCompleted.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // 호스트 종료 시간이 다 됐다. 기다림만 그만둔다.
        }

        await _worker.StopAsync().ConfigureAwait(false);
    }
}
