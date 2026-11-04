using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Service.Commands;
using Purplex.Agent.Service.Hosting;

namespace Purplex.Agent.Service.Bootstrap;

/// <summary>한 번의 실행을 위한 의존 그래프. 서비스 로케이터가 새지 않도록 컨테이너는 여기서만 들고 단계 둘만 내보낸다.</summary>
public sealed class AgentComposition : IAsyncDisposable
{
    private readonly ServiceProvider _provider;

    private AgentComposition(ServiceProvider provider)
    {
        _provider = provider;
        Commands = provider.GetRequiredService<CommandRunner>();
        Host = provider.GetRequiredService<HostRunner>();
    }

    public CommandRunner Commands { get; }

    public HostRunner Host { get; }

    public static AgentComposition Create(ExecutionEnvironment environment, ConsoleStreams console, HostStartSignal signal)
    {
        var services = new ServiceCollection();
        services.AddSingleton(environment);
        services.AddSingleton(console);
        services.AddSingleton(signal);
        AdapterWiring.AddAgentInfrastructure(services);
        StageWiring.AddRunStages(services);
        return new AgentComposition(services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true }));
    }

    public ValueTask DisposeAsync() => _provider.DisposeAsync();
}
