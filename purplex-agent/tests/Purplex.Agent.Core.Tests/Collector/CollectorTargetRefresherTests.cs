using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Portal.Collectors;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Collector;

/// <summary>전송 대상 반영 주기(COLL-001 BR-40). 스트림을 남기고 닫는 쪽은 Communication 시험이 본다.</summary>
public sealed class CollectorTargetRefresherTests
{
    private const string A = "http://10.0.80.11:3030";
    private const string B = "http://10.0.80.12:3030";
    private const string C = "http://10.0.80.13:3030";

    private static CollectorNode Node(string ip) => new(ip, ip, 3030);

    // Scenario: COLL-001/S-28 전송 대상은 TopologyRefreshIntervalSec 안에 반영하고 비어 있으면 바로 반영한다
    [Fact]
    [Trait("Scenario", "COLL-001/S-28")]
    public void Start_FoundListChanges_AppliesAtOnceWhenEmptyAndOtherwiseOnNextPeriod()
    {
        var clock = new ManualTimeProvider();
        var log = new ListAgentLog();
        var found = new FoundCollectors();
        var sink = new RecordingTargetSink();
        var settings = new CollectorTargetSettings(new CollectorFallbacks([], []), Tls: false, Period: TimeSpan.FromSeconds(60));
        using var refresher = new CollectorTargetRefresher(settings, new CollectorTargetPorts(found, sink, clock, log));
        IReadOnlyList<string> LdapNow() => refresher.Current(CollectorChannel.Ldap);
        int LdapChanges() => log.Infos.Count(line => line.StartsWith("Collector 전송 대상을 바꿨습니다: LDAP gRPC ", StringComparison.Ordinal));

        refresher.Start();
        clock.Advance(TimeSpan.FromSeconds(1));
        found.Replace([Node("10.0.80.11"), Node("10.0.80.12")]);
        var atOneSecond = LdapNow();
        var changesAtOneSecond = LdapChanges();
        clock.Advance(TimeSpan.FromSeconds(69));
        found.Replace([Node("10.0.80.12"), Node("10.0.80.13")]);
        clock.Advance(TimeSpan.FromSeconds(49));
        var beforePeriod = LdapNow();
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.True(SpinWait.SpinUntil(() => LdapNow().SequenceEqual([B, C]), TimeSpan.FromSeconds(10)));
        clock.Advance(TimeSpan.FromSeconds(10));

        Assert.Equal([A, B], atOneSecond);
        Assert.Equal(1, changesAtOneSecond);
        Assert.Contains($"Collector 전송 대상을 바꿨습니다: LDAP gRPC 2개 ({A}, {B})", log.Infos);
        Assert.Equal([A, B], beforePeriod);
        Assert.Equal(2, LdapChanges());
        Assert.Contains($"Collector 전송 대상을 바꿨습니다: LDAP gRPC 2개 ({B}, {C})", log.Infos);
        Assert.Equal([B, C], sink.Calls.Last(call => call.Channel == CollectorChannel.Ldap).Targets);
    }
}
