using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Events;

/// <summary>
/// LDAP-007 BR-17: dll_counters의 <c>UnrecordedConnections</c>(기록 없는 연결 요청 수)가 늘면 경고를 한 줄 남긴다.
/// 계약: <c>LdapEventEntry.UnrecordedConnections</c>(long)가 생기고, 경고 줄은 기존 누적 수 경고(<c>LDAP DLL의 유실·오류 수가 늘었습니다</c>)로 시작하며
/// 이 값이 0보다 클 때 <c>기록 없는 연결 {값}</c>을 덧붙인다(값이 0이면 기존 글자 그대로).
/// </summary>
public sealed class UnrecordedConnectionWarningTests
{
    private const string WarningStart = "LDAP DLL의 유실·오류 수가 늘었습니다";

    private static readonly JsonSerializerOptions Relaxed = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private sealed class IgnoredReports : IApplyReportHandler
    {
        public ApplyOutcome HandleReport(LdapEventEntry entry) => new(ApplyResult.None);
    }

    private sealed class IgnoredProtection : IProtectionEventSink
    {
        public void OnProtectionAdded()
        {
        }

        public void OnProtectionRemoved(string reason)
        {
        }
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
        public Flow()
        {
            var intake = new EventIntake(new LdapEventLineReader(Log), new ReceiveBuffer(100), new ManagementBuffer(1024, Log));
            Producer = new EventProducer(
                intake,
                new EventStages
                {
                    AgentId = "agent-1",
                    Throttle = new EventThrottle(0, Clock),
                    Reports = new IgnoredReports(),
                    HashWatch = new RulesetHashWatch(Clock, Log),
                    Status = new FixedStatus(),
                    RecentEvents = new NoRecent(),
                    Protection = new IgnoredProtection(),
                    Log = Log,
                },
                new EventMemoryQueue(1000));
        }

        public ManualTimeProvider Clock { get; } = new();

        public ListAgentLog Log { get; } = new();

        public EventProducer Producer { get; }

        public void Receive(byte[] line)
        {
            Producer.Accept(line);
            Producer.ProcessAvailable();
        }

        public List<string> CounterWarnings() =>
            [.. Log.Warnings.Where(line => line.StartsWith(WarningStart, StringComparison.Ordinal))];
    }

    // 다른 누적 수는 모두 0이고 기록 없는 연결 요청 수만 값이 있는 dll_counters 줄.
    private static byte[] CountersLine(long unrecorded) =>
        Encoding.UTF8.GetBytes(JsonSerializer.Serialize(
            new Dictionary<string, object>
            {
                ["Operation"] = "dll_counters",
                ["User"] = "SYSTEM",
                ["Action"] = "Allowed",
                ["ConnectionsDropped"] = 0L,
                ["EventsLost"] = 0L,
                ["OtherLost"] = 0L,
                ["DiagnosticsLost"] = 0L,
                ["FaultsCaught"] = 0L,
                ["UnrecordedConnections"] = unrecorded,
                ["NativeEventId"] = 42L,
                ["Timestamp"] = 1700000060000L,
            },
            Relaxed));

    // Scenario: LDAP-007/S-14 수가 늘면 경고가 한 줄 남는다
    [Fact]
    [Trait("Scenario", "LDAP-007/S-14")]
    public void Accept_UnrecordedConnectionsGrewFrom3To5_LogsOneWarningWithTheNewValue()
    {
        var flow = new Flow();
        flow.Receive(CountersLine(3));
        var baseline = flow.CounterWarnings().Count;

        flow.Receive(CountersLine(5));

        var added = flow.CounterWarnings().Skip(baseline).ToList();
        var warning = Assert.Single(added);
        Assert.Contains("기록 없는 연결 5", warning, StringComparison.Ordinal);
    }

    // Scenario: LDAP-007/S-14 수가 늘면 경고가 한 줄 남는다
    [Fact]
    [Trait("Scenario", "LDAP-007/S-14")]
    public void Accept_UnrecordedConnectionsUnchanged_LogsNoNewWarning()
    {
        var flow = new Flow();
        flow.Receive(CountersLine(3));
        var baseline = flow.CounterWarnings().Count;

        flow.Receive(CountersLine(3));

        Assert.Equal(baseline, flow.CounterWarnings().Count);
    }
}
