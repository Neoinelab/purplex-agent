using System.ComponentModel;
using System.Security;
using System.Text.Json;
using Purplex.Agent.Core.WindowsLog;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.WindowsLog;

/// <summary>Windows 이벤트 로그 쓰기 실패, 원본 등록, 대기열과 초당 상한(PIPE-001 BR-60·BR-65·BR-66·BR-68).</summary>
public sealed class WindowsEventLogFailureTests
{
    private const string Failed = "Windows 이벤트 로그에 쓰지 못했습니다: Win32Exception";

    // Scenario: PIPE-001/S-57 쓰기가 실패하거나 밀려도 처리를 막지 않고 되풀이 경고를 만들지 않는다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-57")]
    public async Task OnLog_WritesFailAndQueueOverflows_NeverBlocksOrLoops()
    {
        await using var rig = new EventLogRig(enabled: true);
        rig.Target.WriteFailure = new Win32Exception(5);
        rig.Output.Start();

        var burst = Task.Run(() =>
        {
            for (var index = 0; index < 1030; index++)
            {
                rig.Output.OnLog(LogSeverity.Warning, $"경고 {index}");
            }
        });
        await burst.WaitAsync(TimeSpan.FromSeconds(10));
        var queued = rig.Output.QueuedCount;
        rig.Run();
        Assert.True(rig.WaitForWritten(1024));
        rig.Clock.Advance(TimeSpan.FromMilliseconds(61_000));
        rig.Output.OnLog(LogSeverity.Warning, "마지막 경고");
        Assert.True(rig.WaitForWritten(1025));

        Assert.Equal(1024, queued);
        Assert.Contains("Windows 이벤트 로그에 쓸 항목이 많아 6개를 버렸습니다", rig.Log.Warnings);
        Assert.Single(rig.Log.Warnings, line => line == Failed);
        Assert.DoesNotContain(rig.Entries, entry => entry.Message.StartsWith("Windows 이벤트 로그", StringComparison.Ordinal));
    }

    // Scenario: PIPE-001/S-58 원본이 없을 때의 등록
    [Fact]
    [Trait("Scenario", "PIPE-001/S-58")]
    public async Task Start_SourceMissing_RegistersOnceAndWrites()
    {
        await using var rig = new EventLogRig(enabled: true);
        rig.Target.SourcePresent = false;

        rig.Output.Start();
        rig.Run();
        rig.Output.OnLog(LogSeverity.Warning, "시험 문구");

        Assert.True(rig.WaitForWritten(1));
        Assert.Equal(["exists", "create", "write"], rig.Target.Calls);
        Assert.Equal(new EventLogEntry(EventLogEntryKind.Warning, 1001, "시험 문구"), rig.Entries[0]);
    }

    // Scenario: PIPE-001/S-58 원본이 없을 때의 등록
    [Fact]
    [Trait("Scenario", "PIPE-001/S-58")]
    public async Task Start_RegistrationDenied_WarnsAndNeverWrites()
    {
        await using var rig = new EventLogRig(enabled: true);
        rig.Target.SourcePresent = false;
        rig.Target.CreateFailure = new SecurityException("거부");

        rig.Output.Start();
        rig.Run();
        rig.Output.OnLog(LogSeverity.Warning, "시험 문구");

        Assert.Contains("Windows 이벤트 로그 원본 PurplexAgent를 등록하지 못해 이번 실행에서는 Windows 이벤트 로그에 쓰지 않습니다: SecurityException", rig.Log.Warnings);
        Assert.Equal(0, rig.Output.QueuedCount);
        Assert.False(SpinWait.SpinUntil(() => rig.Target.Calls.Contains("write"), TimeSpan.FromMilliseconds(300)));
        Assert.Equal(["exists", "create"], rig.Target.Calls);
    }

    // Scenario: PIPE-001/S-60 LDAP 차단 이벤트는 1초에 100개까지만 쓴다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-60")]
    public async Task Process_BlockedBurst_WritesHundredPerSecondButQueuesAll()
    {
        await using var rig = new EventLogRig(enabled: true);
        rig.Output.Start();
        rig.Run();
        var recent = new LdapFlow.RecentList();
        var stage = new StageRig(new StageRigParts { EventLog = rig.Output, Recent = recent, Clock = rig.Clock });
        var start = rig.Clock.GetUtcNow();

        for (var index = 0; index < 150; index++)
        {
            rig.Clock.SetUtcNow(start.AddMilliseconds(index * 6));
            stage.Receive("search", $"CN=E{index}", "Blocked");
        }

        rig.Clock.SetUtcNow(start.AddMilliseconds(1000));
        stage.Receive("search", "CN=E150", "Blocked");
        rig.Clock.Advance(TimeSpan.FromMilliseconds(1));
        Assert.True(rig.WaitForWritten(101));

        var written = rig.Entries.Select(entry => JsonDocument.Parse(entry.Message).RootElement.GetProperty("dn").GetString());
        Assert.Equal([.. Enumerable.Range(0, 100).Select(index => $"CN=E{index}"), "CN=E150"], written);
        Assert.Equal((151, 151), (stage.Queue.Count, recent.Items.Count));
        Assert.Contains("Windows 이벤트 로그에 쓸 항목이 많아 50개를 버렸습니다", rig.Log.Warnings);
    }
}
