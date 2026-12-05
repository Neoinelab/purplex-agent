using Microsoft.Extensions.Hosting;
using Purplex.Agent.Core.Uninstall;

namespace Purplex.Agent.Service.Hosting;

/// <summary>서비스가 시작할 때 한 번, 끝나지 않은 제거가 남긴 표시 파일을 지운다(INS-003 BR-9).</summary>
public sealed class LeftoverMarkerStart : IHostedService
{
    private readonly LeftoverUninstallMarker _leftover;

    public LeftoverMarkerStart(LeftoverUninstallMarker leftover)
    {
        _leftover = leftover;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _leftover.Remove();
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
