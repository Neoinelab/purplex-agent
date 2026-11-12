using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Probing;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Support;

/// <summary>
/// 조사 작업을 Core 타입만으로 조립한 시험 도구. 계약(Core.Probing): <c>InjectionScanner(IProcessInfoPort, ScanTarget)</c>,
/// <c>ProbeOutcomeRecorder(StatusReasons, RpcApplyTracker, TimeProvider)</c>(<c>Cache</c> 노출),
/// <c>InjectionProbeOptions { Mode, IntervalSec, Scanner, Recorder, Clock }</c>, <c>InjectionProbeJob(options) : IBackgroundWork</c>.
/// </summary>
internal sealed class ProbeRig : IAsyncDisposable
{
    public ProbeRig()
    {
        Port = new FakeProcessInfoPort(Clock);
        Tracker = new RpcApplyTracker(new RpcApplyTrackerOptions { Reasons = Reasons, Log = Log });
        Recorder = new ProbeOutcomeRecorder(Reasons, Tracker, Clock);
        Driver = new ProbeClockDriver(Clock, Port, Recorder.Cache);
    }

    public ManualTimeProvider Clock { get; } = new();

    public ListAgentLog Log { get; } = new();

    public StatusReasons Reasons { get; } = new(new ListAgentLog());

    public FakeProcessInfoPort Port { get; }

    public RpcApplyTracker Tracker { get; }

    public ProbeOutcomeRecorder Recorder { get; }

    public ProbeClockDriver Driver { get; }

    public InjectionProbeJob? Job { get; private set; }

    public string? Gap => Reasons.Get(StatusReasonSlot.RpcNotInjected);

    public string? Unknown => Reasons.Get(StatusReasonSlot.RpcInjectionStatusUnknown);

    public string? NoReport => Reasons.Get(StatusReasonSlot.RpcRulesNotApplied);

    /// <summary>조사 작업을 만들어 시작한다. 시험이 끝나면 멈춘다.</summary>
    public InjectionProbeJob Start(int intervalSec, ProtectionMode mode = ProtectionMode.Both)
    {
        var target = ScanTarget.FromHookPath(ProbeSamples.HookPath, ProbeSamples.SelfPid, ProbeSamples.SelfPath);
        Job = new InjectionProbeJob(new InjectionProbeOptions
        {
            Mode = mode,
            IntervalSec = intervalSec,
            Scanner = new InjectionScanner(Port, target),
            Recorder = Recorder,
            Clock = Clock,
        });
        Job.Start();
        if (mode != ProtectionMode.Ldap && intervalSec >= 1)
        {
            Driver.WaitUntilArmed();
        }

        return Job;
    }

    public async ValueTask DisposeAsync()
    {
        if (Job is not null)
        {
            await Job.StopAsync();
        }
    }
}
