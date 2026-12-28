using Purplex.Agent.Core.Events;

namespace Purplex.Agent.Core.Tests.Support;

/// <summary>실제 EventWal의 묶음 쓰기를 가짜 시계로 20ms 묶음, 100ms 다시 시도 두 번만큼 옮기는 도구(PIPE-001 BR-12·BR-13).</summary>
internal static class WalBatches
{
    /// <summary>이벤트 하나를 넣고 3번 시도가 모두 실패해 붙잡아 둘 때까지 옮긴다. 잃지는 않는다.</summary>
    public static void Hold(WalRig rig, NormalizedEvent item)
    {
        var failures = rig.Wal.ReadQueueFailures().Count;
        Attempt(rig, item);
        Assert.True(WalRig.WaitUntil(() => rig.Wal.ReadQueueFailures().Count == failures + 1), "묶음을 붙잡지 않았습니다");
        Assert.Equal(0, rig.Wal.LostCount);
    }

    /// <summary>붙잡아 둔 묶음을 다시 쓰다가 3번 더 실패할 때까지 옮긴다.</summary>
    public static void FailAgain(WalRig rig)
    {
        var failures = rig.Wal.ReadQueueFailures().Count;
        AdvanceToTimer(rig, 1000);
        rig.PumpRetries(() => rig.Wal.ReadQueueFailures().Count == failures + 1);
    }

    /// <summary>이벤트 하나를 넣고 두 번 실패한 뒤 세 번째에 쓸 때까지 옮긴다.</summary>
    public static void WriteAfterTwoFailures(WalRig rig, NormalizedEvent item)
    {
        var pending = rig.Wal.PendingCount;
        Attempt(rig, item);
        Assert.True(WalRig.WaitUntil(() => rig.Wal.PendingCount == pending + 1), "세 번째 시도에 쓰지 않았습니다");
    }

    private static void Attempt(WalRig rig, NormalizedEvent item)
    {
        rig.StartWriter();
        Assert.True(rig.Wal.TryEnqueue(item), "쓰기 대기열에 넣지 못했습니다");
        AdvanceToTimer(rig, 20);
        AdvanceToTimer(rig, 100);
        AdvanceToTimer(rig, 100);
    }

    private static void AdvanceToTimer(WalRig rig, int ms)
    {
        Assert.True(WalRig.WaitUntil(() => rig.Clock.HasTimerDueIn(TimeSpan.FromMilliseconds(ms))), $"{ms}ms 뒤의 타이머가 없습니다");
        rig.Clock.Advance(TimeSpan.FromMilliseconds(ms));
    }
}
