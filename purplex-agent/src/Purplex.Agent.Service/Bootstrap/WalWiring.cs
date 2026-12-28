using System.Security.Principal;
using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Wal;
using Purplex.Agent.Infrastructure.Markers;
using Purplex.Agent.Infrastructure.Portal;
using Purplex.Agent.Infrastructure.Wal;
using Purplex.Agent.Service.Runtime;

namespace Purplex.Agent.Service.Bootstrap;

/// <summary>
/// 채널별 WAL과 그 폴더, WAL을 쓰는 consumer를 등록한다(PIPE-001 4.7절, BR-25). 폴더와 WAL은 키 <see cref="EventOrigin"/>로 등록해
/// 시험이 같은 키로 폴더를 바꿔 끼울 수 있게 한다. 등록만으로는 폴더가 생기지 않는다(첫 쓰기 때 만든다, BR-11).
/// 호출하는 쪽이 <see cref="AgentSettings"/>, <see cref="IAgentLog"/>, <see cref="TimeProvider"/>, <see cref="StatusReasons"/>를 먼저 등록해야 한다.
/// </summary>
public static class WalWiring
{
    public static void AddWal(IServiceCollection services)
    {
        services.AddKeyedSingleton<IWalFolder>(EventOrigin.Ldap, (provider, _) => new WalFolderFiles(provider.GetRequiredService<AgentSettings>().QueueDirectory, FolderAccess()));
        services.AddKeyedSingleton<IWalFolder>(EventOrigin.Rpc, (provider, _) => new WalFolderFiles(provider.GetRequiredService<AgentSettings>().RpcQueueDirectory, FolderAccess()));
        services.AddKeyedSingleton(EventOrigin.Ldap, (provider, key) => CreateWal(provider, (EventOrigin)key!));
        services.AddKeyedSingleton(EventOrigin.Rpc, (provider, key) => CreateWal(provider, (EventOrigin)key!));

        // 큐만 쓰는 공용 조립의 등록을 덮는다. 메모리 큐가 차면 새 이벤트를 그 채널의 WAL이 받는다(BR-6).
        services.AddSingleton(provider => new EventMemoryQueue(provider.GetRequiredService<AgentSettings>().MaxQueueItems)
        {
            Overflow = item => provider.GetRequiredKeyedService<EventWal>(item.Origin).TryEnqueue(item),
        });
        services.AddSingleton(provider => new EventConsumerSources(
            provider.GetRequiredService<EventMemoryQueue>(),
            provider.GetRequiredKeyedService<EventWal>(EventOrigin.Ldap),
            provider.GetRequiredKeyedService<EventWal>(EventOrigin.Rpc)));

        // 생성자가 둘(큐만, 큐와 WAL)이라 컨테이너가 고르지 못한다. WAL을 쓰는 쪽을 직접 고른다.
        services.AddSingleton(provider => new EventConsumer(
            provider.GetRequiredService<EventConsumerSources>(),
            provider.GetRequiredService<IEventTransport>(),
            provider.GetRequiredService<EventConsumerReporting>()));
        services.AddSingleton(provider => new WalShutdownSpill(
            provider.GetRequiredService<EventConsumerSources>(),
            new WalSpillReporting(provider.GetRequiredService<IAgentLog>(), provider.GetRequiredService<TimeProvider>())));
        services.AddSingleton<EventWalWork>();
        services.AddSingleton(provider => new WalBacklogReason(
            new WalBacklogSetup(provider.GetRequiredService<AgentSettings>().FasterLogFailurePendingThreshold, provider.GetRequiredService<TimeProvider>()),
            provider.GetRequiredService<StatusReasons>()));
        services.AddSingleton<WalBacklogCheck>();
    }

    // 서비스는 SYSTEM으로 돌아 운영 목록(SYSTEM·Administrators)과 같다. 다른 계정으로 돌면(시험) 그 계정도 넣어야 자기가 만든 폴더에 쓸 수 있다.
    private static MarkerAccess FolderAccess() =>
        WindowsIdentity.GetCurrent().User is { } self ? MarkerAccess.Production.With(self) : MarkerAccess.Production;

    private static EventWal CreateWal(IServiceProvider provider, EventOrigin channel)
    {
        var folder = provider.GetRequiredKeyedService<IWalFolder>(channel);
        var ports = new WalPorts(
            folder,
            new LogDriveUsage(folder.Path),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<IAgentLog>());
        return new EventWal(OptionsOf(provider.GetRequiredService<AgentSettings>(), channel), ports);
    }

    private static WalOptions OptionsOf(AgentSettings settings, EventOrigin channel) => new()
    {
        Channel = channel,
        ProducerCapacity = settings.FasterLogProducerCapacity,
        CommitBatchSize = settings.FasterLogCommitBatchSize,
        CommitIntervalMs = settings.FasterLogCommitIntervalMs,
        MaxRecordBytes = settings.FasterLogMaxRecordBytes,
        SegmentSizeMB = settings.FasterLogSegmentSizeMB,
        ConsumerRetryMs = settings.FasterLogConsumerRetryMs,
        MaxDiskUsagePercent = settings.MaxDiskUsagePercent,
    };
}
