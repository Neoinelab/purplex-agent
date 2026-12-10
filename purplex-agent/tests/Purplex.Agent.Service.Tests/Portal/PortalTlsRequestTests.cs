using Purplex.Agent.Core.Portal;
using Purplex.Agent.Service.Portal;

namespace Purplex.Agent.Service.Tests.Portal;

/// <summary>PortalTls에 따른 WebSocket의 검증 설정과 클라이언트 인증서(PORTAL-001 BR-15).</summary>
public sealed class PortalTlsRequestTests
{
    // Scenario: PORTAL-001/S-78 PortalTls에 따라 WebSocket의 검증 설정과 클라이언트 인증서를 정한다
    [Theory]
    [Trait("Scenario", "PORTAL-001/S-78")]
    [InlineData(true, true, @"C:\t\client.crt")]
    [InlineData(false, false, "")]
    public void Apply_PortalTlsSetting_DecidesSkipAndClientCertificate(bool portalTls, bool skip, string certificatePath)
    {
        var options = new PortalOptions
        {
            AgentId = "DC01",
            Url = "wss://mgmt-server:443/ws/agent",
            BaseUrl = "https://mgmt-server:443",
            UsesTls = true,
            TlsSetting = portalTls,
            InsecureSkipVerify = true,
            ClientCertificate = new PortalClientCertificateFiles(@"C:\t\client.crt", @"C:\t\client.key"),
            HeartbeatInterval = TimeSpan.FromSeconds(10),
        };
        var security = new RestSecurity(null, true, null, null);

        var request = PortalHandshakeRequests.Compose(options, security);

        Assert.Equal(skip, request.InsecureSkipVerify);
        Assert.Equal(certificatePath, request.ClientCertificate?.CertPath ?? string.Empty);
    }
}
