using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Collector;
using static Purplex.Agent.Communication.Tests.Collector.TransportRig;

namespace Purplex.Agent.Communication.Tests.Collector;

/// <summary>Collector로 보내지 않는 이벤트(COLL-001 BR-85). 노드는 메모리 gRPC 호출 가짜다.</summary>
public sealed class CollectorUnsentKindTests
{
    // Scenario: COLL-001/S-77 누적 수 보고는 Collector로 보내지 않는다
    [Theory]
    [Trait("Scenario", "COLL-001/S-77")]
    [InlineData(CollectorChannel.Ldap, 1)]
    [InlineData(CollectorChannel.Rpc, 1)]
    [InlineData(CollectorChannel.Rpc, 0)]
    public async Task SendAsync_DllCounters_ReportsSentWithoutWriting(CollectorChannel channel, int nodes)
    {
        await using var rig = new TransportRig();
        if (nodes > 0)
        {
            rig.Targets(channel, A);
        }

        var result = await rig.SendAsync(Counters(channel));

        Assert.Equal(SendResultKind.Sent, result.Kind);
        Assert.Empty(rig.Links.Deliveries);
        Assert.Equal(0, rig.ConnectAttempts(A));
        Assert.Empty(rig.SentLog.Records);
    }

    private static NormalizedEvent Counters(CollectorChannel channel) =>
        channel == CollectorChannel.Ldap ? CollectorSamples.Ldap("dll-counters") : CollectorSamples.Rpc("dll-counters");
}
