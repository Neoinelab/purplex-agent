using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Injection.Processes;

namespace Purplex.Agent.Service.Bootstrap;

/// <summary>
/// 주입 조사 작업과 캐시를 등록한다(RPC-002 BR-37). 호스트 기본 조립과 시작 경로에는 넣지 않는다.
/// <see cref="RpcChannelWiring"/> 뒤에 부른다. <see cref="IProcessInfoPort"/>가 이미 있으면 덮어쓰지 않는다.
/// </summary>
public static class InjectionProbeWiring
{
    public static void AddInjectionProbe(IServiceCollection services)
    {
        services.TryAddSingleton<IProcessInfoPort, WindowsProcessInfoPort>();
        services.AddSingleton(provider => new ProbeOutcomeRecorder(
            provider.GetRequiredService<StatusReasons>(),
            provider.GetRequiredService<RpcApplyTracker>(),
            provider.GetRequiredService<TimeProvider>()));
        services.AddSingleton(provider => provider.GetRequiredService<ProbeOutcomeRecorder>().Cache);
        services.AddSingleton(provider => new InjectionScanner(
            provider.GetRequiredService<IProcessInfoPort>(),
            ScanTarget.FromHookPath(
                provider.GetRequiredService<AgentSettings>().RpcHookDllPath,
                Environment.ProcessId,
                Environment.ProcessPath)));
        services.AddSingleton(provider =>
        {
            var settings = provider.GetRequiredService<AgentSettings>();
            return new InjectionProbeJob(new InjectionProbeOptions
            {
                Mode = settings.ProtectionMode,
                IntervalSec = settings.RpcInjectionProbeIntervalSec,
                Scanner = provider.GetRequiredService<InjectionScanner>(),
                Recorder = provider.GetRequiredService<ProbeOutcomeRecorder>(),
                Clock = provider.GetRequiredService<TimeProvider>(),
            });
        });
    }
}
