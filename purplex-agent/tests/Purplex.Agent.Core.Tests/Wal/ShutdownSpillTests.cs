using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Core.Wal;

namespace Purplex.Agent.Core.Tests.Wal;

/// <summary>멈출 때 메모리 큐를 WAL로 옮기는 시간 상한(PIPE-001 BR-44 3단계·BR-45).</summary>
public sealed class ShutdownSpillTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    private static void AdvanceWhenDue(ConsumerRig rig, int dueMs, int advanceMs)
    {
        Assert.True(WalRig.WaitUntil(() => rig.Clock.HasTimerDueIn(TimeSpan.FromMilliseconds(dueMs))), $"{dueMs}ms 뒤의 타이머가 없습니다");
        rig.Clock.Advance(TimeSpan.FromMilliseconds(advanceMs));
    }

    // Scenario: PIPE-001/S-44 멈출 때 5000ms 안에 쓰지 못한 이벤트는 잃는다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-44")]
    public async Task Run_SlowBatches_MovesWhatFitsInFiveSecondsAndLosesRest()
    {
        await using var rig = new ConsumerRig(_temp);
        rig.Ldap.Files.FlushDelay = TimeSpan.FromMilliseconds(2000);
        rig.Enqueue([.. Enumerable.Range(1, 1000).Select(index => WalSamples.Ldap($"E{index}"))]);
        rig.Ldap.StartWriter();
        rig.Rpc.StartWriter();
        var spill = new WalShutdownSpill(rig.Sources, new WalSpillReporting(rig.Log, rig.Clock));

        var run = spill.RunAsync(CancellationToken.None);
        Assert.True(WalRig.WaitUntil(() => rig.Clock.HasTimerDueIn(TimeSpan.FromMilliseconds(5000))), "5000ms 상한 타이머가 없습니다");
        AdvanceWhenDue(rig, 2000, 2000);
        AdvanceWhenDue(rig, 2000, 2000);
        AdvanceWhenDue(rig, 2000, 1000);
        var result = await run.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(new WalSpillResult(512, 488), result);
        Assert.Equal(512, rig.Ldap.Wal.PendingCount);
        Assert.Equal(488, rig.Ldap.Wal.LostCount);
        Assert.Contains("멈추는 동안 메모리 큐의 이벤트를 모두 WAL에 옮기지 못했습니다: 옮김 512개, 잃음 488개", rig.Log.Warnings);
        Assert.Equal(0, rig.Queue.Count);
    }

    // Scenario: PIPE-001/S-76 멈추기 전부터 쓰기 대기열에 있던 이벤트의 잃음은 L510이 아니라 L501로 남긴다
    [Theory]
    [Trait("Scenario", "PIPE-001/S-76")]
    [InlineData(0, null, 300)]
    [InlineData(10, "멈추는 동안 메모리 큐의 이벤트를 모두 WAL에 옮기지 못했습니다: 옮김 0개, 잃음 10개", 310)]
    public async Task Run_WriteQueueHeldBeforeStop_ReportsItsLossAsL501(int memory, string? spillLine, int lost)
    {
        await using var rig = new ConsumerRig(_temp);
        rig.Ldap.Files.HoldFlush = true;
        try
        {
            rig.Ldap.StartWriter();
            rig.Rpc.StartWriter();
            foreach (var index in Enumerable.Range(1, 300))
            {
                Assert.True(rig.Ldap.Wal.TryEnqueue(WalSamples.Ldap($"W{index}")));
            }

            Assert.True(rig.Ldap.Files.FlushHeld.Wait(TimeSpan.FromSeconds(10)), "쓰기 작업이 묶음을 쓰기 시작하지 않았습니다");
            rig.Enqueue([.. Enumerable.Range(1, memory).Select(index => WalSamples.Ldap($"M{index}"))]);
            var spill = new WalShutdownSpill(rig.Sources, new WalSpillReporting(rig.Log, rig.Clock));

            var run = spill.RunAsync(CancellationToken.None);
            Assert.True(WalRig.WaitUntil(() => rig.Clock.HasTimerDueIn(TimeSpan.FromMilliseconds(5000))), "5000ms 상한 타이머가 없습니다");
            Assert.False(run.IsCompleted, "5000ms 전에 옮기기가 끝났습니다");
            rig.Clock.Advance(TimeSpan.FromMilliseconds(5000));
            await run.WaitAsync(TimeSpan.FromSeconds(10));

            var spillLines = rig.Log.All.Where(line => line.Contains("멈추는 동안 메모리 큐의", StringComparison.Ordinal) || line.Contains("멈추며 메모리 큐의", StringComparison.Ordinal));
            Assert.Equal(spillLine is null ? [] : [spillLine], spillLines);
            Assert.Equal(
                ["WAL에 쓰지 못해 이벤트를 잃었습니다: LDAP 300개 (멈출 때 시간 상한 5000ms)"],
                rig.Log.Warnings.Where(line => line.StartsWith("WAL에 쓰지 못해 이벤트를 잃었습니다:", StringComparison.Ordinal)));
            Assert.Equal(lost, rig.Ldap.Wal.LostCount);
        }
        finally
        {
            rig.Ldap.Files.ReleaseFlush();
        }
    }
}
