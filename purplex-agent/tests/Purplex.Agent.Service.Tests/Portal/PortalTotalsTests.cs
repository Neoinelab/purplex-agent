using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Core.Wal;
using Purplex.Agent.Service.Bootstrap;
using Purplex.Agent.Service.Portal;

namespace Purplex.Agent.Service.Tests.Portal;

/// <summary>포털 숫자 pendingQueueCount·failedCountHour의 원천(PIPE-001 BR-39·BR-40). 실제 큐·WAL·consumer를 컨테이너에 넣고 조립 코드로 숫자를 만든다.</summary>
public sealed class PortalTotalsTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    private static PortalEventTotals Totals(ConsumerRig rig)
    {
        var services = new ServiceCollection();
        services.AddSingleton(rig.Queue);
        services.AddSingleton(rig.Consumer);
        services.AddKeyedSingleton(EventOrigin.Ldap, rig.Ldap.Wal);
        services.AddKeyedSingleton(EventOrigin.Rpc, rig.Rpc.Wal);
        PortalTotalsWiring.AddTotals(services);
        return services.BuildServiceProvider().GetRequiredService<PortalEventTotals>();
    }

    private static NormalizedEvent[] Many(Func<string, NormalizedEvent> make, string prefix, int count) =>
        [.. Enumerable.Range(1, count).Select(index => make($"{prefix}{index}"))];

    private static void AdvanceWhenDue(ConsumerRig rig, int ms)
    {
        Assert.True(WalRig.WaitUntil(() => rig.Clock.HasTimerDueIn(TimeSpan.FromMilliseconds(ms))), $"{ms}ms 타이머가 없습니다");
        rig.Clock.Advance(TimeSpan.FromMilliseconds(ms));
    }

    // Scenario: PIPE-001/S-38 pendingQueueCount는 메모리 큐와 쓰기 대기열과 WAL의 합이다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-38")]
    public async Task Pending_QueueWriteQueuesAndWals_AreAdded()
    {
        WalSamples.WriteSegment(_temp.PathOf("ldap-queue"), 1, WalSamples.SegmentOf(1, Many(name => WalSamples.Ldap(name), "L", 100)));
        WalSamples.WriteSegment(_temp.PathOf("rpc-queue"), 1, WalSamples.SegmentOf(1, Many(name => WalSamples.Rpc(name), "R", 7)));
        await using var rig = new ConsumerRig(_temp);
        await rig.Ldap.Wal.OpenPreviousAsync(CancellationToken.None);
        await rig.Rpc.Wal.OpenPreviousAsync(CancellationToken.None);
        rig.Enqueue(Many(name => WalSamples.Ldap(name), "M", 5));
        Assert.All(Many(name => WalSamples.Ldap(name), "Q", 2), item => Assert.True(rig.Ldap.Wal.TryEnqueue(item)));
        Assert.True(rig.Rpc.Wal.TryEnqueue(WalSamples.Rpc("Q3")));

        var pending = Totals(rig).Pending;

        Assert.Equal(115, pending);
    }

    // Scenario: PIPE-001/S-39 failedCountHour에는 잃은 이벤트만 더한다
    [Fact]
    [Trait("Scenario", "PIPE-001/S-39")]
    public async Task Lost_EachLossKindOnceAndWalEventsNot_SumsToFifteen()
    {
        var unreadable = Enumerable.Range(1, 4).SelectMany(serial => WalRecords.Split("{\"v\":1,"u8, serial, 500)!).ToArray();
        WalSamples.WriteSegment(_temp.PathOf("ldap-queue"), 1, WalSamples.Segment(1, unreadable));
        await using var rig = new ConsumerRig(
            _temp,
            clock => new RecordingTransport(clock)
            {
                Behavior = (item, _, _) => Task.FromResult(WalSamples.NameOf(item) == "drop"
                    ? SendResult.Unsendable("메시지가 상한 4194304바이트를 넘음 (4194400바이트)")
                    : SendResult.Retryable("연결할 Collector가 없습니다")),
            },
            options => options with { ProducerCapacity = 3 });
        await rig.Ldap.Wal.OpenPreviousAsync(CancellationToken.None);

        // 쓰기 대기열 가득 참 2. 나머지 3은 쓰기에 계속 실패해 붙잡아 두며 아직 잃은 것이 아니다(RPC WAL)
        Assert.Equal(3, Many(name => WalSamples.Rpc(name), "F", 5).Count(rig.Rpc.Wal.TryEnqueue));
        rig.Rpc.Files.FailFlushes = -1;
        rig.Rpc.StartWriter();
        AdvanceWhenDue(rig, 20);
        AdvanceWhenDue(rig, 100);
        AdvanceWhenDue(rig, 100);
        Assert.True(WalRig.WaitUntil(() => rig.Rpc.Wal.ReadQueueFailures().Count >= 1));
        Assert.Equal((3, 2L), (rig.Rpc.Wal.QueuedCount, rig.Rpc.Wal.LostCount));

        // 보낼 수 없음 1, 다시 보낼 수 있음으로 WAL에 들어간 50, WAL에서 읽을 수 없음 4(LDAP)
        rig.Enqueue([WalSamples.Ldap("drop"), .. Many(name => WalSamples.Ldap(name), "W", 50)]);
        rig.Start();
        Assert.True(WalRig.WaitUntil(() => rig.Queue.Count == 0 && rig.Consumer.FailedCount == 1));
        rig.Ldap.PumpUntil(() => rig.Ldap.Wal.PendingCount == 50 && rig.Ldap.Wal.LostCount == 4);
        await rig.StopAsync();

        // 멈출 때 옮기지 못함 5와 붙잡아 둔 3(RPC WAL 쓰기 오류가 5000ms 안에 풀리지 않음)
        rig.Enqueue(Many(name => WalSamples.Rpc(name), "S", 5));
        var spill = new WalShutdownSpill(rig.Sources, new WalSpillReporting(rig.Log, rig.Clock)).RunAsync(CancellationToken.None);
        AdvanceWhenDue(rig, 5000);
        Assert.Equal(5, (await spill.WaitAsync(TimeSpan.FromSeconds(10))).Lost);

        var lost = Totals(rig).Lost;

        Assert.Equal(15, lost);
    }
    [Fact]
    public void Lost_AgentQueueAndTwoDllChannels_SumsOnlyEventLosses()
    {
        var ldap = new RuntimeCounters();
        var rpc = new RuntimeCounters();
        ldap.DllLosses.Observe(0, 5, 2);
        rpc.DllLosses.Observe(10, 3, 1);
        rpc.DllLosses.Observe(20, 2, 1);
        var queue = new EventMemoryQueue(1);
        queue.Enqueue(WalSamples.Ldap("first"));
        queue.Enqueue(WalSamples.Ldap("second"));
        var services = new ServiceCollection();
        services.AddSingleton(ldap);
        services.AddKeyedSingleton(RpcChannelWiring.ServiceKey, rpc);
        services.AddSingleton(queue);
        PortalTotalsWiring.AddTotals(services);
        using var provider = services.BuildServiceProvider();

        var lost = provider.GetRequiredService<PortalEventTotals>().Lost;

        Assert.Equal(15, lost);
    }
}
