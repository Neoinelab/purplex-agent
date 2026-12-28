using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Events;
using static Purplex.Agent.Communication.Tests.Collector.TransportRig;

namespace Purplex.Agent.Communication.Tests.Collector;

/// <summary>새 이벤트와 WAL 이벤트를 같은 채널, 같은 노드로 동시에 보낸다(COLL-001 BR-43·BR-50·BR-54).</summary>
public sealed class CollectorConcurrentSendTests
{
    private static readonly TimeSpan WriteLimit = TimeSpan.FromMilliseconds(5000);

    // Scenario: COLL-001/S-80 새 이벤트의 쓰기가 멈춰 있어도 WAL 이벤트는 다른 스트림으로 나간다
    [Fact]
    [Trait("Scenario", "COLL-001/S-80")]
    public async Task SendStoredAsync_FreshWriteStalls_GoesOutOnItsOwnStream()
    {
        await using var rig = new TransportRig();
        rig.Targets(CollectorChannel.Ldap, A);
        var node = rig.Links.Node(A);
        node.HangWrite = true;
        var fresh = rig.SendAsync(Ldap(0));
        node.HangWrite = false;

        var stored = await rig.SendStoredAsync(Ldap(1));

        Assert.Equal(SendResultKind.Sent, stored.Kind);
        Assert.False(fresh.IsCompleted, "새 이벤트의 쓰기가 먼저 끝났습니다");
        Assert.Equal((1, 2), (node.Links, node.Streams.Count));
        Assert.Equal("e1", AsLdap(Assert.Single(node.Streams[1].Messages)).Dn);

        rig.Clock.Advance(WriteLimit);
        Assert.Equal(SendResultKind.Retryable, (await fresh.WaitAsync(TimeSpan.FromSeconds(10))).Kind);
    }

    // Scenario: COLL-001/S-81 두 작업이 같은 노드에 동시에 연결해도 연결은 하나만 남는다
    [Fact]
    [Trait("Scenario", "COLL-001/S-81")]
    public async Task SendBoth_ConnectingTogether_KeepsOneLinkAndClosesTheOther()
    {
        await using var rig = new TransportRig();
        rig.Targets(CollectorChannel.Ldap, A);
        var node = rig.Links.Node(A);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        node.ConnectGate = gate.Task;

        var sends = new[] { rig.SendAsync(Ldap(0)), rig.SendStoredAsync(Ldap(1)) };
        Assert.Equal(2, node.ConnectAttempts);
        gate.SetResult();
        var results = await Task.WhenAll(sends).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.All(results, result => Assert.Equal(SendResultKind.Sent, result.Kind));
        Assert.Equal(1, node.ClosedLinks);

        rig.Targets(CollectorChannel.Ldap, B);
        Assert.True(WaitUntil(() => node.ClosedLinks == 2), "전송 대상에서 뺀 노드의 연결이 남아 있습니다");
    }

    // Scenario: COLL-001/S-82 두 작업이 같은 노드에서 함께 실패하면 실패를 한 번만 센다
    [Fact]
    [Trait("Scenario", "COLL-001/S-82")]
    public async Task SendBoth_FailingTogether_CountsOneFailure()
    {
        await using var rig = new TransportRig();
        rig.Targets(CollectorChannel.Ldap, A);
        rig.Links.Node(A).HangWrite = true;

        var sends = new[] { rig.SendAsync(Ldap(0)), rig.SendStoredAsync(Ldap(1)) };
        rig.Clock.Advance(WriteLimit);
        var results = await Task.WhenAll(sends).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.All(results, result => Assert.Equal(SendResultKind.Retryable, result.Kind));
        Assert.Equal(1, rig.Transport.ConsecutiveFailures(CollectorChannel.Ldap));
    }
}
