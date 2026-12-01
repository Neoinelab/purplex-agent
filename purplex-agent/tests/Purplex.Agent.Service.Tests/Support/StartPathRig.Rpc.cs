using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Health;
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

    /// <summary>프로세스 목록 Fake. 판정의 LSASS 검사가 사유를 켜지 않게 lsass.exe를 미리 둔다(HEALTH-001 BR-8). RPC 프로세스가 아니라 주입 조사는 세지 않는다.</summary>
    public FakeProcessInfoPort Processes => _processes ??= WithLsass(new FakeProcessInfoPort(Clock));

    public FakeProcessNotifications Notifications { get; } = new();

    /// <summary>판정의 445 연결 확인 Fake(HEALTH-001 BR-9). 기본은 연결 성공이다.</summary>
    public FakePortProbe Port445 { get; } = new();

    /// <summary>지표 HTTP 수신 Fake(HEALTH-001 BR-45). 호스트 시험이 실제 포트를 열지 않게 한다.</summary>
    public FakeMetricsListener MetricsListener { get; } = new();

    private static FakeProcessInfoPort WithLsass(FakeProcessInfoPort port)
    {
        port.AddSystem(640, "lsass.exe", new ProcessDetail { CanReceiveRules = false });
        return port;
    }

    private void AddRpcFakes(IServiceCollection services)
    {
        services.AddSingleton<IProcessInfoPort>(Processes);
        services.AddSingleton<ILoopbackPortProbe>(Port445);
        services.AddSingleton<IMetricsListener>(MetricsListener);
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
