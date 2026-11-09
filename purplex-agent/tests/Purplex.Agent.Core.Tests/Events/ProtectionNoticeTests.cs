using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Events;

/// <summary>
/// 보호 시작·해제 판단이 이벤트 전달 큐에 묶이지 않는다(BR-65). 계약(Core.Events):
/// <c>IProtectionEventSink</c>는 <c>void OnProtectionAdded()</c>와 <c>void OnProtectionRemoved(string reason)</c>를 가지고,
/// <c>EventStages.Protection</c>(<c>IProtectionEventSink?</c>, 기본값 null)에 연결한다.
/// <c>EventProducer</c>는 관리 이벤트 protection_added·protection_removed를 처리할 때 큐에 넣기 전에 이 자리로 알린다.
/// 큐가 가득 차 이벤트가 버려지거나 consumer가 없어도 알림은 전달된다.
/// </summary>
public sealed class ProtectionNoticeTests
{
    private readonly ListAgentLog _log = new();
    private readonly ManualTimeProvider _clock = new();
    private readonly RecordingProtectionSink _sink = new();

    private sealed class RecordingProtectionSink : IProtectionEventSink
    {
        public List<string> Notices { get; } = [];

        public void OnProtectionAdded() => Notices.Add("added");

        public void OnProtectionRemoved(string reason) => Notices.Add("removed:" + reason);
    }

    private sealed class Idle : IApplyReportHandler, IRuntimeStatusSource, IRecentEventSink
    {
        public ApplyOutcome HandleReport(LdapEventEntry entry) => new(ApplyResult.None);

        public StatusAttachment Current() => new(0, 0, 0, 0);

        public void Append(NormalizedEvent item)
        {
        }
    }

    private EventProducer ProducerOver(EventMemoryQueue queue)
    {
        var idle = new Idle();
        var intake = new EventIntake(new LdapEventLineReader(_log), new ReceiveBuffer(100), new ManagementBuffer(1024, _log));
        var stages = new EventStages
        {
            AgentId = "agent-1",
            Throttle = new EventThrottle(0, _clock),
            Reports = idle,
            HashWatch = new RulesetHashWatch(_clock, _log),
            Status = idle,
            RecentEvents = idle,
            Protection = _sink,
        };
        return new EventProducer(intake, stages, queue);
    }

    // Scenario: LDAP-002/S-53 새 주입은 protection_added를 30초 기다린다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-53")]
    public void ProcessAvailable_QueueIsFullAndDropsEvents_StillNotifiesAddedAndRemoved()
    {
        var queue = new EventMemoryQueue(1);
        queue.Enqueue(LdapEvents.Normalized("먼저 들어간 이벤트"));
        var producer = ProducerOver(queue);
        producer.Accept(LdapEvents.ManagementLine("protection_added", sequence: 1));
        producer.Accept(LdapEvents.ManagementLine("protection_removed", reason: "함수 위치 없음"));

        producer.ProcessAvailable();

        Assert.Equal(["added", "removed:함수 위치 없음"], _sink.Notices);
        Assert.Equal(1, queue.Count);
        Assert.True(queue.DroppedCount >= 2);
    }

    // Scenario: LDAP-002/S-53 새 주입은 protection_added를 30초 기다린다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-53")]
    public void ProcessAvailable_NoConsumerRunning_NotifiesBeforeAnythingIsDelivered()
    {
        var queue = new EventMemoryQueue(1000);
        var producer = ProducerOver(queue);
        producer.Accept(LdapEvents.ManagementLine("protection_added", sequence: 1));

        producer.ProcessAvailable();

        Assert.Equal(["added"], _sink.Notices);
    }

    // Scenario: LDAP-002/S-53 새 주입은 protection_added를 30초 기다린다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-53")]
    public void ProcessAvailable_OtherManagementAndGeneralEvents_DoNotNotify()
    {
        var producer = ProducerOver(new EventMemoryQueue(1000));
        producer.Accept(LdapEvents.ManagementLine("config_updated", sequence: 1));
        producer.Accept(LdapEvents.SearchLine("dc=example"));

        producer.ProcessAvailable();

        Assert.Empty(_sink.Notices);
    }
}
