using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Events;

public sealed class EventProducerTests
{
    private sealed class CountingReports : IApplyReportHandler
    {
        public int Handled { get; private set; }

        public ApplyOutcome HandleReport(LdapEventEntry entry)
        {
            Handled++;
            return new ApplyOutcome(ApplyResult.None);
        }
    }

    private sealed class FixedStatus : IRuntimeStatusSource
    {
        public StatusAttachment Current() => new(3, 120, 10, 2);
    }

    private sealed class ListRecentEvents : IRecentEventSink
    {
        public List<NormalizedEvent> Items { get; } = [];

        public void Append(NormalizedEvent item) => Items.Add(item);
    }

    private sealed class Flow
    {
        public Flow(int receiveCapacity = 100, int maxPerSecond = 0)
        {
            ReceiveBuffer = new ReceiveBuffer(receiveCapacity);
            Management = new ManagementBuffer(1024, Log);
            Limiter = new EventThrottle(maxPerSecond, Clock);
            HashWatch = new RulesetHashWatch(Clock, Log);
            Queue = new EventMemoryQueue(1000);
            var intake = new EventIntake(new LdapEventLineReader(Log), ReceiveBuffer, Management);
            var stages = new EventStages
            {
                AgentId = "agent-1",
                Throttle = Limiter,
                Reports = Reports,
                HashWatch = HashWatch,
                Status = new FixedStatus(),
                RecentEvents = Recent,
            };
            Producer = new EventProducer(intake, stages, Queue);
        }

        public ManualTimeProvider Clock { get; } = new();

        public ListAgentLog Log { get; } = new();

        public ReceiveBuffer ReceiveBuffer { get; }

        public ManagementBuffer Management { get; }

        public EventThrottle Limiter { get; }

        public RulesetHashWatch HashWatch { get; }

        public CountingReports Reports { get; } = new();

        public ListRecentEvents Recent { get; } = new();

        public EventMemoryQueue Queue { get; }

        public EventProducer Producer { get; }

        public void Receive(byte[] line)
        {
            Producer.Accept(line);
            Producer.ProcessAvailable();
        }

        public async Task<FakeEventTransport> DeliverAsync(int expected)
        {
            var transport = new FakeEventTransport();
            using var stop = new CancellationTokenSource();
            var run = new EventConsumer(Queue, transport, new EventConsumerReporting(Log, TimeProvider.System)).RunAsync(stop.Token);
            Assert.True(SpinWait.SpinUntil(() => transport.Received.Count >= expected, TimeSpan.FromSeconds(10)));
            await stop.CancelAsync();
            await run.WaitAsync(TimeSpan.FromSeconds(10));
            return transport;
        }
    }

    // Scenario: LDAP-001/S-60 이벤트가 순서대로 전송 창구에 도착한다
    [Fact]
    [Trait("Scenario", "LDAP-001/S-60")]
    public async Task Accept_ThreeLines_ArriveAtTransportInOrder()
    {
        var flow = new Flow();
        foreach (var dn in new[] { "a", "b", "c" })
        {
            flow.Receive(LdapEvents.SearchLine(dn));
        }

        var transport = await flow.DeliverAsync(3);

        Assert.Equal(["a", "b", "c"], transport.Received.Select(item => item.Source.Dn));
        Assert.Equal(0, flow.ReceiveBuffer.DroppedCount);
    }

    // Scenario: LDAP-001/S-64 정규화는 번호와 판정 값을 맞춘다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-64")]
    [InlineData("protection_added", "Allowed", 257, "allow")]
    [InlineData("protection_removed", "Allowed", 258, "allow")]
    [InlineData("add", "Allowed", 259, "allow")]
    [InlineData("delete", "Blocked", 260, "block")]
    [InlineData("modify", "Allowed", 261, "allow")]
    [InlineData("modifydn", "Blocked", 262, "block")]
    [InlineData("search", "Blocked", 263, "block")]
    [InlineData("compare", "Allowed", 264, "allow")]
    [InlineData("extended", "Blocked", 265, "block")]
    [InlineData("config_updated", "Allowed", 266, "allow")]
    [InlineData("config_rejected", "Allowed", 267, "allow")]
    public void Normalize_OperationAndAction_MapToEventNumberAndVerdict(string operation, string action, int number, string verdict)
    {
        var entry = new LdapEventEntry { Operation = operation, Action = action, NativeEventId = 1, Timestamp = 1 };

        var normalized = EventNormalizer.Normalize(entry, "agent-1");

        Assert.Equal(number, normalized.EventNumber);
        Assert.Equal(verdict, normalized.Verdict);
        Assert.Equal("agent-1", normalized.AgentId);
    }

    // Scenario: LDAP-001/S-65 초당 처리량을 넘으면 실패로 센다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-65")]
    [InlineData(0, 100, false, 100, 0)]
    [InlineData(2, 3, false, 2, 1)]
    [InlineData(2, 2, true, 3, 0)]
    public void TryPass_WithinOneSecondWindow_PassesUpToLimitAndCountsRest(int limit, int count, bool nextSecond, int passed, int failed)
    {
        var clock = new ManualTimeProvider();
        var limiter = new EventThrottle(limit, clock);
        var passes = 0;

        for (var index = 0; index < count; index++)
        {
            passes += limiter.TryPass() ? 1 : 0;
        }

        if (nextSecond)
        {
            clock.Advance(TimeSpan.FromSeconds(1));
            passes += limiter.TryPass() ? 1 : 0;
        }

        Assert.Equal(passed, passes);
        Assert.Equal(failed, limiter.FailedCount);
    }

    // Scenario: LDAP-001/S-66 관리 이벤트는 수신 버퍼와 처리량 제한을 건너뛴다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-66")]
    [InlineData("buffer-full")]
    [InlineData("rate-exhausted")]
    public void Accept_ConfigUpdatedUnderPressure_StillReachesReportHandling(string condition)
    {
        var flow = condition == "buffer-full" ? new Flow(receiveCapacity: 2) : new Flow(maxPerSecond: 1);
        if (condition == "buffer-full")
        {
            flow.Producer.Accept(LdapEvents.SearchLine("a"));
            flow.Producer.Accept(LdapEvents.SearchLine("b"));
        }
        else
        {
            flow.Receive(LdapEvents.SearchLine("a"));
        }

        flow.Receive(LdapEvents.ManagementLine("config_updated", 7, "d", "r", 3));

        Assert.Equal(1, flow.Reports.Handled);
        Assert.Equal(0, flow.ReceiveBuffer.DroppedCount);
        Assert.Equal(0, flow.Limiter.FailedCount);
        Assert.Equal(0, flow.Management.DroppedCount);
    }

    // Scenario: LDAP-001/S-68 보호 시작과 해제 이벤트에 상태를 첨부한다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-68")]
    [InlineData("protection_added")]
    [InlineData("protection_removed")]
    public async Task Accept_ProtectionEvent_CarriesRuntimeStatusToTransport(string operation)
    {
        var flow = new Flow();

        flow.Receive(LdapEvents.ManagementLine(operation, reason: "x"));
        var transport = await flow.DeliverAsync(1);

        Assert.Equal(new StatusAttachment(3, 120, 10, 2), transport.Received[0].Status);
    }

    // Scenario: LDAP-001/S-69 판정에 쓴 규칙이 최근 문서가 아니면 경고만 남긴다
    [Theory]
    [Trait("Scenario", "LDAP-001/S-69")]
    [InlineData("h4", 1, 0, 0)]
    [InlineData("h2", 1, 0, 0)]
    [InlineData("h1", 1, 0, 1)]
    [InlineData("", 1, 0, 0)]
    [InlineData("h1", 2, 59, 1)]
    [InlineData("h1", 2, 60, 2)]
    public void Accept_EventWithStaleRulesetHash_WarnsAtMostOncePerMinuteAndStillDelivers(string hash, int times, int gapSeconds, int warnings)
    {
        var flow = new Flow();
        foreach (var remembered in new[] { "h1", "h2", "h3", "h4" })
        {
            flow.HashWatch.Remember(remembered);
        }

        for (var index = 0; index < times; index++)
        {
            flow.Receive(LdapEvents.SearchLine("PRIVATEDN", "PRIVATEFILTER", hash, index + 1));
            flow.Clock.Advance(TimeSpan.FromSeconds(gapSeconds));
        }

        Assert.Equal(warnings, flow.Log.Warnings.Count(line => line.Contains("최근 문서와 다릅니다", StringComparison.Ordinal)));
        Assert.Equal(times, flow.Queue.Count);
        Assert.DoesNotContain(flow.Log.All, line => line.Contains("PRIVATEDN", StringComparison.Ordinal) || line.Contains("PRIVATEFILTER", StringComparison.Ordinal));
    }
}
