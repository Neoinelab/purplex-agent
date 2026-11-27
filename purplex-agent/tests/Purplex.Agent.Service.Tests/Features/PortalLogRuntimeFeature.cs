using Microsoft.Extensions.Logging;
using Purplex.Agent.Core.Tests.PortalLogs;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 에이전트는 최근 로그를 돌려주고 새로 쓰인 줄을 2초마다 보낸다(PORTAL-003 BR-18~BR-28).</summary>
public sealed class PortalLogRuntimeFeature
{
    private const string Today = "agent-20261119.log";
    private const string Appended = "log_runtime_appended";

    // Scenario: PORTAL-003/S-16 log_runtime에 최근 줄로 응답하고 2초 뒤 새 줄을 log_runtime_appended로 보낸다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-16")]
    public async Task LogRuntime_TwoLines_RespondsWithRecentLinesThenSendsNewLineAfterTwoSeconds()
    {
        // Given
        using var rig = new LogRig();
        rig.WriteLog(Today, "older\r\n2026-11-19 10:00:00.123 +09:00 [INF] line-1\r\n2026-11-19 10:00:01.456 +09:00 [WRN] line-2\r\n");
        await rig.StartConnectedAsync();
        rig.Send(LogSamples.RuntimeRequest(2));
        Assert.True(rig.WaitForSent(2));
        Assert.True(rig.WaitForLiveStart(Today, 2));
        rig.AppendLog(Today, "2026-11-19 10:00:02.789 +09:00 [INF] line-3\r\n");
        // When
        rig.AdvanceSeconds(2);
        // Then
        Assert.True(rig.WaitForSent(3));
        Assert.Equal(LogRig.Fixture("log-runtime.agent.json"), rig.Sent[1]);
        Assert.Equal(LogRig.Fixture("log-runtime-appended.agent.json"), rig.Sent[2]);
    }

    // Scenario: PORTAL-003/S-17 로그 파일이 없으면 빈 줄 목록으로 성공 응답하고 실시간 전송을 시작하지 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-17")]
    public async Task LogRuntime_NoLogFiles_RespondsEmptySuccessAndNeverStartsLiveSending()
    {
        // Given
        using var rig = new LogRig();
        await rig.StartConnectedAsync();
        rig.Send(LogSamples.RuntimeRequest(2));
        Assert.True(rig.WaitForSent(2));
        // When
        rig.AdvanceSeconds(10);
        // Then
        Assert.Equal(LogRig.Fixture("log-runtime-empty.agent.json"), rig.Sent[1]);
        Assert.Empty(rig.SentOfType(Appended));
    }

    // Scenario: PORTAL-003/S-18 최근 파일을 읽지 못하면 실패 응답하고 실시간 전송을 시작하지 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-18")]
    public async Task LogRuntime_FileLockedAgainstReading_RespondsFailureWithR10()
    {
        // Given
        using var rig = new LogRig();
        var path = rig.WriteLog(Today, "locked\r\n");
        using var locked = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        await rig.StartConnectedAsync();
        // When
        rig.Send(LogSamples.RuntimeRequest(2));
        // Then
        Assert.True(rig.WaitForSent(2));
        var (success, message) = LogSamples.Header(PortalProbe.Payload(rig.Sent[1]).GetRawText());
        Assert.False(success);
        Assert.StartsWith("IOException: ", message, StringComparison.Ordinal);
        Assert.Empty(LogSamples.Lines(PortalProbe.Payload(rig.Sent[1]).GetRawText()));
        Assert.True(PortalRig.WaitUntil(() => rig.Rig.Log.Warnings.Any(line => line.StartsWith("로그 파일을 읽지 못했습니다 (log_runtime): IOException: ", StringComparison.Ordinal))));
        rig.AdvanceSeconds(4);
        Assert.Empty(rig.SentOfType(Appended));
    }

    // Scenario: PORTAL-003/S-21 실시간 전송은 2초마다 확인하고 새 줄이 없으면 보내지 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-21")]
    public async Task LiveSending_CheckedEveryTwoSeconds_SendsOnlyWhenThereIsNewLine()
    {
        // Given
        using var rig = new LogRig();
        rig.WriteLog(Today, "base\r\n");
        await rig.StartConnectedAsync();
        rig.Send(LogSamples.RuntimeRequest(1));
        Assert.True(rig.WaitForSent(2));
        Assert.True(rig.WaitForLiveStart(Today, 1));
        rig.AppendLog(Today, "new-line\r\n");
        // When
        rig.AdvanceSeconds(1.9);
        var beforeTwoSeconds = rig.SentOfType(Appended).Length;
        rig.AdvanceSeconds(0.1);
        Assert.True(PortalRig.WaitUntil(() => rig.SentOfType(Appended).Length == 1));
        rig.AdvanceSeconds(2);
        Thread.Sleep(100);
        // Then
        Assert.Equal(0, beforeTwoSeconds);
        Assert.Single(rig.SentOfType(Appended));
    }

    // Scenario: PORTAL-003/S-22 실시간 전송은 보낼 때마다 로그를 남기지 않아 스스로 새 줄을 만들지 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-22")]
    public async Task LiveSending_AtDebugLevel_DoesNotLogItsOwnSends()
    {
        // Given
        using var rig = new LogRig(new LogRigOptions { FileLogging = true });
        await rig.StartConnectedAsync();
        rig.Send(LogSamples.LevelRequest("DEBUG"));
        Assert.True(rig.WaitForSent(2));
        rig.Send(LogSamples.RuntimeRequest(5));
        Assert.True(rig.WaitForSent(3));
        Assert.True(rig.WaitForAnyLiveStart());
        rig.Rig.Get<ILoggerFactory>().CreateLogger("Probe").LogInformation("probe-line-22");
        // When
        rig.AdvanceSeconds(20);
        // Then
        var sent = rig.SentOfType(Appended);
        Assert.Single(sent);
        Assert.Contains(LogSamples.Lines(PortalProbe.Payload(sent[0]).GetRawText()), line => line.EndsWith("probe-line-22", StringComparison.Ordinal));
        Assert.DoesNotContain(rig.FileLines(), line => line.Contains(Appended, StringComparison.Ordinal));
    }
}
