using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Events;

/// <summary>보내기 작업이 보내지 못한 이벤트만 WAL 쓰기 대기열에 넣는다(PIPE-001 BR-7~BR-9·BR-11).</summary>
public sealed class EventConsumerWalTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    private static Func<TimeProvider, RecordingTransport> Always(SendResult result) =>
        clock => new RecordingTransport(clock) { Behavior = (_, _, _) => Task.FromResult(result) };

    // Scenario: PIPE-001/S-16 다시 보낼 수 있는 이벤트는 WAL에 들어가고 실패로 세지 않는다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-16")]
    public async Task Run_RetryableResults_WritesBothToNewWalWithoutFailures()
    {
        await using var rig = new ConsumerRig(_temp, Always(SendResult.Retryable("연결할 Collector가 없습니다")));
        rig.Enqueue(WalSamples.Ldap("L1"), WalSamples.Ldap("L2"));

        rig.Start();
        Assert.True(rig.WaitForReceived(2));
        rig.Ldap.PumpUntil(() => rig.Ldap.Wal.PendingCount == 2);

        Assert.True(Directory.Exists(rig.Ldap.Folder));
        Assert.Single(rig.Log.Infos, line => line == $"WAL 폴더를 만들었습니다: LDAP {rig.Ldap.Folder}");
        Assert.Equal(["L1", "L2"], WalSamples.NamesIn(WalSamples.DocumentsIn(File.ReadAllBytes(WalSamples.SegmentPath(rig.Ldap.Folder, 1)))));
        Assert.Equal(2, rig.Ldap.Wal.PendingCount);
        Assert.Equal(0, rig.Consumer.FailedCount);
    }

    // Scenario: PIPE-001/S-17 보낼 수 없는 이벤트는 WAL에 쓰지 않고 잃는다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-17")]
    public async Task Run_UnsendableResult_SkipsWalAndCountsLoss()
    {
        await using var rig = new ConsumerRig(_temp, Always(SendResult.Unsendable("메시지가 상한 4194304바이트를 넘음 (4194400바이트)")));
        rig.Enqueue(WalSamples.Ldap("L1"));

        rig.Start();
        Assert.True(rig.WaitForReceived(1));
        Assert.True(WalRig.WaitUntil(() => rig.Consumer.FailedCount == 1));
        rig.Clock.Advance(TimeSpan.FromMilliseconds(20));

        Assert.Equal(0, rig.Ldap.Wal.QueuedCount);
        Assert.Equal(0, rig.Ldap.Wal.PendingCount);
        Assert.Empty(WalSamples.Documents(rig.Ldap.Folder));
        Assert.Equal(1, rig.Consumer.FailedCount);
    }

    // Scenario: PIPE-001/S-20 보내기 작업은 WAL 쓰기를 기다리지 않는다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-20")]
    public async Task Run_WalFlushStalls_NextEventIsSentAtOnce()
    {
        await using var rig = new ConsumerRig(_temp, clock => new RecordingTransport(clock)
        {
            Behavior = (item, _, _) => Task.FromResult(WalSamples.NameOf(item) == "A" ? SendResult.Retryable("연결할 Collector가 없습니다") : SendResult.Sent),
        });
        rig.Ldap.Files.FlushDelay = TimeSpan.FromMilliseconds(5000);
        var start = rig.Clock.GetUtcNow();
        rig.Enqueue(WalSamples.Ldap("A"), WalSamples.Ldap("B"));

        rig.Start();
        Assert.True(rig.WaitForReceived(2));
        rig.Ldap.PumpUntil(() => rig.Ldap.Files.FlushTimes.Count == 1);
        rig.Clock.Advance(TimeSpan.FromMilliseconds(4000));
        var pendingBeforeFlush = rig.Ldap.Wal.PendingCount;
        rig.Clock.Advance(TimeSpan.FromMilliseconds(1000));

        Assert.Equal(("B", start), (rig.Transport.Received[1].Name, rig.Transport.Received[1].At));
        Assert.Equal(0, pendingBeforeFlush);
        Assert.True(WalRig.WaitUntil(() => rig.Ldap.Wal.PendingCount == 1), "내려 쓰기가 끝난 뒤에도 A가 WAL에 없습니다");
    }

    // Scenario: PIPE-001/S-22 멈추는 중 취소된 전송의 이벤트도 WAL에 들어간다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-22")]
    public async Task Run_SendCancelledByStop_PutsEventIntoWriteQueue()
    {
        await using var rig = new ConsumerRig(_temp, clock => new RecordingTransport(clock)
        {
            Behavior = async (_, _, token) =>
            {
                await Task.Delay(Timeout.Infinite, token);
                return SendResult.Sent;
            },
        });
        rig.Enqueue(WalSamples.Ldap("L1"));

        rig.Start();
        Assert.True(rig.WaitForReceived(1));
        await rig.StopAsync();

        Assert.Equal(1, rig.Ldap.Wal.QueuedCount + rig.Ldap.Wal.PendingCount);
        Assert.Equal(0, rig.Ldap.Wal.LostCount);
        Assert.Equal(0, rig.Consumer.FailedCount);
    }
}
