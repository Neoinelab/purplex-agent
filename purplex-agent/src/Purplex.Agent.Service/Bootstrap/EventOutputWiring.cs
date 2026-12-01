using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Purplex.Agent.Core.Enrichment;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Portal.Logs;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.WindowsLog;
using Purplex.Agent.Infrastructure.ActiveDirectory;
using Purplex.Agent.Infrastructure.WindowsLog;
using Purplex.Agent.Service.Hosting;
using Purplex.Agent.Service.Logging;

namespace Purplex.Agent.Service.Bootstrap;

/// <summary>
/// 운영 로그와 Windows 이벤트 로그 출력(PIPE-001 BR-57~BR-69), LDAP 이벤트의 AD 보강(BR-48~BR-56)을 등록한다.
/// OS 경계(<see cref="IWindowsEventLog"/>, <see cref="IDirectoryLookup"/>)는 TryAdd로 등록해 앞서 넣은 대역이 이기게 한다.
/// </summary>
public static class EventOutputWiring
{
    // 보강은 이 DC 자신의 AD에 묻는다(BR-51).
    private const string LocalDirectoryHost = "localhost";

    /// <summary>운영 로그 포트를 주 로그 + Windows 이벤트 로그 복사로 등록한다. 호출하는 쪽이 <see cref="AgentSettings"/>를 먼저 등록해야 한다.</summary>
    public static void AddAgentLog(IServiceCollection services, Serilog.ILogger log)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(new SerilogAgentLog(log));
        services.TryAddSingleton<IWindowsEventLog, WindowsEventLogWriter>();
        // 호스트가 열린 로거의 수준 제어를 넘겼으면 그것이 이긴다. 없을 때(로그 파일 없는 세션)만 설정 값을 든 대역을 쓴다.
        services.TryAddSingleton<ILogLevelControl>(provider => new ValueLevelControl(provider.GetRequiredService<AgentSettings>().LogLevel));
        // 경고를 넘길지는 출력이 주 로그와 같은 수준 제어의 지금 값으로 정한다(BR-61).
        services.AddSingleton(provider => new WindowsEventLogOutput(
            new EventLogOutputOptions(provider.GetRequiredService<AgentSettings>().WriteToEventLog),
            provider.GetRequiredService<ILogLevelControl>(),
            new EventLogOutputPorts(
                provider.GetRequiredService<IWindowsEventLog>(),
                provider.GetRequiredService<SerilogAgentLog>(),
                provider.GetRequiredService<TimeProvider>())));
        services.AddSingleton<IEventLogSink>(provider => provider.GetRequiredService<WindowsEventLogOutput>());
        services.AddSingleton<IAgentLog>(provider => new EventLogCopyingLog(
            provider.GetRequiredService<SerilogAgentLog>(),
            provider.GetRequiredService<WindowsEventLogOutput>()));
        services.AddSingleton<WindowsEventLogLifetime>();
    }

    /// <summary>LDAP 보호가 시작되는 호스트에서만 부른다. 처리 단계가 <c>EventStages.Enrichment</c>로 쓴다.</summary>
    public static void AddDirectoryEnrichment(IServiceCollection services)
    {
        services.TryAddSingleton<IDirectoryLookup>(_ => new LdapDirectoryLookup(LocalDirectoryHost));
        services.AddSingleton(provider => new DirectoryEnricher(
            provider.GetRequiredService<IDirectoryLookup>(),
            new EnricherReporting(provider.GetRequiredService<IAgentLog>(), provider.GetRequiredService<TimeProvider>())));
    }
}
