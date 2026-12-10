using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using Purplex.Agent.Communication.Portal;
using Purplex.Agent.Core.Portal;
using Purplex.Agent.Core.Portal.Collectors;
using Purplex.Agent.Core.Tests.Portal;

namespace Purplex.Agent.Communication.Tests;

/// <summary>Collector 목록 요청의 인증서 판단은 포털 WebSocket과 같은 포털 TLS 규칙이다(PORTAL-003 BR-45).</summary>
public sealed class CollectorCertificateTests
{
    private const string RestUrl = "https://mgmt-server:443/api/cluster/collectors/running";
    private const string WebSocketUrl = "wss://mgmt-server:443/ws/agent";
    private static readonly X509Certificate2 CompanyCa = PortalCertificates.CreateCa("CompanyCA");
    private static readonly X509Certificate2 SelfSigned = PortalCertificates.CreateCa("mgmt-server");
    private static readonly X509Certificate2 SignedByCompany = PortalCertificates.CreateServer(CompanyCa, "mgmt-server");
    private static readonly X509Certificate2 SignedForOtherHost = PortalCertificates.CreateServer(CompanyCa, "other-host");

    private static bool Judge(RemoteCertificateValidationCallback? callback, X509Certificate2 server, SslPolicyErrors errors) =>
        callback is not null && callback(new object(), server, null, errors);

    // Scenario: PORTAL-003/S-52 Collector 요청의 인증서 판단은 포털 WebSocket과 같은 포털 TLS 규칙을 쓴다
    [Theory]
    [Trait("Scenario", "PORTAL-003/S-52")]
    [InlineData(true, false, "self", true)]
    [InlineData(false, true, "company", true)]
    [InlineData(false, true, "other", true)]
    [InlineData(false, true, "unknown-ca", false)]
    [InlineData(false, false, "self", false)]
    public void Callbacks_SameCertificate_AgreeOnAcceptOrReject(bool skipVerify, bool hasCompanyCa, string certificate, bool expected)
    {
        var (server, errors) = certificate switch
        {
            "self" => (SelfSigned, SslPolicyErrors.RemoteCertificateChainErrors),
            "company" => (SignedByCompany, SslPolicyErrors.RemoteCertificateChainErrors),
            "unknown-ca" => (SelfSigned, SslPolicyErrors.RemoteCertificateChainErrors),
            _ => (SignedForOtherHost, SslPolicyErrors.RemoteCertificateChainErrors | SslPolicyErrors.RemoteCertificateNameMismatch),
        };
        var ca = hasCompanyCa ? CompanyCa : null;

        var rest = CollectorCertificateCallback.Create(new CollectorListRequest { Url = RestUrl, InsecureSkipVerify = skipVerify }, ca);
        var socket = PortalCertificateCallback.Create(new PortalConnectRequest { Url = WebSocketUrl, InsecureSkipVerify = skipVerify }, ca);

        Assert.Equal(expected, Judge(rest, server, errors));
        Assert.Equal(expected, Judge(socket, server, errors));
    }

    // Scenario: PORTAL-003/S-52 Collector 요청의 인증서 판단은 포털 WebSocket과 같은 포털 TLS 규칙을 쓴다
    [Fact]
    [Trait("Scenario", "PORTAL-003/S-52")]
    public void Create_PlainHttpAddress_HasNothingToVerify()
    {
        var rest = CollectorCertificateCallback.Create(new CollectorListRequest { Url = "http://10.0.0.9:18080/api/cluster/collectors/running" }, null);

        Assert.Null(rest);
    }
}
