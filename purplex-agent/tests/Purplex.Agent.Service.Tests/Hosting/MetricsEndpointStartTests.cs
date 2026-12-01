using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Hosting;

/// <summary>MetricsPort 0이면 지표 주소를 열지 않는다(HEALTH-001 BR-44, 4.7절 H2). 지표 HTTP 수신은 Fake다.</summary>
public sealed class MetricsEndpointStartTests
{
    private const string NotOpened = "지표 HTTP 주소를 열지 않습니다 (MetricsPort 0)";

    // Scenario: HEALTH-001/S-52 MetricsPort가 0이면 주소를 열지 않는다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-52")]
    public async Task Start_MetricsPortZero_NeverOpensListenerAndLogsH2Once()
    {
        using var rig = new HealthRig(new HealthRigOptions { Mode = "Ldap", Settings = new Dictionary<string, string> { ["MetricsPort"] = "0" } });

        await rig.StartAsync();
        Assert.True(PortalRig.WaitUntil(() => rig.Portal.Log.Infos.Contains(NotOpened)), "H2가 없습니다");
        rig.AdvanceSeconds(30);

        Assert.Empty(rig.Host.MetricsListener.Started);
        Assert.Equal(1, rig.Portal.Log.CountOf("INF", NotOpened));
    }

    // Scenario: HEALTH-001/S-52 MetricsPort가 0이면 주소를 열지 않는다
    [Fact]
    [Trait("Scenario", "HEALTH-001/S-52")]
    public async Task Start_MetricsPortSet_OpensListenerOnThatPortAndLogsH1()
    {
        using var rig = new HealthRig(new HealthRigOptions { Mode = "Ldap", Settings = new Dictionary<string, string> { ["MetricsPort"] = "9101" } });

        await rig.StartAsync();

        Assert.True(PortalRig.WaitUntil(() => rig.Host.MetricsListener.Started.Count == 1), "지표 주소를 열지 않았습니다");
        Assert.Equal([9101], rig.Host.MetricsListener.Started);
        Assert.True(PortalRig.WaitUntil(() => rig.Portal.Log.Infos.Contains("지표 HTTP 주소를 열었습니다: http://localhost:9101/metrics")), "H1이 없습니다");
    }
}
