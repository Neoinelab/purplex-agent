using Purplex.Agent.Core.Tests.PortalLogs;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 에이전트의 실시간 로그 전송은 하나만 돌고 정해진 경우에 멈춘다(PORTAL-003 BR-29, BR-30).</summary>
public sealed class PortalLogStopFeature
{
    private const string Today = "agent-20261119.log";
    private const string Appended = "log_runtime_appended";
    private const string Started = "실시간 로그 전송을 시작합니다: agent-20261119.log (최근 1줄 보냄)";

    private static async Task<LogRig> LiveRigAsync()
    {
        var rig = new LogRig();
        rig.WriteLog(Today, "base\r\n");
        await rig.StartConnectedAsync();
        rig.Send(LogSamples.RuntimeRequest(5));
        Assert.True(rig.WaitForSent(2));
        Assert.True(rig.WaitForLiveStart(Today, 1));
        return rig;
    }

    private static string Stopped(string cause) => "실시간 로그 전송을 멈췄습니다: " + cause;

    // Scenario: PORTAL-003/S-23 log_runtime_stop을 받으면 멈추고 성공 응답을 보낸다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-23")]
    public async Task LogRuntimeStop_WhileLive_StopsSendingAndAnswersSuccess()
    {
        // Given
        using var rig = await LiveRigAsync();
        rig.Send(LogSamples.Request("log_runtime_stop"));
        Assert.True(rig.WaitForSent(3));
        rig.AppendLog(Today, "after-stop\r\n");
        // When
        rig.AdvanceSeconds(10);
        // Then
        Assert.Equal(LogRig.Fixture("log-runtime-stop.agent.json"), rig.Sent[2]);
        Assert.Empty(rig.SentOfType(Appended));
        Assert.True(rig.WaitForInfo(Stopped("log_runtime_stop")));
    }

    // Scenario: PORTAL-003/S-24 실시간 전송이 없어도 log_runtime_stop에 성공 응답한다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-24")]
    public async Task LogRuntimeStop_NothingLive_StillAnswersSuccess()
    {
        // Given
        using var rig = new LogRig();
        await rig.StartConnectedAsync();
        // When
        rig.Send(LogSamples.Request("log_runtime_stop"));
        // Then
        Assert.True(rig.WaitForSent(2));
        Assert.Equal("""{"header":{"success":true,"message":""}}""", PortalProbe.Payload(rig.Sent[1]).GetRawText());
    }

    // Scenario: PORTAL-003/S-25 log_runtime을 두 번 받아도 실시간 전송은 하나만 돌아 같은 줄을 두 번 보내지 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-25")]
    public async Task LogRuntime_SentTwice_KeepsOnlyOneLiveSending()
    {
        // Given
        using var rig = await LiveRigAsync();
        rig.Send(LogSamples.RuntimeRequest(5));
        Assert.True(rig.WaitForSent(3));
        Assert.True(PortalRig.WaitUntil(() => rig.Rig.Log.CountOf("INF", Started) == 2));
        Thread.Sleep(80);
        rig.AppendLog(Today, "only-once\r\n");
        // When
        rig.AdvanceSeconds(4);
        // Then
        Thread.Sleep(100);
        var lines = rig.SentOfType(Appended).SelectMany(text => LogSamples.Lines(PortalProbe.Payload(text).GetRawText()));
        Assert.Single(lines, line => line.Contains("only-once", StringComparison.Ordinal));
        Assert.Equal(1, rig.Rig.Log.CountOf("INF", Stopped("새 log_runtime 요청")));
    }

    // Scenario: PORTAL-003/S-25 log_runtime을 두 번 받아도 실시간 전송은 하나만 돌아 같은 줄을 두 번 보내지 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-25")]
    public async Task LogRuntime_SecondRequestFails_FirstLiveSendingKeepsRunning()
    {
        // Given
        using var rig = await LiveRigAsync();
        rig.Send(LogSamples.RuntimeRequest(0));
        Assert.True(rig.WaitForSent(3));
        rig.AppendLog(Today, "still-live\r\n");
        // When
        rig.AdvanceSeconds(2);
        // Then
        Assert.True(PortalRig.WaitUntil(() => rig.SentOfType(Appended).Length == 1));
        Assert.DoesNotContain(rig.Rig.Log.Infos, text => text.StartsWith("실시간 로그 전송을 멈췄습니다", StringComparison.Ordinal));
    }

    // Scenario: PORTAL-003/S-26 연결이 끊기면 실시간 전송이 멈추고 다시 연결해도 저절로 시작하지 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-26")]
    public async Task Disconnect_WhileLive_StopsAndDoesNotRestartAfterReconnect()
    {
        // Given
        using var rig = await LiveRigAsync();
        rig.Rig.Portal.Latest!.InjectClose(1000);
        Assert.True(rig.WaitForInfo(Stopped("포털 연결 끊김")));
        rig.AdvanceSeconds(1);
        Assert.True(rig.Rig.WaitForConnection(2));
        rig.AppendLog(Today, "after-reconnect\r\n");
        // When
        rig.AdvanceSeconds(10);
        // Then
        var second = rig.Rig.Portal.Connections[1].Sent;
        Assert.DoesNotContain(second, text => PortalProbe.Type(text) == Appended);
    }

    // Scenario: PORTAL-003/S-27 서비스가 멈추기 시작하면 종료 heartbeat보다 먼저 실시간 전송이 멈춘다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-27")]
    public async Task ServiceStop_WhileLive_StopsBeforeOffHeartbeat()
    {
        // Given
        using var rig = await LiveRigAsync();
        rig.AppendLog(Today, "unsent\r\n");
        // When
        var stopped = rig.Rig.StopWithoutAdvancing();
        // Then
        Assert.True(stopped);
        var sent = rig.Rig.Portal.Connections[0].Sent.ToList();
        var off = sent.FindIndex(text => PortalProbe.Type(text) == "heartbeat" && PortalProbe.PayloadText(text, "status") == "off");
        Assert.True(off >= 0, "종료 heartbeat가 없습니다");
        Assert.DoesNotContain(sent.Skip(off + 1), text => PortalProbe.Type(text) == Appended);
        Assert.Contains(Stopped("서비스 멈춤"), rig.Rig.Log.Infos);
    }
}
