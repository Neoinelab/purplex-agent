using System.Text;
using Purplex.Agent.Communication.Portal;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Portal.Collectors;
using Purplex.Agent.Core.Tests.Contracts;

namespace Purplex.Agent.Integration.Tests.Portal;

/// <summary>Collector 목록 REST 어댑터가 실제 소켓의 루프백 모의 포털과 실제 포털에서 같은 계약을 지키는지 본다(PORTAL-003 BR-44~BR-48, BR-56).</summary>
public sealed class CollectorListIntegrationTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    private static async Task<CollectorListResult> AskAsync(string portalUrl, string token)
    {
        var request = new CollectorListRequest { Url = CollectorListUrl.From(portalUrl), Authorization = "Bearer " + token };
        using var cancel = new CancellationTokenSource(Limit);
        var response = await new CollectorListClient().GetAsync(request, cancel.Token);
        Assert.InRange(response.StatusCode, 200, 299);
        return CollectorListReader.Read(response.Body);
    }

    // Scenario: PORTAL-003/S-56 루프백 모의 포털의 실제 HTTP로 Collector 목록을 받는다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-56")]
    public async Task Ask_LoopbackPortal_SendsBearerGetAndReadsMixedList()
    {
        PortalIntegrationSupport.RequireLoopback();
        await using var portal = new LoopbackRestPortal { Body = new UTF8Encoding(false).GetBytes(ContractSamples.ReadText("portal-rest/collectors-mixed.portal.json")) };
        portal.Start();

        var result = await AskAsync($"http://127.0.0.1:{portal.Port}", "tok-9f3a-SECRET");

        Assert.Equal("GET", portal.Method);
        Assert.Equal("/api/cluster/collectors/running", portal.RequestPath);
        Assert.Equal("Bearer tok-9f3a-SECRET", portal.Authorization);
        Assert.Equal("application/json", portal.Accept);
        var node = Assert.Single(result.Nodes);
        Assert.Equal(("c1", "10.0.80.11", 3030), (node.Id, node.Ip, node.GrpcPort));
        Assert.Single(result.Logs, entry => entry.Severity == PortalLogSeverity.Warning && entry.Text.StartsWith("상태 값이 없는 Collector 노드를 건너뜁니다", StringComparison.Ordinal));
    }

    // Scenario: PORTAL-003/S-57 실제 포털에서 Collector 목록을 받아 읽는다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-57")]
    public async Task Ask_RealPortal_ReadsRunningNodeListWithValidPorts()
    {
        var url = PortalIntegrationSupport.RealPortalUrl();
        var token = PortalIntegrationSupport.RealPortalToken();

        var result = await AskAsync(url, token);

        Assert.False(result.Failed, result.FailureCause);
        Assert.All(result.Nodes, node => Assert.InRange(node.GrpcPort, 1, 65535));
    }
}
