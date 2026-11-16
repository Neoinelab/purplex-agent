using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.RpcInjection;
using Purplex.Agent.Core.Rules;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Infrastructure.Rules;

namespace Purplex.Agent.Service.Tests.Support;

public sealed partial class StartPathRig
{
    private FakeProcessInfoPort? _processes;

    public FakeProcessInfoPort Processes => _processes ??= new FakeProcessInfoPort(Clock);

    public FakeProcessNotifications Notifications { get; } = new();

    private void AddRpcFakes(IServiceCollection services)
    {
        services.AddSingleton<IProcessInfoPort>(Processes);
        services.AddSingleton<IProcessCreationSource>(Notifications);
        services.AddSingleton<IRpcInjectionReadiness>(new FakeRpcReadiness(RpcWriter, RpcPipe));
        services.AddKeyedSingleton<IRuleWatcher>(RpcKey, RpcWatch);
        services.AddSingleton<IRpcPipeStarter>(RpcPipe);
        services.AddSingleton(provider => new RpcRuleApplier(
            provider.GetRequiredService<RpcDocumentFactory>(),
            RpcWriter,
            provider.GetRequiredService<RpcApplyTracker>()));
        services.AddSingleton(provider => new RpcStartupSelector(
            new RecordingRpcFiles(Order, provider.GetRequiredKeyedService<RuleFileStore>(RpcKey), _filesScript),
            provider.GetRequiredService<RpcDocumentFactory>(),
            provider.GetRequiredService<StatusReasons>()));
    }
}

public sealed class FakeProcessNotifications : IProcessCreationSource
{
    private IProcessCandidateSink? _sink;
    private int _starts;
    private int _stops;
    private CancellationTokenRegistration _registration;
    private readonly TaskCompletionSource _stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public int Starts => Volatile.Read(ref _starts);

    public int Stops => Volatile.Read(ref _stops);

    public Task Stopped => _stopped.Task;

    public Task<bool> StartAsync(IProcessCandidateSink sink, CancellationToken cancellationToken)
    {
        _sink = sink;
        _registration = cancellationToken.Register(() => Interlocked.Increment(ref _stops));
        Interlocked.Increment(ref _starts);
        return Task.FromResult(true);
    }

    public void Publish(int pid) => _sink!.Offer(new ProcessEntry(pid, $"svc{pid}.exe"));

    public Task StopAsync()
    {
        _registration.Dispose();
        Interlocked.Increment(ref _stops);
        _stopped.TrySetResult();
        return Task.CompletedTask;
    }
}

internal sealed class FakeRpcReadiness(FakeRpcWriter writer, FakeRpcPipe pipe) : IRpcInjectionReadiness
{
    public bool IsReady => writer.Documents.Count > 0 && pipe.Starts > 0 && pipe.Throw is null && pipe.CanCreate;
}
