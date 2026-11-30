using System.Text;
using System.Text.Json;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Events;

/// <summary>
/// 처리 수·차단 수(BR-63)의 계약: <c>RuntimeCounters</c>(Core.Events)가 <c>long Processed</c>, <c>long Blocked</c>를 읽게 하고,
/// <c>EventStages.Counters</c>(<c>RuntimeCounters</c>, 기본값은 새 객체)로 생산자에 연결한다. 상태 첨부는 이 값으로 만든다.
/// </summary>
public sealed class EventCountingTests
{
    private readonly RuntimeCounters _counters = new();
    private readonly ListAgentLog _log = new();
    private readonly ManualTimeProvider _clock = new();

    private sealed class NoStatus : IRuntimeStatusSource
    {
        public StatusAttachment Current() => new(0, 0, 0, 0);
    }

    private sealed class NoReports : IApplyReportHandler
    {
        public ApplyOutcome HandleReport(LdapEventEntry entry) => new(ApplyResult.None);
    }

    private sealed class NoRecentEvents : IRecentEventSink
    {
        public void Append(NormalizedEvent item)
        {
        }
    }

    private EventProducer ProducerWith(int maxPerSecond)
    {
        var intake = new EventIntake(new LdapEventLineReader(_log), new ReceiveBuffer(100), new ManagementBuffer(1024, _log));
        var stages = new EventStages
        {
            AgentId = "agent-1",
            Throttle = new EventThrottle(maxPerSecond, _clock),
            Reports = new NoReports(),
            HashWatch = new RulesetHashWatch(_clock, _log),
            Status = new NoStatus(),
            RecentEvents = new NoRecentEvents(),
            Counters = _counters,
        };
        return new EventProducer(intake, stages, new EventMemoryQueue(1000));
    }

    private static byte[] Line(string operation, string action, long id) =>
        Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["Operation"] = operation,
            ["Dn"] = "dc=example",
            ["Action"] = action,
            ["NativeEventId"] = id,
            ["Timestamp"] = 1700000000000L + id,
        }));

    // Scenario: LDAP-002/S-64 처리 수와 차단 수를 BR-63대로 센다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-64")]
    public void ProcessAvailable_SearchAddAndManagementEvents_CountsGeneralAndBlockedOnly()
    {
        var producer = ProducerWith(maxPerSecond: 0);
        producer.Accept(Line("search", "Allowed", 1));
        producer.Accept(Line("add", "Blocked", 2));
        producer.Accept(LdapEvents.ManagementLine("config_updated", sequence: 1));

        producer.ProcessAvailable();

        Assert.Equal(2, _counters.Processed);
        Assert.Equal(1, _counters.Blocked);
    }

    // Scenario: LDAP-002/S-64 처리 수와 차단 수를 BR-63대로 센다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-64")]
    public void ProcessAvailable_NoEvents_LeavesBothCountsAtZero()
    {
        var producer = ProducerWith(maxPerSecond: 0);

        producer.ProcessAvailable();

        Assert.Equal(0, _counters.Processed);
        Assert.Equal(0, _counters.Blocked);
    }

    // Scenario: LDAP-002/S-65 처리량 제한에 걸린 이벤트는 처리 수에 넣지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-65")]
    public void ProcessAvailable_ThreeEventsWithinOneSecondUnderLimitOfOne_CountsOne()
    {
        var producer = ProducerWith(maxPerSecond: 1);
        for (var id = 1; id <= 3; id++)
        {
            producer.Accept(Line("search", "Allowed", id));
        }

        producer.ProcessAvailable();

        Assert.Equal(1, _counters.Processed);
    }

    // Scenario: LDAP-002/S-66 수를 세는 전송 창구가 성공을 돌려준다
    [Fact]
    [Trait("Scenario", "LDAP-002/S-66")]
    public async Task SendAsync_TwoEvents_BothSucceedAndCountIsTwo()
    {
        var transport = new CountingEventTransport();

        var first = await transport.SendAsync(LdapEvents.Normalized("a", 1), CancellationToken.None);
        var second = await transport.SendAsync(LdapEvents.Normalized("b", 2), CancellationToken.None);

        Assert.Equal(SendResultKind.Sent, first.Kind);
        Assert.Equal(SendResultKind.Sent, second.Kind);
        Assert.Equal(2, transport.SentCount);
    }
}
