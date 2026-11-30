using Microsoft.Extensions.Logging;
using Purplex.Agent.Core.Tests.PortalLogs;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 에이전트는 포털 요청으로 실행 중에 로그 수준을 바꾼다(PORTAL-003 BR-8~BR-16). 로그는 실제 로그 파일에 쓴다.</summary>
public sealed class PortalLogLevelFeature
{
    private const string TraceRejected = "허용되지 않는 레벨: TRACE. ERROR, WARN, INFO, DEBUG만 사용 가능합니다.";
    private const string DiskRejected = "디스크 사용률 96% >= 95%. DEBUG 전환이 차단되었습니다.";
    private static readonly LogRigOptions FileLogged = new() { FileLogging = true };

    private static string PayloadOf(LogRig rig, int index) => PortalProbe.Payload(rig.Sent[index]).GetRawText();

    private static bool HasDebugLine(IEnumerable<string> lines) => lines.Any(line => line.Contains("[DBG]", StringComparison.Ordinal));

    // Scenario: PORTAL-003/S-03 INFO에서 DEBUG로 바꾸면 응답이 오고 그 뒤 디버그 줄이 파일에 남는다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-03")]
    public async Task LevelChange_DebugRequest_RespondsAndThenWritesDebugLines()
    {
        // Given
        using var rig = new LogRig(FileLogged);
        await rig.StartConnectedAsync();
        Assert.True(rig.EmitAgentDebugLine());
        Assert.False(HasDebugLine(rig.FileLines()));
        // When
        rig.Send(LogSamples.LevelRequest("DEBUG"));
        // Then
        Assert.True(rig.WaitForSent(2));
        Assert.Equal("""{"header":{"success":true,"message":""},"previous":"INFO","current":"DEBUG"}""", PayloadOf(rig, 1));
        Assert.True(rig.EmitAgentDebugLine());
        Assert.Contains(rig.FileLines(), line => line.EndsWith("[DBG] 포털 응답을 받았습니다: heartbeat", StringComparison.Ordinal));
    }

    // Scenario: PORTAL-003/S-04 바꾼 수준에서도 프레임워크 범주는 Warning과 새 수준 중 높은 쪽을 따른다
    [Theory]
    [Trait("Scenario", "PORTAL-003/S-04")]
    [InlineData("DEBUG", LogLevel.Information, false)]
    [InlineData("DEBUG", LogLevel.Warning, true)]
    [InlineData("ERROR", LogLevel.Warning, false)]
    [InlineData("ERROR", LogLevel.Error, true)]
    public async Task LevelChange_FrameworkCategory_FollowsHigherOfWarningAndNewLevel(string newLevel, LogLevel lineLevel, bool written)
    {
        // Given
        using var rig = new LogRig(FileLogged);
        await rig.StartConnectedAsync();
        rig.Send(LogSamples.LevelRequest(newLevel));
        Assert.True(rig.WaitForSent(2));
        Assert.True(LogSamples.Header(PayloadOf(rig, 1)).Success);
        var framework = rig.Rig.Get<ILoggerFactory>().CreateLogger("Microsoft.Hosting.Lifetime");
        // When
        framework.Log(lineLevel, "probe-framework-line");
        // Then
        var found = rig.FileLines().Any(line => line.EndsWith("probe-framework-line", StringComparison.Ordinal));
        Assert.Equal(written, found);
    }

    // Scenario: PORTAL-003/S-05 허용되지 않는 수준은 R1로 거부하고 수준을 그대로 둔다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-05")]
    public async Task LevelChange_TraceRequest_RejectsWithR1AndKeepsLevel()
    {
        // Given
        using var rig = new LogRig(FileLogged);
        await rig.StartConnectedAsync();
        // When
        rig.Send(LogSamples.LevelRequest("TRACE"));
        // Then
        Assert.True(rig.WaitForSent(2));
        var payload = LogSamples.Parse(PayloadOf(rig, 1));
        Assert.Equal((false, TraceRejected), LogSamples.Header(PayloadOf(rig, 1)));
        Assert.Equal("INFO", payload.GetProperty("previous").GetString());
        Assert.Equal("INFO", payload.GetProperty("current").GetString());
        Assert.True(rig.WaitForWarning("로그 수준 변경 요청을 거부했습니다: " + TraceRejected));
        Assert.True(rig.EmitAgentDebugLine());
        Assert.False(HasDebugLine(rig.FileLines()));
    }

    // Scenario: PORTAL-003/S-08 디스크가 거의 찼으면 DEBUG 전환을 거부하고 수준을 그대로 둔다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-08")]
    public async Task LevelChange_DiskNearlyFull_RejectsDebugWithFixtureText()
    {
        // Given
        using var rig = new LogRig(new LogRigOptions { FileLogging = true, DrivePercent = 96.2 });
        await rig.StartConnectedAsync();
        // When
        rig.Send(LogSamples.LevelRequest("DEBUG"));
        // Then
        Assert.True(rig.WaitForSent(2));
        Assert.Equal(LogRig.Fixture("log-level-change-disk.agent.json"), rig.Sent[1]);
        Assert.True(rig.WaitForWarning("로그 수준 변경 요청을 거부했습니다: " + DiskRejected));
        Assert.True(rig.EmitAgentDebugLine());
        Assert.False(HasDebugLine(rig.FileLines()));
    }

    // Scenario: PORTAL-003/S-09 드라이브 사용률을 구하지 못하면 DEBUG 전환을 허용하고 경고한다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-09")]
    public async Task LevelChange_DriveUsageUnavailable_AllowsDebugAndWarns()
    {
        // Given
        using var rig = new LogRig(new LogRigOptions { FileLogging = true, DriveFailure = new IOException("drive gone") });
        await rig.StartConnectedAsync();
        // When
        rig.Send(LogSamples.LevelRequest("DEBUG"));
        // Then
        Assert.True(rig.WaitForSent(2));
        Assert.Equal((true, string.Empty), LogSamples.Header(PayloadOf(rig, 1)));
        Assert.Equal("DEBUG", LogSamples.Parse(PayloadOf(rig, 1)).GetProperty("current").GetString());
        Assert.True(rig.WaitForWarning("로그 드라이브 사용률을 구하지 못해 DEBUG 전환을 허용합니다: IOException"));
    }

    // Scenario: PORTAL-003/S-10 수준을 바꾼 기록 L301은 바꾸기 전이나 뒤 중 하나라도 정보 수준을 남길 때만 파일에 있다
    [Theory]
    [Trait("Scenario", "PORTAL-003/S-10")]
    [InlineData("Information", "INFO", "DEBUG", true)]
    [InlineData("Information", "INFO", "ERROR", true)]
    [InlineData("Error", "ERROR", "INFO", true)]
    [InlineData("Error", "ERROR", "WARN", false)]
    [InlineData("Warning", "WARN", "ERROR", false)]
    public async Task LevelChange_ChangeRecord_IsInFileOnlyWhenBeforeOrAfterKeepsInformation(string setting, string previous, string requested, bool written)
    {
        // Given
        using var rig = new LogRig(new LogRigOptions { FileLogging = true, Level = setting });
        await rig.StartConnectedAsync();
        // When
        rig.Send(LogSamples.LevelRequest(requested));
        // Then
        var text = $"로그 수준을 바꿨습니다: {previous} -> {requested}";
        Assert.True(rig.WaitForSent(2));
        Assert.True(rig.WaitForInfo(text));
        Assert.Equal(written, rig.FileLines().Any(line => line.EndsWith(text, StringComparison.Ordinal)));
    }

    // Scenario: PORTAL-003/S-11 다시 시작하면 바꾼 수준이 아니라 설정 LogLevel을 쓴다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-11")]
    public async Task Restart_AfterDebugRequest_UsesConfiguredLevelAgain()
    {
        // Given
        using var folder = new TempFolder();
        using (var first = new LogRig(new LogRigOptions { FileLogging = true, Folder = folder }))
        {
            await first.StartConnectedAsync();
            first.Send(LogSamples.LevelRequest("DEBUG"));
            Assert.True(first.WaitForSent(2));
        }

        var fileOfToday = Path.Combine(folder.Root, "logs", LogRig.TodayName);
        var debugBefore = LogFiles.LinesOf(fileOfToday).Count(line => line.Contains("[DBG]", StringComparison.Ordinal));
        using var second = new LogRig(new LogRigOptions { FileLogging = true, Folder = folder });
        await second.StartConnectedAsync();
        // When
        second.Send(LogSamples.LevelRequest("INFO"));
        // Then
        Assert.True(second.WaitForSent(2));
        Assert.Equal("INFO", LogSamples.Parse(PayloadOf(second, 1)).GetProperty("previous").GetString());
        Assert.True(second.EmitAgentDebugLine());
        var debugAfter = LogFiles.LinesOf(fileOfToday).Count(line => line.Contains("[DBG]", StringComparison.Ordinal));
        Assert.Equal(debugBefore, debugAfter);
    }
}
