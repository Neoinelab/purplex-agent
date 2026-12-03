using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.LogRetention;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Infrastructure.LogRetention;
using Purplex.Agent.Service.LogCleanup;

namespace Purplex.Agent.Service.Bootstrap;

/// <summary>
/// 로그 정리 부품을 등록한다(LOG-001). 서비스 모드로 조립되는 호스트에서만 부른다.
/// 회차 객체는 하나를 오래 두어 "한 번만 남기는 경고"의 상태를 회차 사이에 기억시킨다.
/// </summary>
internal static class LogCleanupWiring
{
    private const string SentFolderName = "sent-logs";

    public static void AddLogCleanup(IServiceCollection services)
    {
        services.AddSingleton<ILogFileStore, LogFileStore>();
        services.AddSingleton<IFolderDriveUsage, FolderDriveUsage>();
        services.AddSingleton(provider => new LogRetentionRound(
            OptionsOf(provider),
            new RetentionDiskPorts(provider.GetRequiredService<ILogFileStore>(), provider.GetRequiredService<IFolderDriveUsage>()),
            provider.GetRequiredService<IAgentLog>()));
        services.AddSingleton<LogCleanupWork>();
    }

    private static RetentionOptions OptionsOf(IServiceProvider provider)
    {
        var settings = provider.GetRequiredService<AgentSettings>();
        return new RetentionOptions
        {
            MainLogPath = settings.LogPath,
            SentFolder = Path.Combine(provider.GetRequiredService<ExecutionEnvironment>().ProgramDataDirectory, SentFolderName),
            Policy = new RetentionPolicy { RetentionDays = settings.LogRetentionDays, CompressAfterDays = settings.LogCompressAfterDays },
            ThresholdPercent = settings.LogDiskThresholdPercent,
        };
    }
}
