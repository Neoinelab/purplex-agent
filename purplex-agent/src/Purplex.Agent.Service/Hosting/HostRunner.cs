using Microsoft.Extensions.Hosting;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Service.Bootstrap;
using Purplex.Agent.Service.Logging;

namespace Purplex.Agent.Service.Hosting;

/// <summary>호스트 실행. 설정 오류면 시작하지 않고 1, 아니면 취소(서비스 중지·Ctrl+C)까지 돌고 0을 돌려준다.</summary>
public sealed class HostRunner
{
    private readonly ExecutionEnvironment _environment;
    private readonly AgentLogOpener _logs;
    private readonly AgentHostFactory _hosts;

    public HostRunner(ExecutionEnvironment environment, AgentLogOpener logs, AgentHostFactory hosts)
    {
        _environment = environment;
        _logs = logs;
        _hosts = hosts;
    }

    public async Task<int> RunAsync(IReadOnlyList<string> settingsArguments, CancellationToken stopToken)
    {
        var loaded = SettingsLoader.Load(_environment, settingsArguments);
        if (loaded.Settings is null)
        {
            using var errorLog = _logs.Open(loaded.LogPath, AgentLogLevel.Information);
            errorLog.ReportSettingsErrors(loaded.Errors);
            return ExitCodes.SettingsError;
        }

        // 로그는 호스트가 멈춘 뒤에 닫아 종료 줄이 파일에 남은 채 반환한다.
        using var log = _logs.Open(loaded.Settings.LogPath, loaded.Settings.LogLevel);
        await _hosts.Build(loaded, log.Logger, log.LevelControl).RunAsync(stopToken);
        return ExitCodes.Success;
    }
}
