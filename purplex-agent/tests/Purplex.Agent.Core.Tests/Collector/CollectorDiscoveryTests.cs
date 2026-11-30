using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Portal.Collectors;
using Purplex.Agent.Core.Tests.Fakes;

namespace Purplex.Agent.Core.Tests.Collector;

/// <summary>포털이 안 될 때 Collector에게 목록을 묻고, 아무도 답하지 않으면 직전 목록을 쓴다(COLL-001 BR-36~BR-38).</summary>
public sealed class CollectorDiscoveryTests
{
    private const string A = "http://10.0.80.11:3030";
    private const string B = "http://10.0.80.12:3030";
    private const string E = "http://10.9.0.1:3030";
    private const string F = "http://10.9.0.2:3030";

    private readonly ManualTimeProvider _clock = new();
    private readonly ListAgentLog _log = new();
    private readonly FakePortalCollectorSource _portal = new();
    private readonly FakeCollectorMemberSource _members = new();
    private readonly FoundCollectors _found = new();

    private CollectorDiscovery Discovery(IReadOnlyList<string> ldap, IReadOnlyList<string> rpc) => new(
        new CollectorDiscoverySources(_portal, _members),
        new CollectorDiscoveryOptions(new CollectorFallbacks(ldap, rpc), Tls: false),
        new CollectorDiscoveryRuntime(_found, _clock, _log));

    private IReadOnlyList<string> FoundText => [.. _found.Nodes.Select(node => $"{node.Ip}:{node.GrpcPort}")];

    private static CollectorNode Node(string ip) => new(ip, ip, 3030);

    // Scenario: COLL-001/S-24 포털이 실패하면 찾은 목록, 비상 주소 순서로 Collector에게 묻는다
    [Fact]
    [Trait("Scenario", "COLL-001/S-24")]
    public async Task RefreshAsync_PortalFailsAndFirstNodeTimesOut_AsksInOrderAndTakesFirstAnswer()
    {
        _found.Replace([Node("10.0.80.11"), Node("10.0.80.12")]);
        _members.Hang(A);
        _members.Answer(B, new ClusterMemberEntry("b", "10.0.80.12", 3030), new ClusterMemberEntry("c", "10.0.80.13", 3030));
        var discovery = Discovery([B, E], [F]);

        var refresh = discovery.RefreshAsync(CancellationToken.None);
        Assert.True(SpinWait.SpinUntil(() => _members.Asked.Count == 1, TimeSpan.FromSeconds(10)));
        _clock.Advance(TimeSpan.FromMilliseconds(5000));
        await refresh.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal([A, B], _members.Asked);
        Assert.Equal(["10.0.80.12:3030", "10.0.80.13:3030"], FoundText);
        Assert.Contains($"Collector에게서 목록을 받지 못했습니다: {A}: 응답 시간 초과 (5000ms)", _log.Warnings);
        Assert.Contains($"Collector에게서 목록을 받았습니다: {B} 실행 중 2개 (10.0.80.12:3030, 10.0.80.13:3030)", _log.Infos);
    }

    // Scenario: COLL-001/S-25 아무도 답하지 않으면 직전 목록을 쓴다
    [Theory]
    [Trait("Scenario", "COLL-001/S-25")]
    [InlineData("10.0.80.11", "10.0.80.11:3030", A)]
    [InlineData("", "", E)]
    public async Task RefreshAsync_NobodyAnswers_KeepsPreviousListAndFallsBackWhenEmpty(string previous, string after, string ldapTarget)
    {
        _found.Replace(previous.Length == 0 ? [] : [Node(previous)]);
        _members.Fail(A, "gRPC Unavailable: refused");
        _members.Fail(E, "gRPC Unavailable: refused");
        var discovery = Discovery([E], []);

        await discovery.RefreshAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(after.Length == 0 ? [] : [after], FoundText);
        Assert.Equal([ldapTarget], CollectorTargetChoice.Choose(_found.Nodes, [E], tls: false));
        Assert.Contains($"Collector에게서 목록을 받지 못했습니다: {E}: gRPC Unavailable: refused", _log.Warnings);
    }

    // Scenario: COLL-001/S-26 실행 중 0개 응답과 형식이 잘못된 구성원
    [Fact]
    [Trait("Scenario", "COLL-001/S-26")]
    public async Task RefreshAsync_PortalHasNoRunningNodeAndMembersAreMalformed_KeepsOnlyValidMember()
    {
        _portal.Answer = new PortalCollectorAnswer(true, []);
        _found.Replace([Node("10.0.80.11")]);
        _members.Answer(
            A,
            new ClusterMemberEntry("x", " ", 3030),
            new ClusterMemberEntry("y", "10.0.80.14", 0),
            new ClusterMemberEntry("z", "10.0.80.15", 3030));
        var discovery = Discovery([], []);

        await discovery.RefreshAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(["10.0.80.15:3030"], FoundText);
        Assert.Contains("형식이 잘못된 Collector 구성원을 건너뜁니다: 1번째 (node_id x): ip 없음", _log.Warnings);
        Assert.Contains("형식이 잘못된 Collector 구성원을 건너뜁니다: 2번째 (node_id y): grpc_port가 1~65535가 아님", _log.Warnings);
    }

    // Scenario: COLL-001/S-73 주소로 쓸 수 없는 노드 ip는 건너뛰고 전송과 목록 다시 묻기는 계속된다
    [Fact]
    [Trait("Scenario", "COLL-001/S-73")]
    public async Task RefreshAsync_PortalNodeIpIsNotAnAddress_SkipsItWithL413()
    {
        _portal.Answer = new PortalCollectorAnswer(true, [new CollectorNode("c1", "10.0.80.11:3030", 3030), new CollectorNode("c2", "10.0.80.12", 3030)]);
        var discovery = Discovery([], []);

        await discovery.RefreshAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(["10.0.80.12:3030"], FoundText);
        Assert.Contains("형식이 잘못된 Collector 구성원을 건너뜁니다: 1번째 (node_id c1): ip가 주소가 아님", _log.Warnings);
    }

    // Scenario: COLL-001/S-73 주소로 쓸 수 없는 노드 ip는 건너뛰고 전송과 목록 다시 묻기는 계속된다
    [Fact]
    [Trait("Scenario", "COLL-001/S-73")]
    public async Task RefreshAsync_MemberIpIsNotAnAddress_SkipsItButKeepsIpv6AndHostName()
    {
        _found.Replace([Node("10.0.80.11")]);
        _members.Answer(
            A,
            new ClusterMemberEntry("x", "10.0.80.11:3030", 3030),
            new ClusterMemberEntry("y", "collector a", 3030),
            new ClusterMemberEntry("v6", "fd00::11", 3030),
            new ClusterMemberEntry("h", "collector-a.corp.example", 3030));
        var discovery = Discovery([], []);

        await discovery.RefreshAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(["fd00::11:3030", "collector-a.corp.example:3030"], FoundText);
        Assert.Contains("형식이 잘못된 Collector 구성원을 건너뜁니다: 1번째 (node_id x): ip가 주소가 아님", _log.Warnings);
        Assert.Contains("형식이 잘못된 Collector 구성원을 건너뜁니다: 2번째 (node_id y): ip가 주소가 아님", _log.Warnings);
    }
}
