using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Core.Wal;

namespace Purplex.Agent.Core.Tests.Wal;

/// <summary>세그먼트 끝의 쓰다 만 이벤트와 쓰는 중인 묶음(PIPE-001 BR-15·BR-24).</summary>
public sealed class WalTailTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    // Scenario: PIPE-001/S-32 이전 실행이 쓰다 끊긴 끝 이벤트만 잃는다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-32")]
    public async Task OpenPrevious_TornLastEvent_LosesItAndNextWriteStartsNewSegment()
    {
        var folder = _temp.PathOf("ldap-queue");
        var torn = WalSamples.Records(WalRecordTests.SizedEvent(1200), 2);
        var first = WalSamples.SegmentPath(folder, 1);
        WalSamples.WriteSegment(folder, 1, WalSamples.Segment(1, [.. WalSamples.Records(WalSamples.Ldap("E1"), 1), torn[0], torn[1]]));
        var length = new FileInfo(first).Length;
        await using var rig = new WalRig(new WalRigSetup { Folder = folder });

        await rig.Wal.OpenPreviousAsync(CancellationToken.None);
        Assert.True(rig.Wal.TryPeek(out var item));
        rig.Write(WalSamples.Ldap("E3"));

        Assert.Equal("E1", WalSamples.NameOf(item.Event));
        Assert.Equal(1, rig.Wal.LostCount);
        Assert.Contains("WAL에서 읽을 수 없는 이벤트를 버렸습니다: LDAP segment-00000001.wal (쓰는 중에 멈춘 이벤트)", rig.Log.Warnings);
        Assert.Equal(length, new FileInfo(first).Length);
        Assert.Equal(["E3"], WalSamples.NamesIn(WalSamples.DocumentsIn(File.ReadAllBytes(WalSamples.SegmentPath(folder, 2)))));
    }

    // Scenario: PIPE-001/S-33 다시 보내는 쪽은 쓰는 중인 묶음을 읽지 않는다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-33")]
    public async Task TryPeek_BatchNotYetFlushed_ReadsNothingUntilFlushEnds()
    {
        await using var rig = new WalRig(new WalRigSetup { Folder = _temp.PathOf("ldap-queue") });
        rig.Files.HoldFlush = true;
        rig.StartWriter();
        Assert.True(rig.Wal.TryEnqueue(WalRecordTests.SizedEvent(1200)));
        rig.PumpUntil(() => rig.Files.FlushHeld.IsSet);

        var before = rig.Wal.TryPeek(out _);

        Assert.False(before);
        Assert.Equal(0, rig.Wal.LostCount);
        Assert.DoesNotContain(rig.Log.Warnings, line => line.StartsWith("WAL의 깨진 부분", StringComparison.Ordinal) || line.StartsWith("WAL에서 읽을 수 없는", StringComparison.Ordinal));
        rig.Files.ReleaseFlush();
        Assert.True(WalRig.WaitUntil(() => rig.Wal.PendingCount == 1));
        Assert.True(rig.Wal.TryPeek(out var after));
        Assert.Equal(WalDocument.Write(WalRecordTests.SizedEvent(1200)), WalDocument.Write(after.Event));
    }
}
