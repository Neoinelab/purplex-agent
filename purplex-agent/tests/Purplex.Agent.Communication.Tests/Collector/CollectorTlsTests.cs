using System.Net;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Purplex.Agent.Communication.Collector;
using Purplex.Agent.Core.Collector;
using Purplex.Agent.Core.Events;
using Purplex.Agent.Core.Tests.Collector;
using Purplex.Agent.Core.Tests.Portal;
using Purplex.Agent.Core.Tests.Support;
using static Purplex.Agent.Communication.Tests.Collector.TransportRig;

namespace Purplex.Agent.Communication.Tests.Collector;

/// <summary>mTLS 설정, 연결마다 인증서 읽기, 서버 인증서 검증(COLL-001 BR-58~BR-62). 인증서는 시험이 메모리와 임시 폴더에 만든다.</summary>
public sealed class CollectorTlsTests : IDisposable
{
    private const string Secure = "https://10.0.80.11:3030";

    private readonly TempFolder _folder = new();

    private static CollectorTransportSettings Tls(string cert, string key, string ca = "") => new()
    {
        AgentIp = CollectorSamples.AgentIp,
        Tls = new CollectorTlsSettings { Enabled = true, CertPath = cert, KeyPath = key, CaCertPath = ca },
    };

    /// <summary>클라이언트 인증서와 짝이 맞는 개인키(PKCS#8 PEM). 인증서 PEM과 함께 돌려준다.</summary>
    private static (string CertificatePem, string KeyPem, string Thumbprint) ClientPair()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=purplex-agent-test", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
        return (certificate.ExportCertificatePem(), key.ExportPkcs8PrivateKeyPem(), certificate.Thumbprint);
    }

    /// <summary>주어진 CA가 서명하고 이름에 IP 하나만 든 서버 인증서.</summary>
    private static X509Certificate2 ServerWithIp(X509Certificate2 ca, string ip)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest($"CN={ip}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddIpAddress(IPAddress.Parse(ip));
        request.CertificateExtensions.Add(names.Build());
        return request.Create(ca, DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(29), [1, 2, 3, 4, 5, 6, 7, 8]);
    }

    // Scenario: COLL-001/S-46 인증서나 개인키 경로가 비면 연결하지 않는다
    [Theory]
    [Trait("Scenario", "COLL-001/S-46")]
    [InlineData("", @"C:\t\client.key", "mTLS 클라이언트 인증서가 설정되지 않았습니다 (GrpcTlsCertPath가 비어 있음)")]
    [InlineData(@"C:\t\client.crt", "", "mTLS 클라이언트 개인키가 설정되지 않았습니다 (GrpcTlsKeyPath가 비어 있음)")]
    public async Task SendAsync_CertificateOrKeyPathEmpty_ConnectsWithoutClientCertificate(string cert, string key, string cause)
    {
        await using var rig = new TransportRig(Tls(cert, key));
        rig.Targets(CollectorChannel.Ldap, Secure);

        var result = await rig.SendAsync(Ldap(0));

        Assert.Equal(SendResultKind.Sent, result.Kind);
        Assert.Null(Assert.Single(rig.Links.Requests).ClientCertificate);
        Assert.Contains(rig.Log.All, line => line.Contains(cause, StringComparison.Ordinal));
        Assert.Equal(0, rig.Links.Node("http://10.0.80.11:3030").ConnectAttempts);
        Assert.Equal(0, rig.Transport.ConsecutiveFailures(CollectorChannel.Ldap));
    }

    // Scenario: COLL-001/S-47 인증서 파일을 고치면 다시 시작하지 않아도 다음 연결부터 쓴다
    [Fact]
    [Trait("Scenario", "COLL-001/S-47")]
    public async Task SendAsync_CertificateFileFixedLater_UsesNewCertificateOnNextConnection()
    {
        var pair = ClientPair();
        var certPath = _folder.Write("client.crt", "not a pem certificate");
        var keyPath = _folder.Write("client.key", pair.KeyPem);
        await using var rig = new TransportRig(Tls(certPath, keyPath));
        rig.Targets(CollectorChannel.Ldap, Secure);

        var first = await rig.SendAsync(Ldap(0));
        _folder.Write("client.crt", pair.CertificatePem);
        rig.Targets(CollectorChannel.Ldap);
        rig.Targets(CollectorChannel.Ldap, Secure);
        var second = await rig.SendAsync(Ldap(1));

        var cause = $"mTLS 클라이언트 인증서를 읽지 못했습니다: {certPath} (CryptographicException)";
        Assert.Equal(SendResultKind.Sent, first.Kind);
        Assert.Null(rig.Links.Requests[0].ClientCertificate);
        Assert.Contains(rig.Log.All, line => line.Contains(cause, StringComparison.Ordinal));
        Assert.Equal(SendResultKind.Sent, second.Kind);
        Assert.Equal(pair.Thumbprint, rig.Links.Requests[^1].ClientCertificate!.Thumbprint);
        var keyBody = pair.KeyPem.Split('\n')[1];
        var certBody = pair.CertificatePem.Split('\n')[1];
        Assert.DoesNotContain(rig.Log.All, line => line.Contains(keyBody, StringComparison.Ordinal) || line.Contains(certBody, StringComparison.Ordinal));
    }

    // Scenario: COLL-001/S-48 서버 인증서 검증 세 갈래
    [Theory]
    [Trait("Scenario", "COLL-001/S-48")]
    [InlineData(true, false, "unsigned", true)]
    [InlineData(false, true, "p-right-ip", true)]
    [InlineData(false, true, "p-other-ip", true)]
    [InlineData(false, true, "q", false)]
    [InlineData(false, false, "p-right-ip", false)]
    [InlineData(false, true, "trusted-not-p", false)]
    public void Callback_ServerCertificate_FollowsThreeWayRule(bool skip, bool hasPrivateCa, string server, bool accepted)
    {
        using var privateCa = PortalCertificates.CreateCa("PrivateCA-P");
        using var otherCa = PortalCertificates.CreateCa("PrivateCA-Q");
        var (certificate, errors) = server switch
        {
            "unsigned" => (PortalCertificates.CreateCa("10.0.80.11"), SslPolicyErrors.RemoteCertificateChainErrors),
            "p-right-ip" => (ServerWithIp(privateCa, "10.0.80.11"), SslPolicyErrors.RemoteCertificateChainErrors),
            "p-other-ip" => (ServerWithIp(privateCa, "10.0.80.99"), SslPolicyErrors.RemoteCertificateChainErrors | SslPolicyErrors.RemoteCertificateNameMismatch),
            "trusted-not-p" => (ServerWithIp(otherCa, "10.0.80.11"), SslPolicyErrors.None),
            _ => (ServerWithIp(otherCa, "10.0.80.11"), SslPolicyErrors.RemoteCertificateChainErrors),
        };
        var callback = CollectorTrustCallback.Create(new CollectorServerTrust(skip, hasPrivateCa ? privateCa : null));

        var result = callback(new object(), certificate, null, errors);

        Assert.Equal(accepted, result);
        certificate.Dispose();
    }

    // Scenario: COLL-001/S-49 CA 파일을 읽지 못하면 서버 인증서를 검증하지 않고 연결한다
    [Fact]
    [Trait("Scenario", "COLL-001/S-49")]
    public async Task SendAsync_CaFileMissing_ConnectsWithoutVerification()
    {
        var pair = ClientPair();
        var certPath = _folder.Write("client.crt", pair.CertificatePem);
        var keyPath = _folder.Write("client.key", pair.KeyPem);
        var caPath = _folder.PathOf("missing-ca.crt");
        await using var rig = new TransportRig(Tls(certPath, keyPath, caPath));
        rig.Targets(CollectorChannel.Ldap, Secure);

        var result = await rig.SendAsync(Ldap(0));

        Assert.Equal(SendResultKind.Sent, result.Kind);
        Assert.True(Assert.Single(rig.Links.Requests).Trust.InsecureSkipVerify);
        Assert.Contains(rig.Log.All, line => line.Contains($"Collector CA 인증서를 읽지 못했습니다: {caPath} (FileNotFoundException)", StringComparison.Ordinal));
    }

    public void Dispose() => _folder.Dispose();
}
