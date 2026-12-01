using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Health;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Settings;
using Purplex.Agent.Core.Tests.Support;

namespace Purplex.Agent.Core.Tests.Health;

/// <summary>상태 정보의 숫자 필드와 규칙 필드(HEALTH-001 BR-16, BR-18, BR-19, BR-23).</summary>
public sealed class AgentHealthComposerTests
{
    private static readonly DateTimeOffset LdapWrittenAt = new(2026, 12, 1, 8, 0, 5, TimeSpan.Zero);
    private static readonly DateTimeOffset RpcWrittenAt = new(2026, 12, 1, 8, 0, 3, TimeSpan.Zero);

    // Scenario: HEALTH-001/S-26 숫자 필드는 포털 heartbeat와 같은 원천으로 센다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-26")]
    public void Compose_PortalNumbersAndRuntimeCounters_CopiesNumbersAndDerivesAllowedAndUptime()
    {
        var rig = new HealthComposerRig();
        rig.Counts.Value = new PortalCounts(3, 120, 5400, 5400, 7);
        rig.Queues.Channels[EventOrigin.Ldap] = new ChannelQueueReading(7, 2, 3, 0, 0);
        for (var index = 0; index < 5400; index++)
        {
            rig.Runtime.RecordGeneral(blocked: index < 10);
        }

        var health = rig.Compose();

        Assert.Equal((3L, 120L, 5400L, 5400L, 7L), (health.EventsPerSecond, health.EventsPerMinute, health.EventsPerHour, health.AcceptedPerDay, health.FailedCount));
        Assert.Equal(12, health.PendingQueueCount);
        Assert.Equal((5400L, 10L, 5390L), (health.TotalProcessed, health.BlockedCount, health.AllowedCount));
        Assert.Equal(3630, health.UptimeSec);
        Assert.Equal((HealthSamples.ExampleTimestamp, HealthSamples.StartedAt, 30, "DC01"), (health.Timestamp, health.StartedAt, health.IntervalSec, health.AgentId));
    }

    // 폴더 없음은 -1로 넘긴다.
    // Scenario: HEALTH-001/S-28 WAL 크기는 두 폴더의 세그먼트 크기 합을 MB로 적는다
    [Theory]
    [Trait("Scenario", "HEALTH-001/S-28")]
    [InlineData(3145728L, 524288L, 3.5)]
    [InlineData(0L, 0L, 0.0)]
    [InlineData(1048577L, 0L, 1.0)]
    [InlineData(5243L, 0L, 0.01)]
    [InlineData(5242L, 0L, 0.0)]
    [InlineData(-1L, -1L, 0.0)]
    public void Compose_SegmentBytes_RoundsSumToMegabytes(long ldap, long rpc, double expected)
    {
        var rig = new HealthComposerRig();
        rig.Queues.Channels[EventOrigin.Ldap] = new ChannelQueueReading(0, 0, 0, 0, ldap < 0 ? null : ldap);
        rig.Queues.Channels[EventOrigin.Rpc] = new ChannelQueueReading(0, 0, 0, 0, rpc < 0 ? null : rpc);

        var health = rig.Compose();

        Assert.Equal(expected, health.QueueSizeMb);
    }

    // Scenario: HEALTH-001/S-29 규칙 수·버전은 공유 메모리에 마지막으로 쓴 문서의 값이다
    [Theory]
    [Trait("Scenario", "HEALTH-001/S-29")]
    [InlineData(ProtectionMode.Both, 4, "2026.11.02-1", 2, "", "2026-12-01T08:00:05Z")]
    [InlineData(ProtectionMode.Ldap, 4, "2026.11.02-1", 0, "", "2026-12-01T08:00:05Z")]
    [InlineData(ProtectionMode.Rpc, 0, "", 2, "", "2026-12-01T08:00:03Z")]
    public void Compose_PublishedDocuments_ReportsRulesOfEnabledChannels(ProtectionMode mode, int lc, string lv, int rc, string rv, string at)
    {
        var rig = new HealthComposerRig();
        rig.Rules.Record(EventOrigin.Ldap, new PublishedRuleSet(4, "2026.11.02-1", LdapWrittenAt));
        rig.Rules.Record(EventOrigin.Rpc, new PublishedRuleSet(2, string.Empty, RpcWrittenAt));

        var health = rig.Compose(mode);

        Assert.Equal((lc, lv, rc, rv), (health.LdapRuleCount, health.LdapRuleVersion, health.RpcRuleCount, health.RpcRuleVersion));
        Assert.Equal(DateTimeOffset.Parse(at, System.Globalization.CultureInfo.InvariantCulture), health.LastRuleDeployedAt);
    }

    // Scenario: HEALTH-001/S-29 규칙 수·버전은 공유 메모리에 마지막으로 쓴 문서의 값이다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-29")]
    public void Compose_NothingPublished_ReportsZeroEmptyAndNoTime()
    {
        var rig = new HealthComposerRig();

        var health = rig.Compose();

        Assert.Equal((0, string.Empty, 0, string.Empty), (health.LdapRuleCount, health.LdapRuleVersion, health.RpcRuleCount, health.RpcRuleVersion));
        Assert.Null(health.LastRuleDeployedAt);
    }
}
