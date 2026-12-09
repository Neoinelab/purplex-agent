using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.RpcInjection;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Injection.Processes;
using Purplex.Agent.Service.Hosting;

namespace Purplex.Agent.Service.Bootstrap;

/// <summary>RPC의 세 발견 경로와 공용 주입 포트를 서비스 시작 경로에 등록한다.</summary>
internal static class RpcInjectionWiring
{
    public static void AddRpcInjection(IServiceCollection services)
    {
        WindowsProtectionWiring.AddCommonAdapters(services);
        InjectionProbeWiring.AddInjectionProbe(services);
        services.TryAddSingleton<IProcessWatchPort, WindowsProcessWatchPort>();
        services.TryAddSingleton<IProcessCreationSource, WindowsProcessCreationSource>();
        services.TryAddSingleton<IRpcInjectionReadiness, RpcChannelReadiness>();
        services.AddSingleton<IRpcReportHandler, RpcProtectionReports>();
        services.AddSingleton(provider =>
        {
            var settings = provider.GetRequiredService<AgentSettings>();
            return new RpcInjectionJob(new RpcInjectionOptions
            {
                Processes = provider.GetRequiredService<IProcessInfoPort>(),
                Notifications = provider.GetRequiredService<IProcessCreationSource>(),
                Readiness = provider.GetRequiredService<IRpcInjectionReadiness>(),
                Attempt = provider.GetRequiredService<IInjectionAttempt>(),
                Target = ScanTarget.FromHookPath(settings.RpcHookDllPath, Environment.ProcessId, Environment.ProcessPath),
                DllPath = settings.RpcHookDllPath,
                CriticalImagePath = LdapProtectionWiring.CriticalImagePath,
                CriticalCoordinator = provider.GetRequiredService<LsassInjectionCoordinator>(),
                Clock = provider.GetRequiredService<TimeProvider>(),
                Log = provider.GetRequiredService<IAgentLog>(),
                Probe = provider.GetRequiredService<InjectionProbeJob>(),
                Attempts = provider.GetRequiredService<RpcAttemptLedger>(),
                Uninjectable = provider.GetRequiredService<UninjectableProcessWarnings>(),
            });
        });
        services.AddSingleton<RpcInjectionHost>();
    }
}
