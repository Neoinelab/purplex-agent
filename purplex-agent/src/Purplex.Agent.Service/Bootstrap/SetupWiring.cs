using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;
using Purplex.Agent.Core.InstallSetup;
using Purplex.Agent.Infrastructure.InstallSetup;
using Purplex.Agent.Service.Commands;

namespace Purplex.Agent.Service.Bootstrap;

/// <summary>
/// setup 명령의 포트와 러너 등록. 시험은 조립 뒤 포트만 덮어쓸 수 있어 구현은 모두 인터페이스로 등록한다.
/// 호출하는 쪽이 <see cref="ExecutionEnvironment"/>, <see cref="TimeProvider"/>, <see cref="OffsetsCommand"/>를 먼저 등록해야 한다.
/// </summary>
internal static class SetupWiring
{
    private const string SettingsKeyPath = @"Software\PurpleXAgent\Settings";
    private const string ServiceKeyPath = @"SYSTEM\CurrentControlSet\Services\" + AgentHostFactory.WindowsServiceName;

    public static void AddSetup(IServiceCollection services)
    {
        services.AddSingleton<ISetupSecurity, WindowsSetupSecurity>();
        services.AddSingleton<ISetupFiles, SetupFileSystem>();
        services.AddSingleton<IMachineDataProtector, DpapiMachineProtector>();
        services.AddSingleton<ISetupOffsets, CommandSetupOffsets>();
        services.AddSingleton<IInstallSettingsStore>(_ => new RegistryInstallSettings(RegistryHive.LocalMachine, SettingsKeyPath));
        services.AddSingleton<IServiceEnvironment>(_ => new RegistryServiceEnvironment(RegistryHive.LocalMachine, ServiceKeyPath));
        services.AddSingleton(provider => ToPaths(provider.GetRequiredService<ExecutionEnvironment>()));
        services.AddSingleton(provider => new SetupPorts
        {
            Files = provider.GetRequiredService<ISetupFiles>(),
            Security = provider.GetRequiredService<ISetupSecurity>(),
            Protector = provider.GetRequiredService<IMachineDataProtector>(),
            Offsets = provider.GetRequiredService<ISetupOffsets>(),
            Settings = provider.GetRequiredService<IInstallSettingsStore>(),
            ServiceEnvironment = provider.GetRequiredService<IServiceEnvironment>(),
        });
        services.AddSingleton<SetupRunner>();
        services.AddSingleton<IAgentServiceRestarter>(_ => new WindowsAgentServiceRestarter(AgentHostFactory.WindowsServiceName));
        services.AddSingleton<TokenChangeRunner>();
    }

    public static SetupPaths ToPaths(ExecutionEnvironment environment) => new()
    {
        ProgramDataDirectory = environment.ProgramDataDirectory,
        InstallDirectory = environment.ApplicationDirectory,
        SymbolCacheDirectory = environment.SymbolCacheDirectory,
    };
}
