using Purplex.Agent.Core.Startup;
using Purplex.Agent.Service.Runtime;

namespace Purplex.Agent.Service.Hosting;

/// <summary>멈출 때 파이프 서버, 주기 처리 순서로 멈춘다(BR-59). 공용 consumer는 두 보호가 함께 쓰므로 ProtectionSupervisor가 마지막에 멈춘다. DLL과 제거 신호와 표시 파일은 건드리지 않는다(BR-60).</summary>
public sealed class ProtectionWorkers
{
    private readonly IPipeStarter _pipe;
    private readonly IBackgroundWork _background;
    private readonly GroupSidRefreshWork _sidRefresh;

    public ProtectionWorkers(IPipeStarter pipe, IBackgroundWork background, GroupSidRefreshWork sidRefresh)
    {
        _pipe = pipe;
        _background = background;
        _sidRefresh = sidRefresh;
    }

    public async Task StopAsync()
    {
        // 먼저 불러 새 조회를 막는다. 기다림은 파이프와 주기 처리를 멈추는 동안 함께 진행한다.
        var sidRefreshStopped = _sidRefresh.StopAsync();
        await _pipe.StopAsync().ConfigureAwait(false);
        await _background.StopAsync().ConfigureAwait(false);
        await sidRefreshStopped.ConfigureAwait(false);
    }
}
