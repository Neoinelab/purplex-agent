using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Purplex.Agent.Communication.Collector;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Infrastructure.Collector;
using Purplex.Agent.Infrastructure.Portal;
using Purplex.Agent.Service.Collector;
using Purplex.Agent.Service.Portal;
using Purplex.Agent.Service.Portal.Collectors;

namespace Purplex.Agent.Service.Bootstrap;

/// <summary>
/// Collector 목록 묻기(서비스 모드, 포털과 함께)와 Collector 전송 창구(보호가 하나라도 시작된 서비스 모드)를 등록한다(COLL-001 BR-35·BR-77).
/// 찾은 목록과 연결 만들기 자리는 두 쪽이 함께 쓴다. 시험은 연결 만들기 자리(<see cref="ICollectorLinkFactory"/>)를 메모리 가짜로 바꾼다.
/// </summary>
public static class CollectorWiring
{
    public static void AddDiscovery(IServiceCollection services, AgentSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        AddCommon(services);
        services.AddSingleton(provider => new CollectorLogBatch(provider.GetRequiredService<IAgentLog>()));
        services.AddSingleton<IPortalCollectorSource>(provider => provider.GetRequiredService<CollectorListTask>());
        services.AddSingleton<ICollectorMemberSource>(provider =>
            new GrpcCollectorMemberSource(
                provider.GetRequiredService<ICollectorLinkFactory>(),
                new CollectorCredentialFiles(CollectorTlsSettings.From(settings), provider.GetRequiredService<IAgentLog>())));
        services.AddSingleton(provider => new CollectorDiscovery(
            new CollectorDiscoverySources(provider.GetRequiredService<IPortalCollectorSource>(), provider.GetRequiredService<ICollectorMemberSource>()),
            new CollectorDiscoveryOptions(FallbacksOf(settings), settings.GrpcTls),
            new CollectorDiscoveryRuntime(provider.GetRequiredService<FoundCollectors>(), provider.GetRequiredService<TimeProvider>(), provider.GetRequiredService<CollectorLogBatch>())));
        services.AddSingleton(provider => new CollectorDiscoverySchedule(
            CollectorRefreshPeriod.Of(settings.ClusterDiscoveryIntervalSec), provider.GetRequiredService<TimeProvider>()));
        services.AddSingleton<CollectorDiscoveryLoop>();
        services.AddSingleton<CollectorWork>();
    }

    /// <summary>
    /// 전송 창구와 WAL을 함께 등록한다. WAL은 Collector 전송 창구를 쓰는 호스트에만 있다(PIPE-001 BR-32).
    /// 호출하는 쪽이 <see cref="ExecutionEnvironment"/>, <see cref="AgentSettings"/>, <see cref="IAgentLog"/>, <see cref="StatusReasons"/>, 메모리 큐(<see cref="SharedChannelWiring"/>), 포털 등록이 만드는 AgentIpKeeper를 먼저 등록해야 한다.
    /// </summary>
    public static void AddTransport(IServiceCollection services)
    {
        AddCommon(services);
        services.AddSingleton(provider => new SentEventLogFile(
            new SentEventLogPlace(provider.GetRequiredService<ExecutionEnvironment>().ProgramDataDirectory, provider.GetRequiredService<AgentSettings>().SentEventLogEnabled),
            new SentEventLogPorts(
                provider.GetRequiredService<TimeProvider>(),
                provider.GetRequiredService<IAgentLog>(),
                new LogDiskGate(new LogDriveUsage(provider.GetRequiredService<ExecutionEnvironment>().ProgramDataDirectory), provider.GetRequiredService<TimeProvider>()))));
        services.AddSingleton(CreateTransport);
        services.AddSingleton<IEventTransport>(provider => provider.GetRequiredService<CollectorEventTransport>());
        services.AddSingleton<ICollectorTargetSink>(provider => provider.GetRequiredService<CollectorEventTransport>());
        services.AddSingleton(provider =>
        {
            var settings = provider.GetRequiredService<AgentSettings>();
            return new CollectorTargetRefresher(
                new CollectorTargetSettings(FallbacksOf(settings), settings.GrpcTls, TimeSpan.FromSeconds(settings.TopologyRefreshIntervalSec)),
                new CollectorTargetPorts(
                    provider.GetRequiredService<FoundCollectors>(),
                    provider.GetRequiredService<ICollectorTargetSink>(),
                    provider.GetRequiredService<TimeProvider>(),
                    provider.GetRequiredService<IAgentLog>()));
        });
        services.AddSingleton<CollectorVerifyNotice>();
        services.AddSingleton<CollectorStreams>();
        WalWiring.AddWal(services);
        services.AddSingleton<CollectorTransportLifetime>();
    }

    private static void AddCommon(IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<FoundCollectors>();
        services.TryAddSingleton<ICollectorLinkFactory, GrpcCollectorLinkFactory>();
    }

    private static CollectorEventTransport CreateTransport(IServiceProvider provider)
    {
        var settings = provider.GetRequiredService<AgentSettings>();
        // agent_ip는 포털 봉투와 같은 원천에서 메시지마다 읽는다(BR-29, 같은 계산은 한 곳에). 만들 때 구하지 않아 시작이 DNS를 기다리지 않는다.
        var agentIp = provider.GetRequiredService<AgentIpKeeper>();
        var ports = new CollectorTransportPorts(
            provider.GetRequiredService<ICollectorLinkFactory>(),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<IAgentLog>())
        {
            Reasons = provider.GetRequiredService<StatusReasons>(),
            SentLog = provider.GetRequiredService<SentEventLogFile>(),
            AgentIp = () => agentIp.Latest,
        };
        return new CollectorEventTransport(CollectorTransportSettings.From(settings, string.Empty), ports);
    }

    private static CollectorFallbacks FallbacksOf(AgentSettings settings) => new(settings.LdapCollectorUrls, settings.RpcCollectorUrls);
}
