using Purplex.Agent.Core.Portal.Collectors;
using Purplex.Agent.Core.Tests.Contracts;
using Purplex.Agent.Core.Tests.Fakes.Portal;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>Feature: 에이전트는 서비스를 시작할 때 포털 REST로 실행 중인 Collector 목록을 한 번 묻는다(PORTAL-003 BR-44~BR-53, BR-62).</summary>
public sealed class CollectorListFeature
{
    private const string Failed = "포털에서 Collector 목록을 받지 못했습니다: ";
    private const string Url = "https://mgmt-server:443/api/cluster/collectors/running";

    // 다시 묻기를 끈 설정(COLL-001 BR-35). 한 번만 묻는 시나리오가 준비 조건으로 쓴다.
    private static readonly Dictionary<string, string> NoRediscovery = new() { ["ClusterDiscoveryIntervalSec"] = "0" };

    private static IReadOnlyList<CollectorNode> NodesOf(LogRig rig) => rig.Rig.Get<RunningCollectors>().Nodes;

    // Scenario: PORTAL-003/S-50 요청은 GET에 Bearer 헤더를 싣고 5초 안에 답이 없으면 시간 초과로 실패한다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-50")]
    public async Task Start_AnswerComesAfterSixSeconds_FailsWithTimeoutAndSendsBearerGet()
    {
        // Given
        var plan = new CollectorPlan { Delay = TimeSpan.FromSeconds(6), Body = [(byte)'['] };
        using var rig = new LogRig(new LogRigOptions { Collector = plan });
        // When
        await rig.Rig.StartAsync();
        Assert.True(PortalRig.WaitUntil(() => rig.Rig.Collectors.Requests.Count == 1));
        Thread.Sleep(80);
        rig.AdvanceSeconds(6);
        // Then
        Assert.True(rig.WaitForWarning(Failed + "시간 초과 (5000ms)"));
        var request = Assert.Single(rig.Rig.Collectors.Requests);
        Assert.Equal(Url, request.Url);
        Assert.Equal("Bearer tok-9f3a-SECRET", request.Authorization);
        Assert.Equal("application/json", request.Accept);
    }

    // Scenario: PORTAL-003/S-51 성공이 아닌 응답 코드는 그 코드로 실패를 알린다
    [Theory]
    [Trait("Scenario", "PORTAL-003/S-51")]
    [InlineData(401, "HTTP 401 (포털 토큰을 확인하세요)")]
    [InlineData(404, "HTTP 404")]
    [InlineData(503, "HTTP 503")]
    public async Task Start_NonSuccessStatus_WarnsWithCodeAndKeepsListEmpty(int status, string cause)
    {
        // Given
        using var rig = new LogRig(new LogRigOptions { Collector = CollectorPlan.Status(status) });
        // When
        await rig.Rig.StartAsync();
        // Then
        Assert.True(rig.WaitForWarning(Failed + cause));
        Assert.Empty(NodesOf(rig));
    }

    // Scenario: PORTAL-003/S-53 서비스 시작 때 WebSocket 연결을 기다리지 않고 Collector 목록을 한 번만 묻는다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-53")]
    public async Task Start_WebSocketAlwaysRejected_AsksCollectorsOnceWithoutWaiting()
    {
        // Given
        var gate = new TaskCompletionSource();
        var body = ContractSamples.ReadText("portal-rest/collectors-running.portal.json");
        var plan = CollectorPlan.Ok(body) with { Gate = gate.Task };
        using var rig = new LogRig(new LogRigOptions { Collector = plan, Settings = NoRediscovery });
        rig.Rig.Portal.Fallback = PortalPlan.Reject(503);
        // When
        await rig.Rig.StartAsync().WaitAsync(TimeSpan.FromSeconds(10));
        Assert.True(PortalRig.WaitUntil(() => rig.Rig.Collectors.Requests.Count == 1));
        gate.SetResult();
        rig.AdvanceSeconds(120);
        // Then
        Assert.Single(rig.Rig.Collectors.Requests);
        Assert.True(rig.WaitForInfo("Collector 목록을 받았습니다: 실행 중 2개 (10.0.80.11:3030, 10.0.80.12:3030)"));
        Assert.Equal(["c1=10.0.80.11:3030", "c2=10.0.80.12:3030"], NodesOf(rig).Select(node => $"{node.Id}={node.Ip}:{node.GrpcPort}"));
    }

    // Scenario: PORTAL-003/S-54 Collector 목록을 받지 못해도 보호와 포털 연결과 상태 사유에 영향이 없다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-54")]
    public async Task Start_CollectorListFails_ProtectionAndHeartbeatAreUnaffected()
    {
        // Given
        using var rig = new LogRig(new LogRigOptions { Collector = CollectorPlan.Status(503), Settings = NoRediscovery });
        // When
        await rig.StartConnectedAsync();
        Assert.True(rig.WaitForWarning(Failed + "HTTP 503"));
        // Then
        Assert.True(rig.Rig.Host.WaitForPaths());
        Assert.Empty(rig.Rig.Reasons);
        rig.AdvanceSeconds(30);
        Assert.True(PortalRig.WaitUntil(() => rig.SentOfType("heartbeat").Length >= 1));
        var heartbeat = rig.SentOfType("heartbeat")[0];
        Assert.Equal(("running", string.Empty), (PortalProbe.PayloadText(heartbeat, "status"), PortalProbe.PayloadText(heartbeat, "message")));
        rig.AdvanceSeconds(120);
        Assert.Single(rig.Rig.Collectors.Requests);
    }

    // Scenario: PORTAL-003/S-55 콘솔 실행과 운영 명령은 Collector 목록을 묻지 않는다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-55")]
    public async Task Start_NotServiceMode_NeverAsksCollectors()
    {
        // Given
        using var rig = new LogRig(new LogRigOptions { IsService = false });
        // When
        await rig.Rig.StartAsync();
        Thread.Sleep(300);
        rig.AdvanceSeconds(10);
        rig.Rig.StopWithoutAdvancing();
        // Then
        Assert.Empty(rig.Rig.Collectors.Requests);
    }
}
