using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using Purplex.Agent.Core.Portal;

namespace Purplex.Agent.Core.Tests.Portal;

/// <summary>포털 인증서 검증 판단(PORTAL-001 BR-13).</summary>
public sealed class PortalCertificateTests
{
    private static readonly X509Certificate2 Ca1 = PortalCertificates.CreateCa("CA1");
    private static readonly X509Certificate2 Ca2 = PortalCertificates.CreateCa("CA2");
    private static readonly X509Certificate2 Server = PortalCertificates.CreateServer(Ca1, "mgmt-server");

    private static X509Certificate2? PickCa(string name) => name switch
    {
        "CA1" => Ca1,
        "CA2" => Ca2,
        _ => null,
    };

    // Scenario: PORTAL-001/S-16 인증서 검증 판단은 설정에 따라 세 갈래이다
    [Theory]
    [Trait("Scenario", "PORTAL-001/S-16")]
    [InlineData(true, "없음", SslPolicyErrors.RemoteCertificateChainErrors, true)]
    [InlineData(false, "CA1", SslPolicyErrors.None, true)]
    [InlineData(false, "CA1", SslPolicyErrors.RemoteCertificateChainErrors, true)]
    [InlineData(false, "CA2", SslPolicyErrors.RemoteCertificateChainErrors, false)]
    [InlineData(false, "없음", SslPolicyErrors.RemoteCertificateChainErrors, false)]
    [InlineData(false, "없음", SslPolicyErrors.None, true)]
    public void Accepts_CertificateFromServer_FollowsThreeWays(bool skip, string caName, SslPolicyErrors windowsResult, bool expected)
    {
        var policy = new PortalCertificatePolicy(skip, PickCa(caName));

        var accepted = PortalCertificateJudge.Accepts(policy, new PortalCertificateCheck(Server, "mgmt-server", windowsResult));

        Assert.Equal(expected, accepted);
    }

    // Scenario: PORTAL-001/S-17 사설 CA가 서명했어도 이름이 다르면 거부한다
    [Fact]
    [Trait("Scenario", "PORTAL-001/S-17")]
    public void Accepts_PrivateCaButNameMismatch_Rejects()
    {
        var policy = new PortalCertificatePolicy(false, Ca1);
        var windowsResult = SslPolicyErrors.RemoteCertificateChainErrors | SslPolicyErrors.RemoteCertificateNameMismatch;

        var accepted = PortalCertificateJudge.Accepts(policy, new PortalCertificateCheck(Server, "10.0.0.9", windowsResult));

        Assert.False(accepted);
    }
}
