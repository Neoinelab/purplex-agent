using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Startup;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Service.Runtime;

namespace Purplex.Agent.Service.Tests.Hosting;

/// <summary>
/// 파이프 관찰자 계약(BR-61): <c>new PipeEventObserver(EventProducer producer, ApplyTracker tracker, ProtectionWaiter waiter)</c>
/// (Service.Runtime)가 <c>IPipeServerObserver</c>를 구현해 줄은 producer 입구로, 연결 변화는 적용 추적과 대기 판단으로 넘긴다.
/// </summary>
public sealed class PipeEventObserverTests
{
    private readonly ManualTimeProvider _clock = new();
    private readonly ListAgentLog _log = new();
    private readonly FakeApplyEffects _effects = new();
    private readonly StatusReasons _reasons = new(new ListAgentLog());

    // Scenario: LDAP-002/S-62 파이프 관찰자가 줄과 연결 변화를 넘긴다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-62")]
    public void Observer_LineAndConnectionOn_ProducerGetsLineAndTrackerStartsItsTimer()
    {
        var tracker = new ApplyTracker(_effects, _log, new ApplyTrackerOptions { Reasons = _reasons, Clock = _clock });
        tracker.Publish(Documents.A, ApplyOrigin.OperatorEdit);
        var producer = NewProducer();
        var waiter = new ProtectionWaiter(new PathServices(_clock, _log, _reasons));
        var observer = new PipeEventObserver(producer, tracker, waiter);

        observer.LineReceived(LdapEvents.SearchLine("dc=example"));
        observer.ConnectionChanged(true);

        Assert.Equal(1, producer.ProcessAvailable());
        // 연결이 알려졌으므로 10초 뒤에는 같은 문서를 다시 쓰고, 다시 쓰기 3번 뒤 응답 없음이 된다(PORTAL-004 BR-1·BR-3).
        _clock.Advance(TimeSpan.FromSeconds(10));
        tracker.CheckTimeout();
        Assert.Equal(2, _effects.Writes.Count);
        var last = ApplyResult.None;
        for (var rewrite = 0; rewrite < 3; rewrite++)
        {
            _clock.Advance(TimeSpan.FromSeconds(10));
            last = tracker.CheckTimeout().Result;
        }

        Assert.Equal(ApplyResult.TimedOut, last);
    }

    private EventProducer NewProducer()
    {
        var intake = new EventIntake(new LdapEventLineReader(_log), new ReceiveBuffer(100), new ManagementBuffer(1024, _log));
        var stages = new EventStages
        {
            AgentId = "agent-1",
            Throttle = new EventThrottle(0, _clock),
            Reports = new Idle(),
            HashWatch = new RulesetHashWatch(_clock, _log),
            Status = new Idle(),
            RecentEvents = new Idle(),
        };
        return new EventProducer(intake, stages, new EventMemoryQueue(100));
    }

    private sealed class Idle : IApplyReportHandler, IRuntimeStatusSource, IRecentEventSink
    {
        public ApplyOutcome HandleReport(LdapEventEntry entry) => new(ApplyResult.None);

        public StatusAttachment Current() => new(0, 0, 0, 0);

        public void Append(NormalizedEvent item)
        {
        }
    }
}
