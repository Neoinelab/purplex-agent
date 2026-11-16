using Purplex.Agent.Core.RpcInjection;
using Purplex.Agent.Core.Probing;

namespace Purplex.Agent.Service.Hosting;

/// <summary>조사와 주입 작업의 종료 대기를 함께 제한하고 진행 중인 호출은 자기 자원을 정리하게 한다.</summary>
public sealed class RpcInjectionHost
{
    private readonly BackgroundStartPath _launcher;
    private readonly RpcInjectionJob _job;
    private readonly InjectionProbeJob _probe;

    public RpcInjectionHost(BackgroundStartPath launcher, RpcInjectionJob job, InjectionProbeJob probe)
    {
        _launcher = launcher;
        _job = job;
        _probe = probe;
    }

    public void Start() => _launcher.Launch(_job.RunAsync);

    public Task StopAsync()
    {
        _ = _launcher.RequestCancellationAsync();
        var stoppingProbe = _probe.StopAsync();
        return _launcher.CancelAndWaitAsync(
            "RPC 주입 작업이 10초 안에 끝나지 않아 기다리지 않고 멈춥니다", CancellationToken.None, stoppingProbe);
    }
}
