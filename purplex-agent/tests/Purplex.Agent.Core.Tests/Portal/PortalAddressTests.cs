using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Core.Tests.Portal;

/// <summary>포털 주소와 경로로 WebSocket 연결 주소를 만든다(PORTAL-001 BR-12).</summary>
public sealed class PortalAddressTests
{
    // Scenario: PORTAL-001/S-14 포털 주소와 경로로 연결 주소를 만든다
    [Theory]
    [Trait("Scenario", "PORTAL-001/S-14")]
    [InlineData("https://mgmt-server:443", "/ws/agent", "wss://mgmt-server:443/ws/agent")]
    [InlineData("http://10.0.0.9:18080/", "/ws/agent", "ws://10.0.0.9:18080/ws/agent")]
    [InlineData("https://portal.example/purplex", "/ws/agent", "wss://portal.example/purplex/ws/agent")]
    [InlineData("HTTPS://portal.example//", "/agent", "wss://portal.example/agent")]
    public void WebSocketUrl_PortalUrlAndPath_BuildsConnectionUrl(string url, string path, string expected)
    {
        var actual = PortalAddress.WebSocketUrl(url, path);

        Assert.Equal(expected, actual);
    }
}
