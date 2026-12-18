using System.Text;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Events;

/// <summary>
/// LDAP-004의 이벤트 읽기와 처리. 계약: <c>LdapEventEntry</c>에 <c>InputLimit</c>(string)과
/// <c>ConnectionsDropped</c>·<c>EventsLost</c>·<c>OtherLost</c>·<c>DiagnosticsLost</c>·<c>FaultsCaught</c>(long)가 생기고,
/// <c>dll_counters</c>는 이벤트 번호 268인 관리 이벤트다. 경고 로그는 <c>EventStages.Log</c>로 나간다.
/// </summary>
public sealed class LdapSafetyEventTests
{
    private const string WarningStart = "LDAP DLL의 유실·오류 수가 늘었습니다";

    private sealed class CountingReports : IApplyReportHandler
    {
        public int Handled { get; private set; }

        public ApplyOutcome HandleReport(LdapEventEntry entry)
        {
            Handled++;
            return new ApplyOutcome(ApplyResult.None);
        }
    }

    private sealed class CountingProtection : IProtectionEventSink
    {
        public int Calls { get; private set; }

        public void OnProtectionAdded() => Calls++;

        public void OnProtectionRemoved(string reason) => Calls++;
    }

    private sealed class FixedStatus : IRuntimeStatusSource
    {
        public StatusAttachment Current() => new(3, 120, 10, 2);
    }

    private sealed class NoRecent : IRecentEventSink
    {
        public void Append(NormalizedEvent item)
        {
        }
    }

    private sealed class Flow
    {
        public Flow(int maxPerSecond = 0)
        {
            Reader = new LdapEventLineReader(Log);
            Limiter = new EventThrottle(maxPerSecond, Clock);
            Queue = new EventMemoryQueue(1000);
            var intake = new EventIntake(Reader, new ReceiveBuffer(100), new ManagementBuffer(1024, Log));
            Producer = new EventProducer(
                intake,
                new EventStages
                {
                    AgentId = "agent-1",
                    Throttle = Limiter,
                    Reports = Reports,
                    HashWatch = new RulesetHashWatch(Clock, Log),
                    Status = new FixedStatus(),
                    RecentEvents = new NoRecent(),
                    Protection = Protection,
                    Log = Log,
                    Counters = Counters,
                },
                Queue);
        }

        public ManualTimeProvider Clock { get; } = new();

        public ListAgentLog Log { get; } = new();

        public LdapEventLineReader Reader { get; }

        public EventThrottle Limiter { get; }

        public CountingReports Reports { get; } = new();

        public CountingProtection Protection { get; } = new();

        public EventMemoryQueue Queue { get; }

        public RuntimeCounters Counters { get; } = new();

        public EventProducer Producer { get; }

        public void Receive(byte[] line)
        {
            Producer.Accept(line);
            Producer.ProcessAvailable();
        }

        public List<string> CounterWarnings() =>
            [.. Log.Warnings.Where(line => line.StartsWith(WarningStart, StringComparison.Ordinal))];
    }

    private static string Warning(long dropped, long events, long other, long diagnostics, long faults) =>
        $"{WarningStart} (연결 기록 {dropped}, 이벤트 {events}, 그 밖 {other}, 진단 {diagnostics}, 잡은 오류 {faults})";

    // Scenario: LDAP-004/S-06 상한 초과 이벤트 예시를 양쪽이 같게 만들고 읽는다
    [Fact]
    [Trait("Scenario", "LDAP-004/S-06")]
    public void TryRead_SearchLimitExceededSample_YieldsInputLimitAndEmptyFilterAndAttributes()
    {
        var line = Encoding.UTF8.GetBytes(ContractSamples.ReadText("ldap-event/search-limit-exceeded.jsonl"));

        var read = new LdapEventLineReader(new ListAgentLog()).TryRead(line, out var entry);

        Assert.True(read);
        Assert.Equal("filter_depth", entry!.InputLimit);
        Assert.Equal(string.Empty, entry.Filter);
        Assert.Empty(entry.Attributes);
        Assert.Equal("Blocked", entry.Action);
        Assert.Equal("subtree", entry.Scope);
        Assert.Equal(string.Empty, entry.MatchedRuleName);
    }

    // Scenario: LDAP-004/S-20 누적 수 보고 예시를 양쪽이 같게 만들고 읽는다
    [Fact]
    [Trait("Scenario", "LDAP-004/S-20")]
    public void TryRead_DllCountersSample_YieldsTheFiveCounters()
    {
        var line = Encoding.UTF8.GetBytes(ContractSamples.ReadText("ldap-event/dll-counters.jsonl"));

        var read = new LdapEventLineReader(new ListAgentLog()).TryRead(line, out var entry);

        Assert.True(read);
        Assert.Equal("dll_counters", entry!.Operation);
        Assert.Equal(
            [3L, 120L, 2L, 0L, 1L],
            [entry.ConnectionsDropped, entry.EventsLost, entry.OtherLost, entry.DiagnosticsLost, entry.FaultsCaught]);
    }

    // Scenario: LDAP-004/S-23 에이전트는 누적 수 보고를 적용 보고가 아닌 관리 이벤트로 처리한다
    [Fact]
    [Trait("Scenario", "LDAP-004/S-23")]
    public void Accept_DllCounters_QueuesEvent268WithoutThrottleReportsStatusOrProtectionNotice()
    {
        var flow = new Flow(maxPerSecond: 1);
        flow.Receive(LdapEvents.SearchLine("a"));

        flow.Receive(LdapEvents.CountersLine(0, 0, 0, 0, 0));

        var queued = flow.Queue.Snapshot();
        Assert.Equal(2, queued.Count);
        Assert.Equal(268, queued[1].EventNumber);
        Assert.Null(queued[1].Status);
        Assert.Equal(0, flow.Reports.Handled);
        Assert.Equal(0, flow.Protection.Calls);
        Assert.Equal(0, flow.Limiter.FailedCount);
    }

    // Scenario: LDAP-004/S-24 값이 늘었을 때만 경고 로그를 한 줄 남긴다
    [Theory]
    [Trait("Scenario", "LDAP-004/S-24")]
    [InlineData(false, 0, 0, 0, 0, 0, false, 0, 0, 0, 0, 0, false)]
    [InlineData(true, 0, 0, 0, 0, 0, false, 0, 2, 0, 0, 0, true)]
    [InlineData(true, 0, 2, 0, 0, 0, false, 0, 2, 0, 0, 0, false)]
    [InlineData(true, 0, 2, 0, 0, 0, true, 0, 1, 0, 0, 0, true)]
    [InlineData(true, 5, 2, 0, 0, 0, false, 4, 2, 0, 0, 0, false)]
    [InlineData(false, 0, 0, 0, 0, 0, false, 3, 5, 2, 7, 4, true)]
    public void Accept_DllCounters_WarnsOnlyWhenAValueGrew(
        bool hasBefore,
        long b1,
        long b2,
        long b3,
        long b4,
        long b5,
        bool protectionAddedBetween,
        long n1,
        long n2,
        long n3,
        long n4,
        long n5,
        bool expectWarning)
    {
        var flow = new Flow();
        if (hasBefore)
        {
            flow.Receive(LdapEvents.CountersLine(b1, b2, b3, b4, b5));
        }

        if (protectionAddedBetween)
        {
            flow.Receive(LdapEvents.ManagementLine("protection_added", 1, "d", "r", 1));
        }

        var baseline = flow.CounterWarnings().Count;
        flow.Receive(LdapEvents.CountersLine(n1, n2, n3, n4, n5));

        var added = flow.CounterWarnings().Skip(baseline).ToList();
        Assert.Equal(expectWarning ? [Warning(n1, n2, n3, n4, n5)] : new List<string>(), added);
        var before = hasBefore ? b2 + b3 : 0;
        var events = !protectionAddedBetween && hasBefore && n2 >= b2 ? n2 - b2 : n2;
        var other = !protectionAddedBetween && hasBefore && n3 >= b3 ? n3 - b3 : n3;
        Assert.Equal(before + events + other, flow.Counters.DllLosses.Total);
    }

    // Scenario: LDAP-004/S-25 값이 잘못된 누적 수 보고 줄은 버린다
    [Theory]
    [Trait("Scenario", "LDAP-004/S-25")]
    [InlineData("\"EventsLost\":120,", "")]
    [InlineData("\"FaultsCaught\":1,", "\"FaultsCaught\":-1,")]
    [InlineData("\"OtherLost\":2,", "\"OtherLost\":\"2\",")]
    [InlineData("\"DiagnosticsLost\":0,", "\"DiagnosticsLost\":1.5,")]
    public void Accept_DllCountersWithABadValue_DropsTheLineAndQueuesNothing(string original, string replacement)
    {
        var text = ContractSamples.ReadText("ldap-event/dll-counters.jsonl");
        Assert.Contains(original, text, StringComparison.Ordinal);
        var line = Encoding.UTF8.GetBytes(text.Replace(original, replacement, StringComparison.Ordinal));
        var flow = new Flow();

        flow.Receive(line);

        Assert.Equal(1, flow.Reader.FailedCount);
        Assert.Equal(0, flow.Queue.Count);
    }
}
