using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Logging;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Events;

/// <summary>RPC 처리 수는 처리량 제한을 통과한 일반 이벤트만 센다(HEALTH-001 BR-17, FR-HEALTH-04). 지금 동작의 회귀 시험이다.</summary>
public sealed class RpcThrottleCountTests
{
    // Scenario: HEALTH-001/S-27 RPC 처리 수는 처리량 제한을 통과한 이벤트만 센다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-27")]
    public void ProcessAvailable_FiveCallsInOneSecondWithLimitTwo_CountsTwoProcessedThreeLost()
    {
        var composer = new HealthComposerRig();
        var clock = new SettableClock();
        var log = new ListAgentLog();
        var gate = new RpcLogGate(clock, log);
        var intake = new RpcEventIntake(new RpcEventLineReader(gate.For(RpcLogKind.UnreadableLine)), new RpcIntakeLimits(100, 1024), gate);
        var hashWatch = RulesetHashWatch.ForRpc(clock, gate);
        var tracker = new RpcApplyTracker(new RpcApplyTrackerOptions { Reasons = new StatusReasons(log), Log = log, HashWatch = hashWatch, Gate = gate });
        var throttle = new EventThrottle(2, clock);
        var producer = new RpcEventProducer(
            intake,
            new RpcEventStages
            {
                AgentId = "dc01",
                Throttle = throttle,
                Reports = tracker,
                HashWatch = hashWatch,
                Status = new RpcRuntimeStatus(tracker, composer.Runtime, clock),
                Counters = composer.Runtime,
                Log = log,
                CounterLog = gate.For(RpcLogKind.DllCounters),
            },
            new EventMemoryQueue(1000));
        var before = composer.Compose().TotalProcessed;

        var connection = intake.OpenConnection(RpcEvents.DefaultProcessId);
        for (var index = 0; index < 5; index++)
        {
            connection.Accept(RpcEvents.CallLine());
        }

        producer.ProcessAvailable();

        Assert.Equal(2, composer.Runtime.Processed);
        Assert.Equal(3, throttle.FailedCount);
        Assert.Equal(before + 2, composer.Compose().TotalProcessed);
    }
}
