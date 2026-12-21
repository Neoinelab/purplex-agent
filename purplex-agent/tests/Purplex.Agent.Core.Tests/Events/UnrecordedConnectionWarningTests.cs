using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Events;

/// <summary>
/// dll_counters의 <c>UnrecordedConnections</c>(기록 없는 연결 요청 수)는 정상 요청으로도 계속 늘어 로그만 쌓이므로
/// 경고 대상이 아니다(2026-12-21 사용자 지시, LDAP-007 BR-17 대체). 값은 읽되 경고 판단에 쓰지 않는다.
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

    // Scenario: LDAP-007/S-14 수가 늘어도 경고가 남지 않는다
    [Fact]
    [Trait("Scenario", "LDAP-007/S-14")]
    public void Accept_UnrecordedConnectionsGrewFrom3To5_LogsNoWarning()
    {
        var flow = new Flow();
        flow.Receive(CountersLine(3));
        var baseline = flow.CounterWarnings().Count;

        flow.Receive(CountersLine(5));

        Assert.Equal(baseline, flow.CounterWarnings().Count);
        Assert.DoesNotContain(flow.Log.Warnings, line => line.Contains("기록 없는 연결", StringComparison.Ordinal));
    }

    [Fact]
    public void Accept_UnrecordedConnectionsUnchanged_LogsNoNewWarning()
    {
        var flow = new Flow();
        flow.Receive(CountersLine(3));
        var baseline = flow.CounterWarnings().Count;

        flow.Receive(CountersLine(3));

        Assert.Equal(baseline, flow.CounterWarnings().Count);
    }
}
