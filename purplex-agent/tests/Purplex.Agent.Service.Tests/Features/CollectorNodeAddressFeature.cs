using Purplex.Agent.Core.Tests.Fakes.Portal;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>
/// Feature: 주소로 쓸 수 없는 Collector 노드 하나가 전송과 목록 다시 묻기를 멈추게 하지 않는다(COLL-001 BR-84, BR-35, BR-44).
/// 대체: 포털 WebSocket·REST(메모리 모의 포털), Collector(메모리 gRPC 호출 가짜, URL이 되지 못하는 주소는 제품처럼 연결 만들기가 예외), 시계(가짜 시계).
/// </summary>
public sealed class CollectorNodeAddressFeature : IDisposable
{
    private const string PortAppendedNode = """[{"id":"c1","ip":"10.0.80.11:3030","grpcPort":3030,"status":"RUNNING"},{"id":"c2","ip":"10.0.80.12","grpcPort":3030,"status":"RUNNING"}]""";
    private const string C2 = CollectorRig.B;

    private readonly CollectorRig _rig = new(new CollectorRigOptions { Settings = new Dictionary<string, string> { ["ClusterDiscoveryIntervalSec"] = "10" } });

    // Scenario: COLL-001/S-73 주소로 쓸 수 없는 노드 ip는 건너뛰고 전송과 목록 다시 묻기는 계속된다
    [Fact]
    [Trait("Scenario", "COLL-001/S-73")]
    public async Task PortalNodeIpHasPort_SkipsItSendsToOtherNodeAndKeepsAsking()
    {
        // Given
        _rig.Rig.Collectors.Plan = CollectorPlan.Ok(PortAppendedNode);
        // When
        await WhenStartedSentOneEventAndClockMovedTwice();
        // Then
        Assert.Contains("형식이 잘못된 Collector 구성원을 건너뜁니다: 1번째 (node_id c1): ip가 주소가 아님", _rig.Log.Warnings);
        Assert.True(_rig.WaitForLdapTargets(C2), "전송 대상이 c2 하나가 아닙니다");
        Assert.True(PortalRig.WaitUntil(() => _rig.Links.Deliveries.Count == 1), "이벤트가 도착하지 않았습니다");
        Assert.Equal(C2, Assert.Single(_rig.Links.Deliveries).Address);
        Assert.Equal(3, _rig.Rig.Collectors.Requests.Count);
    }

    public void Dispose() => _rig.Dispose();

    /// <summary>
    /// 서비스를 시작해 LDAP 이벤트 하나를 보내고, 목록 묻기 반복이 대기를 걸 때마다 그 대기가 깨어날 시각(10초 뒤)까지 시계를 두 번 옮긴다.
    /// 대기가 걸리지 않으면(반복이 멈춤) 시계를 10초만큼 옮기고 넘어가며, 그 결과는 Then의 요청 수 단언이 잡는다.
    /// </summary>
    private async Task WhenStartedSentOneEventAndClockMovedTwice()
    {
        await _rig.Rig.StartConnectedAsync();
        Assert.True(PortalRig.WaitUntil(() => _rig.Rig.Collectors.Requests.Count == 1), "첫 목록 묻기가 없습니다");
        PortalRig.WaitUntil(() => _rig.Log.Infos.Any(line => line.StartsWith("Collector 전송 대상을 바꿨습니다: LDAP gRPC", StringComparison.Ordinal)));
        _rig.EnqueueLdap(1);
        _rig.StartConsumer();
        _rig.WaitForQueueEmpty();
        var clock = _rig.DiscoveryClock ?? throw new InvalidOperationException("목록 묻기 반복의 시계를 감싸지 못했습니다");
        for (var seen = 0; seen < 2; seen++)
        {
            var expected = seen + 2;
            if (SpinWait.SpinUntil(() => clock.WakeUps.Count > seen, TimeSpan.FromSeconds(5)))
            {
                _rig.Rig.Advance(clock.WakeUps[seen] - _rig.Rig.Clock.GetUtcNow());
            }
            else
            {
                _rig.Rig.AdvanceSeconds(10);
            }

            PortalRig.WaitUntil(() => _rig.Rig.Collectors.Requests.Count >= expected);
        }

        _rig.Rig.Settle();
    }
}
