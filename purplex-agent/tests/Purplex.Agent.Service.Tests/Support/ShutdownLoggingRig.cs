using System.Collections.Concurrent;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.RpcInjection;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Service.Hosting;

namespace Purplex.Agent.Service.Tests.Support;

internal sealed class ShutdownLoggingRig : IAsyncDisposable
{
    private readonly BackgroundStartPath _launcher;
    private readonly InjectionProbeJob _probe;

    public ShutdownLoggingRig(ControlledWarningLog log)
    {
        Log = log;
        Processes = new FakeProcessInfoPort(Clock);
        var target = ScanTarget.FromHookPath(ProbeSamples.HookPath, ProbeSamples.SelfPid, ProbeSamples.SelfPath);
        var reasons = new StatusReasons(log);
        var tracker = new RpcApplyTracker(new RpcApplyTrackerOptions { Reasons = reasons, Log = log });
        _probe = new InjectionProbeJob(new InjectionProbeOptions
        {
            Mode = ProtectionMode.Rpc,
            IntervalSec = 0,
            Clock = Clock,
            Scanner = new InjectionScanner(Processes, target),
            Recorder = new ProbeOutcomeRecorder(reasons, tracker, Clock),
        });
        Job = new RpcInjectionJob(new RpcInjectionOptions
        {
            Processes = Processes,
            Notifications = Notifications,
            Readiness = new ReadyRpcChannels(),
            Attempt = Attempt,
            Target = target,
            DllPath = ProbeSamples.HookPath,
            CriticalImagePath = @"C:\Windows\System32\lsass.exe",
            Clock = Clock,
            Log = log,
            Probe = _probe,
        });
        _launcher = new BackgroundStartPath(Clock, log);
        Host = new RpcInjectionHost(_launcher, Job, _probe);
    }

    public ManualTimeProvider Clock { get; } = new();

    public ControlledWarningLog Log { get; }

    public FakeProcessInfoPort Processes { get; }

    public FakeProcessNotifications Notifications { get; } = new();

    public DelayedInjectionAttempt Attempt { get; } = new();

    public RpcInjectionJob Job { get; }

    public RpcInjectionHost Host { get; }

    public Task WarningDelivery => _launcher.WarningDelivery;

    public async ValueTask DisposeAsync()
    {
        Log.Release.Set();
        Attempt.Release.Set();
        await Host.StopAsync().WaitAsync(TimeSpan.FromSeconds(5));
        await _probe.StopAsync().WaitAsync(TimeSpan.FromSeconds(5));
        if (Attempt.Entered.IsSet)
        {
            Assert.True(Attempt.Finished.Wait(TimeSpan.FromSeconds(5)));
        }

        if (Notifications.Starts > 0)
        {
            await Notifications.Stopped.WaitAsync(TimeSpan.FromSeconds(5));
        }

        Job.Dispose();
        _launcher.Dispose();
        Attempt.Dispose();
    }

    private sealed class ReadyRpcChannels : IRpcInjectionReadiness
    {
        public bool IsReady => true;
    }
}

internal sealed class DelayedInjectionAttempt : IInjectionAttempt, IDisposable
{
    private readonly ConcurrentQueue<InjectionRequest> _requests = new();
    private int _running;

    public ManualResetEventSlim Entered { get; } = new(false);

    public ManualResetEventSlim Release { get; } = new(false);

    /// <summary>시작한 시도가 모두 끝났다.</summary>
    public ManualResetEventSlim Finished { get; } = new(false);

    public InjectionRequest[] Requests => _requests.ToArray();

    public ProtectionRead ReadProtection(InjectionRequest request) => ProtectionRead.No;

    public AttemptResult Run(InjectionRequest request)
    {
        Interlocked.Increment(ref _running);
        _requests.Enqueue(request);
        Entered.Set();
        Assert.True(Release.Wait(TimeSpan.FromSeconds(30)));
        if (Interlocked.Decrement(ref _running) == 0)
        {
            Finished.Set();
        }

        return AttemptResult.Success;
    }

    public void Dispose()
    {
        Release.Set();
        Entered.Dispose();
        Release.Dispose();
        Finished.Dispose();
    }
}

internal sealed class ControlledWarningLog(string? blockedFragment) : IAgentLog, IDisposable
{
    private readonly ConcurrentQueue<string> _requested = new();
    private readonly ConcurrentQueue<string> _delivered = new();

    public ManualResetEventSlim Entered { get; } = new(false);

    public ManualResetEventSlim Release { get; } = new(false);

    public string[] Requested => _requested.ToArray();

    public string[] Delivered => _delivered.ToArray();

    public Exception? Failure { get; init; }

    public void Information(string message) => _delivered.Enqueue(message);

    public void Error(string message) => _delivered.Enqueue(message);

    public void Critical(string message) => _delivered.Enqueue(message);

    public void Warning(string message)
    {
        _requested.Enqueue(message);
        if (blockedFragment is not null && message.Contains(blockedFragment, StringComparison.Ordinal))
        {
            Entered.Set();
            Assert.True(Release.Wait(TimeSpan.FromSeconds(30)));
        }

        if (Failure is { } failure)
        {
            throw failure;
        }

        _delivered.Enqueue(message);
    }

    public void Dispose()
    {
        Release.Set();
        Entered.Dispose();
        Release.Dispose();
    }
}
