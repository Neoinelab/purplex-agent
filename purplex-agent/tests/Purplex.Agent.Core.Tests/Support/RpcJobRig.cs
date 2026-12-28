using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.RpcInjection;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Support;

internal sealed class RpcJobRig : IAsyncDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private Task? _running;

    public RpcJobRig(LsassInjectionCoordinator? coordinator = null)
        : this(new RpcJobRigOptions { Coordinator = coordinator })
    {
    }

    public RpcJobRig(RpcJobRigOptions options)
    {
        Processes = new FakeProcessInfoPort(Clock);
        Reasons = new StatusReasons(new ListAgentLog());
        Uninjectable = new UninjectableProcessWarnings(Log);
        Tracker = new RpcApplyTracker(new RpcApplyTrackerOptions { Reasons = Reasons, Log = Log, Attempts = Ledger, Clock = Clock });
        Recorder = new ProbeOutcomeRecorder(Reasons, Tracker, Clock) { Attempts = Ledger, Uninjectable = Uninjectable };
        Probe = options.ProbeIntervalSec is { } interval ? CreateProbe(interval) : null;
        Options = new RpcInjectionOptions
        {
            Processes = Processes,
            Notifications = Source,
            Readiness = Readiness,
            Attempt = options.Attempt ?? Attempt,
            Attempts = Ledger,
            Uninjectable = Uninjectable,
            Probe = Probe,
            Target = ScanTarget.FromHookPath(ProbeSamples.HookPath, ProbeSamples.SelfPid, ProbeSamples.SelfPath),
            DllPath = ProbeSamples.HookPath,
            CriticalImagePath = @"C:\Windows\System32\lsass.exe",
            Clock = Clock,
            Log = Log,
            CriticalCoordinator = options.Coordinator,
            MaxConcurrentCandidates = options.MaxConcurrentCandidates,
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

    /// <summary>시도 기록(PORTAL-004 3.9절). 주입 작업, 적용 추적기, 조사 기록이 함께 쓴다.</summary>
    public RpcAttemptLedger Ledger { get; } = new();

    public StatusReasons Reasons { get; }

    public UninjectableProcessWarnings Uninjectable { get; }

    public RpcApplyTracker Tracker { get; }

    public ProbeOutcomeRecorder Recorder { get; }

    public InjectionProbeJob? Probe { get; }

    public void Add(int pid, ProcessDetail? detail = null) => Processes.Add(pid, $"svc{pid}.exe", detail ?? ProbeSamples.Missing());

    public void Start() => _running = Task.Run(() => Job.RunAsync(_stop.Token));

    public void Offer(int pid) => Job.Offer(new ProcessEntry(pid, $"svc{pid}.exe"));

    private InjectionProbeJob CreateProbe(int intervalSec) => new(new InjectionProbeOptions
    {
        Mode = ProtectionMode.Both,
        IntervalSec = intervalSec,
        Scanner = new InjectionScanner(Processes, ScanTarget.FromHookPath(ProbeSamples.HookPath, ProbeSamples.SelfPid, ProbeSamples.SelfPath)),
        Recorder = Recorder,
        Clock = Clock,
    });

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
        Probe?.Dispose();
        Attempt.Dispose();
        _stop.Dispose();
    }
}

/// <summary>주입 작업 시험 도구의 선택값. <see cref="ProbeIntervalSec"/>가 null이면 정기 조사를 붙이지 않는다.</summary>
internal sealed record RpcJobRigOptions
{
    public LsassInjectionCoordinator? Coordinator { get; init; }

    public int? ProbeIntervalSec { get; init; }

    public IInjectionAttempt? Attempt { get; init; }

    /// <summary>동시에 처리하는 후보 수. 차례를 정해 놓고 보는 시험이 많아 하나를 기본으로 한다.</summary>
    public int MaxConcurrentCandidates { get; init; } = 1;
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
