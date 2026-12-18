using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: heartbeat·health의 숫자는 켜진 보호의 처리 수와 유실 수를 센다(PORTAL-001 BR-50~BR-54).</summary>
public sealed class PortalCountersFeature
{
    private static string LastHeartbeat(PortalRig rig, string field)
    {
        var heartbeat = rig.Portal.Connections[0].Sent.Last(text => PortalProbe.Type(text) == "heartbeat");
        return PortalProbe.PayloadText(heartbeat, field);
    }

    private static async Task<string> AskHealthAsync(PortalRig rig, string field)
    {
        var connection = rig.Portal.Latest!;
        var before = connection.Sent.Count;
        connection.Inject("""{"messageType":"health"}""");
        Assert.True(PortalRig.WaitUntil(() => connection.Sent.Count > before));
        await Task.CompletedTask;
        return PortalProbe.PayloadText(connection.Sent[^1], field);
    }

    // Scenario: PORTAL-001/S-56 failedCount는 에이전트 쪽 다섯 가지 유실을 LDAP·RPC 모두 더한다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-56")]
    public async Task Heartbeat_FiveLossKindsFromBothProtections_SumsToFailedCount()
    {
        // Given
        var transport = new FakeEventTransport { OnFirstCall = FakeEventTransport.FirstCallBehavior.ReturnUnsendable };
        using var rig = new PortalRig(new PortalRigOptions { Settings = PortalLossDriver.Settings, Transport = transport });
        await rig.StartConnectedAsync();
        await PortalLossDriver.ProduceAsync(rig, dllEventsLost: 5);
        // When
        rig.AdvanceSeconds(30);
        // Then
        Assert.True(PortalRig.WaitUntil(() => rig.Portal.Connections[0].MessageTypes().Contains("heartbeat")));
        Assert.Equal((PortalLossDriver.ExpectedLosses + 5).ToString(System.Globalization.CultureInfo.InvariantCulture), LastHeartbeat(rig, "failedCountHour"));
    }

    // Scenario: PORTAL-001/S-57 pendingQueueCount는 보내는 순간 메모리 큐에 든 수이다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-57")]
    public async Task Health_EventsHeldInMemoryQueue_ReportsQueuedCount()
    {
        // Given
        using var rig = new PortalRig();
        await rig.StartConnectedAsync();
        PortalLossDriver.EnqueueLdap(rig, 3);
        PortalLossDriver.EnqueueRpc(rig, 2);
        // When
        var pending = await AskHealthAsync(rig, "pendingQueueCount");
        // Then
        Assert.Equal("5", pending);
    }

    // Scenario: PORTAL-001/S-58 켜진 보호의 수만 세고, 다시 시작하면 0부터 센다
    [Theory]
    [Trait("Scenario", "PORTAL-001/S-58")]
    [InlineData("Both", 4, 6, "10")]
    [InlineData("Ldap", 4, 0, "4")]
    [InlineData("Rpc", 0, 6, "6")]
    public async Task Health_ProtectionModes_CountOnlyEnabledOnesAndRestartFromZero(string mode, int ldap, int rpc, string expected)
    {
        // Given
        using var rig = new PortalRig(new PortalRigOptions { Mode = mode });
        await rig.StartConnectedAsync();
        if (ldap > 0)
        {
            PortalLossDriver.EnqueueLdap(rig, ldap);
        }

        if (rpc > 0)
        {
            PortalLossDriver.EnqueueRpc(rig, rpc);
        }

        rig.AdvanceSeconds(2);
        // When
        var accepted = await AskHealthAsync(rig, "acceptedPerDay");
        // Then
        Assert.Equal(expected, accepted);
        rig.StopWithoutAdvancing();
        using var restarted = new PortalRig(new PortalRigOptions { Mode = mode });
        await restarted.StartConnectedAsync();
        restarted.AdvanceSeconds(30);
        Assert.True(PortalRig.WaitUntil(() => restarted.Portal.Connections[0].MessageTypes().Contains("heartbeat")));
        Assert.Equal("0", LastHeartbeat(restarted, "acceptedPerDay"));
        Assert.Equal("0", LastHeartbeat(restarted, "failedCountHour"));
    }
}
