using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.RpcInjection;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Support;

internal sealed class RpcJobRig : IAsyncDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private Task? _running;

    public RpcJobRig(LsassInjectionCoordinator? coordinator = null)
    {
        Processes = new FakeProcessInfoPort(Clock);
        Options = new RpcInjectionOptions
        {
            Processes = Processes,
            Notifications = Source,
            Readiness = Readiness,
            Attempt = Attempt,
            Target = ScanTarget.FromHookPath(ProbeSamples.HookPath, ProbeSamples.SelfPid, ProbeSamples.SelfPath),
            DllPath = ProbeSamples.HookPath,
            CriticalImagePath = @"C:\Windows\System32\lsass.exe",
            Clock = Clock,
            Log = Log,
            CriticalCoordinator = coordinator,
        };
        Job = new RpcInjectionJob(Options);
    }

    public ManualTimeProvider Clock { get; } = new();

    public ListAgentLog Log { get; } = new();

    public FakeProcessInfoPort Processes { get; }

    public RpcTestNotifications Source { get; } = new();

    public RpcTestReadiness Readiness { get; } = new();

    public RpcTestAttempt Attempt { get; } = new();

    public RpcInjectionOptions Options { get; }

    public RpcInjectionJob Job { get; }

    public void Add(int pid, ProcessDetail? detail = null) => Processes.Add(pid, $"svc{pid}.exe", detail ?? ProbeSamples.Missing());

    public void Start() => _running = Task.Run(() => Job.RunAsync(_stop.Token));

    public void Offer(int pid) => Job.Offer(new ProcessEntry(pid, $"svc{pid}.exe"));

    public static void Until(Func<bool> condition) => Assert.True(SpinWait.SpinUntil(condition, TimeSpan.FromSeconds(5)));

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        Attempt.Release.Set();
        if (_running is not null)
        {
            await _running.WaitAsync(TimeSpan.FromSeconds(5));
        }

        Job.Dispose();
        Attempt.Dispose();
        _stop.Dispose();
    }
}

internal sealed class RpcTestReadiness : IRpcInjectionReadiness
{
    public bool IsReady { get; set; } = true;
}

internal sealed class RpcTestNotifications : IProcessCreationSource
{
    private IProcessCandidateSink? _sink;
    private int _starts;
    private int _stops;

    public int Starts => Volatile.Read(ref _starts);

    public int Stops => Volatile.Read(ref _stops);

    public bool RegistrationSucceeds { get; set; } = true;

    public Action<IProcessCandidateSink>? DuringStart { get; set; }

    public Task<bool> StartAsync(IProcessCandidateSink sink, CancellationToken cancellationToken)
    {
        _sink = sink;
        Interlocked.Increment(ref _starts);
        DuringStart?.Invoke(sink);
        return Task.FromResult(RegistrationSucceeds);
    }

    public void Publish(int pid) => _sink!.Offer(new ProcessEntry(pid, $"svc{pid}.exe"));

    public Task StopAsync()
    {
        Interlocked.Increment(ref _stops);
        return Task.CompletedTask;
    }
}

internal sealed class RpcTestAttempt : IInjectionAttempt, IDisposable
{
    private readonly object _gate = new();
    private readonly List<InjectionRequest> _requests = [];

    public ManualResetEventSlim Entered { get; } = new(false);

    public ManualResetEventSlim Release { get; } = new(true);

    public AttemptResult Result { get; set; } = AttemptResult.Success;

    public Exception? Failure { get; set; }

    public InjectionRequest[] Requests
    {
        get { lock (_gate) { return [.. _requests]; } }
    }

    public ProtectionRead ReadProtection(InjectionRequest request) => ProtectionRead.No;

    public AttemptResult Run(InjectionRequest request)
    {
        lock (_gate)
        {
            _requests.Add(request);
        }

        Entered.Set();
        Assert.True(Release.Wait(TimeSpan.FromSeconds(10)));
        if (Failure is { } failure)
        {
            throw failure;
        }

        return Result;
    }

    public void Dispose()
    {
        Entered.Dispose();
        Release.Dispose();
    }
}
