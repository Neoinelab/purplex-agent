using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Support;

/// <summary>
/// 로그 빈도 제한(RPC-001 BR-66)을 건 RPC 이벤트 경로. 계약(Core.Logging): <c>RpcLogGate(TimeProvider, IAgentLog)</c>와 <c>IAgentLog For(RpcLogKind)</c>,
/// Core.Events: <c>RpcEventIntake(RpcEventLineReader, RpcIntakeLimits, RpcLogGate)</c>, <c>RulesetHashWatch.ForRpc(TimeProvider, RpcLogGate)</c>,
/// Core.Applying: <c>RpcApplyTrackerOptions.Gate</c>(<c>RpcLogGate?</c>).
/// </summary>
internal sealed class RpcGatedFlow
{
    public const string Hash7 = "00c1a2b3d4e5f607";

    public RpcGatedFlow(EventMemoryQueue queue)
    {
        Queue = queue;
        Gate = new RpcLogGate(Clock, Log);
        Intake = new RpcEventIntake(new RpcEventLineReader(Gate.For(RpcLogKind.UnreadableLine)), new RpcIntakeLimits(100, 1024), Gate);
        HashWatch = RulesetHashWatch.ForRpc(Clock, Gate);
        Tracker = new RpcApplyTracker(new RpcApplyTrackerOptions { Reasons = Reasons, Log = Log, HashWatch = HashWatch, Gate = Gate });
        Producer = new RpcEventProducer(
            Intake,
            new RpcEventStages
            {
                AgentId = "dc01",
                Throttle = new EventThrottle(0, Clock),
                Reports = Tracker,
                HashWatch = HashWatch,
                Status = new RpcRuntimeStatus(Tracker, Counters, Clock),
                Counters = Counters,
                Log = Log,
                CounterLog = Gate.For(RpcLogKind.DllCounters),
            },
            queue);
    }

    public SettableClock Clock { get; } = new();

    public ListAgentLog Log { get; } = new();

    public StatusReasons Reasons { get; } = new(new ListAgentLog());

    public RuntimeCounters Counters { get; } = new();

    public RpcLogGate Gate { get; }

    public RpcEventIntake Intake { get; }

    public RulesetHashWatch HashWatch { get; }

    public RpcApplyTracker Tracker { get; }

    public EventMemoryQueue Queue { get; }

    public RpcEventProducer Producer { get; }

    public void Receive(byte[] line, uint connectionProcessId = RpcEvents.DefaultProcessId)
    {
        Intake.OpenConnection(connectionProcessId).Accept(line);
        Producer.ProcessAvailable();
    }
}
