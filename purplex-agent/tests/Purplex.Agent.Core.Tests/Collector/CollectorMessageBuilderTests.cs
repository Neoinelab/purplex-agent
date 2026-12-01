using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Collector;

/// <summary>message_id는 메모리 큐에 넣을 때 한 번 정하고 메시지는 그 값을 쓴다(PIPE-001 BR-1·BR-2).</summary>
public sealed class CollectorMessageBuilderTests
{
    // Scenario: PIPE-001/S-01 메모리 큐에 넣을 때 정한 message_id를 agent_ip가 바뀐 뒤에도 쓴다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-01")]
    public void Build_AgentIpChanges_KeepsMessageIdSetAtEnqueue()
    {
        var rig = new StageRig();
        rig.Receive(LdapEvents.SearchLine("DC=corp,DC=example"));
        var item = Assert.Single(rig.Queue.Snapshot());

        var before = new CollectorMessageBuilder(CollectorOutputMode.Enriched, "10.0.70.5").Build(item);
        var after = new CollectorMessageBuilder(CollectorOutputMode.Enriched, "10.0.70.6").Build(item);

        Assert.Equal(item.MessageId, before.Text(1));
        Assert.Equal(item.MessageId, after.Text(1));
        Assert.True(CollectorSamples.IsUuidV4(item.MessageId), $"UUID 버전 4가 아님: '{item.MessageId}'");
        Assert.Equal(("10.0.70.5", "10.0.70.6"), (before.Text(3), after.Text(3)));
    }
}
