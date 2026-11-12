using Purplex.Agent.Core.Startup;

namespace Purplex.Agent.Service.Hosting;

/// <summary>멈출 때 파이프 서버, 주기 처리 순서로 멈춘다(BR-59). 공용 consumer는 두 보호가 함께 쓰므로 ProtectionSupervisor가 마지막에 멈춘다. DLL과 제거 신호와 표시 파일은 건드리지 않는다(BR-60).</summary>
public sealed class ProtectionWorkers
{
    private readonly IPipeStarter _pipe;
    private readonly IBackgroundWork _background;

    public ProtectionWorkers(IPipeStarter pipe, IBackgroundWork background)
    {
        _pipe = pipe;
        _background = background;
    }

    public async Task StopAsync()
    {
        await _pipe.StopAsync().ConfigureAwait(false);
        await _background.StopAsync().ConfigureAwait(false);
    }
}
