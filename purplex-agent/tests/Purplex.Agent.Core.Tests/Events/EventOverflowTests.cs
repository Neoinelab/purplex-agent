using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Core.Wal;

namespace Purplex.Agent.Core.Tests.Events;

/// <summary>Collector가 느리거나 끊겨 메모리 큐와 디스크 보관이 모두 찬 상황(PIPE-001 BR-6·BR-9·BR-42).</summary>
public sealed class EventOverflowTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    // Scenario: PIPE-001/S-83 디스크 상한에서 Collector가 끊겨도 먼저 받은 이벤트를 지킨다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-83")]
    public async Task RunAsync_CollectorDownAndDiskFull_KeepsEarlierEventsAndSendsThemLater()
    {
        // 준비: 디스크는 상한을 넘었고 쓰기 대기열은 채널마다 2개뿐이다.
        var down = true;
        await using var rig = new ConsumerRig(
            _temp,
            clock => new RecordingTransport(clock) { Behavior = (_, _, _) => Task.FromResult(Volatile.Read(ref down) ? SendResult.Retryable("끊김") : SendResult.Sent) },
            tuneRpc: SmallQueue);
        rig.Rpc.Drive.UsePercent(96);
        string[] names = ["R1", "R2", "R3", "R4", "R5"];
        rig.Enqueue([.. names.Select(name => WalSamples.Rpc(name))]);
        // 실행: 둘은 쓰기 대기열로 가고, 셋째부터는 메모리 큐 앞에 그대로 남는다.
        rig.Start();
        Assert.True(WalRig.WaitUntil(() => rig.Transport.Received.Count == 3 && rig.Queue.Count == 3));
        Assert.Equal(["R3", "R4", "R5"], rig.Queue.Snapshot().Select(WalSamples.NameOf));
        Volatile.Write(ref down, false);
        for (var round = 0; round < 200 && rig.Queue.Count > 0; round++)
        {
            rig.Clock.Advance(TimeSpan.FromMilliseconds(100));
            await Task.Delay(5);
        }

        // 확인: 잃은 것이 없고, 다시 보낼 때도 먼저 받은 것부터 나간다.
        Assert.Equal(["R3", "R4", "R5"], rig.Transport.Names.Skip(3));
        Assert.Equal((0L, 0L), (rig.Rpc.Wal.LostCount, rig.Consumer.FailedCount));
        Assert.Equal(2, rig.Rpc.Wal.QueuedCount);
    }

    // Scenario: PIPE-001/S-82 메모리 큐가 차면 새 이벤트를 그 채널의 WAL에 보관한다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-82")]
    public async Task Enqueue_OnFullQueueWithWal_StoresNewestInItsChannel()
    {
        // 준비: 전송이 느려 아무도 꺼내지 않는 용량 2의 큐
        await using var rig = new ConsumerRig(_temp, tuneRpc: SmallQueue);
        var queue = new EventMemoryQueue(2) { Overflow = item => (item.Origin == EventOrigin.Rpc ? rig.Rpc.Wal : rig.Ldap.Wal).TryEnqueue(item) };
        // 실행
        foreach (var item in new[] { WalSamples.Ldap("L1"), WalSamples.Rpc("R1"), WalSamples.Ldap("L2"), WalSamples.Rpc("R2"), WalSamples.Rpc("R3"), WalSamples.Rpc("R4") })
        {
            queue.Enqueue(item);
        }

        // 확인: RPC 쓰기 대기열도 2개로 차서 맨 나중의 R4만 잃는다.
        Assert.Equal(["L1", "R1"], queue.Snapshot().Select(WalSamples.NameOf));
        Assert.Equal((1, 2), (rig.Ldap.Wal.QueuedCount, rig.Rpc.Wal.QueuedCount));
        Assert.Equal((0L, 0L, 1L), (queue.DroppedCount, rig.Ldap.Wal.LostCount, rig.Rpc.Wal.LostCount));
    }

    private static WalOptions SmallQueue(WalOptions options) => options with { ProducerCapacity = 2 };
}
