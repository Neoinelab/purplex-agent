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
        for (var round = 0; round < 200 && (rig.Queue.Count > 0 || rig.Rpc.Wal.QueuedCount > 0); round++)
        {
            rig.Clock.Advance(TimeSpan.FromMilliseconds(100));
            await Task.Delay(5);
        }

        // 확인: 디스크가 여전히 상한을 넘었지만 붙잡아 둔 R1·R2까지 디스크를 거치지 않고 모두 나간다.
        Assert.True(WalRig.WaitUntil(() => rig.Queue.Count == 0 && rig.Rpc.Wal.QueuedCount == 0));
        Assert.Equal(["R3", "R4", "R5"], rig.Transport.Names.Skip(3).Where(name => name is not ("R1" or "R2")));
        Assert.Equal(["R1", "R2"], rig.Transport.Names.Skip(3).Where(name => name is "R1" or "R2").Distinct());
        Assert.Empty(rig.Rpc.FileNames());
        Assert.Equal((0L, 0L), (rig.Rpc.Wal.LostCount, rig.Consumer.FailedCount));
    }

    [Fact]
    public async Task RunAsync_ClockSetBackWhileMemoryRests_ResumesAfterOneSecond()
    {
        var down = true;
        await using var rig = new ConsumerRig(
            _temp,
            clock => new RecordingTransport(clock) { Behavior = (_, _, _) => Task.FromResult(Volatile.Read(ref down) ? SendResult.Retryable("끊김") : SendResult.Sent) },
            tuneRpc: SmallQueue);
        rig.Rpc.Drive.UsePercent(96);
        rig.Enqueue(WalSamples.Rpc("R1"), WalSamples.Rpc("R2"), WalSamples.Rpc("R3"));
        rig.Start();
        Assert.True(WalRig.WaitUntil(() => rig.Transport.Received.Count == 3 && rig.Queue.Count == 1 && rig.Clock.HasTimerDueIn(TimeSpan.FromSeconds(1))));

        Volatile.Write(ref down, false);
        rig.Clock.ShiftUtcNow(TimeSpan.FromMinutes(-10));
        rig.Clock.Advance(TimeSpan.FromMilliseconds(999));
        var early = SpinWait.SpinUntil(() => rig.Transport.Names.Skip(3).Contains("R3"), TimeSpan.FromMilliseconds(300));
        rig.Clock.Advance(TimeSpan.FromMilliseconds(1));

        Assert.False(early, "1초가 지나기 전에 메모리 큐에서 다시 꺼냈습니다");

        Assert.True(WalRig.WaitUntil(() => rig.Transport.Names.Skip(3).Contains("R3")), "1초가 지났는데 메모리 큐에서 꺼내지 않았습니다");
    }

    // Scenario: PIPE-001/S-82 메모리 큐가 차면 새 이벤트를 그 채널의 WAL에 보관한다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-82")]
    public async Task Enqueue_OnFullQueueWithWal_StoresNewestInItsChannel()
    {
        // 준비: 전송이 느려 아무도 꺼내지 않는, 채널마다 용량 2의 큐
        await using var rig = new ConsumerRig(_temp, tuneRpc: SmallQueue);
        var queue = new EventMemoryQueue(2) { Overflow = item => (item.Origin == EventOrigin.Rpc ? rig.Rpc.Wal : rig.Ldap.Wal).TryEnqueue(item) };
        // 실행
        foreach (var item in new[] { WalSamples.Rpc("R1"), WalSamples.Rpc("R2"), WalSamples.Rpc("R3"), WalSamples.Rpc("R4"), WalSamples.Rpc("R5"), WalSamples.Ldap("L1"), WalSamples.Ldap("L2") })
        {
            queue.Enqueue(item);
        }

        // 확인: RPC가 몰려 RPC 쓰기 대기열까지 차서 R5를 잃어도, LDAP 큐의 자리는 그대로다.
        Assert.Equal(["L1", "L2", "R1", "R2"], queue.Snapshot().Select(WalSamples.NameOf));
        Assert.Equal((0, 2), (rig.Ldap.Wal.QueuedCount, rig.Rpc.Wal.QueuedCount));
        Assert.Equal((0L, 0L, 1L), (queue.DroppedCount, rig.Ldap.Wal.LostCount, rig.Rpc.Wal.LostCount));
    }

    private static WalOptions SmallQueue(WalOptions options) => options with { ProducerCapacity = 2 };
}
