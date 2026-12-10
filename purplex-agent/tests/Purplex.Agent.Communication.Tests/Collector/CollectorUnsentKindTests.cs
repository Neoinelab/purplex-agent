using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Collector;
using static Purplex.Agent.Communication.Tests.Collector.TransportRig;

namespace Purplex.Agent.Communication.Tests.Collector;

/// <summary>Collector로 보내지 않는 이벤트(COLL-001 BR-85). 노드는 메모리 gRPC 호출 가짜다.</summary>
public sealed class CollectorUnsentKindTests
{
    // Scenario: COLL-001/S-77 에이전트 자체에 대한 이벤트는 Collector로 보내지 않는다
    [Theory]
    [Trait("Scenario", "COLL-001/S-77")]
    [InlineData(CollectorChannel.Ldap, "dll_counters", 1)]
    [InlineData(CollectorChannel.Ldap, "config_updated", 1)]
    [InlineData(CollectorChannel.Ldap, "config_rejected", 1)]
    [InlineData(CollectorChannel.Ldap, "protection_added", 1)]
    [InlineData(CollectorChannel.Ldap, "protection_removed", 1)]
    [InlineData(CollectorChannel.Rpc, "dll_counters", 1)]
    [InlineData(CollectorChannel.Rpc, "config_updated", 1)]
    [InlineData(CollectorChannel.Rpc, "config_rejected", 1)]
    [InlineData(CollectorChannel.Rpc, "protection_added", 1)]
    [InlineData(CollectorChannel.Rpc, "protection_removed", 1)]
    [InlineData(CollectorChannel.Rpc, "dll_counters", 0)]
    public async Task SendAsync_AgentEvent_ReportsSentWithoutWriting(CollectorChannel channel, string operation, int nodes)
    {
        await using var rig = new TransportRig();
        if (nodes > 0)
        {
            rig.Targets(channel, A);
        }

        var result = await rig.SendAsync(AgentEvent(channel, operation));

        Assert.Equal(SendResultKind.Sent, result.Kind);
        Assert.Empty(rig.Links.Deliveries);
        Assert.Equal(0, rig.ConnectAttempts(A));
        Assert.Empty(rig.SentLog.Records);
    }

    private static NormalizedEvent AgentEvent(CollectorChannel channel, string operation)
    {
        var sample = channel == CollectorChannel.Ldap ? CollectorSamples.Ldap("dll-counters") : CollectorSamples.Rpc("dll-counters");
        return sample with { Source = sample.Source with { Operation = operation } };
    }
}
