using Microsoft.Extensions.DependencyInjection;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Tests.Support;
using Purplex.Agent.Core.Wal;
using Purplex.Agent.Service.Portal;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Health;

/// <summary>
/// 조립된 서비스의 상태 정보가 LDAP·RPC 두 채널을 어떻게 합치고 나누는지(HEALTH-001 BR-18, BR-23, BR-48).
/// 호스트를 시작하지 않고 조립만 한 뒤 <see cref="IAgentHealthComposer"/>가 만든 상태 정보로 확인한다.
/// </summary>
public sealed class HealthFiguresTests
{
    private const string RpcKey = "rpc";

    // Scenario: HEALTH-001/S-26 숫자 필드는 포털 heartbeat와 같은 원천으로 센다
    [Theory]
    [Trait("Scenario", "HEALTH-001/S-26")]
    [InlineData(true)]
    [InlineData(false)]
    public void Compose_BothChannelsProcessed_SumsCountsAndTakesLaterEventTime(bool ldapRecordedLast)
    {
        using var rig = new HealthRig();
        var clock = rig.Host.Clock;
        var ldap = rig.Portal.Get<RuntimeCounters>();
        var rpc = rig.Host.Host.Services.GetRequiredKeyedService<RuntimeCounters>(RpcKey);
        var second = ldapRecordedLast ? ldap : rpc;
        Record(ldap, processed: 5, blocked: 2);
        Record(rpc, processed: 3, blocked: 1);
        var firstAt = clock.GetUtcNow();
        clock.Advance(TimeSpan.FromSeconds(10));
        Record(second, processed: 1, blocked: 0);

        var health = rig.Portal.Get<IAgentHealthComposer>().Compose(clock.GetUtcNow(), []);

        Assert.Equal((9L, 3L, 6L), (health.TotalProcessed, health.BlockedCount, health.AllowedCount));
        Assert.Equal(health.TotalProcessed, rig.Portal.Get<PortalEventTotals>().Processed);
        Assert.Equal(firstAt.AddSeconds(10), health.LastEventAt);
    }

    // Scenario: HEALTH-001/S-28 WAL 크기는 두 폴더의 세그먼트 크기 합을 MB로 적는다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-28")]
    public void Compose_WalFoldersWithOtherFiles_CountsOnlySegmentFilesInSize()
    {
        using var rig = new HealthRig();
        var reader = rig.Portal.Get<IHealthQueueReader>();
        WriteFolder(rig, EventOrigin.Ldap, segmentBytes: [524288, 524288], otherBytes: 3_000_000);
        WriteFolder(rig, EventOrigin.Rpc, segmentBytes: [524288], otherBytes: 2_000_000);

        var health = rig.Portal.Get<IAgentHealthComposer>().Compose(rig.Host.Clock.GetUtcNow(), []);

        Assert.Equal(1_048_576L, reader.Read(EventOrigin.Ldap)!.SegmentBytes);
        Assert.Equal(524_288L, reader.Read(EventOrigin.Rpc)!.SegmentBytes);
        Assert.Equal((1.5, 1.0), (health.QueueSizeMb, health.Metrics.LdapQueueSizeMb));
    }

    // Scenario: HEALTH-001/S-51 지표 값은 마지막 판정에서 꺼내고 두 pending의 합은 pendingQueueCount다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-51")]
    public void Compose_MemoryQueueHoldsBothChannels_SplitsPendingByChannelAndSumsToPendingQueueCount()
    {
        using var rig = new HealthRig();
        var queue = rig.Portal.Get<EventMemoryQueue>();
        queue.Enqueue(WalSamples.Ldap("a"));
        queue.Enqueue(WalSamples.Ldap("b"));
        queue.Enqueue(WalSamples.Rpc("c"));

        var health = rig.Portal.Get<IAgentHealthComposer>().Compose(rig.Host.Clock.GetUtcNow(), []);

        Assert.Equal((2L, 1L), (health.Metrics.LdapPending, health.Metrics.RpcPending));
        Assert.Equal(health.Metrics.LdapPending + health.Metrics.RpcPending, health.PendingQueueCount);
        Assert.Equal(3L, health.PendingQueueCount);
    }

    private static void Record(RuntimeCounters counters, int processed, int blocked)
    {
        for (var index = 0; index < processed; index++)
        {
            counters.RecordGeneral(blocked: index < blocked);
        }
    }

    // 세그먼트 파일 몇 개와 세그먼트가 아닌 큰 파일(진행 위치 파일, 그 밖의 파일)을 폴더에 만든다.
    private static void WriteFolder(HealthRig rig, EventOrigin channel, int[] segmentBytes, int otherBytes)
    {
        var folder = rig.Host.Host.Services.GetRequiredKeyedService<IWalFolder>(channel);
        Assert.StartsWith(rig.Host.ProgramData, folder.Path, StringComparison.OrdinalIgnoreCase);
        Directory.CreateDirectory(folder.Path);
        for (var index = 0; index < segmentBytes.Length; index++)
        {
            File.WriteAllBytes(Path.Combine(folder.Path, WalSegmentHeader.FileName(index + 1)), new byte[segmentBytes[index]]);
        }

        File.WriteAllBytes(Path.Combine(folder.Path, WalPositionFile.FileName), new byte[otherBytes]);
        File.WriteAllBytes(Path.Combine(folder.Path, "notes.txt"), new byte[otherBytes]);
    }
}
