using System.Text;
using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Events;

/// <summary>RPC 일반·관리 이벤트가 RPC 버퍼와 처리 단계를 지나 RPC 메모리 큐까지 가는 경로(RPC-001 3.7절).</summary>
public sealed class RpcEventFlowTests
{
    // Scenario: RPC-001/S-27 RPC 일반 이벤트가 정규화되어 전송 창구까지 간다
    [Fact]
    [Trait("Scenario", "RPC-001/S-27")]
    public async Task Receive_BlockedTcpSample_ArrivesAtTransportNormalizedWithRpcOrigin()
    {
        var flow = new RpcFlow(new EventMemoryQueue(1000));
        var line = Encoding.UTF8.GetBytes(ContractSamples.ReadText("rpc-event/call-blocked-tcp.jsonl"));

        flow.Receive(line, RpcFieldTable.ProcessIdOf("call-blocked-tcp"));
        var transport = await flow.DeliverAsync(1);

        var item = Assert.Single(transport.Received);
        Assert.Equal(513, item.EventNumber);
        Assert.Equal("dc01", item.AgentId);
        Assert.Equal("block", item.Verdict);
        Assert.Equal(EventOrigin.Rpc, item.Origin);
        RpcFieldTable.AssertMatches(item.RpcSource!, "call-blocked-tcp");
    }

    // Scenario: RPC-001/S-28 RPC Operation을 4.5절의 번호로 바꾼다
    [Theory]
    [Trait("Scenario", "RPC-001/S-28")]
    [InlineData("call", 513)]
    [InlineData("protection_added", 514)]
    [InlineData("protection_removed", 515)]
    [InlineData("config_updated", 516)]
    [InlineData("config_rejected", 517)]
    public void Normalize_RpcOperation_MapsToEventNumber(string operation, int number)
    {
        var entry = RpcEvents.Call("Allowed") with { Operation = operation };

        var normalized = EventNormalizer.Normalize(entry, "agent-1");

        Assert.Equal(number, normalized.EventNumber);
        Assert.Equal(EventOrigin.Rpc, normalized.Origin);
    }

    // Scenario: RPC-001/S-29 RPC 수신 버퍼는 LDAP과 따로 가득 차고 90% 아래에서 표시를 끈다
    [Fact]
    [Trait("Scenario", "RPC-001/S-29")]
    public void Feed_ElevenCallsIntoCapacityTen_FillsRpcBufferOnlyAndClearsMarkBelowNinetyPercent()
    {
        var flow = new RpcFlow(new EventMemoryQueue(1000), receiveCapacity: 10);
        var ldapReceive = new ReceiveBuffer(10);
        var ldapIntake = new EventIntake(new LdapEventLineReader(flow.Log), ldapReceive, new ManagementBuffer(1024, flow.Log));

        for (var count = 0; count < 11; count++)
        {
            flow.Feed(RpcEvents.CallLine());
        }

        ldapIntake.Accept(LdapEvents.SearchLine("dc=example"));

        Assert.Equal(10, flow.Intake.ReceiveCount);
        Assert.Equal(1, flow.Intake.FailedCount);
        Assert.True(flow.Intake.ReceiveFull);
        Assert.False(ldapReceive.QueueFull);
        Assert.Equal(1, ldapReceive.Count);
        flow.Intake.TryTakeGeneral(out _);
        flow.Intake.TryTakeGeneral(out _);
        Assert.Equal(8, flow.Intake.ReceiveCount);
        Assert.False(flow.Intake.ReceiveFull);
    }

    // Scenario: RPC-001/S-30 RPC 관리 이벤트는 수신 버퍼와 처리량 제한을 거치지 않고 1024개 상한을 지킨다
    [Fact]
    [Trait("Scenario", "RPC-001/S-30")]
    public void Feed_ManagementLinesBeyondLimit_KeepsOnlyOneThousandTwentyFourAndLogsError()
    {
        var flow = new RpcFlow(new EventMemoryQueue(1000), receiveCapacity: 2, maxPerSecond: 1);
        var update = RpcEvents.ManagementLine("config_updated", new RpcProcess("lsass.exe", RpcEvents.DefaultProcessId), new RpcPublishedDocument(1, "00c1a2b3d4e5f607", 2));
        flow.Feed(RpcEvents.CallLine());
        flow.Feed(RpcEvents.CallLine());

        for (var count = 0; count < 1025; count++)
        {
            flow.Feed(update);
        }

        Assert.Equal(1024, flow.Intake.ManagementCount);
        Assert.Equal(1, flow.Intake.FailedCount);
        Assert.Single(flow.Log.Errors);
    }

    // Scenario: RPC-001/S-31 처리량 제한은 LDAP과 RPC를 따로 센다
    [Fact]
    [Trait("Scenario", "RPC-001/S-31")]
    public void Receive_ThreeLdapAndThreeRpcLinesUnderLimitTwo_PassesTwoOfEachKind()
    {
        var queue = new EventMemoryQueue(1000);
        var rpc = new RpcFlow(queue, maxPerSecond: 2);
        var ldap = new LdapFlow(queue, rpc.Clock, maxPerSecond: 2);

        for (var id = 1; id <= 3; id++)
        {
            ldap.Receive(LdapEvents.SearchLine("a", id: id));
            rpc.Receive(RpcEvents.CallLine());
        }

        var items = queue.Snapshot();
        Assert.Equal(2, items.Count(item => item.Origin == EventOrigin.Ldap));
        Assert.Equal(2, items.Count(item => item.Origin == EventOrigin.Rpc));
        Assert.Equal(2, ldap.Throttle.FailedCount + rpc.Throttle.FailedCount);
    }

    // Scenario: RPC-001/S-35 RPC 메모리 큐가 가득 차면 새로 들어온 RPC 이벤트만 버린다
    [Fact]
    [Trait("Scenario", "RPC-001/S-35")]
    public void Enqueue_ThreeRpcThenLdapIntoCapacityTwo_DropsOnlyTheLastRpcEvent()
    {
        var queue = new EventMemoryQueue(2);

        for (var id = 1; id <= 3; id++)
        {
            queue.Enqueue(EventNormalizer.Normalize(RpcEvents.Call() with { NativeEventId = id }, "dc01"));
        }

        queue.Enqueue(LdapEvents.Normalized("a", 4));

        var items = queue.Snapshot();
        Assert.Single(items, item => item.Origin == EventOrigin.Ldap);
        Assert.Equal([1, 2], items.Where(item => item.Origin == EventOrigin.Rpc).Select(item => (int)item.RpcSource!.NativeEventId));
        Assert.Equal(3, queue.Count);
        Assert.Equal(1, queue.DroppedCount);
    }
}
