using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Purplex.Agent.Communication.Channels;
using Purplex.Agent.Core.InstallSetup;
using Purplex.Agent.Core.PlatformFilters;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Uninstall;
using Purplex.Agent.Infrastructure.InstallSetup;
using Purplex.Agent.Infrastructure.WindowsLog;
using Purplex.Agent.Injection.Processes;
using Purplex.Agent.Service.Hosting;

namespace Purplex.Agent.Service.Bootstrap;

/// <summary>
/// uninstall 명령의 조립과 서비스의 제거 표시 파일 조립. OS 포트는 시험이 덮어쓸 수 있게 모두 인터페이스로 등록하고,
/// 구현은 만들 때 Windows를 부르지 않는다.
/// </summary>
internal static class UninstallWiring
{
    /// <summary><see cref="SetupWiring"/>과 필터 엔진 등록이 같은 조립에 있어야 한다.</summary>
    public static void AddUninstallCommand(IServiceCollection services)
    {
        services.AddSingleton<IUninstallFiles, UninstallFileSystem>();
        services.AddSingleton<IRunningAccount, WindowsRunningAccount>();
        services.AddSingleton<IAgentServiceProbe>(_ => new WindowsAgentServiceProbe(AgentHostFactory.WindowsServiceName));
        services.AddSingleton<IUnloadTrigger>(_ => new UnloadSignalTrigger(WindowsProtectionWiring.UnloadSignalName));
        services.AddSingleton<ILsassModuleList>(_ => new WindowsLsassModuleList(LdapProtectionWiring.TargetFileName));
        services.AddSingleton<IEventSourceRegistry, WindowsEventSourceRegistry>();
        AddPortGroups(services);
        services.AddSingleton<UninstallRunner>();
        services.AddSingleton<CleanInstallRunner>();
    }

    /// <summary>서비스 모드의 "제거 중" 입력과 남은 표시 파일 지우기. 호출하는 쪽이 환경과 IAgentLog를 등록한다.</summary>
    public static void AddMarkerState(IServiceCollection services)
    {
        services.TryAddSingleton(provider => SetupWiring.ToPaths(provider.GetRequiredService<ExecutionEnvironment>()));
        services.TryAddSingleton<ISetupSecurity, WindowsSetupSecurity>();
        services.TryAddSingleton<IUninstallFiles, UninstallFileSystem>();
        services.AddSingleton<UninstallMarkerState>();
        services.AddSingleton<IUninstallState>(provider => provider.GetRequiredService<UninstallMarkerState>());
        services.AddSingleton<LeftoverUninstallMarker>();
        services.AddSingleton<LeftoverMarkerStart>();
    }

    private static void AddPortGroups(IServiceCollection services)
    {
        services.AddSingleton(provider => new UninstallDataPorts
        {
            Security = provider.GetRequiredService<ISetupSecurity>(),
            Files = provider.GetRequiredService<ISetupFiles>(),
            Entries = provider.GetRequiredService<IUninstallFiles>(),
        });
        services.AddSingleton(provider => new UninstallMachinePorts
        {
            Service = provider.GetRequiredService<IAgentServiceProbe>(),
            Settings = provider.GetRequiredService<IInstallSettingsStore>(),
            EventSources = provider.GetRequiredService<IEventSourceRegistry>(),
        });
        services.AddSingleton(provider => new UninstallProtectionPorts
        {
            Unload = provider.GetRequiredService<IUnloadTrigger>(),
            Modules = provider.GetRequiredService<ILsassModuleList>(),
            Filters = provider.GetRequiredService<IPlatformFilterEngine>(),
        });
        services.AddSingleton(provider => new UninstallPorts
        {
            Account = provider.GetRequiredService<IRunningAccount>(),
            Data = provider.GetRequiredService<UninstallDataPorts>(),
            Machine = provider.GetRequiredService<UninstallMachinePorts>(),
            Protection = provider.GetRequiredService<UninstallProtectionPorts>(),
        });
    }
}
