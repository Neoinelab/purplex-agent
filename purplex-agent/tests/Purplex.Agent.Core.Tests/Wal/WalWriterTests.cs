using Purplex.Agent.Core.Tests.Fakes;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Wal;

/// <summary>쓰기 대기열, 묶음 쓰기, 3번 시도, 디스크 상한(PIPE-001 BR-9·BR-12·BR-13·BR-41~BR-43).</summary>
public sealed class WalWriterTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    private WalRig NewRig(Func<Purplex.Agent.Core.Wal.WalOptions, Purplex.Agent.Core.Wal.WalOptions>? tune = null) =>
        new(new WalRigSetup { Folder = _temp.PathOf("ldap-queue"), Tune = tune ?? (options => options) });

    private static Purplex.Agent.Core.Events.NormalizedEvent[] Events(string prefix, int count) =>
        [.. Enumerable.Range(1, count).Select(index => WalSamples.Ldap($"{prefix}{index}"))];

    private static void Enqueue(WalRig rig, IEnumerable<Purplex.Agent.Core.Events.NormalizedEvent> items)
    {
        foreach (var item in items)
        {
            Assert.True(rig.Wal.TryEnqueue(item));
        }
    }

    /// <summary>쓰기 작업이 <paramref name="ms"/> 뒤 타이머를 걸 때까지 기다렸다가 그만큼 시계를 옮긴다.</summary>
    private static void AdvanceToTimer(WalRig rig, int ms)
    {
        Assert.True(WalRig.WaitUntil(() => rig.Clock.HasTimerDueIn(TimeSpan.FromMilliseconds(ms))), $"{ms}ms 뒤의 타이머가 없습니다");
        rig.Clock.Advance(TimeSpan.FromMilliseconds(ms));
    }

    private static int[] Offsets(IEnumerable<DateTimeOffset> times, DateTimeOffset start) =>
        [.. times.Select(time => (int)(time - start).TotalMilliseconds)];

    // Scenario: PIPE-001/S-18 묶음 쓰기는 3번까지 시도한다
    [Theory]
    [Trait("Scenario", "PIPE-001/S-18")]
    [InlineData(0, new[] { 20 })]
    [InlineData(2, new[] { 20, 120, 220 })]
    [InlineData(3, new[] { 20, 120, 220 })]
    public async Task RunWriter_FlushFailsFirstTimes_RetriesEvery100msUpToThree(int failures, int[] attempts)
    {
        await using var rig = NewRig();
        rig.Files.FailFlushes = failures;
        var start = rig.Clock.GetUtcNow();
        var items = Events("E", 10);
        rig.StartWriter();

        Enqueue(rig, items);
        AdvanceToTimer(rig, 20);
        for (var attempt = 1; attempt < attempts.Length; attempt++)
        {
            Assert.True(WalRig.WaitUntil(() => rig.Files.FlushTimes.Count == attempt));
            AdvanceToTimer(rig, 100);
        }

        Assert.True(WalRig.WaitUntil(() => rig.Files.FlushTimes.Count == attempts.Length && (rig.Wal.PendingCount + rig.Wal.LostCount) == 10));
        rig.Clock.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal(attempts, Offsets(rig.Files.FlushTimes, start));
        if (failures < 3)
        {
            Assert.Equal((10L, 0L), (rig.Wal.PendingCount, rig.Wal.LostCount));
            var expectedLength = WalSamples.HeaderBytes + items.Sum(item => WalSamples.Records(item, 1).Sum(record => record.Length));
            Assert.Equal(expectedLength, new FileInfo(WalSamples.SegmentPath(rig.Folder, 1)).Length);
            Assert.Equal(items.Select(WalSamples.NameOf), WalSamples.NamesIn(WalSamples.Documents(rig.Folder)));
        }
        else
        {
            Assert.Equal((0L, 10L), (rig.Wal.PendingCount, rig.Wal.LostCount));
            Assert.Contains("WAL에 쓰지 못해 이벤트를 잃었습니다: LDAP 10개 (IOException: 디스크 오류)", rig.Log.Warnings);
        }
    }

    // Scenario: PIPE-001/S-19 쓰기 대기열이 가득 차면 잃고 경고는 60초에 한 줄이다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-19")]
    public async Task TryEnqueue_QueueFull_LosesAndWarnsOncePerMinute()
    {
        await using var rig = NewRig(options => options with { ProducerCapacity = 2 });
        var accepted = new List<bool>();

        accepted.AddRange(Events("A", 5).Select(rig.Wal.TryEnqueue));
        rig.Clock.Advance(TimeSpan.FromMilliseconds(1));
        rig.Clock.Advance(TimeSpan.FromMilliseconds(29_999));
        accepted.Add(rig.Wal.TryEnqueue(WalSamples.Ldap("B")));
        rig.Clock.Advance(TimeSpan.FromMilliseconds(31_000));
        accepted.Add(rig.Wal.TryEnqueue(WalSamples.Ldap("C")));
        rig.Clock.Advance(TimeSpan.FromMilliseconds(1));

        Assert.Equal([true, true, false, false, false, false, false], accepted);
        Assert.Equal((2, 5L), (rig.Wal.QueuedCount, rig.Wal.LostCount));
        Assert.Equal(
            ["WAL 쓰기 대기열이 가득 차 이벤트를 잃었습니다: LDAP 3개", "WAL 쓰기 대기열이 가득 차 이벤트를 잃었습니다: LDAP 2개"],
            rig.Log.Warnings);
    }

    // Scenario: PIPE-001/S-21 묶음은 256개가 모이거나 20ms가 지나면 쓴다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-21")]
    public async Task RunWriter_TwoEventsFiveMsApart_WritesOneBatchAt20ms()
    {
        await using var rig = NewRig();
        var start = rig.Clock.GetUtcNow();
        rig.StartWriter();

        Assert.True(rig.Wal.TryEnqueue(WalSamples.Ldap("A")));
        // 첫 이벤트가 건 20ms 묶음 타이머가 생긴 뒤에 5ms만 진행한다. 5ms에 울리는 타이머는 없다(BR-12).
        Assert.True(WalRig.WaitUntil(() => rig.Clock.HasTimerDueIn(TimeSpan.FromMilliseconds(20))), "20ms 뒤의 타이머가 없습니다");
        rig.Clock.Advance(TimeSpan.FromMilliseconds(5));
        Assert.True(rig.Wal.TryEnqueue(WalSamples.Ldap("B")));
        AdvanceToTimer(rig, 15);

        Assert.True(WalRig.WaitUntil(() => rig.Wal.PendingCount == 2));
        Assert.Equal([20], Offsets(rig.Files.FlushTimes, start));
    }

    // Scenario: PIPE-001/S-21 묶음은 256개가 모이거나 20ms가 지나면 쓴다
    [Theory]
    [Trait("Scenario", "PIPE-001/S-21")]
    [InlineData(300)]
    [InlineData(256)]
    public async Task RunWriter_ManyAtOnce_Writes256ImmediatelyAndRestWithin20ms(int count)
    {
        await using var rig = NewRig();
        var start = rig.Clock.GetUtcNow();
        rig.StartWriter();

        Enqueue(rig, Events("E", count));
        Assert.True(WalRig.WaitUntil(() => rig.Wal.PendingCount == 256), "256개를 바로 쓰지 않았습니다");
        rig.Clock.Advance(TimeSpan.FromMilliseconds(20));
        Assert.True(WalRig.WaitUntil(() => rig.Wal.PendingCount == count));
        rig.Clock.Advance(TimeSpan.FromMilliseconds(20));

        var offsets = Offsets(rig.Files.FlushTimes, start);
        Assert.Equal(count == 256 ? 1 : 2, offsets.Length);
        Assert.Equal(0, offsets[0]);
        Assert.All(offsets, offset => Assert.InRange(offset, 0, 20));
    }

    // Scenario: PIPE-001/S-41 디스크 상한이면 3번 확인한 뒤 잃고 Critical 로그는 상태가 시작될 때 한 번이다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-41")]
    public async Task RunWriter_DiskAboveLimit_LosesBatchesAndCriticalOnceThenResumes()
    {
        await using var rig = NewRig();
        rig.Drive.UsePercent(96);
        var start = rig.Clock.GetUtcNow();
        rig.StartWriter();

        Enqueue(rig, Events("A", 10));
        AdvanceToTimer(rig, 20);
        AdvanceToTimer(rig, 100);
        AdvanceToTimer(rig, 100);
        Assert.True(WalRig.WaitUntil(() => rig.Wal.LostCount == 10));
        rig.Clock.Advance(TimeSpan.FromMilliseconds(780));
        Enqueue(rig, Events("B", 10));
        AdvanceToTimer(rig, 20);
        AdvanceToTimer(rig, 100);
        AdvanceToTimer(rig, 100);
        Assert.True(WalRig.WaitUntil(() => rig.Wal.LostCount == 20));
        rig.Clock.Advance(TimeSpan.FromMilliseconds(780));
        rig.Drive.UsePercent(50);
        rig.Clock.Advance(TimeSpan.FromMilliseconds(1000));
        Enqueue(rig, Events("C", 10));
        AdvanceToTimer(rig, 20);

        Assert.True(WalRig.WaitUntil(() => rig.Wal.PendingCount == 10));
        Assert.Equal([20, 120, 220], Offsets(rig.Drive.ReadTimes.Take(3), start));
        Assert.Equal([$"디스크 사용률이 상한에 이르러 WAL에 쓰지 못합니다: LDAP {rig.Folder} (사용률 96.0%, 상한 95%)"], rig.Log.Criticals);
        Assert.Equal("WAL에 쓰지 못해 이벤트를 잃었습니다: LDAP 10개 (디스크 사용률 상한)", rig.Log.Warnings.First(line => line.StartsWith("WAL에 쓰지 못해", StringComparison.Ordinal)));
        Assert.Contains($"WAL 쓰기를 다시 시작합니다: LDAP {rig.Folder}", rig.Log.Infos);
        Assert.Equal(["C1", "C2", "C3", "C4", "C5", "C6", "C7", "C8", "C9", "C10"], WalSamples.NamesIn(WalSamples.Documents(rig.Folder)));
    }

    // Scenario: PIPE-001/S-42 드라이브 용량을 읽지 못하면 확인을 건너뛰고 쓴다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-42")]
    public async Task RunWriter_DriveReadThrows_WritesAnyway()
    {
        await using var rig = NewRig();
        rig.Drive.Failure = new IOException("드라이브를 읽지 못함");

        rig.Write(Events("E", 3));

        Assert.Equal((3L, 0L), (rig.Wal.PendingCount, rig.Wal.LostCount));
        Assert.Equal(3, WalSamples.Documents(rig.Folder).Count);
    }
}
