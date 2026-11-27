using Purplex.Agent.Core.Tests.Fakes.Portal;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 에이전트는 멈출 때 보호 경로보다 먼저 포털에 종료 상태를 알린다(PORTAL-001 BR-55~BR-59).</summary>
public sealed class PortalShutdownFeature
{
    private static readonly string[] ProtectionStops =
        ["LDAP 파이프 멈춤", "RPC 파이프 멈춤", "LDAP 주기 처리 멈춤", "RPC 주기 처리 멈춤", "consumer 멈춤"];

    private static int FirstProtectionStop(PortalRig rig)
    {
        var calls = rig.Order.Calls;
        return calls.Select((call, index) => (call, index)).Where(item => ProtectionStops.Contains(item.call)).Select(item => item.index).DefaultIfEmpty(-1).Min();
    }

    private static bool ProtectionStopped(PortalRig rig) => FirstProtectionStop(rig) >= 0;

    /// <summary>멈추라고 하고, 보호 경로가 멈추기 시작할 때까지 가짜 시계를 0.1초씩 옮긴다. 옮긴 가짜 밀리초를 돌려준다.</summary>
    private static int StopAndMeasureMilliseconds(PortalRig rig, bool hangHeartbeat, bool hangClose)
    {
        var stop = rig.BeginStop();
        var elapsed = 0;
        var stageEnd = 0;
        var stages = new Queue<int>(hangHeartbeat ? (hangClose ? [5000, 2000] : [5000]) : [2000]);
        while (!ProtectionStopped(rig) && elapsed < 20000)
        {
            if (elapsed == stageEnd && stages.Count > 0)
            {
                var length = stages.Dequeue();
                Assert.True(PortalRig.WaitUntil(() => rig.Clock.HasTimerDueIn(TimeSpan.FromMilliseconds(length)) || ProtectionStopped(rig)), "제한 시간 타이머가 등록되지 않았습니다");
                stageEnd += length;
            }

            rig.Clock.Advance(TimeSpan.FromMilliseconds(100));
            elapsed += 100;
            rig.Settle();
            if (elapsed == stageEnd && stages.Count == 0)
            {
                // 마지막 제한 시간이 지났으면 멈춤 경로가 끝날 때까지 시계를 더 옮기지 않고 실제 시간으로 기다린다.
                SpinWait.SpinUntil(() => ProtectionStopped(rig), TimeSpan.FromSeconds(10));
            }
        }

        rig.Host.FinishStop(stop);
        return elapsed;
    }

    private static IEnumerable<string> OffHeartbeats(MemoryPortalConnection connection) =>
        connection.Sent.Where(text => PortalProbe.Type(text) == "heartbeat" && PortalProbe.PayloadText(text, "status") == "off");

    // Scenario: PORTAL-001/S-59 종료 heartbeat와 Close를 보호 경로보다 먼저 보낸다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-59")]
    public async Task Stop_Connected_SendsOffHeartbeatAndCloseBeforeProtectionStops()
    {
        // Given
        using var rig = new PortalRig();
        await rig.StartConnectedAsync();
        rig.Host.WaitForPaths();
        var connection = rig.Portal.Latest!;
        // When
        var finished = rig.StopWithoutAdvancing();
        // Then
        Assert.True(finished);
        var last = connection.Sent[^1];
        Assert.Equal("heartbeat", PortalProbe.Type(last));
        Assert.Equal("off", PortalProbe.PayloadText(last, "status"));
        Assert.Equal("graceful shutdown", PortalProbe.PayloadText(last, "message"));
        Assert.Equal(new RecordedClose(1000, "shutdown"), connection.ClosedByAgent);
        var calls = rig.Order.Calls;
        var closeIndex = calls.ToList().IndexOf("포털 Close 받음");
        Assert.True(closeIndex >= 0 && closeIndex < FirstProtectionStop(rig), "포털 종료 알림이 보호 경로 멈춤보다 먼저여야 합니다");
        Assert.Equal(1, rig.Log.CountOf("INF", "포털에 종료 상태(off)를 보냈습니다"));
        Assert.DoesNotContain(connection.MessageTypes(), type => type == "unregister");
    }

    // Scenario: PORTAL-001/S-60 연결이 없으면 종료 상태를 보내려고 새로 연결하지 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-60")]
    public async Task Stop_NotConnected_DoesNotConnectJustToSendShutdown()
    {
        // Given
        using var rig = new PortalRig();
        rig.Portal.Fallback = PortalPlan.Reject(503);
        await rig.StartAsync();
        rig.WaitForHandshakes(1);
        rig.AdvanceSeconds(1);
        Assert.True(rig.WaitForHandshakes(2));
        var before = rig.Portal.Handshakes.Count;
        // When
        var finished = rig.StopWithoutAdvancing();
        // Then
        Assert.True(finished);
        Assert.Equal(before, rig.Portal.Handshakes.Count);
        Assert.Equal(1, rig.Log.CountOf("WRN", "포털에 종료 상태를 보내지 못했습니다: 연결되어 있지 않음"));
        Assert.True(ProtectionStopped(rig));
    }

    // Scenario: PORTAL-001/S-61 종료 상태 보내기와 Close는 정해진 시간만 기다린다
    [Theory]
    [Trait("Scenario", "PORTAL-001/S-61")]
    [InlineData(true, false, 5000, true)]
    [InlineData(true, true, 7000, true)]
    [InlineData(false, true, 2000, false)]
    public async Task Stop_PortalIsSlow_WaitsOnlyTheLimit(bool hangHeartbeat, bool hangClose, int waitedMs, bool timeoutLogged)
    {
        // Given
        using var rig = new PortalRig();
        await rig.StartConnectedAsync();
        rig.Host.WaitForPaths();
        var connection = rig.Portal.Latest!;
        connection.HangSend = text => hangHeartbeat && text.Contains("\"status\":\"off\"", StringComparison.Ordinal);
        connection.HangClose = hangClose;
        // When
        var elapsed = StopAndMeasureMilliseconds(rig, hangHeartbeat, hangClose);
        // Then
        Assert.InRange(elapsed, waitedMs, waitedMs + 200);
        var timeout = "포털에 종료 상태를 보내지 못했습니다: 시간 초과 (5000ms)";
        Assert.Equal(timeoutLogged ? 1 : 0, rig.Log.CountOf("WRN", timeout));
        Assert.Equal(timeoutLogged ? 0 : 1, rig.Log.CountOf("INF", "포털에 종료 상태(off)를 보냈습니다"));
        Assert.True(ProtectionStopped(rig));
    }

    // Scenario: PORTAL-001/S-62 제거 중이면 종료 heartbeat 대신 unregister를 보낸다
    [Theory]
    [Trait("Scenario", "PORTAL-001/S-62")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Stop_Uninstalling_SendsUnregisterInsteadOfOffHeartbeat(bool receiveFails)
    {
        // Given
        using var rig = new PortalRig();
        await rig.StartConnectedAsync();
        rig.Uninstall.IsUninstalling = true;
        var connection = rig.Portal.Latest!;
        if (receiveFails)
        {
            connection.FailSend = text => PortalProbe.Type(text) == "unregister" ? new IOException("broken") : null;
        }

        // When
        rig.StopWithoutAdvancing();
        // Then
        if (receiveFails)
        {
            Assert.Equal(1, rig.Log.CountOf("WRN", "포털에 unregister를 보내지 못했습니다: IOException: broken"));
        }
        else
        {
            Assert.Equal("unregister", PortalProbe.Type(connection.Sent[^1]));
            Assert.Equal(1, rig.Log.CountOf("INF", "포털에 unregister를 보냈습니다"));
        }

        Assert.Empty(OffHeartbeats(connection));
        Assert.Equal(1000, connection.ClosedByAgent?.Code);
    }
}
