using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Purplex.Agent.Communication.Portal;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Portal.Collectors;
using Purplex.Agent.Core.Portal.Logs;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Infrastructure.Portal;
using Purplex.Agent.Service.Logging;
using Purplex.Agent.Service.Portal;
using Purplex.Agent.Service.Portal.Collectors;
using Purplex.Agent.Service.Portal.Logs;

namespace Purplex.Agent.Service.Bootstrap;

/// <summary>포털 로그 제어(log_level_change, log_runtime, log_runtime_stop, log_file_list, log_file_download)와 Collector 목록(PORTAL-003)의 부품을 등록한다.</summary>
internal static class PortalLogWiring
{
    public static void AddLogs(IServiceCollection services, AgentSettings settings)
    {
        services.TryAddSingleton<ILogLevelControl>(new ValueLevelControl(settings.LogLevel));
        services.AddSingleton<ILogDriveUsage>(new LogDriveUsage(settings.LogPath));
        services.AddSingleton<ILogFolderReader>(new LogFolderReader(settings.LogPath));
        services.AddSingleton(LogFileNamePattern.From(settings.LogPath));
        services.AddSingleton<LevelChangeLogControl>();
        services.AddSingleton(provider => new LogLevelHandler(
            provider.GetRequiredService<LevelChangeLogControl>(),
            provider.GetRequiredService<ILogDriveUsage>(),
            settings.LogDiskThresholdPercent));
        services.AddSingleton<LogRuntimeHandler>();
        services.AddSingleton<LogFileListHandler>();
        services.AddSingleton<LogFileDownloadHandler>();
        services.AddSingleton<LiveLogSender>();
        services.AddSingleton<ICollectorListClient, CollectorListClient>();
        services.AddSingleton<RunningCollectors>();
        services.AddSingleton<CollectorListRequests>();
        services.AddSingleton<CollectorListReport>();
        services.AddSingleton<CollectorListTask>();
        CollectorWiring.AddDiscovery(services, settings);
    }

    /// <summary>로그 다섯 메시지의 처리. 키는 메시지 종류이다.</summary>
    public static IEnumerable<KeyValuePair<string, IPortalHandler>> Handlers(IServiceProvider provider)
    {
        var replies = provider.GetRequiredService<PortalReplies>();
        var live = provider.GetRequiredService<LiveLogSender>();
        return
        [
            new(LogLevelMessageHandler.MessageType, new LogLevelMessageHandler(replies, provider.GetRequiredService<LogLevelHandler>(), provider.GetRequiredService<LevelChangeLogControl>())),
            new(LogRuntimeMessageHandler.MessageType, new LogRuntimeMessageHandler(replies, provider.GetRequiredService<LogRuntimeHandler>(), live)),
            new(LogRuntimeStopMessageHandler.MessageType, new LogRuntimeStopMessageHandler(replies, live)),
            new(LogFileListMessageHandler.MessageType, new LogFileListMessageHandler(replies, provider.GetRequiredService<LogFileListHandler>())),
            new(LogFileDownloadMessageHandler.MessageType, new LogFileDownloadMessageHandler(replies, provider.GetRequiredService<LogFileDownloadHandler>(), provider.GetRequiredService<LogFileNamePattern>())),
        ];
    }
}
