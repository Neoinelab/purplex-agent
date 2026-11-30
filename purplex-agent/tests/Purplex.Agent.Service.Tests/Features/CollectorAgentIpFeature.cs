using System.Text.Json;
using Purplex.Agent.Grpc;
using Purplex.Agent.Service.Tests.Support;

namespace Purplex.Agent.Service.Tests.Features;

/// <summary>
/// Feature: Collector로 보내는 agent_ip는 포털 봉투의 agentIp와 늘 같다(COLL-001 BR-29).
/// 대체: 포털 WebSocket·REST(메모리 모의 포털), 로컬 IPv4 조회(고정 값 가짜), Collector(메모리 gRPC 호출 가짜), 시계(가짜 시계).
/// </summary>
public sealed class CollectorAgentIpFeature : IDisposable
{
    private const string A = CollectorRig.A;

    private readonly CollectorRig _rig = new();

    // Scenario: COLL-001/S-74 agent_ip는 포털 봉투와 같은 원천에서 보낼 때마다 읽는다
    [Fact]
    [Trait("Scenario", "COLL-001/S-74")]
    public async Task LocalIpLookupRecovers_NextEventCarriesSameIpAsNewPortalEnvelope()
    {
        // Given
        await GivenServiceWhoseFirstIpLookupFailed();
        // When
        SendOneEventAndWait(1);
        ReopenPortalSessionWithIp("10.0.1.20");
        SendOneEventAndWait(2);
        // Then
        var sent = _rig.Links.Deliveries.Select(delivery => LdapEvent.Parser.ParseFrom(delivery.Message).AgentIp).ToArray();
        Assert.Equal(["0.0.0.0", "10.0.1.20"], sent);
        Assert.Equal(EnvelopeAgentIp(_rig.Rig.Portal.Connections[1].Sent[0]), sent[1]);
    }

    public void Dispose() => _rig.Dispose();

    private static string EnvelopeAgentIp(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.GetProperty("agentIp").GetString()!;
    }

    private async Task GivenServiceWhoseFirstIpLookupFailed()
    {
        _rig.Rig.Ip.Address = "0.0.0.0";
        await _rig.Rig.StartConnectedAsync();
        Assert.Equal("0.0.0.0", EnvelopeAgentIp(_rig.Rig.Portal.Connections[0].Sent[0]));
        Assert.True(_rig.WaitForLdapTargets(A), "LDAP 전송 대상이 정해지지 않았습니다");
        _rig.StartConsumer();
    }

    private void SendOneEventAndWait(int deliveries)
    {
        _rig.EnqueueLdap(1);
        Assert.True(PortalRig.WaitUntil(() => _rig.Links.Deliveries.Count == deliveries), $"{deliveries}번째 이벤트가 Collector에 닿지 않았습니다");
    }

    private void ReopenPortalSessionWithIp(string address)
    {
        _rig.Rig.Ip.Address = address;
        _rig.Rig.Portal.Latest!.InjectClose(1001);
        PortalRig.WaitUntil(() => _rig.Log.Warnings.Any(line => line.StartsWith("포털 연결이 끊겼습니다", StringComparison.Ordinal)));
        _rig.Rig.AdvanceSeconds(1);
        Assert.True(_rig.Rig.WaitForConnection(2), "포털 세션이 다시 열리지 않았습니다");
    }
}
