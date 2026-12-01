using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Purplex.Agent.Communication.Health;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Portal.Logs;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Wal;
using Purplex.Agent.Infrastructure.Health;
using Purplex.Agent.Service.Health;

namespace Purplex.Agent.Service.Bootstrap;

/// <summary>
/// 상태 판정·상태 파일·지표 주소의 부품을 등록한다(HEALTH-001). 서비스 모드로 조립되는 호스트에서만 부른다.
/// 켜진 보호는 부품이 등록되어 있는지로 알고(안전 잠금이 거절한 보호의 부품은 없다), 꺼진 보호의 값은 null로 넘긴다.
/// 호출하는 쪽이 공용 부품·Collector 전송(WAL)·포털 부품을 먼저 등록해야 한다.
/// </summary>
internal static class HealthWiring
{
    private const string StatusFileName = "agent-status.json";

    public static void AddHealth(IServiceCollection services)
    {
        services.TryAddSingleton<PublishedRuleLedger>();
        services.TryAddSingleton<LdapInjectionState>();
        services.AddSingleton<HealthMetricsBoard>();
        services.AddSingleton<ILoopbackPortProbe, LoopbackPortProbe>();
        services.AddSingleton<IMetricsListener>(provider => new HttpMetricsListener(
            provider.GetRequiredService<HealthMetricsBoard>(), provider.GetRequiredService<IAgentLog>()));
        services.AddSingleton<IAgentStatusFile>(provider => new AgentStatusFile(
            Path.Combine(provider.GetRequiredService<ExecutionEnvironment>().ProgramDataDirectory, StatusFileName)));
        services.AddSingleton<IPortalCountReader, PortalCountReader>();
        services.AddSingleton<IPortalLinkState, PortalLinkState>();
        services.AddSingleton<IHealthQueueReader>(provider => new HealthQueueReader(
            provider.GetRequiredService<EventMemoryQueue>(), WalOf(provider, EventOrigin.Ldap), WalOf(provider, EventOrigin.Rpc)));
        services.AddSingleton(CreateComposer);
        services.AddSingleton(provider => new HealthRoundReporting(
            provider.GetRequiredService<StatusReasons>(), provider.GetRequiredService<IAgentLog>(), provider.GetRequiredService<TimeProvider>()));
        services.AddSingleton(provider => new HealthCheckRound(
            CreateInputs(provider),
            new HealthRoundOutputs(
                provider.GetRequiredService<IAgentHealthComposer>(),
                provider.GetRequiredService<IAgentStatusFile>(),
                provider.GetRequiredService<HealthMetricsBoard>()),
            provider.GetRequiredService<HealthRoundReporting>()));
        services.AddSingleton<HealthRoundScheduler>();
        services.AddSingleton<MetricsEndpoint>();
        services.AddSingleton<HealthLifetime>();
        services.AddSingleton<HealthShutdownRecord>();
    }

    private static bool LdapOn(IServiceProvider provider) => provider.GetService<ReceiveBuffer>() is not null;

    private static bool RpcOn(IServiceProvider provider) => provider.GetService<RpcEventIntake>() is not null;

    private static ChannelWal? WalOf(IServiceProvider provider, EventOrigin channel)
    {
        var on = channel == EventOrigin.Ldap ? LdapOn(provider) : RpcOn(provider);
        return on
            ? new ChannelWal(provider.GetRequiredKeyedService<EventWal>(channel), provider.GetRequiredKeyedService<IWalFolder>(channel))
            : null;
    }

    private static HealthRoundInputs CreateInputs(IServiceProvider provider)
    {
        var ldap = LdapOn(provider);
        var rpc = RpcOn(provider);
        return new HealthRoundInputs
        {
            Processes = provider.GetRequiredService<IProcessInfoPort>(),
            Port445 = provider.GetRequiredService<ILoopbackPortProbe>(),
            IsService = provider.GetRequiredService<ExecutionEnvironment>().IsService,
            LdapBuffer = ldap ? provider.GetRequiredService<ReceiveBuffer>() : null,
            RpcBuffer = rpc ? provider.GetRequiredService<RpcEventIntake>() as IQueueFullSource : null,
            LdapWal = ldap ? provider.GetRequiredKeyedService<EventWal>(EventOrigin.Ldap) : null,
            RpcWal = rpc ? provider.GetRequiredKeyedService<EventWal>(EventOrigin.Rpc) : null,
        };
    }

    // 판정용 사용률 계산기는 포털 health용과 다른 인스턴스다. 서로의 CPU 구간을 짧게 만들지 않으려는 것이다(BR-24).
    private static IAgentHealthComposer CreateComposer(IServiceProvider provider)
    {
        var settings = provider.GetRequiredService<AgentSettings>();
        var clock = provider.GetRequiredService<TimeProvider>();
        var ldap = provider.GetService<RuntimeCounters>();
        var sources = new HealthComposerSources
        {
            Counts = provider.GetRequiredService<IPortalCountReader>(),
            Runtime = ldap ?? new RuntimeCounters(clock),
            Rules = provider.GetRequiredService<PublishedRuleLedger>(),
            Queues = provider.GetRequiredService<IHealthQueueReader>(),
            Usage = new PortalUsageSampler(provider.GetRequiredService<IResourceMeter>(), clock, provider.GetRequiredService<IAgentLog>()),
            Injection = provider.GetRequiredService<LdapInjectionState>(),
            Portal = provider.GetRequiredService<IPortalLinkState>(),
            Probes = provider.GetService<InjectionProbeCache>() ?? new InjectionProbeCache(),
            LogLevel = provider.GetRequiredService<ILogLevelControl>(),
            Reasons = provider.GetRequiredService<StatusReasons>(),
            RpcRuntime = provider.GetKeyedService<RuntimeCounters>(RpcChannelWiring.ServiceKey),
        };
        var identity = new HealthIdentity(settings.AgentId, settings.HealthCheckIntervalSec, clock.GetUtcNow(), ModeOf(provider));
        return new AgentHealthComposer(identity, sources);
    }

    private static ProtectionMode ModeOf(IServiceProvider provider) => (LdapOn(provider), RpcOn(provider)) switch
    {
        (true, false) => ProtectionMode.Ldap,
        (false, true) => ProtectionMode.Rpc,
        _ => ProtectionMode.Both,
    };
}
