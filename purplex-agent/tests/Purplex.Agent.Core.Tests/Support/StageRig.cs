using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Enrichment;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Support;

/// <summary>처리 단계에 끼우는 새 협력자(PIPE-001 BR-48·BR-64). 없으면 끼우지 않는다.</summary>
public sealed record StageRigParts
{
    public IDirectoryLookup? Lookup { get; init; }

    public IEventLogSink? EventLog { get; init; }

    public IRecentEventSink? Recent { get; init; }

    public ManualTimeProvider? Clock { get; init; }
}

/// <summary>실제 LDAP 처리 단계(EventProducer)에 가짜 시계·AD 조회·이벤트 로그 받는 곳을 붙인 시험 도구.</summary>
public sealed class StageRig
{
    private static readonly JsonSerializerOptions Relaxed = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private long _nextId;

    public StageRig(StageRigParts? parts = null)
    {
        parts ??= new StageRigParts();
        Clock = parts.Clock ?? new ManualTimeProvider();
        Enricher = parts.Lookup is null ? null : new DirectoryEnricher(parts.Lookup, new EnricherReporting(Log, Clock));
        var intake = new EventIntake(new LdapEventLineReader(Log), new ReceiveBuffer(100_000), new ManagementBuffer(1024, Log));
        Producer = new EventProducer(
            intake,
            new EventStages
            {
                AgentId = "DC01",
                Throttle = new EventThrottle(0, Clock),
                Reports = new NoReports(),
                HashWatch = new RulesetHashWatch(Clock, Log),
                Status = new NoStatus(),
                RecentEvents = parts.Recent ?? new LdapFlow.RecentList(),
                Enrichment = Enricher,
                EventLog = parts.EventLog,
            },
            Queue);
    }

    public ManualTimeProvider Clock { get; }

    public ListAgentLog Log { get; } = new();

    public EventMemoryQueue Queue { get; } = new(100_000);

    public DirectoryEnricher? Enricher { get; }

    public EventProducer Producer { get; }

    /// <summary>LDAP 일반 이벤트 줄. action은 "Blocked"·"Allowed".</summary>
    public static byte[] Line(string operation, string dn, string action = "Allowed", string matchedRuleName = "") =>
        Encoding.UTF8.GetBytes(JsonSerializer.Serialize(
            new Dictionary<string, object>
            {
                ["Operation"] = operation,
                ["SourceIp"] = "10.0.0.5",
                ["User"] = "CORP\\alice",
                ["Dn"] = dn,
                ["Action"] = action,
                ["MatchedRuleName"] = matchedRuleName,
                ["NativeEventId"] = 1L,
                ["Timestamp"] = 1700000000000L,
            },
            Relaxed));

    public void Receive(byte[] line)
    {
        Producer.Accept(line);
        Producer.ProcessAvailable();
    }

    public void Receive(string operation, string dn, string action = "Allowed") => Receive(Line(operation, dn, action));

    /// <summary>NativeEventId가 다른 이벤트 줄(같은 줄을 여러 번 넣을 때 구별용).</summary>
    public byte[] NextLine(string operation, string dn, string action = "Allowed")
    {
        var line = JsonSerializer.Deserialize<Dictionary<string, object>>(Line(operation, dn, action))!;
        line["NativeEventId"] = Interlocked.Increment(ref _nextId);
        return Encoding.UTF8.GetBytes(JsonSerializer.Serialize(line, Relaxed));
    }

    private sealed class NoReports : IApplyReportHandler
    {
        public ApplyOutcome HandleReport(LdapEventEntry entry) => new(ApplyResult.None);
    }

    private sealed class NoStatus : IRuntimeStatusSource
    {
        public StatusAttachment Current() => new(0, 0, 0, 0);
    }
}
