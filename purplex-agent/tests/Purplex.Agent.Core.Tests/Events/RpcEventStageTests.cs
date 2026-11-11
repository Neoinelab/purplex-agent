using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Events;

/// <summary>RPC 이벤트 처리 단계의 해시 확인·최근 이벤트 제외·보호 상태 첨부(RPC-001 BR-38~40).</summary>
public sealed class RpcEventStageTests
{
    private static readonly RpcProcess Lsass = new("lsass.exe", RpcEvents.DefaultProcessId);

    // Scenario: RPC-001/S-32 RPC 해시 확인은 최근 RPC 문서 해시만 본다
    [Theory]
    [Trait("Scenario", "RPC-001/S-32")]
    [InlineData("h4", false)]
    [InlineData("h2", false)]
    [InlineData("h1", true)]
    [InlineData("l1", true)]
    [InlineData("", false)]
    public void Receive_CallWithRulesetHash_WarnsOnlyWhenNotAmongRecentRpcDocuments(string hash, bool warns)
    {
        var queue = new EventMemoryQueue(1000);
        var flow = new RpcFlow(queue);
        for (var sequence = 1; sequence <= 4; sequence++)
        {
            flow.Tracker.DocumentWritten(new RpcPublishedDocument((ulong)sequence, $"h{sequence}", 2));
        }

        new RulesetHashWatch(flow.Clock, flow.Log).Remember("l1");

        flow.Receive(RpcEvents.CallLine(rulesetHash: hash));

        Assert.Equal(1, queue.Count);
        var warning = $"RPC 이벤트의 규칙 묶음 해시가 최근 문서와 다릅니다 ({hash})";
        Assert.Equal(warns, flow.Log.Warnings.Contains(warning));
    }

    // Scenario: RPC-001/S-33 RPC 이벤트는 recent-events.jsonl에 쓰지 않는다
    [Fact]
    [Trait("Scenario", "RPC-001/S-33")]
    public void Receive_RpcCallAndLdapSearch_RecentEventsGetOnlyTheLdapEvent()
    {
        var queue = new EventMemoryQueue(1000);
        var rpc = new RpcFlow(queue);
        var ldap = new LdapFlow(queue, rpc.Clock);

        rpc.Receive(RpcEvents.CallLine());
        ldap.Receive(LdapEvents.SearchLine("dc=example"));

        var written = Assert.Single(ldap.Recent.Items);
        Assert.Equal(EventOrigin.Ldap, written.Origin);
        Assert.Equal(2, queue.Count);
    }

    // Scenario: RPC-001/S-34 RPC 보호 이벤트에는 RPC 상태만 첨부한다
    [Fact]
    [Trait("Scenario", "RPC-001/S-34")]
    public void Receive_ProtectionAdded_AttachesRpcRuleCountUptimeAndRpcCounts()
    {
        var queue = new EventMemoryQueue(1000);
        var rpc = new RpcFlow(queue);
        var ldap = new LdapFlow(queue, rpc.Clock);
        rpc.Tracker.DocumentWritten(new RpcPublishedDocument(1, "00c1a2b3d4e5f607", 2));
        foreach (var action in new[] { "Allowed", "Allowed", "Allowed", "Blocked" })
        {
            rpc.Receive(CallWith(action));
        }

        for (var id = 1; id <= 5; id++)
        {
            ldap.Receive(LdapEvents.SearchLine("a", id: id));
        }

        rpc.Clock.Advance(TimeSpan.FromSeconds(90));
        rpc.Receive(RpcEvents.ManagementLine("protection_added", Lsass, new RpcPublishedDocument(1, "00c1a2b3d4e5f607", 2)));

        var added = queue.Snapshot().Single(item => item.EventNumber == 514);
        Assert.Equal(new StatusAttachment(2, 90, 4, 1), added.Status);
    }

    private static byte[] CallWith(string action)
    {
        var fields = RpcEvents.CallFields();
        fields["Action"] = action;
        return RpcEvents.Serialize(fields);
    }
}
