using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Purplex.Agent.Communication.Portal;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Infrastructure.Portal;
using Purplex.Agent.Service.Logging;
using Purplex.Agent.Service.Portal;

namespace Purplex.Agent.Service.Bootstrap;

/// <summary>
/// 포털 연결 부품을 등록한다. 서비스 모드이면 LDAP·RPC 안전 잠금의 결과와 관계없이 부른다(PORTAL-001 BR-61).
/// 안전 잠금이 모두 거절해 등록되지 않은 공용 부품(설정, 로그, 상태 사유)은 여기서 채운다.
/// </summary>
public static class PortalWiring
{
    public static void AddPortal(IServiceCollection services, LoadedSettings loaded, ExecutionEnvironment environment)
    {
        var settings = loaded.Settings!;
        AddSharedBasics(services, settings, environment);
        AddAdapters(services, settings, environment);
        UninstallWiring.AddMarkerState(services);
        AddValues(services, settings);
        services.AddSingleton<PortalLogger>();
        services.AddSingleton<PortalCredential>();
        services.AddSingleton<PortalRestSecurity>();
        services.AddSingleton<PortalReplies>();
        services.AddSingleton(provider => new PortalHandlerSet(new Dictionary<string, IPortalHandler>(
            PortalRuleWiring.Handlers(provider).Concat(PortalLogWiring.Handlers(provider)))));
        services.AddSingleton<PortalHandlerStart>();
        PortalRuleWiring.AddRules(services);
        PortalLogWiring.AddLogs(services, settings);
        AddSending(services);
        AddConnecting(services);
        PortalTotalsWiring.AddTotals(services);
    }

    private static void AddSharedBasics(IServiceCollection services, AgentSettings settings, ExecutionEnvironment environment)
    {
        services.TryAddSingleton(environment);
        services.TryAddSingleton(settings);
        services.TryAddSingleton<IAgentLog>(provider => new SerilogAgentLog(provider.GetRequiredService<Serilog.ILogger>()));
        services.TryAddSingleton<IDiagnosticTrace>(provider => new SerilogDiagnosticTrace(provider.GetRequiredService<Serilog.ILogger>()));
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<StatusReasons>();
    }

    private static void AddAdapters(IServiceCollection services, AgentSettings settings, ExecutionEnvironment environment)
    {
        services.AddSingleton<IPortalConnector, WebSocketPortalConnector>();
        services.AddSingleton<IPortalTokenFile>(new DpapiPortalTokenFile(PortalTokenFilePath.For(environment)));
        services.AddSingleton<IResourceMeter>(new ProcessResourceMeter(environment.ProgramDataDirectory));
        services.AddSingleton<IAgentIpSource, RouteLocalIpSource>();
        services.AddSingleton<IPortalRandom, SystemPortalRandom>();
        services.AddSingleton(new PortalCaCertificateFile(settings.TlsCaCertPath));
    }

    private static void AddValues(IServiceCollection services, AgentSettings settings)
    {
        var options = PortalOptions.From(settings);
        services.AddSingleton(options);
        services.AddSingleton(provider => new PortalHeartbeatSchedule
        {
            Interval = options.HeartbeatInterval,
            Clock = provider.GetRequiredService<TimeProvider>(),
        });
        services.AddSingleton(new ReconnectBackoff(settings.ReconnectInitialDelaySec, settings.ReconnectMaxDelaySec));
        services.AddSingleton<PortalDispatchTable>();
        services.AddSingleton<PortalEventCounter>();
        services.AddSingleton<PortalUsageSampler>();
    }

    private static void AddSending(IServiceCollection services)
    {
        services.AddSingleton<PortalCounterSource>();
        services.AddSingleton<PortalReportSource>();
        services.AddSingleton<PortalOutgoing>();
        services.AddSingleton<PortalMessageHandler>();
        services.AddSingleton<PortalCounterTicker>();
        services.AddSingleton<PortalHeartbeatTicker>();
        services.AddSingleton<PortalPeriodicWork>();
        services.AddSingleton<PortalShutdown>();
    }

    private static void AddConnecting(IServiceCollection services)
    {
        services.AddSingleton<AgentIpKeeper>();
        services.AddSingleton<PortalSessionHolder>();
        services.AddSingleton<PortalHandshakeRequests>();
        services.AddSingleton<PortalDialer>();
        services.AddSingleton<PortalRetryPolicy>();
        services.AddSingleton<PortalConnectionNotes>();
        services.AddSingleton<PortalSessionRunner>();
        services.AddSingleton<PortalConnectionLoop>();
        services.AddSingleton<PortalPreparation>();
        services.AddSingleton<PortalConnectionService>();
    }
}
