using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.InstallSetup;
using Purplex.Agent.Core.Uninstall;
using Purplex.Agent.Service.Commands;
using Purplex.Agent.Service.Hosting;

namespace Purplex.Agent.Service.Bootstrap;

/// <summary>조립에 더하는 값. 시작 신호와, 조립이 끝난 등록 위에 덮어쓸 포트(시험이 Windows 대신 Fake를 끼울 때 쓴다).</summary>
public sealed record CompositionOptions(HostStartSignal Signal, Action<IServiceCollection>? PortOverrides = null);

/// <summary>한 번의 실행을 위한 의존 그래프. 서비스 로케이터가 새지 않도록 컨테이너는 여기서만 들고 단계만 내보낸다.</summary>
public sealed class AgentComposition : IAsyncDisposable
{
    private readonly ServiceProvider _provider;

    private AgentComposition(ServiceProvider provider)
    {
        _provider = provider;
        Commands = provider.GetRequiredService<CommandRunner>();
        Filters = provider.GetRequiredService<PlatformFilterCommand>();
        Status = provider.GetRequiredService<StatusCommand>();
        Offsets = provider.GetRequiredService<OffsetsCommand>();
        Host = provider.GetRequiredService<HostRunner>();
        Setup = provider.GetRequiredService<SetupRunner>();
        TokenChange = provider.GetRequiredService<TokenChangeRunner>();
        Uninstall = provider.GetRequiredService<UninstallRunner>();
        CleanInstall = provider.GetRequiredService<CleanInstallRunner>();
    }

    public CommandRunner Commands { get; }

    public PlatformFilterCommand Filters { get; }

    public StatusCommand Status { get; }

    public OffsetsCommand Offsets { get; }

    public HostRunner Host { get; }

    public SetupRunner Setup { get; }

    public TokenChangeRunner TokenChange { get; }

    public UninstallRunner Uninstall { get; }

    public CleanInstallRunner CleanInstall { get; }

    public static AgentComposition Create(ExecutionEnvironment environment, ConsoleStreams console, CompositionOptions options)
    {
        var services = new ServiceCollection();
        services.AddSingleton(environment);
        services.AddSingleton(console);
        services.AddSingleton(options.Signal);
        AdapterWiring.AddAgentInfrastructure(services);
        StageWiring.AddRunStages(services);
        options.PortOverrides?.Invoke(services);
        return new AgentComposition(services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true }));
    }

    public ValueTask DisposeAsync() => _provider.DisposeAsync();
}
