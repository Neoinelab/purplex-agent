using Microsoft.Extensions.Hosting;
using Purplex.Agent.Service.Bootstrap;
using Serilog;

namespace Purplex.Agent.Service.Hosting;

/// <summary>Phase 0의 빈 서비스. 모르는 설정 키 경고와 시작·종료 줄만 남긴다(BR-28, BR-34, BR-35).</summary>
public sealed class AgentLifecycleService : IHostedService
{
    private readonly ILogger _log;
    private readonly LoadedSettings _loaded;
    private readonly HostStartSignal _signal;

    public AgentLifecycleService(ILogger log, LoadedSettings loaded, HostStartSignal signal)
    {
        _log = log;
        _loaded = loaded;
        _signal = signal;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        var settings = _loaded.Settings!;
        foreach (var key in _loaded.UnknownKeys)
        {
            _log.Warning("알 수 없는 설정 키를 무시합니다: {Key}", key);
        }

        _log.Information(
            "에이전트를 시작합니다 (에이전트 ID {AgentId}, 프로필 {Profile}, 보호 모드 {ProtectionMode})",
            settings.AgentId,
            _loaded.Profile?.ToString(),
            settings.ProtectionMode.ToString());
        _signal.MarkStarted();
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _log.Information("에이전트를 멈춥니다");
        return Task.CompletedTask;
    }
}
