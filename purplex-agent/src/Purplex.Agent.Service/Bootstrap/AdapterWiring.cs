using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Offsets;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Injection.Symbols;
using Purplex.Agent.Service.Logging;
using Purplex.Agent.Injection.Processes;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Infrastructure.Rules;

namespace Purplex.Agent.Service.Bootstrap;

/// <summary>Core 포트의 구현(Infrastructure)을 등록하는 유일한 곳.</summary>
public static class AdapterWiring
{
    public static void AddAgentInfrastructure(IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IProcessInfoPort, WindowsProcessInfoPort>();
        PlatformFilterWiring.AddEngine(services);
        AddOffsetsPorts(services);
        SetupWiring.AddSetup(services);
        UninstallWiring.AddUninstallCommand(services);
        services.AddSingleton<IRuleDocumentValidator>(provider =>
            new NativeRuleDocumentValidator(provider.GetRequiredService<ExecutionEnvironment>().ApplicationDirectory));
    }

    // offsets 명령이 쓴다. 로그 파일을 만들지 않도록 심볼 쪽 로그는 조용한 로그다(HEALTH-001 BR-43). 호스트 조립은 따로 등록한다.
    private static void AddOffsetsPorts(IServiceCollection services)
    {
        services.AddSingleton<INtdsaiFile, SystemDirectoryImage>();
        services.AddSingleton<ISymbolSource>(provider => new SymbolWorkerSource(
            new WindowsSymbolSource(provider.GetRequiredService<ExecutionEnvironment>().ApplicationDirectory, QuietAgentLog.Instance),
            provider.GetRequiredService<TimeProvider>(),
            QuietAgentLog.Instance));
    }
}
