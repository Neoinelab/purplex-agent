using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: heartbeat는 서비스 시작부터 주기마다, 연결된 동안만 나가고 startedAt은 바뀌지 않는다(PORTAL-001 BR-43·BR-44).</summary>
public sealed class PortalHeartbeatFeature
{
    // Scenario: PORTAL-001/S-49 heartbeat는 서비스 시작부터 주기마다, 연결된 동안만 나간다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-49")]
    public async Task Run_PortalClosedAndRejectedForAWhile_SkipsMissedHeartbeats()
    {
        // Given
        using var rig = new PortalRig();
        var start = rig.Clock.GetUtcNow();
        rig.Portal.RejectUntil = null;
        await rig.StartAsync();
        Assert.True(rig.WaitForConnection());
        // When
        for (var second = 1; second <= 130; second++)
        {
            if (second == 45)
            {
                rig.Portal.RejectUntil = start.AddSeconds(100);
                rig.Portal.Latest!.InjectClose(1001);
                rig.Settle();
            }

            rig.AdvanceSeconds(1);
            rig.Settle();
        }

        // Then
        var heartbeatTimes = rig.Portal.Connections
            .SelectMany(connection => connection.Sent.Select((text, index) => (text, At: connection.SentAt[index])))
            .Where(item => PortalProbe.Type(item.text) == "heartbeat")
            .Select(item => (item.At - start).TotalSeconds)
            .ToArray();
        Assert.Equal([30d, 120d], heartbeatTimes);
        Assert.DoesNotContain(rig.Log.Lines, line => line.Message.Contains("heartbeat", StringComparison.OrdinalIgnoreCase));
    }

    // Scenario: PORTAL-001/S-77 다시 연결해도 register의 startedAt은 서비스 시작 시각이다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-77")]
    public async Task Run_ReconnectAfterTenMinutes_KeepsServiceStartTimeInStartedAt()
    {
        // Given
        var startAt = new DateTimeOffset(2026, 11, 19, 1, 2, 3, 500, TimeSpan.Zero);
        using var rig = new PortalRig(new PortalRigOptions { StartAt = startAt });
        await rig.StartAsync();
        Assert.True(rig.WaitForConnection());
        // When
        rig.Clock.Advance(TimeSpan.FromMinutes(10));
        rig.Portal.Latest!.InjectClose(1001);
        PortalRig.WaitUntil(() => rig.Log.Warnings.Any(line => line.StartsWith("포털 연결이 끊겼습니다", StringComparison.Ordinal)));
        rig.AdvanceSeconds(1);
        // Then
        Assert.True(rig.WaitForConnection(2));
        var registers = rig.Portal.Connections.Select(connection => PortalProbe.PayloadText(connection.Sent[0], "startedAt")).ToArray();
        Assert.Equal(["2026-11-19T01:02:03Z", "2026-11-19T01:02:03Z"], registers);
        var heartbeats = rig.Portal.Connections[0].Sent.Where(text => PortalProbe.Type(text) == "heartbeat").ToArray();
        Assert.NotEmpty(heartbeats);
        Assert.All(heartbeats, text => Assert.Equal("2026-11-19T01:02:03Z", PortalProbe.PayloadText(text, "startedAt")));
    }
}
