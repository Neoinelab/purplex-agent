using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Probing;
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
        services.AddSingleton<IRuleDocumentValidator>(provider =>
            new NativeRuleDocumentValidator(provider.GetRequiredService<ExecutionEnvironment>().ApplicationDirectory));
    }
}
