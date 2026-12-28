using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Purplex.Agent.Communication.Channels;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Offsets;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Injection.Processes;
using Purplex.Agent.Injection.Symbols;

namespace Purplex.Agent.Service.Bootstrap;

/// <summary>운영 어댑터는 안전 잠금이 허락한 호스트에만 등록한다.</summary>
internal static class WindowsProtectionWiring
{
    /// <summary>서비스는 이 신호를 꺼 둔 채 만들고, 켜는 것은 제거 정리 명령뿐이다(INS-003 BR-26).</summary>
    public const string UnloadSignalName = @"Global\PurplexLdapUnload";

    public static void AddAdapters(IServiceCollection services)
    {
        services.AddSingleton<INtdsaiFile, SystemDirectoryImage>();
        services.AddSingleton<ILoadedImageReader>(_ => new WindowsLoadedImageReader("ntdsai.dll"));
        services.AddSingleton<WindowsSymbolSource>(provider => new WindowsSymbolSource(
            provider.GetRequiredService<ExecutionEnvironment>().ApplicationDirectory,
            provider.GetRequiredService<IAgentLog>()));
        services.AddSingleton<ISymbolSource>(provider => new SymbolWorkerSource(
            provider.GetRequiredService<WindowsSymbolSource>(),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<IAgentLog>()));
        AddCommonAdapters(services);
        services.AddSingleton<IUnloadSignal>(_ => new ManualUnloadSignal(UnloadSignalName, ChannelProfiles.LdapProduction.Access));
        LdapProtectionWiring.AddHookOffsets(services);
        LdapProtectionWiring.AddLdapProtection(services);
    }

    public static void AddCommonAdapters(IServiceCollection services)
    {
        services.TryAddSingleton<WindowsInjectionPort>();
        services.TryAddSingleton<IInjectionPort>(provider => provider.GetRequiredService<WindowsInjectionPort>());
        services.TryAddSingleton<LibraryLoadAttempt>();
        services.TryAddSingleton<IInjectionAttempt, ServiceLibraryLoad>();
        LdapProtectionWiring.AddCommonInjection(services);
    }
}
