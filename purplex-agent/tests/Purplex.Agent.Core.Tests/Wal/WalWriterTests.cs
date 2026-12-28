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

        Assert.True(WalRig.WaitUntil(() => rig.Files.FlushTimes.Count == attempts.Length && (rig.Wal.PendingCount == 10 || rig.Wal.ReadQueueFailures().Count == 1)));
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
            // 3번 모두 실패해도 잃지 않고 붙잡아 둔다.
            Assert.Equal((10, 0L, 0L), (rig.Wal.QueuedCount, rig.Wal.PendingCount, rig.Wal.LostCount));
            Assert.Equal([$"WAL에 쓰지 못해 이벤트를 붙잡아 두고 다시 씁니다: LDAP {rig.Folder} (IOException: 디스크 오류)"], rig.Log.Warnings);
        }
    }

    [Fact]
    public async Task RunWriter_WriteKeepsFailing_HoldsBatchWithOneWarningThenWritesInOrder()
    {
        await using var rig = NewRig();
        rig.Files.FailFlushes = 9;
        rig.StartWriter();

        Enqueue(rig, Events("A", 10));
        rig.PumpRetries(() => rig.Wal.ReadQueueFailures().Count >= 1);
        Enqueue(rig, Events("B", 10));
        rig.PumpRetries(() => rig.Wal.PendingCount == 20);

        Assert.Equal((3L, 9L, 0L), (rig.Wal.ReadQueueFailures().Count, rig.Wal.WriteErrorCount, rig.Wal.LostCount));
        Assert.Single(rig.Log.Warnings);
        Assert.Contains($"WAL 쓰기를 다시 시작합니다: LDAP {rig.Folder}", rig.Log.Infos);
        Assert.Equal([.. Events("A", 10).Concat(Events("B", 10)).Select(WalSamples.NameOf)], WalSamples.NamesIn(WalSamples.Documents(rig.Folder)));
    }

    [Fact]
    public async Task RunWriter_OpenSegmentKeepsFailing_MovesToNewSegmentAndLeavesNoExtraFiles()
    {
        // 열어 둔 파일이 망가지면 같은 파일에는 몇 번을 다시 써도 실패한다.
        await using var rig = NewRig();
        rig.Write(Events("A", 2));
        rig.Files.BrokenFile = Path.GetFileName(WalSamples.SegmentPath(rig.Folder, 1));

        Enqueue(rig, Events("B", 2));
        rig.PumpRetries(() => rig.Wal.PendingCount == 4);

        Assert.Equal(2, rig.FileNames().Count(name => name.EndsWith(".wal", StringComparison.Ordinal)));
        Assert.Equal(["A1", "A2", "B1", "B2"], rig.SendAll());
        Assert.Equal(0, rig.Wal.LostCount);
        Assert.Empty(rig.FileNames());
    }

    [Fact]
    public async Task RunWriter_FailedFileCannotBeRolledBack_DoesNotPileUpFiles()
    {
        await using var rig = NewRig();
        rig.Files.FailFlushes = -1;
        rig.Files.FailSetLength = true;
        rig.StartWriter();

        Enqueue(rig, Events("A", 2));
        rig.PumpRetries(() => rig.Wal.ReadQueueFailures().Count >= 3);

        // 실패할 때마다 새 파일을 만들므로, 지우지 않으면 1초에 3개씩 쌓인다.
        Assert.InRange(rig.FileNames().Count, 0, 1);
        Assert.Equal((2, 0L), (rig.Wal.QueuedCount, rig.Wal.LostCount));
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

    // Scenario: PIPE-001/S-41 디스크 상한이면 쓰지 않고 붙잡아 두었다가 내려가면 쓴다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-41")]
    public async Task RunWriter_DiskAboveLimit_HoldsBatchWithOneCriticalThenWritesWhenBelow()
    {
        await using var rig = NewRig();
        rig.Drive.UsePercent(96);
        var start = rig.Clock.GetUtcNow();
        rig.StartWriter();

        Enqueue(rig, Events("A", 10));
        AdvanceToTimer(rig, 20);
        AdvanceToTimer(rig, 100);
        AdvanceToTimer(rig, 100);
        // 붙잡은 동안은 1초마다 다시 확인하고, 새로 들어온 이벤트는 뒤에 줄을 선다.
        Assert.True(WalRig.WaitUntil(() => rig.Clock.HasTimerDueIn(TimeSpan.FromMilliseconds(1000))), "1초 뒤에 다시 확인하지 않습니다");
        Assert.Equal((10, 0L, 0L), (rig.Wal.QueuedCount, rig.Wal.PendingCount, rig.Wal.LostCount));
        Assert.Empty(rig.FileNames());
        Enqueue(rig, Events("B", 10));
        AdvanceToTimer(rig, 1000);
        rig.PumpUntil(() => rig.Drive.ReadTimes.Count >= 4);
        rig.Drive.UsePercent(50);
        rig.PumpUntil(() => rig.Wal.PendingCount == 20);

        Assert.Equal([20, 120, 220], Offsets(rig.Drive.ReadTimes.Take(3), start));
        Assert.Equal([$"디스크 사용률이 상한에 이르러 WAL에 쓰지 못합니다: LDAP {rig.Folder} (사용률 96.0%, 상한 90%)"], rig.Log.Criticals);
        Assert.Equal(0, rig.Wal.LostCount);
        Assert.Contains($"WAL 쓰기를 다시 시작합니다: LDAP {rig.Folder}", rig.Log.Infos);
        Assert.Equal([.. Events("A", 10).Concat(Events("B", 10)).Select(WalSamples.NameOf)], WalSamples.NamesIn(WalSamples.Documents(rig.Folder)));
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
        rig.Write(Events("F", 1));
        Assert.Single(rig.Log.Warnings, line => line.Contains("드라이브 용량을 읽지 못해", StringComparison.Ordinal));
    }
}
