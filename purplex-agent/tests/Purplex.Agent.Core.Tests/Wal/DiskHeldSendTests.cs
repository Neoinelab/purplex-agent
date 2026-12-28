using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Wal;

/// <summary>디스크 상한이나 쓰기 오류로 붙잡아 둔 이벤트를 디스크 없이 보내는 일(PIPE-001 BR-13·BR-42).</summary>
public sealed class DiskHeldSendTests : IDisposable
{
    private readonly TempFolder _temp = new();
    private readonly WalRig _rig;

    public DiskHeldSendTests()
    {
        _rig = new WalRig(new WalRigSetup { Folder = _temp.PathOf("ldap-queue") });
    }

    public void Dispose()
    {
        Assert.True(_rig.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(20)), "쓰기 작업이 끝나지 않았습니다");
        _temp.Dispose();
    }

    [Fact]
    public void TryPeek_DiskHeld_SendsFileEventsFirstAndDeletesTheFile()
    {
        // 다 보낸 WAL 파일이 디스크를 채우고 있으면 파일을 지워야만 상한에서 벗어난다.
        _rig.Write(WalSamples.Ldap("A1"), WalSamples.Ldap("A2"));
        Hold("B1", "B2");

        Assert.Equal("A1", WalSamples.NameOf(_rig.SendNext()));
        Assert.Equal("A2", WalSamples.NameOf(_rig.SendNext()));
        Assert.Empty(_rig.FileNames());

        Assert.Equal(["B1", "B2"], _rig.SendAll());
        Assert.Equal((0, 0L), (_rig.Wal.QueuedCount, _rig.Wal.LostCount));
    }

    [Fact]
    public void TryPeek_WriteKeepsFailing_SendsHeldEventsWithoutDisk()
    {
        _rig.Files.FailFlushes = -1;
        _rig.StartWriter();
        Assert.True(_rig.Wal.TryEnqueue(WalSamples.Ldap("B1")));
        Assert.True(_rig.Wal.TryEnqueue(WalSamples.Ldap("B2")));
        _rig.PumpRetries(() => _rig.Wal.ReadQueueFailures().Count >= 1 && _rig.Clock.HasTimerDueIn(TimeSpan.FromSeconds(1)));

        Assert.Equal(["B1", "B2"], _rig.SendAll());

        Assert.Equal((0, 0L), (_rig.Wal.QueuedCount, _rig.Wal.LostCount));
    }

    [Fact]
    public void Complete_RetryableHeldEvent_KeepsItFirstAndWritesItWhenDiskAllows()
    {
        Hold("B1", "B2");
        Assert.True(_rig.Wal.TryPeek(out var item));

        _rig.Wal.Complete(item, SendResult.Retryable("끊김"));

        Assert.False(_rig.Wal.TryPeek(out _));
        Assert.Equal((2, 0L), (_rig.Wal.QueuedCount, _rig.Wal.LostCount));
        _rig.Drive.UsePercent(50);
        PumpSeconds(() => _rig.Wal.PendingCount == 2);
        Assert.Equal(["B1", "B2"], WalSamples.NamesIn(WalSamples.Documents(_rig.Folder)));
    }

    [Fact]
    public void Release_HeldEventWhenStopping_PutsItBackOnce()
    {
        Hold("B1", "B2");
        Assert.True(_rig.Wal.TryPeek(out var item));
        Assert.Equal(2, _rig.Wal.QueuedCount);

        _rig.Wal.Release(item);
        _rig.Wal.Complete(item, SendResult.Sent);

        Assert.Equal((2, 0L), (_rig.Wal.QueuedCount, _rig.Wal.LostCount));
        Assert.Equal(["B1", "B2"], _rig.SendAll());
    }

    [Fact]
    public async Task Complete_LastHeldEvent_EndsTheShutdownWait()
    {
        Hold("B1");
        Assert.True(_rig.Wal.TryPeek(out var item));
        var written = _rig.Wal.WaitWrittenAsync(CancellationToken.None);
        Assert.False(written.IsCompleted);

        _rig.Wal.Complete(item, SendResult.Sent);

        await written.WaitAsync(TimeSpan.FromSeconds(10));
    }

    // 상한에 막힌 묶음이 대기열로 돌아와 1초 뒤 확인을 기다리는 상태까지 간다.
    private void Hold(params string[] names)
    {
        _rig.Drive.UsePercent(96);
        _rig.StartWriter();
        foreach (var name in names)
        {
            Assert.True(_rig.Wal.TryEnqueue(WalSamples.Ldap(name)));
        }

        for (var round = 0; round < 500 && !Held(); round++)
        {
            _rig.Clock.Advance(TimeSpan.FromMilliseconds(20));
            Thread.Sleep(2);
        }

        Assert.True(Held(), "묶음을 붙잡지 않았습니다");
    }

    private bool Held() => _rig.Log.Criticals.Count > 0 && _rig.Clock.HasTimerDueIn(TimeSpan.FromSeconds(1));

    private void PumpSeconds(Func<bool> condition)
    {
        for (var round = 0; round < 500 && !condition(); round++)
        {
            _rig.Clock.Advance(TimeSpan.FromMilliseconds(100));
            Thread.Sleep(2);
        }

        Assert.True(condition());
    }
}
