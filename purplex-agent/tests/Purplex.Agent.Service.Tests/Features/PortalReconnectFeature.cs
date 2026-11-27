using Purplex.Agent.Core.Tests.Fakes.Portal;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 에이전트는 포털이 없어도 기다렸다가 다시 연결한다(PORTAL-001 BR-17~BR-26).</summary>
public sealed class PortalReconnectFeature
{
    private const string Reason = "Collector disconnected: WebSocket";
    private const string FailedPrefix = "포털에 연결하지 못했습니다";

    private static bool HasReason(PortalRig rig) => rig.Reasons.Contains(Reason);

    // Scenario: PORTAL-001/S-24 첫 연결은 기다리지 않고, 연결되면 register가 첫 메시지이다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-24")]
    public async Task Start_DefaultSettings_ConnectsAtOnceAndSendsRegisterFirst()
    {
        // Given
        using var rig = new PortalRig();
        // When
        await rig.StartAsync();
        // Then
        Assert.True(rig.WaitForConnection());
        Assert.Equal("wss://mgmt-server:443/ws/agent", rig.Portal.Handshakes[0].Url);
        Assert.Equal("register", PortalProbe.Type(rig.Portal.Connections[0].Sent[0]));
        var infos = rig.Log.Infos.ToList();
        var first = infos.IndexOf("포털에 연결합니다: wss://mgmt-server:443/ws/agent");
        var second = infos.IndexOf("포털에 연결했고 register를 보냈습니다 (에이전트 ID DC01, 에이전트 IP 10.0.70.5)");
        Assert.True(first >= 0 && second > first, "L1 다음에 L2가 남아야 합니다");
    }

    // Scenario: PORTAL-001/S-25 핸드셰이크가 거부되면 대기 뒤 다시 시도하고 연결되면 register를 보낸다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-25")]
    public async Task Start_ThreeRejections_RetriesAtOneThreeSevenSeconds()
    {
        // Given
        using var rig = new PortalRig();
        rig.Portal.Enqueue(3, PortalPlan.Reject(503));
        // When
        await rig.StartAsync();
        double[] waits = [1, 2, 4];
        for (var index = 0; index < waits.Length; index++)
        {
            Assert.True(rig.WaitForHandshakes(index + 1));
            var wakeAt = rig.Portal.Handshakes[index].At + TimeSpan.FromSeconds(waits[index]);
            Assert.True(PortalRig.WaitUntil(() => rig.Clock.HasTimerDueAt(wakeAt)), "대기 타이머가 가짜 시계에 등록되지 않았습니다");
            rig.AdvanceSeconds(waits[index]);
        }

        // Then
        Assert.True(rig.WaitForConnection());
        var start = rig.Portal.Handshakes[0].At;
        Assert.Equal([0d, 1d, 3d, 7d], rig.Portal.Handshakes.Select(handshake => (handshake.At - start).TotalSeconds));
        string[] expected =
        [
            "포털에 연결하지 못했습니다: HTTP 503 (연속 실패 1번, 1.0초 뒤 다시 시도)",
            "포털에 연결하지 못했습니다: HTTP 503 (연속 실패 2번, 2.0초 뒤 다시 시도)",
            "포털에 연결하지 못했습니다: HTTP 503 (연속 실패 3번, 4.0초 뒤 다시 시도)",
        ];
        Assert.Equal(expected, rig.Log.Warnings.Where(line => line.StartsWith(FailedPrefix, StringComparison.Ordinal)));
        Assert.Equal("register", PortalProbe.Type(rig.Portal.Connections[0].Sent[0]));
    }

    // Scenario: PORTAL-001/S-25 핸드셰이크가 거부되면 대기 뒤 다시 시도하고 연결되면 register를 보낸다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-25")]
    public async Task Start_CancellationNotFromStop_RetriesAfterWaitAndConnects()
    {
        // Given
        using var rig = new PortalRig();
        rig.Portal.Enqueue(PortalPlan.Throw(new TaskCanceledException("소켓 계층이 멈춤과 무관하게 취소함")));
        // When
        await rig.StartAsync();
        Assert.True(rig.WaitForHandshakes(1));
        for (var second = 0; second < 5 && rig.Portal.Handshakes.Count < 2; second++)
        {
            rig.Settle();
            rig.AdvanceSeconds(1);
        }

        // Then
        Assert.True(rig.WaitForConnection(), "멈춤이 아닌 취소 뒤에도 재연결해야 합니다(BR-22)");
        Assert.Equal(2, rig.Portal.Handshakes.Count);
        Assert.Equal("register", PortalProbe.Type(rig.Portal.Connections[0].Sent[0]));
    }

    // Scenario: PORTAL-001/S-26 핸드셰이크가 30초 안에 끝나지 않으면 시간 초과로 실패한다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-26")]
    public async Task Start_PortalNeverAnswers_TimesOutAtThirtySeconds()
    {
        // Given
        using var rig = new PortalRig();
        rig.Portal.Fallback = PortalPlan.Hang();
        // When
        await rig.StartAsync();
        rig.WaitForHandshakes(1);
        rig.AdvanceSeconds(29.9);
        // Then
        Assert.DoesNotContain(rig.Log.Warnings, line => line.StartsWith(FailedPrefix, StringComparison.Ordinal));
        rig.AdvanceSeconds(0.1);
        var expected = "포털에 연결하지 못했습니다: 시간 초과 (30000ms) (연속 실패 1번, 1.0초 뒤 다시 시도)";
        Assert.True(PortalRig.WaitUntil(() => rig.Log.CountOf("WRN", expected) == 1));
    }

    // Scenario: PORTAL-001/S-27 연결 실패와 끊김 동안만 상태 사유가 켜진다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-27")]
    public async Task Run_FailureThenCloseThenReconnect_TogglesStatusReason()
    {
        // Given
        using var rig = new PortalRig();
        var gate = new TaskCompletionSource();
        rig.Portal.Enqueue((PortalPlan.Reject(503) with { Gate = gate.Task }), PortalPlan.Accept());
        // When
        await rig.StartAsync();
        rig.WaitForHandshakes(1);
        var beforeResult = HasReason(rig);
        gate.SetResult();
        var afterFailure = PortalRig.WaitUntil(() => HasReason(rig));
        rig.AdvanceSeconds(1);
        rig.WaitForConnection();
        var afterConnect = PortalRig.WaitUntil(() => !HasReason(rig));
        rig.Portal.Latest!.InjectClose(1001);
        var afterClose = PortalRig.WaitUntil(() => HasReason(rig));
        rig.AdvanceSeconds(1);
        rig.WaitForConnection(2);
        var afterReconnect = PortalRig.WaitUntil(() => !HasReason(rig));
        // Then
        Assert.False(beforeResult);
        Assert.True(afterFailure);
        Assert.True(afterConnect);
        Assert.True(afterClose);
        Assert.True(afterReconnect);
        Assert.Equal(2, rig.Log.CountOf("WRN", "상태 사유: " + Reason));
        Assert.Equal(2, rig.Log.CountOf("INF", "상태 사유 해제: " + Reason));
    }

    // Scenario: PORTAL-001/S-28 포털이 닫으면 시작값 대기 뒤 다시 연결해 register를 다시 보낸다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-28")]
    public async Task Run_PortalCloses_ReconnectsAfterOneSecondAndRegistersAgain()
    {
        // Given
        using var rig = new PortalRig();
        rig.Portal.Enqueue(2, PortalPlan.Reject(503));
        await rig.StartAsync();
        double[] waits = [1, 2];
        for (var index = 0; index < waits.Length; index++)
        {
            Assert.True(rig.WaitForHandshakes(index + 1));
            var wakeAt = rig.Portal.Handshakes[index].At + TimeSpan.FromSeconds(waits[index]);
            Assert.True(PortalRig.WaitUntil(() => rig.Clock.HasTimerDueAt(wakeAt)), "대기 타이머가 가짜 시계에 등록되지 않았습니다");
            rig.AdvanceSeconds(waits[index]);
        }

        Assert.True(rig.WaitForConnection());
        var closedAt = rig.Clock.GetUtcNow();
        // When
        rig.Portal.Latest!.InjectClose(1001);
        // Then
        var expected = "포털 연결이 끊겼습니다: 포털이 연결을 닫음 (코드 1001) (1.0초 뒤 다시 연결)";
        Assert.True(PortalRig.WaitUntil(() => rig.Log.CountOf("WRN", expected) == 1));
        Assert.True(PortalRig.WaitUntil(() => rig.Clock.HasTimerDueAt(closedAt + TimeSpan.FromSeconds(1))), "재연결 대기 타이머가 등록되지 않았습니다");
        rig.AdvanceSeconds(1);
        Assert.True(rig.WaitForHandshakes(4));
        Assert.Equal(TimeSpan.FromSeconds(1), rig.Portal.Handshakes[3].At - closedAt);
        Assert.True(rig.WaitForConnection(2));
        Assert.Equal("register", PortalProbe.Type(rig.Portal.Connections[1].Sent[0]));
        Assert.Equal(1, rig.Portal.OpenConnectionCount);
        Assert.True(rig.Portal.Connections[0].IsDisposed);
    }

    // Scenario: PORTAL-001/S-29 메시지 하나를 보내는 데 10초가 넘으면 끊긴 것으로 본다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-29")]
    public async Task Run_SendHangsForTenSeconds_TreatsConnectionAsLost()
    {
        // Given
        using var rig = new PortalRig();
        await rig.StartConnectedAsync();
        rig.Portal.Latest!.HangSend = _ => true;
        // When
        rig.AdvanceSeconds(30);
        rig.AdvanceSeconds(10);
        // Then
        var expected = "포털 연결이 끊겼습니다: 보내기 시간 초과 (10000ms) (1.0초 뒤 다시 연결)";
        Assert.True(PortalRig.WaitUntil(() => rig.Log.CountOf("WRN", expected) == 1));
        Assert.True(PortalRig.WaitUntil(() => HasReason(rig)));
    }

    // Scenario: PORTAL-001/S-30 다시 연결을 기다리는 중 서비스가 멈추면 더 시도하지 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-30")]
    public async Task Stop_WhileWaitingToReconnect_EndsWithoutMoreAttempts()
    {
        // Given
        using var rig = new PortalRig();
        rig.Portal.Fallback = PortalPlan.Reject(503);
        await rig.StartAsync();
        double[] waits = [1, 2, 4, 8];
        for (var index = 0; index < waits.Length; index++)
        {
            Assert.True(rig.WaitForHandshakes(index + 1));
            var wakeAt = rig.Portal.Handshakes[index].At + TimeSpan.FromSeconds(waits[index]);
            Assert.True(PortalRig.WaitUntil(() => rig.Clock.HasTimerDueAt(wakeAt)), "대기 타이머가 가짜 시계에 등록되지 않았습니다");
            rig.AdvanceSeconds(waits[index]);
        }

        Assert.True(rig.WaitForHandshakes(5));
        // When
        var finished = rig.StopWithoutAdvancing();
        // Then
        Assert.True(finished);
        rig.AdvanceSeconds(60);
        Assert.Equal(5, rig.Portal.Handshakes.Count);
    }
}
