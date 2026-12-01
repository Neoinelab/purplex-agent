using System.Security;
using System.Text;
using Purplex.Agent.Core.WindowsLog;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Tests.Collector;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.WindowsLog;

/// <summary>Windows 이벤트 로그에 무엇을 어떤 종류·ID로 쓰는가(PIPE-001 BR-57~BR-63·BR-81, 4.6절).</summary>
public sealed class WindowsEventLogOutputTests
{
    private const string Marker = "표지 문구";

    private static NormalizedEvent Blocked() => CollectorSamples.Ldap("search-blocked") with { MessageId = WalSamples.MessageId };

    /// <summary>시험 항목 뒤에 표지 경고를 하나 더 넣고, 표지가 쓰일 때까지 기다린 뒤 표지 앞의 항목만 돌려준다.</summary>
    private static IReadOnlyList<EventLogEntry> EntriesBeforeMarker(EventLogRig rig)
    {
        rig.Output.OnLog(LogSeverity.Warning, Marker);
        Assert.True(SpinWait.SpinUntil(() => rig.Entries.Any(entry => entry.Message == Marker), TimeSpan.FromSeconds(10)), "표지가 쓰이지 않았습니다");
        return [.. rig.Entries.TakeWhile(entry => entry.Message != Marker)];
    }

    // Scenario: PIPE-001/S-53 WriteToEventLog가 false면 원본을 확인하지도 쓰지도 않는다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-53")]
    public async Task Disabled_WarningAndBlockedEvent_TouchesNothing()
    {
        await using var rig = new EventLogRig(enabled: false);

        rig.Output.Start();
        rig.Run();
        rig.Output.OnLog(LogSeverity.Warning, "시험 문구");
        rig.Output.OnLdapEvent(Blocked());

        Assert.Equal(0, rig.Output.QueuedCount);
        Assert.False(SpinWait.SpinUntil(() => rig.Target.Calls.Count > 0, TimeSpan.FromMilliseconds(300)));
        Assert.Empty(rig.Target.Calls);
    }

    // Scenario: PIPE-001/S-54 주 로그의 수준에 따라 항목 종류와 ID가 정해진다
    [Theory]
    [Trait("Scenario", "PIPE-001/S-54")]
    [InlineData(AgentLogLevel.Information, LogSeverity.Information, null, 0)]
    [InlineData(AgentLogLevel.Information, LogSeverity.Warning, EventLogEntryKind.Warning, 1001)]
    [InlineData(AgentLogLevel.Information, LogSeverity.Error, EventLogEntryKind.Error, 1002)]
    [InlineData(AgentLogLevel.Information, LogSeverity.Critical, EventLogEntryKind.Error, 1003)]
    [InlineData(AgentLogLevel.Error, LogSeverity.Warning, null, 0)]
    public async Task OnLog_SeverityAndLevel_GivesKindAndId(AgentLogLevel level, LogSeverity severity, EventLogEntryKind? kind, int id)
    {
        await using var rig = new EventLogRig(enabled: true, level);
        rig.Output.Start();
        rig.Run();

        rig.Output.OnLog(severity, "시험 문구");
        var entries = level == AgentLogLevel.Error ? WaitAll(rig) : EntriesBeforeMarker(rig);

        Assert.Equal(kind is null ? [] : [new EventLogEntry(kind.Value, id, "시험 문구")], entries.Where(entry => entry.Message == "시험 문구"));
        Assert.All(rig.Target.Written, written => Assert.Equal(WindowsEventLogOutput.SourceName, written.Source));
        Assert.Equal("PurplexAgent", WindowsEventLogOutput.SourceName);
    }

    // Scenario: PIPE-001/S-80 실행 중 로그 수준을 바꾸면 그 뒤의 경고부터 새 수준을 따른다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-80")]
    public async Task OnLog_LevelLoweredFromErrorToWarningWhileRunning_WritesLaterWarningAs1001()
    {
        await using var rig = new EventLogRig(enabled: true, AgentLogLevel.Error);
        rig.Output.Start();
        rig.Run();

        rig.Output.OnLog(LogSeverity.Warning, "낮추기 전 경고");
        rig.Level.Apply(AgentLogLevel.Warning);
        rig.Output.OnLog(LogSeverity.Warning, "낮춘 뒤 경고");
        var entries = WaitAll(rig);

        // 출력은 만들 때의 수준이 아니라 로그를 받을 때의 주 로그 수준으로 거른다(BR-61).
        Assert.Equal([new EventLogEntry(EventLogEntryKind.Warning, 1001, "낮춘 뒤 경고")], entries.Where(entry => entry.Message is "낮추기 전 경고" or "낮춘 뒤 경고"));
    }

    // LogLevel이 Error이면 경고 표지도 쓰이지 않으므로, 차단 이벤트를 표지로 쓴다.
    private static IReadOnlyList<EventLogEntry> WaitAll(EventLogRig rig)
    {
        rig.Output.OnLdapEvent(Blocked());
        Assert.True(rig.WaitForWritten(1));
        return rig.Entries;
    }

    // Scenario: PIPE-001/S-55 LDAP 일반 이벤트 중 차단만 쓴다
    [Theory]
    [Trait("Scenario", "PIPE-001/S-55")]
    [InlineData("ldap-event/search-blocked.jsonl", true)]
    [InlineData("ldap-event/add-allowed.jsonl", false)]
    [InlineData("ldap-event/config-updated.jsonl", false)]
    public async Task Process_LdapEvent_WritesOnlyBlockedAsWarning2001(string sample, bool written)
    {
        await using var rig = new EventLogRig(enabled: true);
        rig.Output.Start();
        rig.Run();
        var stage = new StageRig(new StageRigParts { EventLog = rig.Output });

        stage.Receive(Encoding.UTF8.GetBytes(ContractSamples.ReadText(sample)));
        var entries = EntriesBeforeMarker(rig);

        var item = Assert.Single(stage.Queue.Snapshot());
        Assert.Equal(written ? [new EventLogEntry(EventLogEntryKind.Warning, 2001, RecentEventLine.Of(item))] : [], entries);
    }

    // Scenario: PIPE-001/S-55 LDAP 일반 이벤트 중 차단만 쓴다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-55")]
    public async Task OnLdapEvent_RpcBlockedCall_WritesNothing()
    {
        await using var rig = new EventLogRig(enabled: true);
        rig.Output.Start();
        rig.Run();

        rig.Output.OnLdapEvent(CollectorSamples.Rpc("call-blocked-tcp"));
        var entries = EntriesBeforeMarker(rig);

        Assert.Empty(entries);
    }

    // Scenario: PIPE-001/S-59 본문이 31000자를 넘으면 자른다
    [Theory]
    [Trait("Scenario", "PIPE-001/S-59")]
    [InlineData(31000, 31000, false)]
    [InlineData(31001, 31005, true)]
    public async Task OnLog_LongMessage_CutsAt31000Characters(int length, int written, bool cut)
    {
        await using var rig = new EventLogRig(enabled: true);
        rig.Output.Start();
        rig.Run();
        var message = new string('가', length);

        rig.Output.OnLog(LogSeverity.Warning, message);
        Assert.True(rig.WaitForWritten(1));

        var body = rig.Entries[0].Message;
        Assert.Equal(written, body.Length);
        Assert.Equal(cut ? message[..31000] + "…(잘림)" : message, body);
    }

    // Scenario: PIPE-001/S-77 원본 확인이 끝나기 전에 생긴 항목은 대기열에 두었다가 확인 뒤 쓴다
    [Theory]
    [Trait("Scenario", "PIPE-001/S-77")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Start_ItemsBeforeSourceCheckEnds_KeptThenWrittenOrDropped(bool createFails)
    {
        await using var rig = new EventLogRig(enabled: true);
        rig.Target.SourcePresent = false;
        rig.Target.Clock = rig.Clock;
        rig.Target.CreateDelay = TimeSpan.FromMilliseconds(500);
        rig.Target.CreateFailure = createFails ? new SecurityException("등록 권한 없음") : null;
        var blocked = Blocked();

        rig.Run();
        var check = Task.Run(rig.Output.Start);
        Assert.True(SpinWait.SpinUntil(() => rig.Clock.HasTimerDueIn(TimeSpan.FromMilliseconds(500)), TimeSpan.FromSeconds(10)), "원본 등록이 시작되지 않았습니다");
        rig.Clock.Advance(TimeSpan.FromMilliseconds(100));
        rig.Output.OnLog(LogSeverity.Warning, "시작 경고");
        rig.Clock.Advance(TimeSpan.FromMilliseconds(100));
        rig.Output.OnLdapEvent(blocked);
        var quiet = !SpinWait.SpinUntil(() => rig.Target.Calls.Contains("write"), TimeSpan.FromMilliseconds(300));
        rig.Clock.Advance(TimeSpan.FromMilliseconds(300));
        await check.WaitAsync(TimeSpan.FromSeconds(10));
        rig.Clock.Advance(TimeSpan.FromMilliseconds(500));

        Assert.True(quiet, "원본 확인이 끝나기 전에 썼습니다");
        if (createFails)
        {
            Assert.Contains("Windows 이벤트 로그 원본 PurplexAgent를 등록하지 못해 이번 실행에서는 Windows 이벤트 로그에 쓰지 않습니다: SecurityException", rig.Log.Warnings);
            Assert.False(SpinWait.SpinUntil(() => rig.Target.Calls.Contains("write"), TimeSpan.FromMilliseconds(300)), "등록에 실패했는데 썼습니다");
            Assert.Equal(0, rig.Output.QueuedCount);
        }
        else
        {
            Assert.True(rig.WaitForWritten(2), "보관한 항목이 쓰이지 않았습니다");
            Assert.Equal(
                [new EventLogEntry(EventLogEntryKind.Warning, 1001, "시작 경고"), new EventLogEntry(EventLogEntryKind.Warning, 2001, RecentEventLine.Of(blocked))],
                rig.Entries);
        }

        rig.Clock.Advance(TimeSpan.FromMilliseconds(61_000));
        Assert.DoesNotContain(rig.Log.Warnings, line => line.StartsWith("Windows 이벤트 로그에 쓸 항목이 많아", StringComparison.Ordinal));
    }
}
